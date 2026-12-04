using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TAOM.Core.Validation;

namespace TAOM.Features.Autorun.Scenario;

/// <summary>The parser of the arm file's <c>key=value</c> lines; <see cref="ScenarioPlan.Resolve(Func{string, string?}, Func{string, bool}, Func{string, string})"/> reads the file and calls it.</summary>
internal static class ScenarioArmFile
{
    internal static ScenarioPlan Parse(string path, string text)
    {
        var warnings = new List<string>();
        string? kind = null, outFolder = null;
        string scenario = "-", mission = "-", save = "-";
        var culture = ScenarioPlan.DefaultCulture;
        string? daysText = null, mapTour = null;
        var speed = ScenarioPlan.DefaultSpeed;
        double stall = ScenarioPlan.DefaultStallSeconds, wallLimit = ScenarioPlan.DefaultWallLimitSeconds, missionLimit = ScenarioPlan.DefaultMissionLimitSeconds;
        bool quit = false, openByDate = false;
        var commands = new List<string>();
        var after = new List<string>();
        string offerEvent = "-", choice = "-";
        var lifeDeath = ScenarioPlan.LifeDeathUnset;

        foreach (var raw in text.TrimStart('﻿').Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;

            var split = line.IndexOf('=');
            if (split <= 0)
            {
                warnings.Add("ignored line without a key: " + line);
                continue;
            }

            var key = line.Substring(0, split).Trim().ToLowerInvariant();
            var value = line.Substring(split + 1).Trim();
            switch (key)
            {
                case "kind": kind = value; break;
                case "out": outFolder = value; break;
                case "scenario": scenario = value.Length == 0 ? "-" : value; break;
                case "mission": mission = value.Length == 0 ? "-" : value; break;
                case "save": save = value.Length == 0 ? "-" : value; break;
                case "mission_limit_seconds": missionLimit = Seconds(key, value, missionLimit, warnings); break;
                case "culture": culture = value.Length == 0 ? culture : value; break;
                case "days": daysText = value; break;
                case "speed": speed = Speed(key, value, speed, warnings); break;
                case "stall_seconds": stall = Seconds(key, value, stall, warnings); break;
                case "wall_limit_seconds": wallLimit = Seconds(key, value, wallLimit, warnings); break;
                case "quit": quit = Flag(key, value, quit, warnings); break;
                case "command":
                    if (value.Length > 0) commands.Add(value);
                    break;
                case "after":
                    if (value.Length > 0) after.Add(value);
                    break;
                case "event": offerEvent = value.Length == 0 ? "-" : value; break;
                case "choice": choice = value.Length == 0 ? "-" : value.ToLowerInvariant(); break;
                case "open_by_date": openByDate = Flag(key, value, openByDate, warnings); break;
                case "map_tour": mapTour = value.Length == 0 ? null : value; break;
                case "life_death": lifeDeath = LifeDeath(key, value, warnings); break;
                default: warnings.Add("unknown key '" + key + "' ignored"); break;
            }
        }

        var days = Days(daysText, kind == ScenarioPlan.KindCampaignNew && mapTour != null ? 0 : 1, warnings);
        if (kind != ScenarioPlan.KindCampaignNew && kind != ScenarioPlan.KindCampaignLoad && kind != ScenarioPlan.KindStoryMission && kind != ScenarioPlan.KindStoryOffer)
            return ScenarioPlan.Unarmed("the arm file " + path + " needs kind=" + ScenarioPlan.KindCampaignNew + ", kind=" + ScenarioPlan.KindCampaignLoad
                + ", kind=" + ScenarioPlan.KindStoryMission + " or kind=" + ScenarioPlan.KindStoryOffer + " (got '" + (kind ?? "") + "')");

        if (string.IsNullOrEmpty(outFolder) || !IsAbsolute(outFolder!))
            return ScenarioPlan.Unarmed("the arm file " + path + " needs an absolute out=<folder> for the done file");

        var load = kind == ScenarioPlan.KindCampaignLoad;
        if (load && save == "-")
            return ScenarioPlan.Unarmed("the arm file " + path + " needs save=<save name> for kind=" + ScenarioPlan.KindCampaignLoad);
        if (load && !IsValidSaveName(save))
            return ScenarioPlan.Unarmed("the arm file " + path + " has an unusable save name '" + save + "' for kind=" + ScenarioPlan.KindCampaignLoad
                + " (give a save name without path or .sav, and no single quote)");

        var story = kind == ScenarioPlan.KindStoryMission;
        if (story && mission == "-")
            return ScenarioPlan.Unarmed("the arm file " + path + " needs mission=<story mission id> for kind=" + ScenarioPlan.KindStoryMission);

        var offer = kind == ScenarioPlan.KindStoryOffer;
        if (offer && offerEvent == "-")
            return ScenarioPlan.Unarmed("the arm file " + path + " needs event=<id> for kind=" + ScenarioPlan.KindStoryOffer);
        if (offer && choice != ScenarioPlan.ChoiceDefend && choice != ScenarioPlan.ChoiceAttack && choice != ScenarioPlan.ChoiceFate)
            return ScenarioPlan.Unarmed("the arm file " + path + " needs choice=" + ScenarioPlan.ChoiceDefend + ", choice=" + ScenarioPlan.ChoiceAttack + " or choice="
                + ScenarioPlan.ChoiceFate + " for kind=" + ScenarioPlan.KindStoryOffer + " (got '" + choice + "')");

        return new ScenarioPlan
        {
            Armed = true, Warnings = warnings, ArmPath = path, Kind = kind, OutFolder = outFolder!, Scenario = scenario, Culture = load ? "-" : culture,
            SaveName = load ? save : "-", Days = days, Speed = speed, StallSeconds = stall, WallLimitSeconds = wallLimit, Quit = quit,
            MissionId = story ? mission : "-", MissionLimitSeconds = missionLimit, Commands = commands,
            EventId = offer ? offerEvent : "-", Choice = offer ? choice : "-", AfterCommands = offer ? after : new List<string>(),
            MapTour = kind == ScenarioPlan.KindCampaignNew ? mapTour : null,
            OpenByDate = offer && openByDate, LifeDeath = kind == ScenarioPlan.KindCampaignNew ? lifeDeath : ScenarioPlan.LifeDeathUnset,
        };
    }

