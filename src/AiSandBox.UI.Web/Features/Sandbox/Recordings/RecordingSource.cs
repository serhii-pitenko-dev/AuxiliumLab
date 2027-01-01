using System.Globalization;
using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;

namespace AiSandBox.UI.Web.Features.Sandbox.Recordings;

/// <summary>
/// A recording for the player. Host keeps the one that was opened last in its memory, so its answers do not show that the
/// database can be used.
/// </summary>
internal sealed class RecordingSource(IApiClient api, ApiReader reader, long seriesId, int episode) : IEpisodeSource
{
    public Task<PagedListDto<ViewedStepDto>> ReadStepsAsync(int from, int take, CancellationToken cancellationToken) =>
        reader.ReadUntilAvailableAsync(
            token => api.GetRecordingStepsAsync(seriesId, episode, from, take, token),
            cancellationToken,
            needsDatabase: false);

    public Task<PagedListDto<ViewedStepDto>> ReadActorStepsAsync(
        int actor, int before, int take, CancellationToken cancellationToken) =>
        ReadActorStepsAsync(actor, new StepRangeDto { Before = before, Take = take }, cancellationToken);

    public Task<PagedListDto<ViewedStepDto>> ReadNextStepAsync(int actor, int from, CancellationToken cancellationToken) =>
        ReadActorStepsAsync(actor, new StepRangeDto { From = from, Take = 1 }, cancellationToken);

    public Task<ViewedMapDto> ReadMapAsync(int step, CancellationToken cancellationToken) =>
        reader.ReadUntilAvailableAsync(
            token => api.GetRecordingStateAsync(seriesId, episode, step, token), cancellationToken, needsDatabase: false);

    public Task<EpisodeProgress> ReadProgressAsync(CancellationToken cancellationToken) =>
        throw new NotSupportedException("A recording has ended from the beginning.");

    private Task<PagedListDto<ViewedStepDto>> ReadActorStepsAsync(
        int actor, StepRangeDto range, CancellationToken cancellationToken)
    {
        var ofActor = range with { Actor = actor.ToString(CultureInfo.InvariantCulture) };
        return reader.ReadUntilAvailableAsync(
            token => api.GetRecordingActorStepsAsync(seriesId, episode, ofActor, token), cancellationToken, needsDatabase: false);
    }
}
