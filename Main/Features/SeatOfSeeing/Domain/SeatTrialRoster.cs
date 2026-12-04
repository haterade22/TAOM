using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.Chariot;
using TAOM.Features.Elephant;
using TAOM.Features.MissionPerf;
using TAOM.Features.SkeletonBuffer;
using TAOM.Features.Spider;
using TAOM.Features.Stamina.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Features.Warg;

namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>A troop id and how many of it the trial fields.</summary>
internal sealed record SeatTrialGroup(string Id, int Count);

/// <summary>
/// The field trial's two armies (build-spec section 12): the Gondor commander's defenders and the Mordor attackers, each id checked by <see cref="Missing"/> before the mission opens.
/// </summary>
internal static class SeatTrialRoster
{
    internal const string PlayerCulture = "gondor";
    internal const string EnemyCulture = "mordor";
    internal const string Hero = "lord_1_9";

    /// <summary>Pinnath Gelin Light Horseman, a mounted troop of <c>fords_of_war/fords_troops.xml</c> (Horse and HorseHarness slots, Culture.gondor).</summary>
    internal const string MountedTroop = "fow_gondor_pg_cavalry";

    internal static readonly IReadOnlyList<SeatTrialGroup> Player = new[]
    {
        new SeatTrialGroup(SpearmenTroop, 40),
        new SeatTrialGroup("fow_gondor_ano_archer_militia", 40),
        new SeatTrialGroup(MountedTroop, 20),
    };

    internal static readonly IReadOnlyList<SeatTrialGroup> Enemy = new[]
    {
        new SeatTrialGroup("fow_mordor_orc_fighter", 120),
        new SeatTrialGroup("fow_mordor_orc_hunter", 30),
    };

    /// <summary>The cultures of the roles battle (#1649): the Gundabad army the player leads against a Rohirrim force, the culture of each troop of both files.</summary>
    internal const string RolesPlayerCulture = "gundabad";

    internal const string RolesEnemyCulture = "vlandia";

    /// <summary>
    /// The player's army of the roles battle: one hundred fifty Gundabad troops that cover every role of the Gundabad rows (shock, line, pike,
    /// berserker, shieldbearer, bowman, beast rider), weighted to shock, line and pike (<c>troops/troops_gundabad.xml</c>, roles in <c>troop_roles_generated.json</c>).
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> RolesPlayer = new[]
    {
        new SeatTrialGroup("gundabad_grunt", 40),
        new SeatTrialGroup("gundabad_sword_warrior", 20),
        new SeatTrialGroup("gundabad_brute", 30),
        new SeatTrialGroup("gundabad_veteran_spear_warrior", 30),
        new SeatTrialGroup("gundabad_veteran_berserker", 10),
        new SeatTrialGroup("gundabad_bolgs_ironfang", 8),
        new SeatTrialGroup("gundabad_archer", 8),
        new SeatTrialGroup("gundabad_tracker", 4),
    };

    /// <summary>
    /// The enemy of the roles battle: one hundred fifty Rohirrim of level 21 (<c>troops/troops_rohan.xml</c>). The riders charge the spears, the archers shoot at the shields, and
    /// the infantry holds the line, so a missile can meet a shield, a rider can meet a spear and a charge can land.
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> RolesEnemy = new[]
    {
        new SeatTrialGroup("rohan_eastemnet_elite_lancer", 50),
        new SeatTrialGroup("rohan_eastfold_veteran_bowman", 45),
        new SeatTrialGroup("rohan_edoras_veteran_swordsman", 55),
    };

    /// <summary>
    /// The player's army of the outnumbered step (#1652 slice 4): sixty Gundabad troops that the shipped Last Stand entry covers, thirty shieldbearers and thirty berserkers
    /// (<c>troops/troops_gundabad.xml</c>, roles in <c>troop_roles_generated.json</c>), both of tier seven, so the culture's never-rout rule would hold them without the hold-nerve rule
    /// and a rout (or none) in this battle shows nothing about it.
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> OutnumberedPlayer = new[]
    {
        new SeatTrialGroup("gundabad_bolgs_ironfang", 30),
        new SeatTrialGroup("gundabad_veteran_berserker", 30),
    };

