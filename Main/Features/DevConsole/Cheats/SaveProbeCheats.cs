using System;
using System.Collections.Generic;
using TAOM.Features.SaveSlimming;
using TaleWorlds.Library;

namespace TAOM.Features.DevConsole.Cheats;

/// <summary>
/// `taom.save_probe` (#1713, docs/features/save-slimming.md): a save on a chosen campaign day, so an unattended run can measure one.
/// </summary>
public static class SaveProbeCheats
{
    private const string Usage =
        "Usage: taom.save_probe <day> [name] [full|slim|compare] [keep] | taom.save_probe delete\n"
        + "Writes a save on that campaign day (0: at once); the file name is taom_probe or taom_probe_<name>. full: as the engine saves. "
        + "slim: without the empty links between factions. compare: both, one after the other, and one [Check] line with the difference. "
        + "The files are deleted when they are measured, unless 'keep' is given; delete removes only marked probe files.";

    [CommandLineFunctionality.CommandLineArgumentFunction("save_probe", "taom")]
    public static string SaveProbe(List<string> strings) =>
        TaomConsole.RunInCampaign(strings, Usage, args =>
        {
            var probe = IoC.Resolve<SaveProbeService>();
            if (args.Count == 1 && string.Equals(args[0], "delete", StringComparison.OrdinalIgnoreCase))
                return probe.DeleteFiles();

            var plan = SaveProbePlan.Parse(args, out var error);
            return plan == null ? error + "\n" + Usage : probe.Arm(plan);
        });
}
