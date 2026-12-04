using System;
using System.Reflection;
using System.Runtime.Serialization;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace TAOM.Tests.Infrastructure;

/// <summary>Bare engine objects with just the fields the siege reads touch, and a bare campaign while it lives.</summary>
internal sealed class BareMap : IDisposable
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly PropertyInfo CurrentCampaign = typeof(Campaign).GetProperty(nameof(Campaign.Current))!;

    private static readonly FieldInfo TicksPerHour =
        typeof(CampaignTime).GetField("TimeTicksPerHour", BindingFlags.Static | BindingFlags.NonPublic)!;

    private static readonly FieldInfo TicksPerDay =
        typeof(CampaignTime).GetField("TimeTicksPerDay", BindingFlags.Static | BindingFlags.NonPublic)!;

    private static readonly FieldInfo CurrentGame =
        typeof(Game).GetField("_current", BindingFlags.Static | BindingFlags.NonPublic)!;

    private readonly object? _previous = CurrentCampaign.GetValue(null);
    private readonly object? _previousTicksPerHour = TicksPerHour.GetValue(null);
    private readonly object? _previousTicksPerDay = TicksPerDay.GetValue(null);
    private bool _gameStaged;
    private object? _previousGame;

    internal BareMap()
    {
        CurrentCampaign.SetValue(null, Bare<Campaign>());
        var tracker = typeof(Campaign).GetProperty("MapTimeTracker", Any)!.PropertyType;
        Set(Campaign.Current, "MapTimeTracker", FormatterServices.GetUninitializedObject(tracker));
        TicksPerHour.SetValue(null, 1000L);
        TicksPerDay.SetValue(null, 24000L);
    }

    public void Dispose()
    {
        CurrentCampaign.SetValue(null, _previous);
        TicksPerHour.SetValue(null, _previousTicksPerHour);
        TicksPerDay.SetValue(null, _previousTicksPerDay);
        if (_gameStaged)
            CurrentGame.SetValue(null, _previousGame);
    }

    internal Hero StageMainHero()
    {
        if (!_gameStaged)
        {
            _previousGame = CurrentGame.GetValue(null);
            _gameStaged = true;
        }
        var game = Bare<Game>();
        var hero = Bare<Hero>();
        hero.StringId = "main_hero";
        var character = Bare<CharacterObject>();
        Set(hero, "_characterObject", character);
        Set(character, "_heroObject", hero);
        game.PlayerTroop = character;
        CurrentGame.SetValue(null, game);
        return hero;
    }

    internal static void SetHour(int hour) =>
        Set(typeof(Campaign).GetProperty("MapTimeTracker", Any)!.GetValue(Campaign.Current)!, "_numTicks", hour * 1000L);

    internal static T Bare<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    internal static void Set(object target, string name, object? value)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
        {
            var field = type.GetField(name, Any | BindingFlags.DeclaredOnly)
                ?? type.GetField("<" + name + ">k__BackingField", Any | BindingFlags.DeclaredOnly);
            if (field == null) continue;
            field.SetValue(target, value);
            return;
        }
        throw new MissingFieldException(target.GetType().Name, name);
    }

    internal static Kingdom Realm()
    {
        var kingdom = Bare<Kingdom>();
        Set(kingdom, "_armies", new MBList<Army>());
        return kingdom;
    }

    internal static void SetWarParties(Kingdom kingdom, params MobileParty?[] parties)
    {
        var components = new MBList<WarPartyComponent>();
        foreach (var party in parties)
        {
            var component = Bare<LordPartyComponent>();
            if (party != null)
                Set(component, "MobileParty", party);
            components.Add(component);
        }
        Set(kingdom, "_warPartyComponentsCache", components);
    }

    internal static Clan ClanOf(Kingdom? kingdom)
    {
        var clan = Bare<Clan>();
        Set(clan, "_kingdom", kingdom);
        return clan;
    }

    internal static Settlement Fort(Clan owner, bool castle = false)
    {
        var fort = Bare<Settlement>();
        var town = Bare<Town>();
        Set(town, "_isCastle", castle);
        Set(town, "_ownerClan", owner);
        fort.Town = town;
        Set(fort, "SettlementComponent", town);
        var party = Bare<PartyBase>();
        Set(party, "Settlement", fort);
        Set(fort, "Party", party);
        Set(town, "_owner", party);
        return fort;
    }

    internal static IFaction EnemyOf(params IFaction[] factions)
    {
        var enemy = Substitute.For<IFaction>();
        foreach (var faction in factions)
            enemy.IsAtWarWith(faction).Returns(true);
        return enemy;
    }

    internal static SiegeEvent Besiege(Settlement fort, IFaction besieger, MobileParty? leader = null)
    {
        var siege = Bare<SiegeEvent>();
        var camp = Bare<BesiegerCamp>();
        Set(camp, "_faction", besieger);
        Set(camp, "_leaderParty", leader);
        Set(siege, "BesiegedSettlement", fort);
        Set(siege, "BesiegerCamp", camp);
        fort.SiegeEvent = siege;
        return siege;
    }

    internal static MobileParty Lord(Clan clan, Settlement? inside = null)
    {
        var lord = Bare<MobileParty>();
        Set(lord, "_actualClan", clan);
        Set(lord, "_currentSettlement", inside);
        lord.IsActive = true;
        var party = Bare<PartyBase>();
        Set(party, "MobileParty", lord);
        Set(lord, "Party", party);
        return lord;
    }

    internal static Army ArmyOf(Kingdom kingdom, MobileParty leader, Army.ArmyTypes type = Army.ArmyTypes.Defender)
    {
        var army = Bare<Army>();
        Set(army, "LeaderParty", leader);
        army.ArmyType = type;
        Set(leader, "_army", army);
        ((MBList<Army>)typeof(Kingdom).GetField("_armies", Any)!.GetValue(kingdom)!).Add(army);
        return army;
    }

    internal static MapEventComponent BattleComponent(string kind, MapEvent.BattleTypes type)
    {
        switch (kind)
        {
            case "assault":
                var assault = Bare<SiegeAssaultEventComponent>();
                Set(assault, "_eventType", type);
                return assault;
            case "sally":
                return Bare<SiegeSallyOutEventComponent>();
            case "relief":
                var relief = Bare<SiegeOutsideEventComponent>();
                Set(relief, "_eventType", type);
                return relief;
            case "field":
                return Bare<FieldBattleEventComponent>();
            case "raid":
                return Bare<RaidEventComponent>();
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "unknown battle component");
        }
    }

    internal static MapEvent Battle(
        string kind, MapEvent.BattleTypes type, BattleState state = BattleState.None, Settlement? settlement = null)
    {
        var battle = Bare<MapEvent>();
        Set(battle, "_battleState", state);
        var component = BattleComponent(kind, type);
        if (settlement != null)
            Set(component, "MapEventSettlement", settlement);
        Set(battle, "Component", component);
        Set(battle, "_sides", new[] { EmptySide(battle, BattleSideEnum.Defender), EmptySide(battle, BattleSideEnum.Attacker) });
        return battle;
    }

    internal static MapEvent PutInBattle(
        MobileParty party, Settlement? place, string kind, MapEvent.BattleTypes type, BattleState state = BattleState.None)
    {
        var battle = Battle(kind, type, state, place);
        Set(party.Party, "_mapEventSide", battle.AttackerSide);
        return battle;
    }

    internal static void PutInBattle(MobileParty party, Settlement place, MapEvent.BattleTypes type) =>
        PutInBattle(party, place, type switch
        {
            MapEvent.BattleTypes.Siege => "assault",
            MapEvent.BattleTypes.SallyOut => "sally",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "unsupported battle type"),
        }, type);

    private static MapEventSide EmptySide(MapEvent battle, BattleSideEnum missionSide)
    {
        var side = Bare<MapEventSide>();
        Set(side, "_battleParties", new MBList<MapEventParty>());
        Set(side, "_mapEvent", battle);
        typeof(MapEventSide).GetProperty(nameof(MapEventSide.MissionSide))!.GetSetMethod(nonPublic: true)!
            .Invoke(side, new object[] { missionSide });
        return side;
    }
}
