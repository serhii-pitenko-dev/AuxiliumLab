using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Shell;

/// <summary>The place of a queued series or training in words.</summary>
internal static class QueueTexts
{
    /// <summary><c>2 before it in the queue</c></summary>
    public static string GetBefore(QueuePlaceDto place) => $"{Format.Count(place.Before)} before it in the queue";

    /// <summary><c>Waiting for training PPO 30x30 b20 r5 #3</c></summary>
    public static string GetHolder(QueuePlaceDto place) => place.HeldBy switch
    {
        null => "Starts in a moment",
        { Kind: QueueHolderDto.Training } training => $"Waiting for training {training.Name}",
        { State: SeriesStates.Interrupted } series =>
            $"Waiting for series {series.Id}: it is interrupted and has to be resumed, stopped or cancelled",
        var series => $"Waiting for series {series.Id}",
    };
}
