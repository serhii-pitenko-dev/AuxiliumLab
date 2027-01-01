using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Shell;

/// <summary>How the deletion of several rows has ended.</summary>
/// <param name="Total">All that were confirmed.</param>
/// <param name="Deleted">Those that are gone, also when somebody else has deleted them.</param>
/// <param name="Refused">Those that still exist, with the answers.</param>
/// <param name="Lost">
/// The row whose outcome is not known, because the server or the database could not be reached. Nothing was sent after it.
/// </param>
internal sealed record DeletionResult(
    int Total,
    int Deleted,
    IReadOnlyList<(ListedRowDto Row, ApiException Exception)> Refused,
    (ListedRowDto Row, ApiException Exception)? Lost)
{
    /// <summary>Those that were never sent, after a loss or because the list was left.</summary>
    public int NotTried => Total - Deleted - Refused.Count - (Lost is null ? 0 : 1);

    /// <summary>What stands behind the message when there is more to say than a success. Its details are in the log of Host.</summary>
    public ApiException? Failure => Lost?.Exception ?? (Refused.Count > 0 ? Refused[0].Exception : null);
}
