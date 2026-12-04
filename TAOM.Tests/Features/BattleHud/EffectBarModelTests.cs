using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.MissionPerf;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Tests.Features.BattleHud;

[TestClass]
[TestCategory("RequiresGame")]
public class EffectBarModelTests
{
    private const float Delta = 0.01f;

    private static HeldEffect[] One(HeldEffectKind kind, float strength, float secondsLeft) =>
        new[] { new HeldEffect(kind, strength, secondsLeft) };

    [TestMethod]
    public void Refresh_EffectStarts_AppearsWithFullBarTextsAndMessageDue()
    {
        var model = new EffectBarModel();

        model.Refresh(One(HeldEffectKind.Bleed, 1.5f, 6f), 1, 10f);

        Assert.IsTrue(model.AnyVisible);
        Assert.IsTrue(model.AnyMessageDue);
        var bleed = model.Row(HeldEffectKind.Bleed);
        Assert.IsTrue(bleed.IsVisible);
        Assert.AreEqual(6, bleed.WholeSeconds);
        Assert.AreEqual("1.5 health a second", bleed.StrengthText);
        Assert.AreEqual("6 s", bleed.SecondsText);
        Assert.AreEqual(EffectBarModel.TrackWidth, bleed.BarWidth, Delta);
        Assert.IsTrue(bleed.MessageDue);
        Assert.IsFalse(model.Row(HeldEffectKind.Poison).IsVisible);
        Assert.IsFalse(model.Row(HeldEffectKind.Sunder).IsVisible);
        Assert.IsFalse(model.Row(HeldEffectKind.Slow).IsVisible);
    }

    [TestMethod]
    public void Refresh_TimePasses_CountsDownSecondsAndShrinksBar()
    {
        var model = new EffectBarModel();
        model.Refresh(One(HeldEffectKind.Sunder, 15f, 8f), 1, 10f);

        model.Refresh(One(HeldEffectKind.Sunder, 15f, 4f), 1, 14f);

        var sunder = model.Row(HeldEffectKind.Sunder);
        Assert.IsTrue(sunder.IsVisible);
        Assert.AreEqual(4, sunder.WholeSeconds);
        Assert.AreEqual("4 s", sunder.SecondsText);
        Assert.AreEqual(EffectBarModel.TrackWidth * 0.5f, sunder.BarWidth, Delta);
        Assert.IsFalse(sunder.MessageDue);
        Assert.IsFalse(model.AnyMessageDue);
    }

    [TestMethod]
    public void Refresh_NewHitExtendsEffect_MakesTheBarLongerAgainWithoutSecondMessage()
    {
        var model = new EffectBarModel();
        model.Refresh(One(HeldEffectKind.Bleed, 1f, 6f), 1, 10f);
        model.Refresh(One(HeldEffectKind.Bleed, 1f, 2f), 1, 14f);
        var shrunk = model.Row(HeldEffectKind.Bleed).BarWidth;

        model.Refresh(One(HeldEffectKind.Bleed, 2f, 6f), 1, 14.5f);

        var refreshed = model.Row(HeldEffectKind.Bleed);
        Assert.IsTrue(refreshed.BarWidth > shrunk);
        Assert.AreEqual(EffectBarModel.TrackWidth, refreshed.BarWidth, Delta);
        Assert.AreEqual("2 health a second", refreshed.StrengthText);
        Assert.AreEqual("6 s", refreshed.SecondsText);
        Assert.IsFalse(refreshed.MessageDue, "a running effect refreshed by another hit writes no second line");
    }

