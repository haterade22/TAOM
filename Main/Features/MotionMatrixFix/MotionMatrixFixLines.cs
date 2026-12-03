using System.Globalization;

namespace TAOM.Features.MotionMatrixFix;

/// <summary>The motion matrix fix's log lines, built in one place so the tests pin their wording.</summary>
internal static class MotionMatrixFixLines
{
    internal const string Tag = "[MotionMatrix]";

    internal const string SettingOff = "setting off (MCM Dynamic Shadow Motion Fix)";

    internal const string DedicatedServer = "dedicated server, nothing is drawn";

    internal const string NotFound =
        "not found: the signature matched nothing in .text, so this engine build differs from the one it was written for";

    internal const string FoundTwice =
        "found twice: the signature matched 2 or more times in .text, so the site is ambiguous";

    internal const string AlreadyChanged =
        "already changed by another module: the site already holds the new byte order, so TAOM writes nothing";

    internal const string WriteFailed =
        "write failed: the write to the engine code failed and the engine code was left unchanged";

    internal static string On(long siteRva, double scanMs, string scanPath) =>
        string.Format(CultureInfo.InvariantCulture, "{0} ON: site=0x{1:X} scanMs={2:0.0} scan={3}", Tag, siteRva, scanMs, scanPath);

    internal static string Off(string reason) => Tag + " OFF: " + reason;

    internal static string BytesDiffer(long siteRva) =>
        string.Format(CultureInfo.InvariantCulture,
            "bytes differ: the 11 bytes at 0x{0:X} are no longer the ones the scan found, so TAOM writes nothing", siteRva);

    internal static string StateUnconfirmed(string detail) =>
        "state unconfirmed: the engine code at the site may have been changed (" + detail
            + "). Restart the game, and send this log if soldiers look wrong";
}
