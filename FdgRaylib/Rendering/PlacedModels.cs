using System.Collections.Concurrent;
using System.Collections.Generic;
using FDG;

namespace FdgRaylib.Rendering;

/// <summary>
/// The models the table draws: every model that has a position, paired each frame with the unit that owns it.
/// <para>#463: a model registers the moment it has a position, whether or not its unit exists yet. It used to
/// register only if the owning unit could be found at that instant, and nothing retried. A networked client
/// joining a RESUMED game receives the whole store in one catch-up that is replayed in dependency order - a
/// unit holds bindings to its models, so every model is created (already positioned, so no later position
/// change) before the unit that owns it. All of them missed their one chance and no base was ever drawn, while
/// the labels, which read the table state live, drew normally. The unit is now looked up at draw time, so a
/// model whose unit has not arrived simply waits a frame.</para>
/// <para>#309 still holds: the unit is resolved from LIVE table state by ModelID every frame (a client's store
/// replaces UnitData instances on each replicated update); the last one seen is kept only as the fallback for a
/// frame in which the unit is not enumerable.</para>
/// </summary>
internal sealed class PlacedModels
{
    private readonly ConcurrentDictionary<IModel, IUnit?> _models = new();
    private volatile bool _detached;

    public int Count => _models.Count;

    /// <summary>Follow one model: it joins the set now if it already has a position (a model restored from a
    /// save or a catch-up gets no position change to announce it), otherwise when it is first placed.
    /// (0,0) means unplaced.</summary>
    public void Track(IModel model)
    {
        model.OnPositionChanged += (_, _) => Add(model);
        if (model.Position.x != 0f || model.Position.z != 0f)
            Add(model);
    }

    /// <summary>Drop everything and ignore the per-model position subscriptions, which are lambdas nothing can
    /// unsubscribe and which may still fire after the game they belonged to is gone.</summary>
    public void Detach()
    {
        _detached = true;
        _models.Clear();
    }

    private void Add(IModel model)
    {
        if (!_detached) _models.TryAdd(model, null);
    }

    /// <summary>Each placed model with its owning unit; a model whose unit is not in the table state yet (and
    /// never has been) is left out until it is.</summary>
    public IEnumerable<(IModel Model, IUnit Unit)> WithUnits(ITableState tableState)
    {
        var liveUnitByModel = new Dictionary<ModelID, IUnit>();
        foreach (IUnit unit in tableState.Units.Objects)
            foreach (IModel model in unit.Models)
                liveUnitByModel[model.ID] = unit;

        foreach ((IModel model, IUnit? lastSeen) in _models)
        {
            if (liveUnitByModel.TryGetValue(model.ID, out IUnit? live))
            {
                if (!ReferenceEquals(live, lastSeen)) _models[model] = live;
                yield return (model, live);
            }
            else if (lastSeen != null)
            {
                yield return (model, lastSeen);
            }
        }
    }
}