    /// <summary>The enemy of the outnumbered step: one hundred eighty Rohirrim on foot, three to one, the infantry and archer ids of the roles battle (<c>troops/troops_rohan.xml</c>), so the small side can survive a melee for a while.</summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> OutnumberedEnemy = new[]
    {
        new SeatTrialGroup("rohan_edoras_veteran_swordsman", 130),
        new SeatTrialGroup("rohan_eastfold_veteran_bowman", 50),
    };

    /// <summary>
    /// The player's army of the roles_spears step (#1652 slice 10): sixty Gundabad Spearmen (<c>troops/troops_gundabad.xml</c>), whose only battle set is one spear and no shield, no sidearm and no mount,
    /// so every blow of a man who has hit another on foot is a polearm blow; their function in <c>troop_roles_generated.json</c> is spear.
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> SpearsPlayer = new[]
    {
        new SeatTrialGroup("gundabad_spear_warrior", 60),
    };

    /// <summary>The enemy of the roles_spears step: sixty Rohan foot swordsmen, the infantry id of the roles battle (<c>troops/troops_rohan.xml</c>), so every thrust lands on a man on foot.</summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> SpearsEnemy = new[]
    {
        new SeatTrialGroup("rohan_edoras_veteran_swordsman", 60),
    };

    /// <summary>
    /// The player's army of the roles_screen step (#1649): sixty Rohan riders (<c>troops/troops_rohan.xml</c>) who charge the AI side, so the AI spearmen have cavalry to screen against and to brace for.
    /// The cultures of this step are swapped (<see cref="PlayerCultureFor"/>): the riders are of <see cref="RolesEnemyCulture"/>. The roles_slow probe (#1690) fields the same armies.
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> ScreenPlayer = new[]
    {
        new SeatTrialGroup("rohan_eastemnet_elite_lancer", 60),
    };

    /// <summary>The AI side of the roles_screen step: forty Gundabad spearmen and thirty Gundabad archers (<c>troops/troops_gundabad.xml</c>), the spears to screen and brace and the archers they cover.</summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> ScreenEnemy = new[]
    {
        new SeatTrialGroup("gundabad_spear_warrior", 40),
        new SeatTrialGroup("gundabad_archer", 30),
    };

    /// <summary>
    /// The player's army of the two thousand-soldier steps (#1649): five hundred Gundabad troops, the ids and about the shares of <see cref="RolesPlayer"/>, so every role of the Gundabad rows is on the field.
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> ThousandPlayer = new[]
    {
        new SeatTrialGroup("gundabad_grunt", 130),
        new SeatTrialGroup("gundabad_sword_warrior", 70),
        new SeatTrialGroup("gundabad_brute", 100),
        new SeatTrialGroup("gundabad_veteran_spear_warrior", 100),
        new SeatTrialGroup("gundabad_veteran_berserker", 34),
        new SeatTrialGroup("gundabad_bolgs_ironfang", 26),
        new SeatTrialGroup("gundabad_archer", 26),
        new SeatTrialGroup("gundabad_tracker", 14),
    };

    /// <summary>
    /// The enemy of the two thousand-soldier steps: five hundred Rohirrim, the ids of <see cref="RolesEnemy"/> with a smaller share of riders (a rider takes two engine slots), so
    /// the whole field of 1,001 soldiers and their mounts fits the default slot budget of Large Battles at the start.
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> ThousandEnemy = new[]
    {
        new SeatTrialGroup("rohan_eastemnet_elite_lancer", 100),
        new SeatTrialGroup("rohan_eastfold_veteran_bowman", 150),
        new SeatTrialGroup("rohan_edoras_veteran_swordsman", 250),
    };

