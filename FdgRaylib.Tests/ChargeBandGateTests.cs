using System.Collections.Generic;
using FDG;
using FDG.Data;
using FDG.StageResolution.Requests;
using FDG.Stages;
using FdgRaylib.Rendering.Resolvers;
using NUnit.Framework;

namespace FdgRaylib.Tests;

/// <summary>
/// #468 — the orange charge-only band (charge reach beyond Rush reach) took clicks with no explanation and
/// only failed at Done. The movement screen now refuses a step that ends past Rush unless the unit would
/// have a model within melee reach of an enemy, and offers a Stay-within-Rush clamp. These pin the gate's
/// decisions and the clamp's cap; the ghost tint, label and checkbox are ImGui and stay hand-verified.
/// Numbers: 0.75" bases, Rush 12", charge 14" (a Highborn-style +2").
/// </summary>
[TestFixture]
public class ChargeBandGateTests
{
    private const float Rush = 12f;
    private GameDataStore _store = null!;

    [SetUp]
    public void SetUp() => _store = GameDataStore.GameDataStoreBuilder.GetDefault();

    private DataBinding<ModelData> Model(float x, float z) =>
        _store.GetDataBinding<ModelData>(_store.Create(
            new ModelData(new CircleBase(0.75f), new List<Weapon>(), new Position(x, z), _store)));

    private static ModelMoveEntry Unmoved(DataBinding<ModelData> model) => new(model, new List<Position>());

    private static Dictionary<IModel, ChargeBandGate.PendingStep> Step(DataBinding<ModelData> model, float x, float z) =>
        new() { [model.GetValue()] = new ChargeBandGate.PendingStep(new Position(x, z), new Float2(0f, 1f)) };

    private static List<EnemyModelFootprint> EnemyAt(float x, float z) => new() { new(new Position(x, z), 0.75f, 0) };

    [Test]
    public void StepWithinRush_IsNeverRefused()
    {
        var model = Model(0, 0);

        Assert.That(ChargeBandGate.RefusesPendingStep(new[] { Unmoved(model) }, Step(model, 11f, 0f),
            _ => Rush, new List<EnemyModelFootprint>()), Is.False);
    }

    [Test]
    public void StepPastRush_WithNoEnemyInReach_IsRefused()
    {
        var model = Model(0, 0);

        // 13" travelled; the enemy's base is 5.5" away from the ghost's - no charge to be had.
        Assert.That(ChargeBandGate.RefusesPendingStep(new[] { Unmoved(model) }, Step(model, 13f, 0f),
            _ => Rush, EnemyAt(20f, 0f)), Is.True);
    }

    [Test]
    public void StepPastRush_EndingInMeleeReach_IsAccepted()
    {
        var model = Model(0, 0);

        // Ghost at 13", enemy centre at 17": base gap 2.5", inside the 3" melee reach.
        Assert.That(ChargeBandGate.RefusesPendingStep(new[] { Unmoved(model) }, Step(model, 13f, 0f),
            _ => Rush, EnemyAt(17f, 0f)), Is.False);
    }

    [Test]
    public void StepPastRush_IsAccepted_WhenAnAlreadyPlannedModelHasTheContact()
    {
        // The rule is per UNIT: a rear model may follow past Rush once a front model's planned end is in reach.
        var front = Model(2, 0);
        var rear = Model(0, 0);
        var committed = new[]
        {
            new ModelMoveEntry(front, new List<Position> { new Position(13.5f, 0f) }),
            Unmoved(rear),
        };

        Assert.That(ChargeBandGate.RefusesPendingStep(committed, Step(rear, 0f, 12.5f),
            _ => Rush, EnemyAt(17f, 0f)), Is.False);
    }

    [Test]
    public void StepPastRush_IsRefused_WhenTheOnlyContactIsTheSpotTheModelIsLeaving()
    {
        // The stepping model is measured at its pending end, not where it stands now.
        var model = Model(0, 0);

        Assert.That(ChargeBandGate.RefusesPendingStep(new[] { Unmoved(model) }, Step(model, 0f, 13f),
            _ => Rush, EnemyAt(3f, 0f)), Is.True);
    }

    [Test]
    public void PastRush_IsJudgedOverTheWholePath_NotJustTheLastLeg()
    {
        var model = Model(0, 0);
        var committed = new[] { new ModelMoveEntry(model, new List<Position> { new Position(8f, 0f) }) };

        // 8" committed + 5" pending = 13": past Rush although the pending leg alone is short.
        Assert.That(ChargeBandGate.RefusesPendingStep(committed, Step(model, 8f, 5f),
            _ => Rush, new List<EnemyModelFootprint>()), Is.True);
    }

    [Test]
    public void WithPendingSteps_LeavesTheCommittedPlanUntouched()
    {
        var model = Model(0, 0);
        var entry = new ModelMoveEntry(model, new List<Position> { new Position(4f, 0f) });

        List<ModelMoveEntry> planned = ChargeBandGate.WithPendingSteps(new[] { entry }, Step(model, 9f, 0f));

        Assert.That(entry.Positions, Has.Count.EqualTo(1), "the live plan must not gain the ghost's step");
        Assert.That(planned[0].Positions, Has.Count.EqualTo(2));
        Assert.That(planned[0].Facings, Has.Count.EqualTo(2), "facings stay 1:1 with positions");
    }

    [Test]
    public void MoveCap_AdvanceBeatsRush_AndRushKeepsOutOfTheChargeBand()
    {
        Assert.That(ChargeBandGate.MoveCap(false, false, 6f, 12f, 14f), Is.EqualTo(14f));
        Assert.That(ChargeBandGate.MoveCap(false, true, 6f, 12f, 14f), Is.EqualTo(12f));
        Assert.That(ChargeBandGate.MoveCap(true, true, 6f, 12f, 14f), Is.EqualTo(6f), "the tighter toggle wins");
        Assert.That(ChargeBandGate.MoveCap(false, true, 6f, 6f, 6f), Is.EqualTo(6f),
            "a Cumbersome unit (Rush == Advance == cap) is unchanged");
    }

    [Test]
    public void Labels_AreAscii_AndNameTheMeleeReach()
    {
        foreach (string text in new[] { ChargeBandGate.HEADER, ChargeBandGate.DETAIL_ALLOWED, ChargeBandGate.DetailRefused })
            Assert.That(text, Has.All.LessThan((char)0x80), "game text is ASCII-only");
        Assert.That(ChargeBandGate.DetailRefused, Does.Contain("3\""));
    }
}
