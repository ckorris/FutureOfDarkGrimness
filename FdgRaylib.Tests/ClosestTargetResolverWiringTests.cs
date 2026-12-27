using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FDG;
using FDG.Data;
using FDG.StageResolution;
using FDG.StageResolution.Requests;
using FdgRaylib.Cli;
using FdgRaylib.Rendering.Resolvers;
using NUnit.Framework;

namespace FdgRaylib.Tests;

// #480 review (test gaps): the melee-defender pickers the factories actually register show the engine's closest-valid-target
// mark through MeleeDefenderText - the CLI one through ResolverRegistryFactory.Build (stdin / stdout), the GUI one through
// BuildGui (its canvas hover label, which reads the request the resolver holds) - and keep the original's TaskID and
// display name. Plus the main move request's two #480 fields across the wire (and into a replay), and old JSON without
// them still loading.
[TestFixture]
[NonParallelizable] // redirects Console
public class ClosestTargetResolverWiringTests
{
    private TextReader _originalIn = null!;
    private TextWriter _originalOut = null!;
    private GameDataStore _store = null!;

    [SetUp]
    public void SetUp()
    {
        _originalIn = Console.In;
        _originalOut = Console.Out;
        _store = GameDataStore.GameDataStoreBuilder.GetDefault();
    }

    [TearDown]
    public void TearDown()
    {
        Console.SetIn(_originalIn);
        Console.SetOut(_originalOut);
    }

    [Test]
    public async Task TheCliRegistry_ShowsTheMarkOnTheOption_AndRepliesWithTheOriginalBinding()
    {
        (ChooseMeleeDefenderRequest marked, DataBinding<UnitData> near, _) = Marked();
        var output = new StringWriter();
        Console.SetOut(output);
        Console.SetIn(new StringReader("1\n"));

        IStageResolverRegistry registry = ResolverRegistryFactory.Build(new TableState(_store));
        CancellableResult<DataBinding<UnitData>> reply = await registry
            .ResolveRequest<ChooseMeleeDefenderRequest, CancellableResult<DataBinding<UnitData>>>(marked);

        Assert.Multiple(() =>
        {
            Assert.That(output.ToString(), Does.Contain("[1] Near, closest valid target (Brutal)"));
            Assert.That(output.ToString(), Does.Contain("[2] Far" + Environment.NewLine));
            Assert.That(reply, Is.InstanceOf<Selected<DataBinding<UnitData>>>());
            Assert.That(((Selected<DataBinding<UnitData>>)reply).Value, Is.EqualTo(near));
        });
    }

    [Test]
    public void TheGuiRegistry_HoldsTheAnnotatedRequest_ForTheCanvasLabel()
    {
        (ChooseMeleeDefenderRequest marked, DataBinding<UnitData> near, DataBinding<UnitData> far) = Marked();
        (IStageResolverRegistry registry, GuiResolverOverlay overlay) = ResolverRegistryFactory.BuildGui(new TableState(_store));

        Task<CancellableResult<DataBinding<UnitData>>> pending = registry
            .ResolveRequest<ChooseMeleeDefenderRequest, CancellableResult<DataBinding<UnitData>>>(marked);
        ICanvasInteractionHandler? handler = overlay.ActiveInteractionHandler;

        Assert.Multiple(() =>
        {
            Assert.That(pending.IsCompleted, Is.False, "precondition: the picker is waiting for the player");
            Assert.That(handler, Is.InstanceOf<GuiChooseMeleeDefenderResolver>(), "the registered melee-defender picker");
            Assert.That(handler!.GetHoverLabel(near.GetValue(), near.GetValue().Models[0]),
                Is.EqualTo("Click to select Near, closest"));
            Assert.That(handler.GetHoverLabel(far.GetValue(), far.GetValue().Models[0]), Is.EqualTo("Click to select Far"));
        });
    }

