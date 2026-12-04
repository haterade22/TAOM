using System.Globalization;
using TAOM.Core.Logging;

namespace TAOM.Features.Autorun.Scenario;

/// <summary>The one <c>[Check]</c> line a finished run writes, for the in-game verdict reader (#1069).</summary>
internal static class ScenarioOutcomes
{
    internal const string DoneId = "taom.autorun.campaign-new.done";
    internal const string LoadDoneId = "taom.autorun.campaign-load.done";
    internal const string StoryDoneId = "taom.autorun.story-mission.done";
    internal const string StoryOfferDoneId = "taom.autorun.story-offer.done";
    internal const string LifeDeathId = "taom.autorun.life-death.cycle";

    internal static string Detail(ScenarioPlan plan, ScenarioRunFacts facts) =>
        plan.Kind == ScenarioPlan.KindStoryOffer
            ? "reason=" + facts.Reason + " event=" + plan.EventId + " choice=" + plan.Choice + " verdict=" + facts.Verdict + " mission_seconds="
                + ScenarioAutorunDone.F1(facts.MissionSeconds) + " culture=" + plan.Culture
            : plan.Kind == ScenarioPlan.KindStoryMission
            ? "reason=" + facts.Reason + " mission=" + plan.MissionId + " verdict=" + facts.Verdict + " mission_seconds=" + ScenarioAutorunDone.F1(facts.MissionSeconds)
                + " culture=" + plan.Culture
            : plan.Kind == ScenarioPlan.KindCampaignLoad
            ? "reason=" + facts.Reason + " days_run=" + ScenarioAutorunDone.DaysRun(plan, facts).ToString(CultureInfo.InvariantCulture)
                + " days_wanted=" + plan.Days.ToString(CultureInfo.InvariantCulture) + " save=" + plan.SaveName
            : "reason=" + facts.Reason + " days_run=" + ScenarioRules.DaysRun(facts.DayStart, facts.DayEnd).ToString(CultureInfo.InvariantCulture)
        + " days_wanted=" + plan.Days.ToString(CultureInfo.InvariantCulture) + " culture=" + plan.Culture;

    internal static void Report(IOutcomeLog outcomes, ScenarioPlan plan, ScenarioRunFacts facts)
    {
        var id = plan.Kind switch
        {
            ScenarioPlan.KindStoryOffer => StoryOfferDoneId,
            ScenarioPlan.KindStoryMission => StoryDoneId,
            ScenarioPlan.KindCampaignLoad => LoadDoneId,
            _ => DoneId,
        };
        if (facts.Reason == ScenarioAutorunDone.ReasonOk)
            outcomes.Pass(id, "", Detail(plan, facts));
        else
            outcomes.Fail(id, "", Detail(plan, facts));
    }
}
