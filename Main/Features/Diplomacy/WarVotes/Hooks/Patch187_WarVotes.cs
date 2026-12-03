using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TAOM.Features.CoopInterop;

namespace TAOM.Features.Diplomacy.WarVotes.Hooks;

/// <summary>
/// Patch187 (#1697): <c>Kingdom.AddDecision</c> runs an AI kingdom's election inside the call, and
/// <c>AllianceCampaignBehavior.OnWarDeclared</c> calls it once for each ally, so every vote of a war ran in one frame.
/// The prefix hands the vote to <see cref="WarVoteQueue"/>, which calls the same method again when its turn comes.
/// </summary>
[HarmonyPatch(typeof(Kingdom), nameof(Kingdom.AddDecision))]
[HarmonyPatchCategory(Category)]
public static class Patch187_WarVotes
{
    internal const string Category = "Patch187_WarVotes";

    private static WarVoteQueue? _queue;
    private static ICoopSessionProvider? _coop;

    internal static void Initialize(WarVoteQueue? queue, ICoopSessionProvider? coop)
    {
        _queue = queue;
        _coop = coop;
    }

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    public static bool Prefix(Kingdom __instance, KingdomDecision kingdomDecision, bool ignoreInfluenceCost)
    {
        if (_queue == null || _coop == null || !(kingdomDecision is ProposeCallToWarAgreementDecision vote)
            || _coop.IsSessionActive || _coop.ShouldDeferToHost
            || IsPlayerKingdom(__instance) || IsPlayerKingdom(vote.KingdomToCallToWarAgainst))
            return true;
        return !_queue.Defer(vote, () => Renewed(vote), now => __instance.AddDecision((KingdomDecision)now, ignoreInfluenceCost));
    }

    // The engine makes the decision just before the vote: its constructor fixes the price, which earlier votes of the queue can change.
    private static object? Renewed(ProposeCallToWarAgreementDecision vote) =>
        vote.IsAllowed() && vote.Kingdom.RulingClan is { } proposer
            ? new ProposeCallToWarAgreementDecision(proposer, vote.CalledKingdom, vote.KingdomToCallToWarAgainst)
            : null;

    // The engine keeps the player kingdom's votes for the player. A war against that kingdom can open a battle before the next tick,
    // and the engine asks then which allies are at war. Coop patches AddDecision for its own flow.
    internal static Func<Kingdom, bool> IsPlayerKingdom = kingdom => kingdom == Clan.PlayerClan?.Kingdom;
}
