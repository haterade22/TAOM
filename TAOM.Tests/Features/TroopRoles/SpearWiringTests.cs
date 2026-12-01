using System;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

// Where the two spear traits of #1652 slice 10 reach the engine. The models take an Agent, a Blow and an AttackCollisionData, which a test cannot build, so each
// pin is the call, its arguments and its place in the expression: the engine's own answer comes first in all three, so its rule is never second-guessed and a
// roll is never drawn for a blow the engine already rears. The decisions are SpearRulesTests'; the hook's reads are SpearHooksTests'. Each pin is checked against
// the cheapest edit that brings the defect back (swapping the two sides of the `||`, or the penetration's argument order) and fails on it.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpearWiringTests
{
    private const string CampaignDamageModel = "Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs";
    private const string CustomBattleDamageModel = "Main/Features/CombatMechanics/Models/TaomCustomBattleDamageModel.cs";
    private const string SpearHooks = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.Spear.cs";
    private const string DamageHooks = "Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs";

    private static string Squashed(string path) => Regex.Replace(RepoPaths.ReadSource(path, stripComments: true), @"\s+", " ");

    /// <summary>From the declaration of the method to the next one (comments are stripped, so the next member's modifier ends it). The first declaration must come before its callers in the file.</summary>
    private static string MethodText(string source, string name)
    {
        var start = source.IndexOf(" " + name + "(", StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, name + " is gone");
        var end = int.MaxValue;
        foreach (var modifier in new[] { "public static ", "internal static ", "private static " })
        {
            var at = source.IndexOf(modifier, start, StringComparison.Ordinal);
            if (at >= 0 && at < end)
                end = at;
        }

        return end == int.MaxValue ? source.Substring(start) : source.Substring(start, end - start);
    }

    [TestMethod]
    public void BothDamageModels_AskTheEngineFirst_ThenTheSpearHook_ForTheRear()
    {
        foreach (var path in new[] { CampaignDamageModel, CustomBattleDamageModel })
            StringAssert.Contains(Squashed(path),
                "base.DecideMountRearedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow) || TroopRoleHooks.SetSpearRears(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow)", path);
    }

    [TestMethod]
    public void BothDamageModels_AskTheEngineFirst_ThenTheReachHook_ForTheKnockBackPermission()
    {
        foreach (var path in new[] { CampaignDamageModel, CustomBattleDamageModel })
            StringAssert.Contains(Squashed(path),
                "base.CanWeaponKnockback(attackerAgent, attackerWeapon, in blow, in collisionData) || TroopRoleHooks.ReachAllowsKnockback(attackerAgent, attackerWeapon, in blow, in collisionData)", path);
    }

    [TestMethod]
    public void BothDamageModels_HandTheReachHookTheEnginesPenetration_AsItsLastArgument()
    {
        foreach (var path in new[] { CampaignDamageModel, CustomBattleDamageModel })
            StringAssert.Contains(Squashed(path),
                "TroopRoleHooks.ReachPenetration(attackerAgent, attackerWeapon, in blow, in collisionData, base.GetKnockBackPenetration(attackerAgent, attackerWeapon, in blow, in collisionData))", path);
    }

    [TestMethod]
    public void BothDamageModels_KeepTheDamageScalingAsItWas_TheSpearFactorsRideTheSameHook()
    {
        foreach (var path in new[] { CampaignDamageModel, CustomBattleDamageModel })
            StringAssert.Contains(Squashed(path), "TroopRoleHooks.ScaleDamage(in attackInformation, in collisionData,", path);
    }

    [TestMethod]
    public void RearHook_ReadsTheCheapThingsFirst_TheNativeSpeedsNext_AndRollsOnlyWhenEveryConditionHolds()
    {
        var text = MethodText(Squashed(SpearHooks), "SetSpearRears");

        var trait = text.IndexOf("SetSpearOf(", StringComparison.Ordinal);
        var flags = text.IndexOf("CanRear(", StringComparison.Ordinal);
        var speeds = text.IndexOf("MovementVelocity", StringComparison.Ordinal);
        var facing = text.IndexOf("FacesTheSpear(", StringComparison.Ordinal);
        var roll = text.IndexOf("RearRoll(", StringComparison.Ordinal);

        Assert.IsTrue(trait >= 0 && trait < flags && flags < speeds && speeds < facing && facing < roll,
            "trait, then the horse's flags, then the two native speeds, then the facing, then the roll: " + text);
        Assert.AreEqual(1, Regex.Matches(text, @"RandomFloat").Count, "one roll, drawn at the end");
    }

    [TestMethod]
    public void RearHook_ReadsTheEnginesOwnFacingConditions_BladeAgainstTheFrontAndTheBlowAhead()
    {
        var source = Squashed(SpearHooks);

        StringAssert.Contains(source, "Vec3.DotProduct(blow.Direction, mount.Frame.rotation.f)");
        StringAssert.Contains(source, "Vec2.DotProduct(blow.GlobalPosition.AsVec2 - mount.Position.AsVec2, mount.GetMovementDirection())");
    }

    [TestMethod]
    public void KnockBackSeam_ReadsNoNativeState_OnlyTheArgumentsTheEngineHandsOver()
    {
        var source = Squashed(SpearHooks);
        foreach (var name in new[] { "float ReachOf", "bool ReachAllowsOf", "float ReachPenetrationOf" })
        {
            var text = MethodText(source, name);
            foreach (var native in new[] { "MovementVelocity", ".Frame", ".Position", "GetMovementDirection", "GetAgentFlags" })
                Assert.IsFalse(text.Contains(native), name + " must not read " + native + ": it runs for every hit on a man on foot");
        }
    }

    [TestMethod]
    public void SpearHooks_LogNothing_AndTakeNoIoC()
    {
        var source = RepoPaths.ReadSource(SpearHooks, stripComments: true);

        foreach (var banned in new[] { "Logger", "LogWarning", "LogInformation", "LogError", "Outcomes.", "IoC.", ".Pass(", ".Fail(", ".Skip(" })
            Assert.IsFalse(source.Contains(banned), "a per-hit hook may not use " + banned);
    }

    [TestMethod]
    public void DamageHook_ReadsTheThreeNewFactsOffTheAttackInformation_WithNoNativeCall()
    {
        var source = Squashed(DamageHooks);

        StringAssert.Contains(source, "attackerMounted: attack.DoesAttackerHaveMountAgent");
        StringAssert.Contains(source, "victimSpeed: attack.VictimAgentMovementVelocity.y");
        StringAssert.Contains(source, "MissionCombatMechanicsHelper.IsCollisionBoneDifferentThanWeaponAttachBone(in collision, attack.WeaponAttachBoneIndex)");
    }

    [TestMethod]
    public void DamageHook_TheSpearFactorsAreOneMoreFactorInTheService_AfterTheBane()
    {
        var source = Squashed("Main/Features/TroopRoles/TroopRoleService.cs");

        StringAssert.Contains(source, "* might * resist * bane * spear * nonTip * mountWeak;");
    }
}
