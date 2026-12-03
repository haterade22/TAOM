using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using System.Xml.Xsl;
using TAOM.Core.Logging;

namespace TAOM.Features.XmlMerge;

/// <summary>
/// The engine's <c>MBObjectManager.ApplyXslt</c> (v1.5.3, MBObjectManager.cs:980-991) line for line, except that the
/// compiled stylesheet is cached. The engine compiles every stylesheet on every call; TAOM's lords.xslt alone takes 136
/// to 212 ms to compile. The cache is keyed by the full path, in any letter case, and re-validated by
/// the file's last-write time (UTC) and length, so a stylesheet edited between two loads of one process recompiles.
/// Compilation reads the file the engine's way (<c>XmlReader.Create(new StreamReader(path))</c>, default settings and
/// default <c>XsltSettings</c>), so a missing or malformed stylesheet throws what the engine throws, and nothing broken
/// is ever cached. <c>XslCompiledTransform.Transform</c> is thread-safe once loaded; the lock guards the dictionary and
/// the counters.
///
/// <para>Trade-off: a compiled stylesheet stays alive for the process (lords.xslt's holds about 11 MB of managed heap
/// once run), and a reused instance also skips the first-run JIT of its templates, about 1 s for lords.xslt. Not
/// re-validated: stylesheets pulled in by <c>xsl:include</c> or <c>xsl:import</c> (no installed one uses either), and
/// a rewrite that keeps both the length and the last-write time.</para>
/// </summary>
public sealed class XsltTransformCache : IDisposable
{
    private static readonly Regex StartsWithPattern = new Regex(
        @"starts-with\s*\(\s*@([A-Za-z_][A-Za-z0-9_.-]*)\s*,\s*(?:'([^']*)'|""([^""]*)"")\s*\)", RegexOptions.Compiled);
    private static readonly Regex AttrEqualsPattern = new Regex(
        @"@([A-Za-z_][A-Za-z0-9_.-]*)\s*=\s*(?:'([^']*)'|""([^""]*)"")", RegexOptions.Compiled);

    private readonly object _gate = new object();
    private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, InFlightWarmup> _warmups = new Dictionary<string, InFlightWarmup>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _warmupFailureLogged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private long _compiles;
    private long _cacheHits;
    private bool _disposed;

    /// <summary>Stylesheets compiled since the process started.</summary>
    public long Compiles
    {
        get { lock (_gate) return _compiles; }
    }

    /// <summary>Applications served by an already compiled stylesheet.</summary>
    public long CacheHits
    {
        get { lock (_gate) return _cacheHits; }
    }

    public XmlDocument Apply(string xsltPath, XmlDocument baseDocument) =>
        Apply(xsltPath, baseDocument, out _);

    internal XmlDocument Apply(string xsltPath, XmlDocument baseDocument, out bool cacheHit)
    {
        XslCompiledTransform transform = GetOrCompile(xsltPath, out cacheHit);

        XmlReader input = new XmlNodeReader(baseDocument);
        XmlDocument output = new XmlDocument(baseDocument.CreateNavigator().NameTable);
        using XmlWriter writer = output.CreateNavigator().AppendChild();
        transform.Transform(input, writer);
        writer.Close();
        return output;
    }

    /// <summary>Starts at most one low-priority background thread to compile and first-run <paramref name="xsltPath"/>.</summary>
    public bool StartWarmup(string xsltPath, IModLogger? logger = null) =>
        StartWarmup(xsltPath, logger, beforePublishHook: null);

    internal bool StartWarmup(string xsltPath, IModLogger? logger, Action? beforePublishHook)
    {
        if (string.IsNullOrWhiteSpace(xsltPath))
            return false;

        string key;
        try
        {
            key = NormalizeKey(xsltPath);
        }
        catch (Exception ex)
        {
            LogWarmupFailureOnce(xsltPath, xsltPath, logger, ex);
            return false;
        }

        InFlightWarmup inflight;
        lock (_gate)
        {
            if (_disposed || _entries.ContainsKey(key) || _warmups.ContainsKey(key))
                return false;
            inflight = new InFlightWarmup();
            _warmups[key] = inflight;
        }

        var thread = new Thread(() => RunWarmup(xsltPath, key, inflight, logger, beforePublishHook))
        {
            IsBackground = true,
            Priority = ThreadPriority.BelowNormal,
            Name = "TAOM-XsltWarmup",
        };
        inflight.Thread = thread;
        thread.Start();
        return true;
    }

    public void Dispose()
    {
        lock (_gate)
            _disposed = true;
    }