    [TestMethod]
    public void Refresh_AHitAfterTheTimeRanDown_FillsTheBarToTheNewTime()
    {
        var model = new EffectBarModel();
        model.Refresh(One(HeldEffectKind.Slow, 30f, 5f), 1, 10f);
        model.Refresh(One(HeldEffectKind.Slow, 30f, 1f), 1, 14f);
        Assert.AreEqual(EffectBarModel.TrackWidth * 0.2f, model.Row(HeldEffectKind.Slow).BarWidth, Delta);

        model.Refresh(One(HeldEffectKind.Slow, 30f, 4f), 1, 14.1f);

        Assert.AreEqual(EffectBarModel.TrackWidth, model.Row(HeldEffectKind.Slow).BarWidth, Delta);
        model.Refresh(One(HeldEffectKind.Slow, 30f, 2f), 1, 16.1f);
        Assert.AreEqual(EffectBarModel.TrackWidth * 0.5f, model.Row(HeldEffectKind.Slow).BarWidth, Delta);
    }

    [TestMethod]
    public void Refresh_EffectEnds_RowHidesAndBarClears()
    {
        var model = new EffectBarModel();
        model.Refresh(One(HeldEffectKind.Poison, 2f, 5f), 1, 10f);

        model.Refresh(Array.Empty<HeldEffect>(), 0, 16f);

        Assert.IsFalse(model.AnyVisible);
        Assert.IsFalse(model.AnyMessageDue);
        var poison = model.Row(HeldEffectKind.Poison);
        Assert.IsFalse(poison.IsVisible);
        Assert.AreEqual(0, poison.WholeSeconds);
        Assert.AreEqual("", poison.StrengthText);
        Assert.AreEqual("", poison.SecondsText);
        Assert.AreEqual(0f, poison.BarWidth, Delta);
    }

    [TestMethod]
    public void Refresh_AnyInputOrder_KeepsFixedBleedPoisonSunderSlowUnsteadyOrder()
    {
        var model = new EffectBarModel();
        var scrambled = new[]
        {
            new HeldEffect(HeldEffectKind.Unsteady, 17.5f, 5.2f),
            new HeldEffect(HeldEffectKind.Slow, 30f, 4f),
            new HeldEffect(HeldEffectKind.Sunder, 10f, 7f),
            new HeldEffect(HeldEffectKind.Poison, 2.5f, 5f),
            new HeldEffect(HeldEffectKind.Bleed, 1f, 6f),
        };

        model.Refresh(scrambled, scrambled.Length, 20f);

        Assert.AreEqual(HeldEffectKind.Bleed, model.Row(0).Kind);
        Assert.AreEqual(HeldEffectKind.Poison, model.Row(1).Kind);
        Assert.AreEqual(HeldEffectKind.Sunder, model.Row(2).Kind);
        Assert.AreEqual(HeldEffectKind.Slow, model.Row(3).Kind);
        Assert.AreEqual("1 health a second", model.Row(0).StrengthText);
        Assert.AreEqual("2.5 health a second", model.Row(1).StrengthText);
        Assert.AreEqual("10% less armour", model.Row(2).StrengthText);
        Assert.AreEqual("30% slower", model.Row(3).StrengthText);
        Assert.AreEqual(HeldEffectKind.Unsteady, model.Row(4).Kind);
        Assert.IsTrue(model.Row(4).IsVisible);
        Assert.AreEqual("18% weaker blows", model.Row(4).StrengthText);
        Assert.AreEqual(6, model.Row(4).WholeSeconds);

        model.Refresh(scrambled, 0, 26f);
        Assert.IsFalse(model.Row(4).IsVisible, "it ends with its seconds");
    }

