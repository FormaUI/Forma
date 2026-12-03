namespace Forma.Blazor.Showcase.Components.Pages.Files;

using Forma.Blazor.Components.Files;
using Forma.Blazor.Showcase.Features.Upload;
using Forma.Framework.Files;
using Forma.Framework.Localization;
using Forma.Framework.Resources;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

/// <summary>Demonstrates uploader transfer, failure, rollback, and cancellation states.</summary>
public sealed partial class FormaFileUploaderPage
{
    private const long LargeLimit = 2L * 1024 * 1024;

    private const long MediumLimit = 256L * 1024;

    private const long SmallLimit = 4L * 1024;

    [Inject] private SandboxAssets Sandbox { get; set; } = default!;

    private readonly Dictionary<string, List<string>> _logs = [];

    private readonly Dictionary<string, IReadOnlyList<IBrowserFile>> _selectedFiles = [];

    private readonly Dictionary<string, DefaultFileStore> _stores = [];

    private string LargeMarkup
        => Limit(LargeLimit);

    private string MediumMarkup
        => Limit(MediumLimit);

    private string SmallMarkup
        => Limit(SmallLimit);

    private string Limit(long bytes)
        => $"""<bdi dir="ltr">{ResourceFormatter.FromByteCount(bytes, CultureState.Culture)}</bdi>""";

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        SetStore("auto");
        SetStore("bare");
        SetStore("closed", refusalMessage: LocalizableText.For<FormaFileUploaderPage>("You can no longer add files to this folder."));
        SetStore("disk");
        SetStore("manual");
        SetStore("rollback", LargeLimit);
        SetStore("slow", chunkDelay: TimeSpan.FromMilliseconds(120));
        SetStore("small", SmallLimit);
        SetStore("stop", MediumLimit);
    }

    private void Accept(string key, IReadOnlyList<IBrowserFile> files)
    {
        GetEntries(key).Clear();
        Store(key).ClearBeforeSave = true;
        _selectedFiles[key] = files;
    }

    private void Complete(string key, IReadOnlyList<ResourceInfo> resources)
    {
        foreach (var resource in resources)
        {
            GetEntries(key).Add(L["Stored at {Source}", resource.Source]);
        }
    }

    private List<string> GetEntries(string key)
    {
        if (!_logs.TryGetValue(key, out var lines))
        {
            lines = [];
            _logs[key] = lines;
        }

        return lines;
    }

    private void Fail(string key, UploadFailure failure)
        => GetEntries(key).Add(L["{Name} couldn't be stored.", failure.Name]);

    private void Refuse(string key, UploadRefusal refusal)
        => GetEntries(key).Add(refusal.Message);

    private string DescribeHeldFiles(DefaultFileStore store)
    {
        var heldResources = store.HeldResources;

        return heldResources.Count == 0
            ? L["The store is holding nothing."]
            : L["The store is holding: {Names}", string.Join(", ", heldResources.Select(resource => resource.Name))];
    }

    private List<string> Log(string key)
        => _logs.TryGetValue(key, out var lines) ? lines : [];

    private IReadOnlyList<IBrowserFile>? GetSelectedFiles(string key)
        => _selectedFiles.TryGetValue(key, out var files) ? files : null;

    private void SetStore(string key, long? refusesOver = null, TimeSpan chunkDelay = default, LocalizableText? refusalMessage = null)
    {
        _stores[key] = new DefaultFileStore(Sandbox)
        {
            ChunkDelay = chunkDelay,
            RefusesOver = refusesOver,
            RefusalMessage = refusalMessage
        };
    }

    private DefaultFileStore Store(string key)
        => _stores[key];
}
