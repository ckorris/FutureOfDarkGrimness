using FDG;
using FDG.Data;
using FDG.StageResolution.Requests;
using FDG.Stages;

namespace FdgRaylib.Rendering.Resolvers;

/// <summary>
/// #468 — the movement screen's rules for the charge-only band (orange): the ground between a unit's Rush
/// reach and its longer charge reach (Highborn's +2", say). A model may end there only when the move is a
/// charge, which the engine reads as "some model of the unit ends within melee reach of an enemy"
/// (<c>MovementUtilities.ValidateChargeReach</c>). That used to be enforced only at Done, on a band that
/// took clicks and said nothing.
///
/// <para>This class holds the parts that are not drawing, so they can be tested: which cap a click is
/// clamped to (the Advance / Rush stay-within toggles), whether a pending step past Rush has the contact
/// that makes it legal - asked of the engine's own predicate, over the committed paths plus the pending
/// step - and the words the band shows.</para>
/// </summary>
internal static class ChargeBandGate
{
    /// <summary>Label header shown over a ghost in the charge-only band.</summary>
    public const string HEADER = "Charge only";

    /// <summary>Label detail while the pending step is a legal charge.</summary>
    public const string DETAIL_ALLOWED = "Past Rush range - this move is a charge";

    /// <summary>Label detail while the click is refused: nothing of the unit would be in melee reach.</summary>
    public static string DetailRefused =>
        $"A model must end within {GameWideConstants.MELEE_RANGE_INCHES_HORIZONTAL:0.#}\" of an enemy";

    /// <summary>
    /// The distance a click is clamped to: Advance when that toggle is on (it is the tighter one, so it
    /// wins when both are held), else Rush when that toggle is on, else the full charge reach.
    /// </summary>
    public static float MoveCap(bool stayInAdvance, bool stayInRush, float maxAdvance, float maxRush, float maxCharge) =>
        stayInAdvance ? maxAdvance : stayInRush ? MathF.Min(maxRush, maxCharge) : maxCharge;

    /// <summary>A pending end position for one model: where the step would put it and how it would face.</summary>
    public readonly record struct PendingStep(Position Position, Float2 Facing);

    /// <summary>
    /// True when the pending step(s) must be refused: at least one model would end past its own Rush
    /// budget, and no model of the unit - at its pending position, its committed one, or where it stands -
    /// would be within melee reach of an enemy. <paramref name="committed"/> is the plan so far (one entry
    /// per model of the unit, as <c>PathTemplate.GetResultsAsList</c> returns it); <paramref name="pending"/>
    /// maps the models taking the step to where it would leave them.
    /// </summary>
    public static bool RefusesPendingStep(IReadOnlyList<ModelMoveEntry> committed,
        IReadOnlyDictionary<IModel, PendingStep> pending, Func<ModelID, float> maxRushFor,
        IEnumerable<EnemyModelFootprint> enemies)
    {
        List<ModelMoveEntry> planned = WithPendingSteps(committed, pending);

        bool anyPastRush = false;
        foreach (ModelMoveEntry entry in planned)
        {
            ModelData model = entry.Model.GetValue();
            if (!pending.ContainsKey(model)) continue; // only the step being placed is this click's to refuse
            if (MovementUtilities.IsPastRush(TotalDistance(model, entry.Positions), maxRushFor(model.ID)))
            {
                anyPastRush = true;
                break;
            }
        }
        if (!anyPastRush) return false;

        return !MovementUtilities.AnyModelEndsInMeleeReach(planned, enemies);
    }

    /// <summary>The committed plan with each pending step appended to its model's path (inputs untouched).</summary>
    internal static List<ModelMoveEntry> WithPendingSteps(IReadOnlyList<ModelMoveEntry> committed,
        IReadOnlyDictionary<IModel, PendingStep> pending)
    {
        var planned = new List<ModelMoveEntry>(committed.Count);
        foreach (ModelMoveEntry entry in committed)
        {
            ModelData model = entry.Model.GetValue();
            if (!pending.TryGetValue(model, out PendingStep step))
            {
                planned.Add(entry);
                continue;
            }

            var positions = new List<Position>(entry.Positions) { step.Position };
            // The validator reads only the LAST facing (the attitude the move leaves the base at); earlier
            // waypoints without one are padded with the resting facing to keep the lists 1:1.
            var facings = new List<Float2>(positions.Count);
            for (int i = 0; i < entry.Positions.Count; i++)
                facings.Add(entry.Facings != null && i < entry.Facings.Count ? entry.Facings[i] : model.Facing);
            facings.Add(step.Facing);
            planned.Add(new ModelMoveEntry(entry.Model, positions, facings));
        }
        return planned;
    }

    private static float TotalDistance(ModelData model, List<Position> path)
    {
        float total = 0f;
        Position from = model.Position;
        foreach (Position to in path)
        {
            total += Position.GetDistance2D(from, to);
            from = to;
        }
        return total;
    }
}
