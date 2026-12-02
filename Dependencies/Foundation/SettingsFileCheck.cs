namespace TAOM.Dependencies.Foundation;

/// <summary>
/// ButterLib reads its settings file in OnSubModuleLoad as <c>new StringReader(FileHelper.GetFileContentString(path))</c>
/// after a FileExists check. The engine returns null when the read fails, so a file that exists but cannot be read
/// (an OneDrive online-only file while OneDrive is not running) makes ButterLib throw, and the engine closes the game.
/// This is the decision and the player's text. Pure: no engine types.
/// </summary>
public static class SettingsFileCheck
{
    /// <summary>True when the file is there but the engine could not read it: the case where ButterLib throws.</summary>
    public static bool CannotRead(bool exists, string? content) => exists && content == null;

    public const string Caption = "TAOM: the game cannot open your settings";

    /// <summary>
    /// Plain English with no language key: the game's text files are not loaded yet when this shows.
    /// Short steps for players who do not read logs.
    /// </summary>
    public const string Text =
        "Bannerlord cannot open its settings files, so the game will close after this message.\n\n" +
        "This usually happens when your Documents folder is kept in OneDrive and OneDrive is not running.\n\n" +
        "How to fix it:\n" +
        "A. Open the Start menu, type OneDrive, and open it. Sign in if it asks you to.\n" +
        "B. Open File Explorer and go to Documents. Right-click the \"Mount and Blade II Bannerlord\" folder and choose \"Always keep on this device\".\n" +
        "C. Start the game again.\n\n" +
        "If you do not use OneDrive, restart your computer and start the game again.";
}
