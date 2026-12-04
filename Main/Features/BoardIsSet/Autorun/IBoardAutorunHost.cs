namespace TAOM.Features.BoardIsSet.Autorun;

/// <summary>What the unattended run asks of the engine. The client implements it; every call is on the main thread.</summary>
internal interface IBoardAutorunHost
{
    bool AtMainMenu { get; }

    /// <summary>Hides a popup nobody will click; true when one was open.</summary>
    bool HideAnyInquiry();

    bool Start(BoardMatchSetup setup);

    void ReturnToMainMenu();

    /// <summary>What the button on the result plate does.</summary>
    void PlayAgain();

    void WriteFile(string name, string text);

    void TakeScreenshot(string name);

    void Quit();
}

/// <summary>Core's host, for a process with no client: nothing is ever at the main menu.</summary>
internal sealed class NullBoardAutorunHost : IBoardAutorunHost
{
    public bool AtMainMenu => false;

    public bool HideAnyInquiry() => false;

    public bool Start(BoardMatchSetup setup) => false;

    public void ReturnToMainMenu()
    {
    }

    public void PlayAgain()
    {
    }

    public void WriteFile(string name, string text)
    {
    }

    public void TakeScreenshot(string name)
    {
    }

    public void Quit()
    {
    }
}
