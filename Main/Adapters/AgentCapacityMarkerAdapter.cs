using System;
using System.IO;
using System.Text;

namespace TAOM.Adapters;

/// <summary>
/// The marker file <c>agent-capacity.inflight</c> in Documents\Mount and Blade II Bannerlord\TAOM. The write goes
/// through the file system cache to the disk (<see cref="FileOptions.WriteThrough"/> and a flush to disk), so it is there
/// even if the next instruction freezes the process.
/// </summary>
public sealed class AgentCapacityMarkerAdapter : IAgentCapacityMarkerAdapter
{
    internal const string FileName = "agent-capacity.inflight";
    private const string Unreadable = "unreadable";

    private readonly string _directory;

    public AgentCapacityMarkerAdapter()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "TAOM"))
    {
    }

    internal AgentCapacityMarkerAdapter(string directory) => _directory = directory;

    internal string FilePath => Path.Combine(_directory, FileName);

    public string? Read()
    {
        try
        {
            return File.Exists(FilePath) ? File.ReadAllText(FilePath, Encoding.UTF8) : null;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return Unreadable;
        }
    }

    public bool Write(string text)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            var bytes = new UTF8Encoding(false).GetBytes(text);
            using var stream = new FileStream(FilePath, FileMode.Create, FileAccess.Write, FileShare.Read, 4096,
                FileOptions.WriteThrough);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
        {
            return false;
        }
    }

    public void Clear()
    {
        try
        {
            File.Delete(FilePath);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            // swallow-ok: a marker that cannot be removed only skips the patch once more, and the caller has no better answer
        }
    }
}