    /// <summary>
    /// The player's army of the large battle (#1690): 950 Gundabad troops on foot, all of a race that demoralizes, and all but the 60 shieldbearers of a role that bleeds, dents or suppresses. With <see cref="FullEnemy"/>, its
    /// riders' mounts and the hero it fills the default slot budget of Large Battles.
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> FullPlayer = new[]
    {
        new SeatTrialGroup("gundabad_grunt", 250),
        new SeatTrialGroup("gundabad_sword_warrior", 150),
        new SeatTrialGroup("gundabad_veteran_spear_warrior", 200),
        new SeatTrialGroup("gundabad_spear_warrior", 100),
        new SeatTrialGroup("gundabad_veteran_berserker", 70),
        new SeatTrialGroup("gundabad_bolgs_ironfang", 60),
        new SeatTrialGroup("gundabad_archer", 120),
    };

    /// <summary>The enemy of the large battle: 900 Rohirrim, bowmen, shock infantry and spearmen, who all have an effect, and 95 riders.</summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> FullEnemy = new[]
    {
        new SeatTrialGroup("rohan_eastemnet_elite_lancer", 95),
        new SeatTrialGroup("rohan_eastfold_veteran_bowman", 250),
        new SeatTrialGroup("rohan_westfold_veteran_2h_axeman", 255),
        new SeatTrialGroup("rohan_westmarches_veteran_spearman", 300),
    };

    /// <summary>The cultures of the warg battle (#1717): the Mordor army the player leads against a Rohirrim force.</summary>
    internal const string WargFullPlayerCulture = "mordor";

    internal const string WargFullEnemyCulture = "vlandia";

    /// <summary>The warg riders of the warg battle: 180 Nurn Warg Raiders, each on a warg (<c>troops/troops_mordor.xml</c>, Item.warg_brown, Monster.warg).</summary>
    internal const string WargFullRider = "mordor_warg_raider";

    /// <summary>
    /// The player's army of the warg battle (#1717): 180 warg riders and 700 Mordor orcs on foot. A rider takes two engine slots, so with <see cref="WargFullEnemy"/>, the hero and his mount the field
    /// is 1,942 slots, the same as the large battle's (<see cref="FullPlayer"/>, 1,947).
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> WargFullPlayer = new[]
    {
        new SeatTrialGroup(WargFullRider, 180),
        new SeatTrialGroup("mordor_orc_fighter", 300),
        new SeatTrialGroup("mordor_orc_warrior", 150),
        new SeatTrialGroup("mordor_orc_infantry", 100),
        new SeatTrialGroup("mordor_orc_hunter", 100),
        new SeatTrialGroup("mordor_orc_archer", 50),
    };

    /// <summary>The enemy of the warg battle: 880 Rohirrim on foot, spearmen, axemen, swordsmen and bowmen (<c>troops/troops_rohan.xml</c>), the ids of the large battle and the roles battle, none mounted.</summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> WargFullEnemy = new[]
    {
        new SeatTrialGroup("rohan_westmarches_veteran_spearman", 300),
        new SeatTrialGroup("rohan_westfold_veteran_2h_axeman", 240),
        new SeatTrialGroup("rohan_edoras_veteran_swordsman", 200),
        new SeatTrialGroup("rohan_eastfold_veteran_bowman", 140),
    };

    /// <summary>The cultures and hero of the roles_show step: Gondor with a Fountain Guard foot hero against Gundabad. The army holds no Fountain Guard: the engine spawns one man alone in each formation for the player's own troop.</summary>
    internal const string ShowPlayerCulture = "gondor";

    internal const string ShowEnemyCulture = "gundabad";

    internal const string ShowHero = "gondor_mt_fountain_guard";

    /// <summary>The player's army of the roles_show step: 220 Gondor troops across shieldbearers, spearmen (<c>gondor_osg_dome_guard</c>, level 36, function <c>spear</c>), hybrid rangers, longbowmen and swan knights.</summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> ShowPlayer = new[]
    {
        new SeatTrialGroup("gondor_mt_captain", 40),
        new SeatTrialGroup("gondor_da_swan_guard", 40),
        new SeatTrialGroup("gondor_osg_dome_guard", 40),
        new SeatTrialGroup("gondor_ithilien_ranger", 40),
        new SeatTrialGroup("gondor_mt_sharpshooter", 30),
        new SeatTrialGroup("gondor_da_swan_knight", 30),
    };

