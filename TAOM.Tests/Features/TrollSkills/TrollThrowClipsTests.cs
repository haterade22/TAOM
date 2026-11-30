using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TrollSkills;

namespace TAOM.Tests.Features.TrollSkills;

// The reactions a man thrown by a troll's strike plays, by the side the blow came from (2026-11-23).
[TestClass]
public class TrollThrowClipsTests
{
    [DataTestMethod]
    [DataRow(TrollThrowSide.Front, false, "act_strike_fall_front_heavy_back_rise")]
    [DataRow(TrollThrowSide.Back, false, "act_strike_fall_back_heavy_back_rise")]
    [DataRow(TrollThrowSide.Left, false, "act_strike_fall_left_heavy_back_rise")]
    [DataRow(TrollThrowSide.Right, false, "act_strike_fall_right_heavy_back_rise")]
    [DataRow(TrollThrowSide.Front, true, "act_strike_fall_front_heavy_back_rise_left_stance")]
    [DataRow(TrollThrowSide.Right, true, "act_strike_fall_right_heavy_back_rise_left_stance")]
    public void AFlooredMan_PlaysTheHeavyFallOfTheSideTheBlowCameFrom_InHisStance(TrollThrowSide side, bool leftStance, string expected)
    {
        Assert.AreEqual(expected, TrollThrowClips.Fall(side, leftStance));
    }

    [DataTestMethod]
    [DataRow(TrollThrowSide.Front, "act_strike_knock_back_abdomen_front")]
    [DataRow(TrollThrowSide.Back, "act_strike_knock_back_abdomen_back")]
    [DataRow(TrollThrowSide.Left, "act_strike_knock_back_abdomen_left")]
    [DataRow(TrollThrowSide.Right, "act_strike_knock_back_abdomen_right")]
    public void AManWhoKeepsHisFeet_PlaysTheKnockBackOfThatSide(TrollThrowSide side, string expected)
    {
        Assert.AreEqual(expected, TrollThrowClips.KnockBack(side));
    }

    // Every name is one Native declares (action_types.xml, v1.5.7); a typo would resolve to act_none and throw nobody.
    [TestMethod]
    public void EveryName_IsAnActionNativeDeclares()
    {
        var gameDir = System.Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        var file = gameDir == null ? null : System.IO.Path.Combine(gameDir, "Modules", "Native", "ModuleData", "action_types.xml");
        if (file == null || !System.IO.File.Exists(file))
            Assert.Inconclusive("the game install is not available");

        var declared = System.IO.File.ReadAllText(file);
        foreach (TrollThrowSide side in System.Enum.GetValues(typeof(TrollThrowSide)))
        {
            StringAssert.Contains(declared, "name=\"" + TrollThrowClips.KnockBack(side) + "\"");
            StringAssert.Contains(declared, "name=\"" + TrollThrowClips.Fall(side, false) + "\"");
            StringAssert.Contains(declared, "name=\"" + TrollThrowClips.Fall(side, true) + "\"");
        }
    }

    [TestMethod]
    public void ASwingAcrossTheGround_ComesFromOneStepAgainstItsTravel()
    {
        Assert.IsTrue(TrollThrowClips.TrySwingOrigin(10f, 20f, swingX: -2f, swingY: 0f, out float x, out float y));
        Assert.AreEqual(11f, x, 0.0001f);
        Assert.AreEqual(20f, y, 0.0001f);
    }

    [DataTestMethod]
    [DataRow(0f, 0f, DisplayName = "unknown")]
    [DataRow(0.1f, 0.1f, DisplayName = "an overhead blow barely crosses the ground")]
    [DataRow(float.NaN, 1f)]
    [DataRow(float.PositiveInfinity, 0f)]
    public void ASwingThatDoesNotCrossTheGround_GivesNoOrigin(float swingX, float swingY)
    {
        Assert.IsFalse(TrollThrowClips.TrySwingOrigin(10f, 20f, swingX, swingY, out _, out _));
    }
}
