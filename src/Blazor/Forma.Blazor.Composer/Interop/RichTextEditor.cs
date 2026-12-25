namespace Forma.Blazor.Components.Composer.Interop;

using System.Diagnostics.CodeAnalysis;

using Forma.Blazor.Components.Composer.Dialogs;
using Forma.Framework.Composer.Editing;
using Forma.Framework.Composer.Plugins;
using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

/// <summary>The interop of the rich text editor's contenteditable canvas.</summary>
internal sealed class RichTextEditor(IJSEnvironment js)
    : JSInterop(js, "./_content/Forma.Blazor.Composer/scripts/RichTextEditor.js")
{
    /// <summary>Attaches the rich text canvas to the contenteditable target.</summary>
    public ValueTask<bool> AttachAsync<TOwner>(ElementReference target, DotNetObjectReference<TOwner> owner, int debounceDelay = 400)
        where TOwner : class
        => AttachCoreAsync(target, new AttachOptions<TOwner> { Owner = owner, DebounceDelay = debounceDelay });

    /// <summary>Commits what the canvas holds through its edits at once, cutting its pause short.</summary>
    public ValueTask<bool> CommitAsync()
        => InvokeAsync("commit");

    /// <summary>Freezes the selection a link dialog will act on, and reports what it covers.</summary>
    public ValueTask<RichTextLinkTargetDto?> BeginLinkDialogAsync(bool isAnchor)
        => InvokeJsonAsync("beginLinkDialog", RichTextEditorJsonContext.Default.RichTextLinkTargetDto, isAnchor ? "a[name]" : "a[href]");

    /// <summary>Freezes the selection a plugin's dialog will put its insertion at, and reports where it stands, where null means the canvas holds none.</summary>
    public ValueTask<RichTextSelectionDto?> FreezeSelectionAsync()
        => InvokeAsync("freezeSelection", RichTextEditorJsonContext.Default.RichTextSelectionDto);

    /// <summary>Releases the selection a plugin's dialog froze.</summary>
    public ValueTask<bool> ReleaseSelectionAsync()
        => InvokeAsync("releaseSelection");

    /// <summary>Gives the canvas the focus with its selection over the text between <paramref name="start"/> and <paramref name="end"/>, as the canvas counts its text.</summary>
    public ValueTask<bool> SelectAsync(int start, int end)
        => InvokeAsync("select", start, end);

    /// <summary>Gives the canvas the focus with the selection the author last made in it, or the last edit left; a canvas that already holds the focus keeps its selection as it stands.</summary>
    public ValueTask<bool> FocusAsync()
        => InvokeAsync("focus");

    /// <summary>Writes <paramref name="text"/>, as text, at the selection a dialog froze, or at the author's where none was frozen, answering null where the frozen selection no longer holds.</summary>
    public ValueTask<RichTextCommandResult?> WriteTextAsync(string text)
        => InvokeAsync("writeText", RichTextEditorJsonContext.Default.RichTextCommandResult, text);

    /// <summary>Takes the plugins whose labels the canvas shows text by, in the order they match, and answers those whose pattern the browser won't compile.</summary>
    public ValueTask<string[]?> ConfigureTextLabelsAsync(IEnumerable<IComposerTextLabelPlugin> plugins)
        => InvokeAsync(
            "configureTextLabels",
            RichTextEditorJsonContext.Default.StringArray,
            [plugins.Select(plugin => new TextLabelPattern { Plugin = plugin.Id, Pattern = plugin.TextLabelPattern }).ToArray()]);

    /// <summary>Asks the plugin named <paramref name="plugin"/> again for the labels of every text it matched in the canvas.</summary>
    public ValueTask<bool> RefreshTextLabelsAsync(string plugin)
        => InvokeAsync("refreshTextLabels", plugin);

    /// <summary>Answers, for each plugin, the stretches of <paramref name="texts"/> its pattern matches whose labels the canvas doesn't hold.</summary>
    public ValueTask<TextLabelMatchDto[]?> MatchTextLabelsAsync(IReadOnlyList<string> texts)
        => InvokeAsync("matchTextLabels", RichTextEditorJsonContext.Default.TextLabelMatchDtoArray, texts);

    /// <summary>Holds the <paramref name="labels"/> the plugin named <paramref name="plugin"/> gave for <paramref name="texts"/>, asked for before they're written.</summary>
    public ValueTask<bool> HoldTextLabelsAsync(string plugin, IReadOnlyList<string> texts, IReadOnlyList<TextLabelDto> labels)
        => InvokeAsync("holdTextLabels", plugin, texts, labels);

    /// <summary>Executes a rich text formatting command on the active selection.</summary>
    public ValueTask<RichTextCommandResult?> ExecuteCommandAsync(string command, string? value = null)
        => InvokeAsync("exec", RichTextEditorJsonContext.Default.RichTextCommandResult, command, value);

    /// <summary>Executes a rich text command that takes a number on the active selection.</summary>
    public ValueTask<RichTextCommandResult?> ExecuteCommandAsync(string command, int value)
        => InvokeAsync("exec", RichTextEditorJsonContext.Default.RichTextCommandResult, command, value);

    /// <summary>Executes the command a dialog collected <paramref name="result"/> for on the active selection.</summary>
    public ValueTask<RichTextCommandResult?> ExecuteCommandAsync(string command, ComposerDialogResult result)
        => InvokeAsync("exec", RichTextEditorJsonContext.Default.RichTextCommandResult, command, result);

    /// <summary>Executes the command that puts <paramref name="insertion"/> into the document at the active selection.</summary>
    public ValueTask<RichTextCommandResult?> ExecuteCommandAsync(string command, ComposerInsertion insertion)
        => InvokeAsync("exec", RichTextEditorJsonContext.Default.RichTextCommandResult, command, insertion);

    /// <summary>A plugin's identifier and the pattern of the text it labels.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record TextLabelPattern
    {
        public required string Plugin { get; init; }

        public required string Pattern { get; init; }
    }

    /// <summary>The options the script attaches with.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record AttachOptions<TOwner>
        where TOwner : class
    {
        public required DotNetObjectReference<TOwner> Owner { get; init; }

        public required int DebounceDelay { get; init; }
    }
}

/// <summary>The result of executing a rich text command: the selection it leaves, the document it leaves having reached the canvas's edits ahead of it.</summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
public sealed record RichTextCommandResult
{
    public RichTextSelectionDto? Selection { get; init; }
}

/// <summary>What a link dialog acts on: the text it covers, the address, name and tab of the single link or anchor it covers, and the number it covers.</summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Constructed by JSON deserialization from JS interop.")]
internal sealed record RichTextLinkTargetDto
{
    public string Text { get; init; } = "";

    public string? Href { get; init; }

    public string? Name { get; init; }

    public bool OpensInNewTab { get; init; }

    public int Count { get; init; }
}

/// <summary>The label a text is shown by in the rich text canvas.</summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
public sealed record TextLabelDto
{
    public required string Text { get; init; }

    public required string Label { get; init; }
}

/// <summary>The stretches of texts a plugin's pattern matches whose labels the rich text canvas doesn't hold.</summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
public sealed record TextLabelMatchDto
{
    public string? Plugin { get; init; }

    public IReadOnlyList<string?>? Texts { get; init; }
}

/// <summary>A selection snapshot reported by the rich text editor.</summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
public sealed record RichTextSelectionDto
{
    public int Start { get; init; }

    public int End { get; init; }

    public bool IsCollapsed { get; init; }

    public string? BlockType { get; init; }

    public IReadOnlyList<string> ActiveStyles { get; init; } = [];
}
