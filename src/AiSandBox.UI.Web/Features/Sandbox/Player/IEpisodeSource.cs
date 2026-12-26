using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>
/// Where the player gets an episode from: a live run or a recording. While the server or the database is unavailable, a read
/// goes on trying. When it is refused, it throws an <see cref="ApiException"/>.
/// </summary>
internal interface IEpisodeSource
{
    /// <summary>The steps <paramref name="from"/> to <paramref name="from"/> + <paramref name="take"/> - 1 that exist.</summary>
    /// <param name="from">At least 1.</param>
    /// <param name="take">1 to 100.</param>
    /// <param name="cancellationToken">Ends the read.</param>
    Task<PagedListDto<ViewedStepDto>> ReadStepsAsync(int from, int take, CancellationToken cancellationToken);

    /// <summary>The last steps of the hero before a number, fewer than asked for only when there are no more.</summary>
    /// <param name="before">At least 1.</param>
    /// <param name="take">1 to 100.</param>
    /// <param name="cancellationToken">Ends the read.</param>
    Task<PagedListDto<ViewedStepDto>> ReadHeroStepsAsync(int before, int take, CancellationToken cancellationToken);

    /// <summary>The map after a step with what the actor sees then, 0 for the initial state.</summary>
    Task<ViewedMapDto> ReadMapAsync(int step, CancellationToken cancellationToken);

    /// <summary>Is asked only while the episode has not ended.</summary>
    Task<EpisodeProgress> ReadProgressAsync(CancellationToken cancellationToken);
}
