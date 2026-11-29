using FDG;
using FDG.Data;
using FDG.StageResolution;
using FDG.StageResolution.Requests;
using FdgRaylib.Rendering.Resolvers;

namespace FdgRaylib.Cli.Resolvers;

/// <summary>
/// The CLI melee-defender pick: the stdin cancellable unit picker (#191 A4-3's split), with the option a charge at would
/// be at the closest valid target suffixed ", closest valid target (Brutal)" (#480, <see cref="MeleeDefenderText"/>) -
/// the ranged CLI row's wording. A relabelled copy of the request, so the reply is the original's.
/// </summary>
public sealed class ChooseMeleeDefenderResolver
    : IStageResolver<ChooseMeleeDefenderRequest, CancellableResult<DataBinding<UnitData>>>
{
    private readonly IStageResolver<CancellableSelectionRequest<UnitData>, CancellableResult<DataBinding<UnitData>>> _inner;

    public ChooseMeleeDefenderResolver(
        IStageResolver<CancellableSelectionRequest<UnitData>, CancellableResult<DataBinding<UnitData>>> inner) =>
        _inner = inner;

    public Task<CancellableResult<DataBinding<UnitData>>> Resolve(ChooseMeleeDefenderRequest request) =>
        _inner.Resolve(request.ClosestTargetReaders == null
            ? request
            : MeleeDefenderText.Annotated(request, MeleeDefenderText.CliMark(request)));
}