    [DataTestMethod]
    [DataRow(HeldEffectKind.Bleed, 0.01f, "0.01 health a second")]
    [DataRow(HeldEffectKind.Bleed, 0.0625f, "0.06 health a second")]
    [DataRow(HeldEffectKind.Bleed, 0.004f, "0.01 health a second")]
    [DataRow(HeldEffectKind.Bleed, 0.1f, "0.1 health a second")]
    [DataRow(HeldEffectKind.Bleed, 0.5f, "0.5 health a second")]
    [DataRow(HeldEffectKind.Bleed, 1.0f, "1 health a second")]
    [DataRow(HeldEffectKind.Bleed, 1.004f, "1 health a second")]
    [DataRow(HeldEffectKind.Bleed, 1.25f, "1.25 health a second")]
    [DataRow(HeldEffectKind.Bleed, 5.0f, "5 health a second")]
    [DataRow(HeldEffectKind.Poison, 0.02f, "0.02 health a second")]
    [DataRow(HeldEffectKind.Poison, 2.0f, "2 health a second")]
    [DataRow(HeldEffectKind.Poison, 3.7f, "3.7 health a second")]
    [DataRow(HeldEffectKind.Poison, 0f, "0 health a second")]
    [DataRow(HeldEffectKind.Sunder, 5f, "5% less armour")]
    [DataRow(HeldEffectKind.Sunder, 7.5f, "8% less armour")]
    [DataRow(HeldEffectKind.Sunder, 25f, "25% less armour")]
    [DataRow(HeldEffectKind.Slow, 30f, "30% slower")]
    [DataRow(HeldEffectKind.Slow, 34.5f, "35% slower")]
    [DataRow(HeldEffectKind.Slow, 45f, "45% slower")]
    public void Refresh_StrengthRounding_FormatsByKindRules(HeldEffectKind kind, float strength, string expected)
    {
        var model = new EffectBarModel();

        model.Refresh(One(kind, strength, 5f), 1, 1f);

        Assert.AreEqual(expected, model.Row(kind).StrengthText);
    }

