using FDG;
using FdgRaylib.Rendering;
using FdgRaylib.Rendering.Resolvers;
using NUnit.Framework;

namespace FdgRaylib.Tests;

/// <summary>
/// #471 - the two-band reposition placement (Teleport 3.6: 3in free, up to 6in as a Rush). These pin the
/// display-independent half of "stay within the free band" (the toggle / hold Shift): when a request has two
/// bands at all, how a single ghost is held inside the free radius, and how far a whole-unit drop may follow
/// the cursor. Which band a spot is in is the engine's PlacementBandRules (tested there).
/// </summary>
[TestFixture]
public class PlacementBandPlanTests
{
    [Test]
    public void IsBanded_NeedsAFreeRadiusStrictlyInsideTheReach()
    {
        Assert.That(PlacementBandPlan.IsBanded(freeInches: 3f, maxInches: 6f), Is.True, "Teleport.");
        Assert.That(PlacementBandPlan.IsBanded(freeInches: 0f, maxInches: 6f), Is.False, "every other reposition.");
        Assert.That(PlacementBandPlan.IsBanded(freeInches: 0f, maxInches: 3f), Is.False, "an Advance-only teleport.");
        Assert.That(PlacementBandPlan.IsBanded(freeInches: 3f, maxInches: 3f), Is.False, "no outer band to warn about.");
        Assert.That(PlacementBandPlan.IsBanded(freeInches: 0f, maxInches: 0f), Is.False, "deployment.");
    }

    [Test]
    public void ClampToRadius_LeavesASpotInsideTheRadiusAlone()
    {
        Position clamped = PlacementBandPlan.ClampToRadius(new Position(10f, 10f), new Position(12f, 10f), 3f);

        Assert.That((clamped.x, clamped.z), Is.EqualTo((12f, 10f)));
    }

    [Test]
    public void ClampToRadius_PullsAFartherSpotBackAlongItsOwnLine_ToTheRing()
    {
        var start = new Position(10f, 10f);

        Position clamped = PlacementBandPlan.ClampToRadius(start, new Position(13f, 14f), 3f); // 5in out, on a 3-4-5

        Assert.That(clamped.x, Is.EqualTo(11.8f).Within(0.001f));
        Assert.That(clamped.z, Is.EqualTo(12.4f).Within(0.001f));
        Assert.That(PlacementBandRules.IsPastFreeDistance(clamped, start, 3f), Is.False,
            "the clamped spot must read as the free band to the engine, or holding Shift would still commit a Rush.");
    }

    [Test]
    public void LargestShiftFraction_CursorInsideEveryRing_IsTheWholeWay()
    {
        var starts = new[] { new Position(10f, 10f), new Position(12f, 10f) };
        var offsets = new[] { (-1f, 0f), (1f, 0f) };

        float? fraction = PlacementBandPlan.LargestShiftFraction(starts, offsets,
            restCentroid: new Position(11f, 10f), cursorCentroid: new Position(13f, 10f), radiusInches: 3f);

        Assert.That(fraction, Is.EqualTo(1f));
    }

    [Test]
    public void LargestShiftFraction_CursorBeyondTheRings_StopsWhereTheFirstModelReachesItsRing()
    {
        var starts = new[] { new Position(10f, 10f), new Position(12f, 10f) };
        var offsets = new[] { (-1f, 0f), (1f, 0f) };

        float? fraction = PlacementBandPlan.LargestShiftFraction(starts, offsets,
            restCentroid: new Position(11f, 10f), cursorCentroid: new Position(17f, 10f), radiusInches: 3f);

        Assert.That(fraction, Is.EqualTo(0.5f).Within(0.001f), "a 6in pull, 3in of it allowed.");
    }

    [Test]
    public void LargestShiftFraction_FormationAloneBreaksTheRadius_HasNothingToClampTo()
    {
        // The chosen formation spreads the two models 10in apart: each is 4in from its start before the
        // cursor has moved at all.
        var starts = new[] { new Position(10f, 10f), new Position(12f, 10f) };
        var offsets = new[] { (-5f, 0f), (5f, 0f) };

        float? fraction = PlacementBandPlan.LargestShiftFraction(starts, offsets,
            restCentroid: new Position(11f, 10f), cursorCentroid: new Position(11.5f, 10f), radiusInches: 3f);

        Assert.That(fraction, Is.Null);
    }

    [Test]
    public void FooterHeight_MakesRoomForTheBandLine()
    {
        const float spacing = 4f, lineH = 18f;
        float bare = PlacementPanelLayout.FooterHeight(spacing, lineH, lineH, null, null, allowCancel: true);
        float withBand = PlacementPanelLayout.FooterHeight(spacing, lineH, lineH, null, null, allowCancel: true,
            bandTextHeight: lineH * 2f);

        Assert.That(withBand - bare, Is.EqualTo(lineH * 2f + spacing).Within(0.001f),
            "the band line and its item spacing - or Done slides off the bottom of a Teleport panel.");
    }
}
