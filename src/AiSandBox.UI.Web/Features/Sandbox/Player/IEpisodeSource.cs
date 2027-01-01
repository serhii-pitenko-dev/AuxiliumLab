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

    /// <summary>The last steps of an actor before a number, fewer than asked for only when there are no more.</summary>
    /// <param name="actor">Its id.</param>
    /// <param name="before">At least 1.</param>
    /// <param name="take">1 to 100.</param>
    /// <param name="cancellationToken">Ends the read.</param>
    Task<PagedListDto<ViewedStepDto>> ReadActorStepsAsync(
        int actor, int before, int take, CancellationToken cancellationToken);

    /// <summary>
    /// The first step of an actor from a number on, in a list of at most one. Its total is the number of the steps of all actors at
    /// this moment: when the list is empty, none of them from the number on is one of this actor.
    /// </summary>
    /// <param name="actor">Its id.</param>
    /// <param name="from">At least 1.</param>
    /// <param name="cancellationToken">Ends the read.</param>
    Task<PagedListDto<ViewedStepDto>> ReadNextStepAsync(int actor, int from, CancellationToken cancellationToken);

    /// <summary>The map after a step with what the actor sees then, 0 for the initial state.</summary>
    Task<ViewedMapDto> ReadMapAsync(int step, CancellationToken cancellationToken);

    /// <summary>Is asked only while the episode has not ended.</summary>
    Task<EpisodeProgress> ReadProgressAsync(CancellationToken cancellationToken);
}
