using System.Collections.Generic;
using System.Linq;
using FDG;
using FDG.Data;
using FDG.StageResolution.Requests;
using FdgRaylib.Rendering.Resolvers;
using NUnit.Framework;

namespace FdgRaylib.Tests;

// #480: the CLI and GUI melee-defender pickers show the engine's closest-valid-target mark (OPR 3.6.1) on the option a
// charge at would be at it, name the rules that read it, say nothing for a charger without such a rule, and resolve the
// relabelled request as the original (same TaskID, same bindings). ASCII-only (the font atlas).
[TestFixture]
public class MeleeDefenderTextTests
{
    [Test]
    public void TheMarkedOption_IsSuffixed_TheRestAndTheReplyAreUntouched()
    {
        var store = GameDataStore.GameDataStoreBuilder.GetDefault();
        DataBinding<UnitData> Unit(string name)
        {
            var model = new ModelData(0.5f, new List<Weapon>(), new Position(1, 1), store);
            var unit = new UnitData(new PlayerID(System.Guid.NewGuid()), name, quality: 4, defense: 4,
                modelBindings: new List<DataBinding<ModelData>> { store.GetDataBinding<ModelData>(store.Create(model)) });
            return store.GetDataBinding<UnitData>(store.Create(unit));
        }
        DataBinding<UnitData> near = Unit("Near"), far = Unit("Far");
        var options = new[]
        {
            new CancellableSelectionRequest<UnitData>.ValidOption(near, "Near"),
            new CancellableSelectionRequest<UnitData>.ValidOption(far, "Far"),
        };
        var none = System.Array.Empty<CancellableSelectionRequest<UnitData>.InvalidOption>();
        var marked = new ChooseMeleeDefenderRequest(new PlayerID(System.Guid.NewGuid()), "Choose defending unit", options,
            none, new List<UnitID> { near.GetValue().ID }, "Brutal");
        var unread = new ChooseMeleeDefenderRequest(new PlayerID(System.Guid.NewGuid()), "Choose defending unit", options,
            none);

        ChooseMeleeDefenderRequest cli = MeleeDefenderText.Annotated(marked, MeleeDefenderText.CliMark(marked));
        ChooseMeleeDefenderRequest gui = MeleeDefenderText.Annotated(marked, MeleeDefenderText.GuiMark);

        Assert.Multiple(() =>
        {
            Assert.That(cli.ValidOptions.Select(o => o.Name),
                Is.EqualTo(new[] { "Near, closest valid target (Brutal)", "Far" }));
            Assert.That(gui.ValidOptions.Select(o => o.Name), Is.EqualTo(new[] { "Near, closest", "Far" }));
            Assert.That(cli.TaskID, Is.EqualTo(marked.TaskID), "the copy resolves the original");
            Assert.That(cli.ValidOptions.Select(o => o.Option), Is.EqualTo(new[] { near, far }));
            Assert.That(MeleeDefenderText.Annotated(unread, MeleeDefenderText.GuiMark), Is.SameAs(unread),
                "no reader: nothing said");
            Assert.That(MeleeDefenderText.ConfirmNote(marked, near), Is.EqualTo("Charging the closest valid target (Brutal)."));
            Assert.That(MeleeDefenderText.ConfirmNote(marked, far),
                Is.EqualTo("Not the closest valid target - a nearer enemy could have been charged (Brutal)."));
            Assert.That(MeleeDefenderText.ConfirmNote(unread, near), Is.Null);
            foreach (string text in cli.ValidOptions.Concat(gui.ValidOptions).Select(o => o.Name)
                         .Append(MeleeDefenderText.ConfirmNote(marked, far)!))
                Assert.That(text.All(c => c <= 0x7F), Is.True, $"ASCII only: {text}");
        });
    }

    // #480: the movement overlay's per-enemy "N can charge" line names the charge's closest valid target from the move
    // request's mark (the engine's judgement), and stays as it was for a mover without a reader.
    [Test]
    public void TheChargePreviewLine_SaysClosest_FromTheRequestsMark()
    {
        var store = GameDataStore.GameDataStoreBuilder.GetDefault();
        var model = new ModelData(0.5f, new List<Weapon>(), new Position(1, 1), store);
        var unit = new UnitData(new PlayerID(System.Guid.NewGuid()), "Mover", quality: 4, defense: 4,
            modelBindings: new List<DataBinding<ModelData>> { store.GetDataBinding<ModelData>(store.Create(model)) });
        DataBinding<UnitData> mover = store.GetDataBinding<UnitData>(store.Create(unit));
        var enemy = new UnitData(new PlayerID(System.Guid.NewGuid()), "Enemy", 4, 4, new List<DataBinding<ModelData>>());
        var other = new UnitData(new PlayerID(System.Guid.NewGuid()), "Other", 4, 4, new List<DataBinding<ModelData>>());
        DefineMovementPathRequest Request(IReadOnlyList<UnitID>? marks) => new(new PlayerID(System.Guid.NewGuid()),
            "Moving Mover", mover, 6f, 12f, 12f, closestChargeTargets: marks, closestTargetReaders: marks == null ? null : "Brutal");

        Assert.Multiple(() =>
        {
            Assert.That(GuiDefineMovementResolver.ChargeCountLabel(Request(new[] { enemy.ID }), enemy, 3),
                Is.EqualTo("3 can charge - closest"));
            Assert.That(GuiDefineMovementResolver.ChargeCountLabel(Request(new[] { enemy.ID }), other, 3),
                Is.EqualTo("3 can charge"));
            Assert.That(GuiDefineMovementResolver.ChargeCountLabel(Request(null), enemy, 1), Is.EqualTo("1 can charge"));
        });
    }
}
