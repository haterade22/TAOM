using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>Opens the field trial's battle (build-spec section 12): the vanilla custom battle mission with the two armies of <see cref="SeatTrialRoster"/>, refusing a roster id the game does not have. A refused duel (#1670) also writes the duel step's FAIL line, so a runner reads why.</summary>
internal sealed class CommandTrialLauncher
{
    private const float Noon = 12f;

    private readonly CommandTrialOptions _options;
    private readonly IModLogger _logger;

    internal CommandTrialLauncher(CommandTrialOptions options, IModLogger logger)
    {
        _options = options;
        _logger = logger;
    }

    /// <summary>Opens the battle the run is on, or ends that battle with the reason no mission opened.</summary>
    internal static void LaunchOrFinish(CommandTrialOptions options, IModLogger logger)
    {
        var refusal = new CommandTrialLauncher(options, logger).Launch();
        if (refusal == null)
            return;

        logger.LogError($"[SeatTrial] the launcher opened no mission, so the battle ends as {refusal}");
        CommandTrialRun.Finish(refusal);
    }

    /// <summary>Null once the mission is open, else the reason the battle cannot start: <c>start_refused</c> or <c>start_failed</c>, or <c>final</c> for a refused duel, whose FAIL line is the battle's result. Never throws.</summary>
    private string? Launch()
    {
        try
        {
            var objects = MBObjectManager.Instance;
            _logger.LogInfo($"[SeatTrial] battle {CommandTrialRun.Battle + 1} of {CommandTrialRun.Battles}");
            var row = CommandTrialRun.Duel;
            var duel = row?.Armies;
            var missing = SeatTrialRoster.Missing(id => objects.GetObject<BasicCultureObject>(id) != null,
                id => objects.GetObject<BasicCharacterObject>(id) != null, _options.Steps, duel);
            if (missing.Count > 0)
            {
                var duelStep = RolesTrialRows.DuelNamedIn(_options.Steps);
                if (duelStep)
                    _logger.LogWarning(SeatTrialRules.Line(RolesTrialRows.Duel, false, DuelTrialRules.RefusedFacts(row, missing)));
                _logger.LogError($"[SeatTrial] refused to start: the game has no [{string.Join(", ", missing)}]");
                return duelStep ? "final" : "start_refused";
            }

            var heroId = SeatTrialRoster.HeroFor(_options.Steps);
            var hero = objects.GetObject<BasicCharacterObject>(heroId);
            Game.Current.PlayerTroop = hero;

            var player = Combatant("{=!}Seat trial, defenders", CultureOf(duel?.PlayerGroup.Id, objects) ?? objects.GetObject<BasicCultureObject>(SeatTrialRoster.PlayerCultureFor(_options.Steps)), BattleSideEnum.Defender);
            player.AddCharacter(hero, 1);
            player.SetGeneral(hero);
            Fill(player, SeatTrialRoster.PlayerFor(_options.Steps, duel), objects);

            var enemy = Combatant("{=!}Seat trial, attackers", CultureOf(duel?.EnemyGroup.Id, objects) ?? objects.GetObject<BasicCultureObject>(SeatTrialRoster.EnemyCultureFor(_options.Steps)), BattleSideEnum.Attacker);
            Fill(enemy, SeatTrialRoster.EnemyFor(_options.Steps, duel), objects);

            _logger.LogInfo($"[SeatTrial] launching scene {_options.Scene}: {player.CountOfCharacters} defenders with {heroId}, {enemy.CountOfCharacters} attackers");
            BannerlordMissions.OpenCustomBattleMission(_options.Scene, hero, player, enemy, true, null, "", "", Noon);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError($"[SeatTrial] opening the mission failed: {ex}");
            return "start_failed";
        }
    }

    private static void Fill(CustomBattleCombatant side, IEnumerable<SeatTrialGroup> groups, MBObjectManager objects)
    {
        foreach (var group in groups)
            side.AddCharacter(objects.GetObject<BasicCharacterObject>(group.Id), group.Count);
    }

    /// <summary>A duel side opens with its troop's own culture; null for any other step, or a troop with no culture, so the step list's culture is used.</summary>
    private static BasicCultureObject? CultureOf(string? troopId, MBObjectManager objects) =>
        troopId == null ? null : CharacterCulture.Of(objects.GetObject<BasicCharacterObject>(troopId));

    private static CustomBattleCombatant Combatant(string name, BasicCultureObject culture, BattleSideEnum side) =>
        new(new TextObject(name), culture, new Banner(culture.Banner, culture.Color, culture.Color2)) { Side = side };
}
