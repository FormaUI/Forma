namespace Forma.Framework.Share.Targets;

using System.Text.Json.Serialization;

/// <summary>The message a Discord webhook posts, and the mentions in it that notify anyone.</summary>
internal sealed record DiscordMessage(
    [property: JsonPropertyName("content")] string Content,
    [property: JsonPropertyName("allowed_mentions")] DiscordAllowedMentions AllowedMentions);

/// <summary>The kinds of mention a Discord message notifies, read from its text.</summary>
internal sealed record DiscordAllowedMentions([property: JsonPropertyName("parse")] IReadOnlyList<string> Parse)
{
    /// <summary>No mention notifies anyone, so a name reading <c>@everyone</c> is posted as text.</summary>
    public static DiscordAllowedMentions None { get; } = new([]);
}
