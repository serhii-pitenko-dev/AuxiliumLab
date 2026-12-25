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

    public Task<PagedListDto<ViewedStepDto>> ReadHeroStepsAsync(
        int before, int take, CancellationToken cancellationToken) =>
        reader.ReadUntilAvailableAsync(
            token => api.GetRecordingHeroStepsAsync(seriesId, episode, before, take, token),
            cancellationToken,
            needsDatabase: false);

    public Task<ViewedMapDto> ReadMapAsync(int step, CancellationToken cancellationToken) =>
        reader.ReadUntilAvailableAsync(
            token => api.GetRecordingStateAsync(seriesId, episode, step, token), cancellationToken, needsDatabase: false);

    public Task<EpisodeProgress> ReadProgressAsync(CancellationToken cancellationToken) =>
        throw new NotSupportedException("A recording has ended from the beginning.");
}