    /// <summary>The enemy of the roles_show step: 270 Gundabad troops whose roles apply lasting effects to the hero and showcase company marks.</summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> ShowEnemy = new[]
    {
        new SeatTrialGroup("gundabad_veteran_berserker", 50),
        new SeatTrialGroup("gundabad_sword_warrior", 70),
        new SeatTrialGroup("gundabad_veteran_spear_warrior", 50),
        new SeatTrialGroup("gundabad_archer", 50),
        new SeatTrialGroup("gundabad_bolgs_ironfang", 30),
        new SeatTrialGroup("gundabad_tracker", 20),
    };

    /// <summary>
    /// The player's army of the brace probe (#1652 slice 10): forty Gundabad war-pikes (<c>troops/troops_gundabad.xml</c>). Its only battle set is one Isengard pike and no shield, no mount, so the soldier is on foot and
    /// can brace (<c>Agent.CanPerformBrace</c> needs no mount, no shield and a weapon with a passive usage), and the pike's pieces are listed under the bracing weapon description of the Armory.
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> BracePlayer = new[]
    {
        new SeatTrialGroup("gundabad_guardian_of_the_tower", 40),
    };

    /// <summary>
    /// The player's army of the spear sibling of the brace probe: forty Gundabad Spearmen (<c>troops/troops_gundabad.xml</c>), whose only battle set is one <c>taom_ph_gundabad_spear_a02_t4</c> and no shield, no mount.
    /// The spear is crafted from the <c>TwoHandedPolearm</c> template, so its first usage is a plain thrust and the bracing usage is one of the later, alternative ones.
    /// </summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> BracePlayerSpear = new[]
    {
        new SeatTrialGroup("gundabad_spear_warrior", 40),
    };

    /// <summary>The enemy of the brace probe and of its spear sibling: forty Rohirrim riders, the cavalry id of the roles battle (<c>troops/troops_rohan.xml</c>), so there is a charge for a brace to meet.</summary>
    internal static readonly IReadOnlyList<SeatTrialGroup> BraceEnemy = new[]
    {
        new SeatTrialGroup("rohan_eastemnet_elite_lancer", 40),
    };

    /// <summary>Culture and 1,500-soldier Erebor dwarf infantry army fielded on both sides in <c>helmets_full_off</c> and <c>helmets_full</c> (#1728): every troop in <c>troops/troops_erebor.xml</c> is a dwarf on foot whose battle rosters all include a helmet.</summary>
    internal const string HelmetsCulture = "erebor";

    internal static readonly IReadOnlyList<SeatTrialGroup> HelmetsArmy = new[]
    {
        new SeatTrialGroup("erebor_noble_infantry", 500),
        new SeatTrialGroup("erebor_noble_longbeard", 500),
        new SeatTrialGroup("erebor_reg_warrior", 500),
    };

    internal const string SpearmenTroop = "fow_gondor_militia_spearman";

    internal const string ThrowerTroop = "gondor_har_javelineer";

    internal static readonly IReadOnlyList<string> ThrowerSteps = new[] { "advance_throwers", "advance_throwers_vanilla" };

