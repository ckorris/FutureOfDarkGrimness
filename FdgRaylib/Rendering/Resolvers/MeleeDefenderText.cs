using FDG;
using FDG.Data;
using FDG.StageResolution.Requests;

namespace FdgRaylib.Rendering.Resolvers;

/// <summary>
/// #480 (OPR 3.6.1 "charges the closest valid target"): what the CLI and GUI melee-defender pickers say about the
/// engine's closest-valid-target mark (<see cref="ChooseMeleeDefenderRequest.ClosestValidTargets"/>). When a charge
/// contacts two units the pick decides whether Brutal / Havocbound / a Versatile pick apply, so the option a charge at
/// would be at the closest valid target is marked - the engine's own judgement, never re-measured here. Nothing is said
/// for a charger whose rules do not read it (<see cref="ChooseMeleeDefenderRequest.ClosestTargetReaders"/> null).
/// Display only: the reply is the chosen binding, so a relabelled copy of the request resolves exactly as the original.
/// </summary>
public static class MeleeDefenderText
{
    /// <summary>The GUI's row suffix (the shoot panel's ", closest" twin).</summary>
    public const string GuiMark = ", closest";

    /// <summary>The CLI row suffix, with the readers: ", closest valid target (Brutal)".</summary>
    public static string CliMark(ChooseMeleeDefenderRequest request) =>
        $", closest valid target ({request.ClosestTargetReaders})";

    /// <summary>
    /// The request with the marked options' names suffixed by <paramref name="mark"/> - the same TaskID, options and
    /// marks, so resolving it resolves the original. The request itself when no rule reads the fact.
    /// </summary>
    public static ChooseMeleeDefenderRequest Annotated(ChooseMeleeDefenderRequest request, string mark)
    {
        if (request.ClosestTargetReaders == null || request.ClosestValidTargets == null) return request;
        var valid = request.ValidOptions
            .Select(option => request.IsClosestValidTarget(option.Option)
                ? new CancellableSelectionRequest<UnitData>.ValidOption(option.Option, option.Name + mark)
                : option)
            .ToList();
        return new ChooseMeleeDefenderRequest(request.TargetPlayerID, request.TaskID, request.Instructions, valid,
            request.InvalidOptions, request.ClosestValidTargets, request.ClosestTargetReaders, request.DisplayName);
    }

    /// <summary>
    /// The one-defender confirm card's line: "Charging the closest valid target (Brutal)." / "Not the closest valid target
    /// - a nearer enemy could have been charged (Brutal)." Null when no rule of the charger reads it.
    /// </summary>
    public static string? ConfirmNote(ChooseMeleeDefenderRequest request, DataBinding<UnitData> option)
    {
        if (request.ClosestTargetReaders == null) return null;
        return request.IsClosestValidTarget(option)
            ? $"Charging the closest valid target ({request.ClosestTargetReaders})."
            : $"Not the closest valid target - a nearer enemy could have been charged ({request.ClosestTargetReaders}).";
    }
}
