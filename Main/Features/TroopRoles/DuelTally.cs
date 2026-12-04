using System;
using System.Threading;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles;

/// <summary>Whose an agent is in the duel step: troop A's side, troop B's side, the trial's hero, or none of them.</summary>
internal enum DuelParty
{
    None,
    A,
    B,
    Hero,
}

/// <summary>How a man left the duel: killed, knocked out, or run off the field.</summary>
internal enum DuelLoss
{
    None,
    Killed,
    Wounded,
    Routed,
}

/// <summary>What one side of the duel did: blows that landed on men of the other side and their damage, its blows that were blocked, its blows on the other side's mounts, its missiles that landed, its shots, its shots from men who walked or ran as they loosed, its kills, its own losses, and the damage it did to its own men.</summary>
internal readonly record struct DuelPartyCounts(long Hits, long Blocked, float Damage, long MountHits, float MountDamage, long MissileHits, long Shots, long WalkShots, long Kills, long Dead, long Wounded, long Routed, float FriendlyDamage);

/// <summary>Both sides' counts, and the trial hero's blows given, blows taken and kills, which no side's number holds.</summary>
internal readonly record struct DuelTallyReading(DuelPartyCounts A, DuelPartyCounts B, long HeroGave, long HeroTook, long HeroKills);

/// <summary>
/// The duel step's own counts (#1670, docs/reference/unattended-game-runs.md). Only the command trial's duel mission logic feeds it, so a normal game pays nothing. The engine may call the hit callback off the
/// main thread, so every add is atomic, and damage is kept in hundredths of a health point. A blow by the hero counts as one he gave, a blow on him as one he took, and a man
/// he kills or knocks out as his kill; none of them is in a side's number. <see cref="Reset"/> sets every count to zero; an add from another thread while it runs may stay.
/// </summary>
internal sealed class DuelTally
{
    private const int Kinds = 13;
    private const int Hits = 0;
    private const int Blocked = 1;
    private const int Damage = 2;
    private const int MountHits = 3;
    private const int MountDamage = 4;
    private const int MissileHits = 5;
    private const int Shots = 6;
    private const int Kills = 7;
    private const int Dead = 8;
    private const int Wounded = 9;
    private const int Routed = 10;
    private const int FriendlyDamage = 11;
    private const int WalkShots = 12;

    /// <summary>A man on foot who moves faster than this, in metres a second, shoots on the move (#1720).</summary>
    private const float WalkSpeed = 1f;

    /// <summary>A blow's damage above this is no real number of health points and adds nothing.</summary>
    private const float MaxDamage = 100000f;

    private const int HeroGave = 0;
    private const int HeroTook = 1;
    private const int HeroKills = 2;

    private readonly long[] _counts = new long[2 * Kinds];
    private readonly long[] _hero = new long[3];

    /// <summary>The hero first, then the team: the player's team is A's side when A stands there, and the player's enemies are the other side.</summary>
    internal static DuelParty PartyOf(bool isMainAgent, bool onPlayerTeam, bool enemyOfPlayer, bool aOnPlayerSide)
    {
        if (isMainAgent)
            return DuelParty.Hero;
        if (onPlayerTeam)
            return aOnPlayerSide ? DuelParty.A : DuelParty.B;
        if (enemyOfPlayer)
            return aOnPlayerSide ? DuelParty.B : DuelParty.A;
        return DuelParty.None;
    }

    internal static DuelLoss LossOf(AgentState state) => state switch
    {
        AgentState.Killed => DuelLoss.Killed,
        AgentState.Unconscious => DuelLoss.Wounded,
        AgentState.Routed => DuelLoss.Routed,
        _ => DuelLoss.None,
    };

    /// <summary>One blow of the engine's score callback, the attacker's mount already read as its rider.</summary>
    internal void NoteHit(DuelParty attacker, DuelParty victim, bool victimIsMount, bool blocked, bool missile, float damage)
    {
        if (attacker == DuelParty.Hero)
        {
            Interlocked.Increment(ref _hero[HeroGave]);
            return;
        }

        if (victim == DuelParty.Hero)
        {
            Interlocked.Increment(ref _hero[HeroTook]);
            return;
        }

        if (attacker == DuelParty.None || victim == DuelParty.None)
            return;
        var centi = damage >= 0f && damage <= MaxDamage ? (long)Math.Round(damage * 100f) : 0L;
        if (attacker == victim)
        {
            Add(attacker, FriendlyDamage, centi);
            return;
        }

        if (blocked)
        {
            Add(attacker, Blocked, 1);
            return;
        }

        if (victimIsMount)
        {
            Add(attacker, MountHits, 1);
            Add(attacker, MountDamage, centi);
            return;
        }

        Add(attacker, Hits, 1);
        Add(attacker, Damage, centi);
        if (missile)
            Add(attacker, MissileHits, 1);
    }

    /// <summary>One missile loosed. <paramref name="footSpeed"/>: the shooter's speed in metres a second, 0 for a rider.</summary>
    internal void NoteShot(DuelParty shooter, float footSpeed)
    {
        if (shooter != DuelParty.A && shooter != DuelParty.B)
            return;
        Add(shooter, Shots, 1);
        if (footSpeed > WalkSpeed)
            Add(shooter, WalkShots, 1);
    }

    /// <summary>A man of a side left the field: his loss counts for his side, and a death or a wound by the other side is that side's kill, by the hero the hero's.</summary>
    internal void NoteRemoved(DuelParty victim, DuelParty affector, DuelLoss loss)
    {
        if ((victim != DuelParty.A && victim != DuelParty.B) || loss == DuelLoss.None)
            return;
        Add(victim, loss == DuelLoss.Killed ? Dead : loss == DuelLoss.Wounded ? Wounded : Routed, 1);
        if (loss == DuelLoss.Routed)
            return;
        if (affector == DuelParty.Hero)
            Interlocked.Increment(ref _hero[HeroKills]);
        else if ((affector == DuelParty.A || affector == DuelParty.B) && affector != victim)
            Add(affector, Kills, 1);
    }

    internal DuelTallyReading Read() => new(Counts(DuelParty.A), Counts(DuelParty.B), Interlocked.Read(ref _hero[HeroGave]), Interlocked.Read(ref _hero[HeroTook]),
        Interlocked.Read(ref _hero[HeroKills]));

    internal void Reset()
    {
        for (var i = 0; i < _counts.Length; i++)
            Interlocked.Exchange(ref _counts[i], 0L);
        for (var i = 0; i < _hero.Length; i++)
            Interlocked.Exchange(ref _hero[i], 0L);
    }

    private DuelPartyCounts Counts(DuelParty party) => new(Get(party, Hits), Get(party, Blocked), Hp(party, Damage), Get(party, MountHits), Hp(party, MountDamage),
        Get(party, MissileHits), Get(party, Shots), Get(party, WalkShots), Get(party, Kills), Get(party, Dead), Get(party, Wounded), Get(party, Routed), Hp(party, FriendlyDamage));

    private void Add(DuelParty party, int kind, long value) => Interlocked.Add(ref _counts[Slot(party, kind)], value);

    private long Get(DuelParty party, int kind) => Interlocked.Read(ref _counts[Slot(party, kind)]);

    private float Hp(DuelParty party, int kind) => Get(party, kind) / 100f;

    private static int Slot(DuelParty party, int kind) => (party == DuelParty.A ? 0 : Kinds) + kind;
}