    /// <summary>
    /// The player's army for a step list: a list that names a thousand-soldier step fields <see cref="ThousandPlayer"/> alone, one that names the large battle <see cref="FullPlayer"/>, one that names the warg battle <see cref="WargFullPlayer"/> and one that names the show step <see cref="ShowPlayer"/>, a list that names the roles step fields <see cref="RolesPlayer"/> alone, an explicit list that names a thrower step fields javelineers where the spearmen stand, so the infantry company is a pure thrower company,
    /// a list that names the outnumbered step fields <see cref="OutnumberedPlayer"/> alone, a list that names the duel step fields the troop of <paramref name="duel"/> that stands on the player's side alone (nobody when no duel is armed), a list that names the spears step fields <see cref="SpearsPlayer"/> alone, a list that names the brace probe fields <see cref="BracePlayer"/> alone, a list that names its spear sibling fields <see cref="BracePlayerSpear"/> alone,
    /// a list that names the spider, the warg or the chariot step adds the riders of <see cref="SpiderTrialRows.Riders"/>, <see cref="WargTrialRows.Riders"/> or <see cref="ChariotTrialRows.Riders"/>, and a list that names a crew step adds the beasts of <see cref="CrewTrialRows.Beasts"/> after the army.
    /// </summary>
    internal static IReadOnlyList<SeatTrialGroup> PlayerFor(string? steps, DuelArmies? duel = null)
    {
        if (RolesTrialRows.DuelNamedIn(steps))
            return duel == null ? Array.Empty<SeatTrialGroup>() : new[] { duel.PlayerGroup };
        if (HelmetsTrialRows.NamedIn(steps))
            return HelmetsArmy;
        if (RolesTrialRows.ThousandNamedIn(steps))
            return ThousandPlayer;
        if (RolesTrialRows.FullNamedIn(steps) || FarCostTrialRows.NamedIn(steps))
            return FullPlayer;
        if (RolesTrialRows.WargFullNamedIn(steps))
            return WargFullPlayer;
        if (RolesTrialRows.ShowNamedIn(steps))
            return ShowPlayer;
        if (RolesTrialRows.ScreenArmiesNamedIn(steps))
            return ScreenPlayer;
        if (RolesTrialRows.BraceProbeSpearNamedIn(steps))
            return BracePlayerSpear;
        if (RolesTrialRows.BraceProbeNamedIn(steps))
            return BracePlayer;
        if (RolesTrialRows.SpearsNamedIn(steps))
            return SpearsPlayer;
        if (RolesTrialRows.OutnumberedNamedIn(steps))
            return OutnumberedPlayer;
        if (RolesTrialRows.BattleNamedIn(steps))
            return RolesPlayer;
        var chosen = (steps ?? "").Split(',').Select(SeatTrialSteps.NameOf);
        var army = chosen.Any(s => ThrowerSteps.Contains(s))
            ? Player.Select(g => g.Id == SpearmenTroop ? g with { Id = ThrowerTroop } : g).ToList()
            : Player;
        if (SpiderTrialRows.NamedIn(steps))
            army = army.Concat(SpiderTrialRows.Riders).ToList();
        if (WargTrialRows.NamedIn(steps))
            army = army.Concat(WargTrialRows.Riders).ToList();
        if (ChariotTrialRows.NamedIn(steps))
            army = army.Concat(ChariotTrialRows.Riders).ToList();
        return CrewTrialRows.NamedIn(steps) ? army.Concat(CrewTrialRows.Beasts).ToList() : army;
    }

    /// <summary>The hero of a step list: <see cref="ShowHero"/> when it names <c>roles_show</c>, else <see cref="Hero"/>.</summary>
    internal static string HeroFor(string? steps) => RolesTrialRows.ShowNamedIn(steps) ? ShowHero : Hero;

