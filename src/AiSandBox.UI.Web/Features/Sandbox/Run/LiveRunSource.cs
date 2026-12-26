using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;

namespace AiSandBox.UI.Web.Features.Sandbox.Run;

/// <summary>A live run for the player. It is in the memory of Host, so no read needs the database.</summary>
/// <param name="api">The API.</param>
/// <param name="reader">Reads.</param>
/// <param name="id">Of the live run.</param>
/// <param name="show">Gets every state that the player has read, for the rest of the page.</param>
internal sealed class LiveRunSource(IApiClient api, ApiReader reader, Guid id, Action<LiveRunDto> show) : IEpisodeSource
{
    public Task<PagedListDto<ViewedStepDto>> ReadStepsAsync(int from, int take, CancellationToken cancellationToken) =>
        reader.ReadUntilAvailableAsync(
            token => api.GetLiveRunStepsAsync(id, from, take, token), cancellationToken, needsDatabase: false);

    public Task<PagedListDto<ViewedStepDto>> ReadHeroStepsAsync(
        int before, int take, CancellationToken cancellationToken) =>
        reader.ReadUntilAvailableAsync(
            token => api.GetLiveRunHeroStepsAsync(id, before, take, token), cancellationToken, needsDatabase: false);

    public Task<ViewedMapDto> ReadMapAsync(int step, CancellationToken cancellationToken) =>
        reader.ReadUntilAvailableAsync(
            token => api.GetLiveRunStateAsync(id, step, token), cancellationToken, needsDatabase: false);

    public async Task<EpisodeProgress> ReadProgressAsync(CancellationToken cancellationToken)
    {
        var liveRun = await reader.ReadUntilAvailableAsync(
            token => api.GetLiveRunAsync(id, token), cancellationToken, needsDatabase: false);
        cancellationToken.ThrowIfCancellationRequested();
        show(liveRun);
        return ShownLiveRun.GetProgress(liveRun);
    }
}