    private static bool IsValidSaveName(string name) =>
        name.IndexOf('/') < 0 && name.IndexOf('\\') < 0 && name.IndexOf('\'') < 0 && !name.EndsWith(".sav", StringComparison.OrdinalIgnoreCase);

    /// <summary>.NET Framework's <c>Path.IsPathRooted</c> throws on a quote, <c>&lt;</c>, <c>&gt;</c> or <c>|</c>; such a value is no folder.</summary>
    private static bool IsAbsolute(string folder)
    {
        try
        {
            return Path.IsPathRooted(folder);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Only a run that also makes a map tour has something to do with no campaign day.</summary>
    private static int Days(string? value, int least, List<string> warnings)
    {
        if (value == null)
            return ScenarioPlan.DefaultDays;
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var days) && days >= least && days <= ScenarioPlan.MaxDays)
            return days;

        warnings.Add("days='" + value + "' is not a whole number from " + least + " to " + ScenarioPlan.MaxDays + "; using " + ScenarioPlan.DefaultDays);
        return ScenarioPlan.DefaultDays;
    }

    private static float Speed(string key, string value, float fallback, List<string> warnings)
    {
        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var speed)
            && FiniteFloatValidator.IsFiniteInRange(speed, 0f, ScenarioPlan.MaxSpeed) && speed > 0f)
            return speed;

        warnings.Add(key + "='" + value + "' is not a number above 0 up to " + ScenarioPlan.Num(ScenarioPlan.MaxSpeed) + "; using " + ScenarioPlan.Num(fallback));
        return fallback;
    }

    private static double Seconds(string key, string value, double fallback, List<string> warnings)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && FiniteFloatValidator.IsFinite(seconds) && seconds > 0.0)
            return seconds;

        warnings.Add(key + "='" + value + "' is not a positive number; using " + ScenarioPlan.Num(fallback));
        return fallback;
    }

    private static int LifeDeath(string key, string value, List<string> warnings)
    {
        if (value == "0" || value == "1")
            return value[0] - '0';

        warnings.Add(key + "='" + value + "' is not 0 or 1; the box is left alone");
        return ScenarioPlan.LifeDeathUnset;
    }

    private static bool Flag(string key, string value, bool fallback, List<string> warnings)
    {
        if (value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase))
            return true;
        if (value == "0" || value.Equals("false", StringComparison.OrdinalIgnoreCase))
            return false;

        warnings.Add(key + "='" + value + "' is not 0 or 1; using " + (fallback ? 1 : 0));
        return fallback;
    }
}
