namespace Forma.Framework.Share.Targets;

using System.Net.Http.Headers;

using Forma.Framework.Icons;

/// <summary>Uploads a share item's resource into the OneDrive of the account the user connected.</summary>
/// <param name="tokens">The source of the user's Microsoft Graph token.</param>
/// <param name="http">The connection to post over, or null for one of the target's own.</param>
public sealed class OneDriveShare(IShareTokenSource tokens, HttpClient? http = null) : AccountShare("onedrive", "OneDrive", Glyph.CloudUpload, tokens, http)
{
    // The longest file Microsoft Graph's simple upload takes, 250 MB.
    private const long MaximumLength = 250L * 1024 * 1024;

    /// <inheritdoc />
    public override bool Supports(ShareItem item)
        => GetReachableSource(item) is not null;

    /// <inheritdoc />
    protected override Task ShareAsync(ShareItem item, string accessToken, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);

        var address = new Uri($"https://graph.microsoft.com/v1.0/me/drive/root:/{Uri.EscapeDataString(item.Resource!.Name)}:/content");

        return ShareSource.UploadAsync(Http, new Uri(GetReachableSource(item)!), MaximumLength, content =>
        {
            var request = new HttpRequestMessage(HttpMethod.Put, address) { Content = content };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            return request;
        }, cancellationToken);
    }
}
