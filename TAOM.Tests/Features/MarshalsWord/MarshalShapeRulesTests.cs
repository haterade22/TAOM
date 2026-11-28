using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Tests.Features.MarshalsWord;

[TestClass]
public class MarshalShapeRulesTests
{
    [TestMethod]
    [DataRow(ArrayShape.Line, true, false)]
    [DataRow(ArrayShape.Line, false, false)]
    [DataRow(ArrayShape.Column, true, true)]
    [DataRow(ArrayShape.Column, false, true)]
    [DataRow(ArrayShape.Circle, true, true)]
    [DataRow(ArrayShape.Circle, false, false)]
    [DataRow(ArrayShape.Square, true, true)]
    [DataRow(ArrayShape.Square, false, false)]
    [DataRow(ArrayShape.Skein, true, true)]
    [DataRow(ArrayShape.Skein, false, false)]
    public void KeepsWidth_EveryShapeAndSetting(ArrayShape shape, bool keepShape, bool expected)
    {
        Assert.AreEqual(expected, MarshalShapeRules.KeepsWidth(shape, keepShape));
    }

    [TestMethod]
    [DataRow(ArrayShape.Line, true, false, false)]
    [DataRow(ArrayShape.Column, true, false, true)]
    [DataRow(ArrayShape.Circle, true, false, true)]
    [DataRow(ArrayShape.Square, true, false, true)]
    [DataRow(ArrayShape.Skein, true, false, true)]
    [DataRow(ArrayShape.Column, true, true, false)]
    [DataRow(ArrayShape.Circle, true, true, false)]
    [DataRow(ArrayShape.Column, false, false, false)]
    [DataRow(ArrayShape.Circle, false, false, false)]
    [DataRow(ArrayShape.Skein, false, false, false)]
    public void TakesOne_NeedsTheSetting_AShapedArrangement_AndALongLine(ArrayShape shape, bool keepShape, bool isLineShort, bool expected)
    {
        Assert.AreEqual(expected, MarshalShapeRules.TakesOne(shape, keepShape, isLineShort));
    }
}
