using System.IO;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Autorun;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>The engine half of the board's unattended run. It is in the client because the way out goes through <see cref="BoardGameManager"/>, and a dedicated server never loads this assembly.</summary>
internal sealed class BoardAutorunHost : IBoardAutorunHost
{
    private readonly BoardSetupPrompt _prompt;
    private readonly string _out;
    private readonly IModLogger _logger;

    public BoardAutorunHost(BoardAutorunPlan plan, BoardSetupPrompt prompt, IModLogger logger)
    {
        _prompt = prompt;
        _out = plan.OutFolder;
        _logger = logger;
    }

    public bool AtMainMenu => BoardGameManager.IsAtMainMenu;

    public bool HideAnyInquiry()
    {
        if (!InformationManager.IsAnyInquiryActive())
            return false;

        InformationManager.HideInquiry();
        return true;
    }

    public bool Start(BoardMatchSetup setup) => _prompt.Start(setup);

    public void ReturnToMainMenu() => BoardGameManager.ReturnToMainMenu(_logger);

    public void PlayAgain() => BoardGameManager.PlayAgain();

    public void WriteFile(string name, string text)
    {
        Directory.CreateDirectory(_out);
        var part = Path.Combine(_out, name + ".tmp");
        File.WriteAllText(part, text);
        var path = Path.Combine(_out, name);
        File.Delete(path);
        File.Move(part, path);
    }

    public void TakeScreenshot(string name)
    {
        Directory.CreateDirectory(_out);
        TaleWorlds.Engine.Utilities.TakeScreenshot(Path.Combine(_out, name));
    }

    public void Quit() => TaleWorlds.Engine.Utilities.QuitGame();
}
