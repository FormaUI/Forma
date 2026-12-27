namespace Forma.Blazor.StaticPosts.Integration.Tests.Support;

using System.Globalization;
using System.Text;

using Forma.Blazor.Models;
using Forma.Framework.Composer.Documents;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Forms.Mapping;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;

/// <summary>The document every page renders: the page its address routes to.</summary>
public sealed class StaticPostDocument : ComponentBase
{
    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.OpenComponent<Router>(0);
        builder.AddComponentParameter(1, nameof(Router.AppAssembly), typeof(StaticPostDocument).Assembly);
        builder.AddComponentParameter(2, nameof(Router.Found), (RenderFragment<RouteData>)(routeData => found =>
        {
            found.OpenComponent<RouteView>(0);
            found.AddComponentParameter(1, nameof(RouteView.RouteData), routeData);
            found.CloseComponent();
        }));
        builder.CloseComponent();
    }
}

/// <summary>A page whose form, named <c>post</c>, binds a <typeparamref name="TModel"/>, which shows what the model bound once the form posted and the errors the form mapping reported.</summary>
/// <typeparam name="TModel">The model the form binds.</typeparam>
/// <remarks>The page takes a post without an antiforgery token, since what it probes is the binding alone.</remarks>
[RequireAntiforgeryToken(required: false)]
public abstract class StaticPostPage<TModel> : ComponentBase
    where TModel : class, new()
{
    private string? _bound;

    /// <summary>The model the form bound.</summary>
    [SupplyParameterFromForm(FormName = "post")]
    public TModel? Model { get; set; }

    /// <summary>The form mapping's state, which holds the errors it reported.</summary>
    [CascadingParameter]
    public FormMappingContext? MappingContext { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized()
        => Model ??= new();

    /// <summary>Describes what <paramref name="model"/> bound.</summary>
    protected abstract Task<string> DescribeAsync(TModel model);

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.OpenElement(0, "form");
        builder.AddAttribute(1, "method", "post");
        builder.AddAttribute(2, "enctype", "multipart/form-data");
        builder.AddAttribute(3, "onsubmit", EventCallback.Factory.Create(this, HandleSubmitAsync));
        builder.AddNamedEvent("onsubmit", "post");
        builder.CloseElement();
        builder.OpenElement(4, "output");
        builder.AddAttribute(5, "id", "bound");
        builder.AddContent(6, _bound);
        builder.CloseElement();
        builder.OpenElement(7, "output");
        builder.AddAttribute(8, "id", "errors");
        builder.AddContent(9, string.Join('\n', (MappingContext?.GetAllErrors("post") ?? []).Select(error => $"{error.Path}: {string.Join(' ', error.ErrorMessages)}")));
        builder.CloseElement();
    }

    private async Task HandleSubmitAsync()
        => _bound = await DescribeAsync(Model!).ConfigureAwait(true);
}

/// <summary>A form binding a range of dates, a type that is <see cref="IParsable{TSelf}"/>.</summary>
[Route("/period")]
public sealed class PeriodPage : StaticPostPage<PeriodModel>
{
    /// <inheritdoc />
    protected override Task<string> DescribeAsync(PeriodModel model)
        => Task.FromResult(model.Period?.ToString(null, CultureInfo.InvariantCulture) ?? "null");
}

/// <summary>A form binding a moment with its offset, as the date and time picker posts one in its companion field, and a clock with none, as the browser's own field posts it.</summary>
[Route("/moment")]
public sealed class MomentPage : StaticPostPage<MomentModel>
{
    /// <inheritdoc />
    protected override Task<string> DescribeAsync(MomentModel model)
        => Task.FromResult($"{Describe(model.At)}|{Describe(model.Clock)}");

    private static string Describe(DateTimeOffset? moment)
        => moment?.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture) ?? "null";
}

/// <summary>A form binding a composer's document from its format and content.</summary>
[Route("/document")]
public sealed class DocumentPage : StaticPostPage<DocumentModel>
{
    /// <inheritdoc />
    protected override Task<string> DescribeAsync(DocumentModel model)
        => Task.FromResult(model.Document is { } document ? $"{document.Format.Id}|{document.Content}" : "null");
}

/// <summary>A form binding a file and a list of files a multipart post carries.</summary>
[Route("/files")]
public sealed class FilesPage : StaticPostPage<FilesModel>
{
    /// <inheritdoc />
    protected override async Task<string> DescribeAsync(FilesModel model)
    {
        List<string> described = [model.Attachment is { } attachment ? await DescribeAsync(attachment).ConfigureAwait(true) : "null"];

        foreach (var file in model.Attachments ?? [])
        {
            described.Add(await DescribeAsync(file).ConfigureAwait(true));
        }

        return string.Join('|', described);
    }

    private static async Task<string> DescribeAsync(IBrowserFile file)
    {
        var stream = file.OpenReadStream();

        await using (stream.ConfigureAwait(true))
        {
            using var reader = new StreamReader(stream, Encoding.UTF8);

            return $"{file.Name} {file.ContentType} {file.Size.ToString(CultureInfo.InvariantCulture)} {await reader.ReadToEndAsync().ConfigureAwait(true)}";
        }
    }
}

/// <summary>A model holding a range of dates.</summary>
public sealed class PeriodModel
{
    /// <summary>The range.</summary>
    public DateRange? Period { get; set; }
}

/// <summary>A model holding two moments.</summary>
public sealed class MomentModel
{
    /// <summary>A moment posted with its offset.</summary>
    public DateTimeOffset? At { get; set; }

    /// <summary>A moment posted as a clock alone.</summary>
    public DateTimeOffset? Clock { get; set; }
}

/// <summary>A model holding a composer's document.</summary>
public sealed class DocumentModel
{
    /// <summary>The document.</summary>
    public ComposerDocument? Document { get; set; }
}

/// <summary>A model holding the files a post carries.</summary>
public sealed class FilesModel
{
    /// <summary>A single file.</summary>
    public IBrowserFile? Attachment { get; set; }

    /// <summary>Several files under one name.</summary>
    public IReadOnlyList<IBrowserFile>? Attachments { get; set; }
}