    [DataTestMethod]
    [DataRow(6.0f, 6, "6 s")]
    [DataRow(5.01f, 6, "6 s")]
    [DataRow(5.0f, 5, "5 s")]
    [DataRow(0.5f, 1, "1 s")]
    [DataRow(0.001f, 1, "1 s")]
    public void Refresh_SecondsRounding_RoundsUpToAtLeastOne(float secondsLeft, int expectedWhole, string expectedText)
    {
        var model = new EffectBarModel();

        model.Refresh(One(HeldEffectKind.Bleed, 1f, secondsLeft), 1, 1f);

        var row = model.Row(HeldEffectKind.Bleed);
        Assert.AreEqual(expectedWhole, row.WholeSeconds);
        Assert.AreEqual(expectedText, row.SecondsText);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-1f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void Refresh_InvalidSecondsLeft_HidesRow(float secondsLeft)
    {
        var model = new EffectBarModel();

        model.Refresh(One(HeldEffectKind.Bleed, 1f, secondsLeft), 1, 1f);

        Assert.IsFalse(model.AnyVisible);
        Assert.IsFalse(model.Row(HeldEffectKind.Bleed).IsVisible);
    }

    [TestMethod]
    public void Refresh_TenSecondRule_SuppressesRepeatUnderTenSecondsAndAllowsAtTenSeconds()
    {
        var model = new EffectBarModel();
        model.Refresh(One(HeldEffectKind.Bleed, 1f, 3f), 1, 5f);
        Assert.IsTrue(model.Row(HeldEffectKind.Bleed).MessageDue, "first start writes a line");

        model.Refresh(Array.Empty<HeldEffect>(), 0, 9f);
        model.Refresh(One(HeldEffectKind.Bleed, 1f, 3f), 1, 14.9f);
        Assert.IsFalse(model.Row(HeldEffectKind.Bleed).MessageDue, "9.9 s since last message is under 10 s");

        model.Refresh(Array.Empty<HeldEffect>(), 0, 14.95f);
        model.Refresh(One(HeldEffectKind.Bleed, 1f, 3f), 1, 15.0f);
        Assert.IsTrue(model.Row(HeldEffectKind.Bleed).MessageDue, "at 10 s the line is written again");
    }

    [TestMethod]
    public void Refresh_SecondKindStartsWhileFirstRuns_BothVisibleAndSecondGetsMessage()
    {
        var model = new EffectBarModel();
        model.Refresh(One(HeldEffectKind.Bleed, 1f, 6f), 1, 10f);
        Assert.IsTrue(model.Row(HeldEffectKind.Bleed).MessageDue);

        var both = new[]
        {
            new HeldEffect(HeldEffectKind.Bleed, 1f, 4f),
            new HeldEffect(HeldEffectKind.Poison, 2f, 5f),
        };
        model.Refresh(both, 2, 12f);

        Assert.IsTrue(model.Row(HeldEffectKind.Bleed).IsVisible);
        Assert.IsFalse(model.Row(HeldEffectKind.Bleed).MessageDue);
        Assert.IsTrue(model.Row(HeldEffectKind.Poison).IsVisible);
        Assert.IsTrue(model.Row(HeldEffectKind.Poison).MessageDue);
        Assert.IsTrue(model.AnyMessageDue);
    }

    [TestMethod]
    public void Refresh_TimeGoesBackOrReset_ClearsAllStateAndMessageCooldown()
    {
        var model = new EffectBarModel();
        model.Refresh(One(HeldEffectKind.Sunder, 20f, 8f), 1, 15f);
        Assert.IsTrue(model.Row(HeldEffectKind.Sunder).MessageDue);

        model.Refresh(Array.Empty<HeldEffect>(), 0, 2f);
        Assert.IsFalse(model.AnyVisible);

        model.Refresh(One(HeldEffectKind.Sunder, 5f, 8f), 1, 3f);
        Assert.IsTrue(model.Row(HeldEffectKind.Sunder).MessageDue, "new battle time reset clears the 10 s cooldown");
        Assert.AreEqual(EffectBarModel.TrackWidth, model.Row(HeldEffectKind.Sunder).BarWidth, Delta);

        model.Reset();
        Assert.IsFalse(model.AnyVisible);
        model.Refresh(One(HeldEffectKind.Sunder, 5f, 8f), 1, 4f);
        Assert.IsTrue(model.Row(HeldEffectKind.Sunder).MessageDue, "explicit Reset clears the 10 s cooldown");
    }

    [TestMethod]
    public void Refresh_UnchangedShownNumbers_DoesNotRebuildTextOrAllocate()
    {
        var model = new EffectBarModel();
        var buffer = new HeldEffect[HeldEffect.Kinds];
        buffer[0] = new HeldEffect(HeldEffectKind.Bleed, 1.5f, 5.9f);
        model.Refresh(buffer, 1, 10f);
        var buildsAfterStart = model.TextBuildCount;
        var initialStrength = model.Row(HeldEffectKind.Bleed).StrengthText;
        var initialSeconds = model.Row(HeldEffectKind.Bleed).SecondsText;

        buffer[0] = new HeldEffect(HeldEffectKind.Bleed, 1.502f, 5.2f);
        model.Refresh(buffer, 1, 10.7f);

        Assert.AreEqual(buildsAfterStart, model.TextBuildCount);
        Assert.AreSame(initialStrength, model.Row(HeldEffectKind.Bleed).StrengthText);
        Assert.AreSame(initialSeconds, model.Row(HeldEffectKind.Bleed).SecondsText);

        if (AllocationCounter.Available)
        {
            var allocated = long.MaxValue;
            for (var run = 0; run < 5 && allocated != 0; run++)
            {
                var before = AllocationCounter.ReadOrZero();
                for (var f = 0; f < 200; f++)
                    model.Refresh(buffer, 1, 10.7f + f * 0.001f);
                allocated = Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
            }
            Assert.AreEqual(0L, allocated, "active refresh with unchanged shown numbers allocates nothing");

            model.Reset();
            model.Refresh(buffer, 0, 1f);
            allocated = long.MaxValue;
            for (var run = 0; run < 5 && allocated != 0; run++)
            {
                var before = AllocationCounter.ReadOrZero();
                for (var f = 0; f < 200; f++)
                    model.Refresh(buffer, 0, 2f + run * 10f + f * 0.016f);
                allocated = Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
            }
            Assert.AreEqual(0L, allocated, "idle refresh with nothing on the player allocates nothing");
        }
    }

    [TestMethod]
    public void Metadata_EveryKind_HasExpectedKeysNamesMessagesAndColors()
    {
        Assert.AreEqual("taom_effect_bar_name_bleed", EffectBarModel.NameTextObject(HeldEffectKind.Bleed).GetID());
        Assert.AreEqual("Bleeding", EffectBarModel.NameText(HeldEffectKind.Bleed));
        Assert.AreEqual("taom_effect_bar_name_poison", EffectBarModel.NameTextObject(HeldEffectKind.Poison).GetID());
        Assert.AreEqual("Poisoned", EffectBarModel.NameText(HeldEffectKind.Poison));
        Assert.AreEqual("taom_effect_bar_name_sunder", EffectBarModel.NameTextObject(HeldEffectKind.Sunder).GetID());
        Assert.AreEqual("Armour dented", EffectBarModel.NameText(HeldEffectKind.Sunder));
        Assert.AreEqual("taom_effect_bar_name_slow", EffectBarModel.NameTextObject(HeldEffectKind.Slow).GetID());
        Assert.AreEqual("Mount slowed", EffectBarModel.NameText(HeldEffectKind.Slow));
        Assert.AreEqual("taom_effect_bar_name_unsteady", EffectBarModel.NameTextObject(HeldEffectKind.Unsteady).GetID());
        Assert.AreEqual("Unsteadied", EffectBarModel.NameText(HeldEffectKind.Unsteady));

        Assert.AreEqual("taom_effect_bar_msg_bleed", EffectBarModel.MessageTextObject(HeldEffectKind.Bleed).GetID());
        Assert.AreEqual("You are bleeding", EffectBarModel.MessageText(HeldEffectKind.Bleed));
        Assert.AreEqual("taom_effect_bar_msg_poison", EffectBarModel.MessageTextObject(HeldEffectKind.Poison).GetID());
        Assert.AreEqual("You are poisoned", EffectBarModel.MessageText(HeldEffectKind.Poison));
        Assert.AreEqual("taom_effect_bar_msg_sunder", EffectBarModel.MessageTextObject(HeldEffectKind.Sunder).GetID());
        Assert.AreEqual("Your armour is dented", EffectBarModel.MessageText(HeldEffectKind.Sunder));
        Assert.AreEqual("taom_effect_bar_msg_slow", EffectBarModel.MessageTextObject(HeldEffectKind.Slow).GetID());
        Assert.AreEqual("Your mount is slowed", EffectBarModel.MessageText(HeldEffectKind.Slow));
        Assert.AreEqual("taom_effect_bar_msg_unsteady", EffectBarModel.MessageTextObject(HeldEffectKind.Unsteady).GetID());
        Assert.AreEqual("You are unsteadied", EffectBarModel.MessageText(HeldEffectKind.Unsteady));

        Assert.AreEqual("#FF9C86FF", EffectBarModel.NameColorOf(HeldEffectKind.Bleed));
        Assert.AreEqual("#B8402FFF", EffectBarModel.BarColorOf(HeldEffectKind.Bleed));
        Assert.AreEqual("#C8E68AFF", EffectBarModel.NameColorOf(HeldEffectKind.Poison));
        Assert.AreEqual("#82A83CFF", EffectBarModel.BarColorOf(HeldEffectKind.Poison));
        Assert.AreEqual("#DBE3EEFF", EffectBarModel.NameColorOf(HeldEffectKind.Sunder));
        Assert.AreEqual("#93A1B4FF", EffectBarModel.BarColorOf(HeldEffectKind.Sunder));
        Assert.AreEqual("#9FE4D0FF", EffectBarModel.NameColorOf(HeldEffectKind.Slow));
        Assert.AreEqual("#48A38CFF", EffectBarModel.BarColorOf(HeldEffectKind.Slow));
        Assert.AreEqual("#E3CB94FF", EffectBarModel.NameColorOf(HeldEffectKind.Unsteady));
        Assert.AreEqual("#B59A62FF", EffectBarModel.BarColorOf(HeldEffectKind.Unsteady));
    }
}
