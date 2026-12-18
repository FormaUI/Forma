namespace Forma.Framework.Share.Targets;

using System.Globalization;
using System.Text.Json.Serialization.Metadata;

using Forma.Framework.Icons;

/// <summary>Posts a share item into the Discord channel a webhook address names.</summary>
/// <param name="webhookAddress">The Discord channel webhook's address.</param>
/// <param name="http">The connection to post over, or null for one of the target's own.</param>
/// <remarks>The message notifies nobody, whatever mention its name holds, and stays within the 2,000 characters Discord takes: a name that would carry it past them is shortened, and an address longer than they are can't be posted.</remarks>
public sealed class DiscordShare(Uri webhookAddress, HttpClient? http = null) : WebhookShare("discord", "Discord", Brand.Discord, webhookAddress, http)
{
    // Discord refuses a message past 2,000 characters; counting UTF-16 units bounds it however Discord counts them.
    private const int MaxContentLength = 2000;

    private const string Ellipsis = "…";

    /// <inheritdoc />
    protected override JsonTypeInfo PayloadType
        => ShareTargetsJsonContext.Default.DiscordMessage;

    /// <inheritdoc />
    protected override object? GetPayload(ShareItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if ((item.Address ?? GetReachableSource(item)) is not { } address || address.Length > MaxContentLength)
        {
            return null;
        }

        return new DiscordMessage(GetContent(item.Name, address), DiscordAllowedMentions.None);
    }

    // The name above the address, shortened at a text element's end where the two would pass Discord's length, and left out
    // where no part of it fits.
    private static string GetContent(string? name, string address)
    {
        if (string.IsNullOrEmpty(name))
        {
            return address;
        }

        var room = MaxContentLength - address.Length - 1;

        if (name.Length <= room)
        {
            return $"{name}\n{address}";
        }

        var nameLength = 0;

        while (nameLength < name.Length && StringInfo.GetNextTextElementLength(name, nameLength) is var elementLength && nameLength + elementLength <= room - Ellipsis.Length)
        {
            nameLength += elementLength;
        }

        return nameLength == 0 ? address : $"{name[..nameLength]}{Ellipsis}\n{address}";
    }
}