    /// <summary>The enemy's army for a step list: the troop of <paramref name="duel"/> that stands on the enemy's side when the list names the duel step (nobody when no duel is armed), <see cref="ThousandEnemy"/> when the list names a thousand-soldier step, <see cref="FullEnemy"/> when it names the large battle, <see cref="WargFullEnemy"/> when it names the warg battle, <see cref="ShowEnemy"/> when it names the show step, <see cref="SpearsEnemy"/> when the list names the spears step, <see cref="BraceEnemy"/> when the list names the brace probe or its spear sibling, <see cref="OutnumberedEnemy"/> when the list names the outnumbered step, <see cref="RolesEnemy"/> when it names the roles battle, else <see cref="Enemy"/>, or the melee army of <see cref="CrewTrialRows.Enemy"/> when the list names a crew, a stamina, the spider, the warg or the chariot step.</summary>
    internal static IReadOnlyList<SeatTrialGroup> EnemyFor(string? steps, DuelArmies? duel = null) => RolesTrialRows.DuelNamedIn(steps) ? (duel == null ? Array.Empty<SeatTrialGroup>() : new[] { duel.EnemyGroup }) : HelmetsTrialRows.NamedIn(steps) ? HelmetsArmy : RolesTrialRows.ThousandNamedIn(steps) ? ThousandEnemy : RolesTrialRows.FullNamedIn(steps) || FarCostTrialRows.NamedIn(steps) ? FullEnemy : RolesTrialRows.WargFullNamedIn(steps) ? WargFullEnemy : RolesTrialRows.ShowNamedIn(steps) ? ShowEnemy : RolesTrialRows.ScreenArmiesNamedIn(steps) ? ScreenEnemy : RolesTrialRows.SpearsNamedIn(steps) ? SpearsEnemy : RolesTrialRows.BraceProbeNamedIn(steps) || RolesTrialRows.BraceProbeSpearNamedIn(steps) ? BraceEnemy : RolesTrialRows.OutnumberedNamedIn(steps) ? OutnumberedEnemy : RolesTrialRows.BattleNamedIn(steps) ? RolesEnemy : CrewTrialRows.NamedIn(steps) || StaminaTrialRows.NamedIn(steps) || SpiderTrialRows.NamedIn(steps) || WargTrialRows.NamedIn(steps) || ChariotTrialRows.NamedIn(steps) ? CrewTrialRows.Enemy : Enemy;

    /// <summary>The culture of the player's side for a step list: the show step's (Gondor), the warg battle's (Mordor), the screen step's (the Rohan riders' own), the roles battle's own, else <see cref="PlayerCulture"/>.</summary>
    internal static string PlayerCultureFor(string? steps) => HelmetsTrialRows.NamedIn(steps) ? HelmetsCulture : RolesTrialRows.ShowNamedIn(steps) ? ShowPlayerCulture : RolesTrialRows.WargFullNamedIn(steps) ? WargFullPlayerCulture : RolesTrialRows.ScreenArmiesNamedIn(steps) ? RolesEnemyCulture : RolesTrialRows.NamedIn(steps) || FarCostTrialRows.NamedIn(steps) ? RolesPlayerCulture : PlayerCulture;

    /// <summary>The culture of the enemy's side for a step list: the show step's (Gundabad), the warg battle's (the Rohirrim's), the screen step's (the Gundabad troops' own), the roles battle's own, else <see cref="EnemyCulture"/>.</summary>
    internal static string EnemyCultureFor(string? steps) => HelmetsTrialRows.NamedIn(steps) ? HelmetsCulture : RolesTrialRows.ShowNamedIn(steps) ? ShowEnemyCulture : RolesTrialRows.WargFullNamedIn(steps) ? WargFullEnemyCulture : RolesTrialRows.ScreenArmiesNamedIn(steps) ? RolesPlayerCulture : RolesTrialRows.NamedIn(steps) || FarCostTrialRows.NamedIn(steps) ? RolesEnemyCulture : EnemyCulture;

    /// <summary>The ids the game does not have, each once and tagged <c>culture:</c> or <c>character:</c>, and <c>duel:armies</c> when the list names the duel step and no duel is armed; empty when the mission can open.</summary>
    internal static IReadOnlyList<string> Missing(Func<string, bool> cultureExists, Func<string, bool> characterExists, string? steps = null, DuelArmies? duel = null)
    {
        var missing = new List<string>();
        if (RolesTrialRows.DuelNamedIn(steps) && duel == null)
            missing.Add("duel:armies");
        foreach (var culture in new[] { PlayerCultureFor(steps), EnemyCultureFor(steps) })
        {
            if (!cultureExists(culture))
                missing.Add("culture:" + culture);
        }

        foreach (var character in new[] { HeroFor(steps) }.Concat(PlayerFor(steps, duel).Concat(EnemyFor(steps, duel)).Select(g => g.Id)).Distinct())
        {
            if (!characterExists(character))
                missing.Add("character:" + character);
        }

        return missing;
    }
}