    internal bool WaitForWarmupForTests(string xsltPath, int timeoutMs)
    {
        string key = NormalizeKey(xsltPath);
        InFlightWarmup? inflight;
        lock (_gate)
            _warmups.TryGetValue(key, out inflight);
        return inflight == null || inflight.Done.Wait(timeoutMs);
    }

    /// <summary>Builds a synthetic input document matching every template selector in <paramref name="xsltText"/>.</summary>
    internal static XmlDocument BuildWarmupDocument(string xsltText)
    {
        var doc = new XmlDocument();
        var root = doc.CreateElement("Warmup");
        doc.AppendChild(root);

        var fallback = doc.CreateElement("_warmup");
        fallback.SetAttribute("a", "1");
        var child = doc.CreateElement("_child");
        child.InnerText = "x";
        fallback.AppendChild(child);
        root.AppendChild(fallback);

        using var sr = new StringReader(xsltText);
        using var reader = XmlReader.Create(sr);
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element
                || reader.LocalName != "template")
                continue;
            string? match = reader.GetAttribute("match");
            if (!string.IsNullOrWhiteSpace(match))
                AppendMatchingElements(doc, root, match!);
        }
        return doc;
    }

    private XslCompiledTransform GetOrCompile(string xsltPath, out bool cacheHit)
    {
        var file = new FileInfo(xsltPath);
        bool exists = file.Exists;
        DateTime stamp = exists ? file.LastWriteTimeUtc : default;
        long length = exists ? file.Length : -1;
        string key = NormalizeKey(xsltPath);

        InFlightWarmup? inflight = null;
        lock (_gate)
        {
            if (exists && _entries.TryGetValue(key, out var cached) && cached.Stamp == stamp && cached.Length == length)
            {
                _cacheHits++;
                cacheHit = true;
                return cached.Transform;
            }
            if (exists)
                _warmups.TryGetValue(key, out inflight);
        }

        if (inflight != null)
        {
            BoostPriority(inflight.Thread);
            inflight.Done.Wait();
            lock (_gate)
            {
                if (_entries.TryGetValue(key, out var warmed) && warmed.Stamp == stamp && warmed.Length == length)
                {
                    _cacheHits++;
                    cacheHit = true;
                    return warmed.Transform;
                }
            }
        }

        // Compiled outside the lock: a missing file throws FileNotFoundException from the StreamReader, as in the engine.
        var transform = new XslCompiledTransform();
        using (var text = new StreamReader(xsltPath))
        using (var stylesheet = XmlReader.Create(text))
        {
            transform.Load(stylesheet);
        }

        lock (_gate)
        {
            _compiles++;
            _entries[key] = new Entry(transform, stamp, length);
        }
        cacheHit = false;
        return transform;
    }

    private void RunWarmup(string xsltPath, string key, InFlightWarmup inflight, IModLogger? logger, Action? beforePublishHook)
    {
        bool cancelled = false;
        try
        {
            if (IsDisposed())
            {
                cancelled = true;
                return;
            }

            var file = new FileInfo(xsltPath);
            if (!file.Exists)
                throw new FileNotFoundException("Stylesheet not found for warmup.", xsltPath);
            DateTime stamp = file.LastWriteTimeUtc;
            long length = file.Length;

            string xsltText;
            using (var text = new StreamReader(xsltPath))
                xsltText = text.ReadToEnd();
            if (IsDisposed())
            {
                cancelled = true;
                return;
            }

            var transform = new XslCompiledTransform();
            using (var sr = new StringReader(xsltText))
            using (var stylesheet = XmlReader.Create(sr))
                transform.Load(stylesheet);
            if (IsDisposed())
            {
                cancelled = true;
                return;
            }

            var warmupDoc = BuildWarmupDocument(xsltText);
            using (var nullWriter = XmlWriter.Create(Stream.Null))
                transform.Transform(new XmlNodeReader(warmupDoc), nullWriter);

            beforePublishHook?.Invoke();

            lock (_gate)
            {
                if (_disposed)
                {
                    cancelled = true;
                    return;
                }
                _compiles++;
                _entries[key] = new Entry(transform, stamp, length);
            }
        }
        catch (Exception ex)
        {
            LogWarmupFailureOnce(key, xsltPath, logger, ex);
        }
        finally
        {
            if (cancelled)
                LogWarmupCancelledOnce(key, xsltPath, logger);
            lock (_gate)
            {
                if (_warmups.TryGetValue(key, out var current) && ReferenceEquals(current, inflight))
                    _warmups.Remove(key);
            }
            inflight.Done.Set();
        }
    }

    private bool IsDisposed()
    {
        lock (_gate)
            return _disposed;
    }

    private void LogWarmupFailureOnce(string key, string xsltPath, IModLogger? logger, Exception ex)
    {
        if (logger == null)
            return;
        lock (_gate)
        {
            if (!_warmupFailureLogged.Add("fail:" + key))
                return;
        }
        try
        {
            string name = Path.GetFileName(xsltPath);
            string msg = ex.Message.Replace("\r", " ").Replace("\n", " ");
            logger.LogWarning(XmlMergeLines.WarmupFailed(string.IsNullOrEmpty(name) ? xsltPath : name, ex.GetType().Name, msg));
        }
        catch
        {
        }
    }

    private void LogWarmupCancelledOnce(string key, string xsltPath, IModLogger? logger)
    {
        if (logger == null)
            return;
        lock (_gate)
        {
            if (!_warmupFailureLogged.Add("cancel:" + key))
                return;
        }
        try
        {
            string name = Path.GetFileName(xsltPath);
            logger.LogInfo(XmlMergeLines.WarmupCancelled(string.IsNullOrEmpty(name) ? xsltPath : name));
        }
        catch
        {
        }
    }

    private static void BoostPriority(Thread? thread)
    {
        if (thread == null || !thread.IsAlive)
            return;
        try { thread.Priority = ThreadPriority.Normal; }
        catch (ThreadStateException) { }
    }

    private static string NormalizeKey(string xsltPath) => Path.GetFullPath(xsltPath);

    private static void AppendMatchingElements(XmlDocument doc, XmlElement root, string match)
    {
        string normalized = Regex.Replace(match.Trim(), @"\s+", " ");
        int bracketStart = normalized.IndexOf('[');
        string elementName = bracketStart >= 0 ? normalized.Substring(0, bracketStart).Trim() : normalized;
        int slash = elementName.LastIndexOf('/');
        if (slash >= 0)
            elementName = elementName.Substring(slash + 1);
        if (!IsSimpleXmlName(elementName))
            return;

        if (bracketStart < 0)
        {
            root.AppendChild(doc.CreateElement(elementName));
            return;
        }

        int bracketEnd = normalized.LastIndexOf(']');
        if (bracketEnd <= bracketStart)
            return;

        string predicate = normalized.Substring(bracketStart + 1, bracketEnd - bracketStart - 1);
        string tail = normalized.Substring(bracketEnd + 1).Trim();
        string? targetAttr = tail.StartsWith("/@", StringComparison.Ordinal) && IsSimpleXmlName(tail.Substring(2))
            ? tail.Substring(2)
            : null;

        foreach (string branch in predicate.Split(new[] { " or " }, StringSplitOptions.RemoveEmptyEntries))
        {
            var elem = doc.CreateElement(elementName);
            foreach (Match m in StartsWithPattern.Matches(branch))
            {
                string attr = m.Groups[1].Value;
                string prefix = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                if (IsSimpleXmlName(attr))
                    elem.SetAttribute(attr, prefix + "_warmup");
            }
            foreach (Match m in AttrEqualsPattern.Matches(branch))
            {
                string attr = m.Groups[1].Value;
                string val = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                if (IsSimpleXmlName(attr))
                    elem.SetAttribute(attr, val);
            }
            if (targetAttr != null && !elem.HasAttribute(targetAttr))
                elem.SetAttribute(targetAttr, "warmup");
            if (targetAttr == null && !elem.HasAttribute("culture"))
                elem.SetAttribute("culture", "warmup");
            root.AppendChild(elem);
        }
    }

    private static bool IsSimpleXmlName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;
        if (!char.IsLetter(name[0]) && name[0] != '_')
            return false;
        for (int i = 1; i < name.Length; i++)
        {
            char c = name[i];
            if (!char.IsLetterOrDigit(c) && c != '_' && c != '-' && c != '.')
                return false;
        }
        return true;
    }

    private sealed class InFlightWarmup
    {
        public ManualResetEventSlim Done { get; } = new ManualResetEventSlim(false);
        public Thread? Thread { get; set; }
    }

    private sealed class Entry
    {
        public Entry(XslCompiledTransform transform, DateTime stamp, long length)
        {
            Transform = transform;
            Stamp = stamp;
            Length = length;
        }

        public XslCompiledTransform Transform { get; }

        public DateTime Stamp { get; }

        public long Length { get; }
    }
}
