namespace Forma.Blazor.StaticPosts.Integration.Tests.Support;

using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>A Web App built as a host builds one, rendering its pages statically on a loopback port, every request in <c>de-DE</c>, whose pages bind what a form posts.</summary>
internal sealed partial class StaticPostHost(WebApplication application) : IAsyncDisposable
{
    /// <summary>Starts the application.</summary>
    public static async Task<StaticPostHost> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddRazorComponents();

        var application = builder.Build();
        CultureInfo[] cultures = [CultureInfo.GetCultureInfo("de-DE")];
        application.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture = new("de-DE"),
            SupportedCultures = cultures,
            SupportedUICultures = cultures,
        });
        application.UseAntiforgery();
        application.MapRazorComponents<StaticPostDocument>();
        await application.StartAsync().ConfigureAwait(false);

        return new StaticPostHost(application);
    }

    /// <summary>Posts <paramref name="fields"/>, and the files <paramref name="files"/> names in a multipart form where it names any, to the form named <c>post</c> at <paramref name="address"/>, and reads what the page rendered after it.</summary>
    /// <param name="address">The page's address.</param>
    /// <param name="fields">The fields' names and values.</param>
    /// <param name="files">The files' field names, file names, media types and contents.</param>
    /// <returns>The response's status, what the page's model bound, as the page describes it, and the errors the form mapping reported.</returns>
    public async Task<StaticPostResult> PostAsync(string address, IReadOnlyList<KeyValuePair<string, string>> fields, IReadOnlyList<StaticPostFile>? files = null)
    {
        using var content = CreateContent([new("_handler", "post"), .. fields], files ?? []);
        using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, CheckCertificateRevocationList = true };
        using var client = new HttpClient(handler) { BaseAddress = new Uri(application.Urls.Single()) };
        using var response = await client.PostAsync(new Uri(address, UriKind.Relative), content).ConfigureAwait(false);
        var markup = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

        return new(response.StatusCode, ReadOutput(markup, "bound"), ReadOutput(markup, "errors"));
    }

    public async ValueTask DisposeAsync()
    {
        await application.StopAsync().ConfigureAwait(false);
        await application.DisposeAsync().ConfigureAwait(false);
    }

    private static HttpContent CreateContent(IReadOnlyList<KeyValuePair<string, string>> fields, IReadOnlyList<StaticPostFile> files)
    {
        if (files.Count == 0)
        {
            return new FormUrlEncodedContent(fields);
        }

        // The form takes each part over and disposes of it with itself; a part it refused is disposed of here.
        var multipart = new MultipartFormDataContent();

        foreach (var (name, value) in fields)
        {
            StringContent? part = null;

            try
            {
                part = new StringContent(value);
                multipart.Add(part, name);
                part = null;
            }
            finally
            {
                part?.Dispose();
            }
        }

        foreach (var file in files)
        {
            ByteArrayContent? part = null;

            try
            {
                part = new ByteArrayContent(file.Content);
                part.Headers.ContentType = new(file.MediaType);
                multipart.Add(part, file.FieldName, file.FileName);
                part = null;
            }
            finally
            {
                part?.Dispose();
            }
        }

        return multipart;
    }

    private static string? ReadOutput(string markup, string id)
        => Output().Matches(markup).FirstOrDefault(match => match.Groups["id"].Value == id) is { } found ? WebUtility.HtmlDecode(found.Groups["text"].Value) : null;

    [GeneratedRegex("""<output id="(?<id>[^"]+)">(?<text>[^<]*)</output>""")]
    private static partial Regex Output();
}

/// <summary>What a static post's page rendered after the post.</summary>
/// <param name="Status">The response's status.</param>
/// <param name="Bound">What the page's model bound, as the page describes it.</param>
/// <param name="Errors">The errors the form mapping reported, a line apiece.</param>
internal sealed record StaticPostResult(HttpStatusCode Status, string? Bound, string? Errors);

/// <summary>A file a static post carries.</summary>
/// <param name="FieldName">The name of the field it posts under.</param>
/// <param name="FileName">Its file name.</param>
/// <param name="MediaType">Its media type.</param>
/// <param name="Content">Its bytes.</param>
internal sealed record StaticPostFile(string FieldName, string FileName, string MediaType, byte[] Content);
