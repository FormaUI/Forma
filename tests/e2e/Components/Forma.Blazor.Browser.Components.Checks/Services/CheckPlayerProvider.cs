namespace Forma.Blazor.Browser.Components.Checks.Services;

using Forma.Framework.Media;

/// <summary>A player provider resolving the checks' own <c>check:</c> addresses, standing in for a hosting service: its markup and the script that renders it for <c>check:markup</c> and <c>check:markup-next</c>, and a page the check pages ship for every other.</summary>
public sealed class CheckPlayerProvider : IPlayerProvider
{
    private const string Scheme = "check:";
    private const string PlayerPage = "_content/Forma.Blazor.Browser.Components.Checks/ready.html";
    private const string MarkupSource = "check:markup";
    private const string NextMarkupSource = "check:markup-next";
    private const string MarkupScript = "_content/Forma.Blazor.Browser.Components.Checks/embed.js";

    /// <inheritdoc />
    public ValueTask<PlayerFrame?> GetPlayerFrameAsync(string source, PlayerOptions options, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        return ValueTask.FromResult<PlayerFrame?>(source switch
        {
            MarkupSource => new HtmlPlayerFrame(MarkupSource, "<blockquote class=\"check-post\">A post</blockquote>", MarkupScript),
            NextMarkupSource => new HtmlPlayerFrame(NextMarkupSource, "<blockquote class=\"check-post\">The next post</blockquote>", MarkupScript),
            _ when source.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase) => new EmbeddedPlayerFrame(PlayerPage),
            _ => null,
        });
    }
}