    // GuiChooseMeleeDefenderResolver itself: the request it holds is the relabelled copy - same TaskID, same display name
    // (#480 review, finding 7: the copy used to drop it), same bindings.
    [Test]
    public void TheGuiResolver_HoldsARelabelledCopy_WithTheOriginalsIdentity()
    {
        (ChooseMeleeDefenderRequest marked, DataBinding<UnitData> near, DataBinding<UnitData> far) = Marked();
        var probe = new ProbeResolver();
        _ = probe.Resolve(marked);
        CancellableSelectionRequest<UnitData> held = probe.Held!;

        Assert.Multiple(() =>
        {
            Assert.That(held.ValidOptions.Select(o => o.Name), Is.EqualTo(new[] { "Near, closest", "Far" }));
            Assert.That(held.ValidOptions.Select(o => o.Option), Is.EqualTo(new[] { near, far }));
            Assert.That(held.TaskID, Is.EqualTo(marked.TaskID));
            Assert.That(held.DisplayName, Is.EqualTo(marked.DisplayName).And.EqualTo("Choosing a Melee Target"));
        });
    }

    [Test]
    public void TheMoveRequest_RoundTrips_WithAndWithoutTheClosestTargetFields()
    {
        DataBinding<UnitData> mover = Unit("Mover");
        DataBinding<UnitData> near = Unit("Near");
        var marked = new DefineMovementPathRequest(new PlayerID(Guid.NewGuid()), "Moving Mover", mover, 6f, 12f, 12f,
            mainActivationMove: true, closestChargeTargets: new[] { near.GetValue().ID }, closestTargetReaders: "Brutal");
        var plain = new DefineMovementPathRequest(new PlayerID(Guid.NewGuid()), "Moving Mover", mover, 6f, 12f, 12f,
            mainActivationMove: true);

        string json = Newtonsoft.Json.JsonConvert.SerializeObject(marked, _store.GetJsonSettings());
        var back = Newtonsoft.Json.JsonConvert.DeserializeObject<DefineMovementPathRequest>(json, _store.GetJsonSettings())!;
        var oldJson = Newtonsoft.Json.Linq.JObject.Parse(
            Newtonsoft.Json.JsonConvert.SerializeObject(plain, _store.GetJsonSettings()));
        oldJson.Remove("ClosestChargeTargets");
        oldJson.Remove("ClosestTargetReaders");
        var old = Newtonsoft.Json.JsonConvert.DeserializeObject<DefineMovementPathRequest>(oldJson.ToString(),
            _store.GetJsonSettings())!;

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Contain("ClosestChargeTargets").And.Contain("ClosestTargetReaders"),
                "precondition: the fields are on the wire");
            Assert.That(back.TaskID, Is.EqualTo(marked.TaskID));
            Assert.That(back.ClosestChargeTargets, Is.EqualTo(new[] { near.GetValue().ID }));
            Assert.That(back.ClosestTargetReaders, Is.EqualTo("Brutal"));
            Assert.That(GuiDefineMovementResolver.ChargeCountLabel(back, near.GetValue(), 2), Is.EqualTo("2 can charge - closest"));
            Assert.That((old.ClosestChargeTargets, old.ClosestTargetReaders),
                Is.EqualTo(((IReadOnlyList<UnitID>?)null, (string?)null)), "a pre-#480 request loads and says nothing");
        });
    }

    private (ChooseMeleeDefenderRequest Marked, DataBinding<UnitData> Near, DataBinding<UnitData> Far) Marked()
    {
        DataBinding<UnitData> near = Unit("Near"), far = Unit("Far");
        var options = new[]
        {
            new CancellableSelectionRequest<UnitData>.ValidOption(near, "Near"),
            new CancellableSelectionRequest<UnitData>.ValidOption(far, "Far"),
        };
        var marked = new ChooseMeleeDefenderRequest(new PlayerID(Guid.NewGuid()), "Choose defending unit", options,
            Array.Empty<CancellableSelectionRequest<UnitData>.InvalidOption>(), new List<UnitID> { near.GetValue().ID },
            "Brutal");
        return (marked, near, far);
    }

    private DataBinding<UnitData> Unit(string name)
    {
        var model = new ModelData(0.5f, new List<Weapon>(), new Position(1, 1), _store);
        var unit = new UnitData(new PlayerID(Guid.NewGuid()), name, quality: 4, defense: 4,
            modelBindings: new List<DataBinding<ModelData>> { _store.GetDataBinding<ModelData>(_store.Create(model)) });
        return _store.GetDataBinding<UnitData>(_store.Create(unit));
    }

    private sealed class ProbeResolver : GuiChooseMeleeDefenderResolver
    {
        public CancellableSelectionRequest<UnitData>? Held
        {
            get { lock (_lock) return _request; }
        }
    }
}
