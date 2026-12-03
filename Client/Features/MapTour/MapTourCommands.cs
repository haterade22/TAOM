using System;
using System.Collections.Generic;
using System.IO;
using TaleWorlds.Library;
using TAOM.Features.DevConsole;

namespace TAOM.Client.Features.MapTour;

/// <summary>The <c>taom.start_map_tour</c> console command (docs/features/map-tour.md).</summary>
public static class MapTourCommands
{
    private const string Usage =
        "Usage: taom.start_map_tour [plan file | stop]\n"
        + "Stops the campaign's time, moves the camera from place to place and measures the frame with the settlements' models shown and hidden.\n"
        + "Without a plan file it measures the main party's place. The numbers go to the TAOM log as [MapTour] lines.";

    [CommandLineFunctionality.CommandLineArgumentFunction("start_map_tour", "taom")]
    public static string StartMapTour(List<string> strings) => TaomConsole.RunInCampaign(strings, Usage, Run);

    private static string Run(List<string> args)
    {
        var tour = IoC.Resolve<MapTourControl>();
        var argument = string.Join(" ", args).Trim().Trim('"');
        if (argument.Equals("stop", StringComparison.OrdinalIgnoreCase))
            return tour.Stop() ? "The tour is stopped and the models are back." : "No tour runs.";

        if (argument.Length > 0 && !File.Exists(argument))
            return "No plan file at " + argument + "\n" + Usage;

        return tour.Start(argument.Length > 0 ? File.ReadAllText(argument) : null, out var message) ? message : "Not started: " + message;
    }
}
