namespace Forma.Blazor.Components.Inputs;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Browser.Interop.Operations;
using Forma.Framework.Css;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

/// <summary>A checkbox bound to a Boolean, with an indeterminate state and a checked state the caller can take over.</summary>
public sealed partial class FormaCheckBox : FormaInputBase<bool>, IDisableable
{
    /// <summary>Whether the checkbox shows the "some but not all" state.</summary>
    /// <remarks>The state has no content attribute, so it is set on the element through script after render; a checkbox that never becomes indeterminate never calls the script.</remarks>
    [Parameter] public bool Indeterminate { get; set; }

    /// <summary>Whether the checkbox is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the checkbox is disabled, which it shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    /// <summary>Raised when the checkbox is clicked.</summary>
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>Whether the native toggle is suppressed, leaving the checked state to the caller.</summary>
    [Parameter] public bool PreventDefault { get; set; }

    /// <summary>The label rendered next to the checkbox, wrapped together with it in a label element.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private CheckBox _checkBox = default!;

    // Starts at the element's own default, so a checkbox never made indeterminate never calls the script.
    private bool _isIndeterminateApplied;

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    // A checkbox disabled with a reason stays reachable, so its reader can learn why.
    private bool HasDisabledAttribute
        => !ShowsDisabledReason && (Disabled || (OnClick.HasDelegate && !RendererInfo.IsInteractive));

    /// <inheritdoc />
    protected override bool HasFieldContainer
        => false;

    /// <inheritdoc />
    protected override bool CanFocus
        => (!Disabled || ShowsDisabledReason) && base.CanFocus;

    /// <inheritdoc />
    protected override void OnInitialized()
        => _checkBox = new CheckBox(Context.JS);

    // The browser alone keeps a reader from a disabled checkbox, so a change that reaches one is refused. A click the browser lets toggle
    // the checkbox also clears its indeterminate state, which is set again where the checkbox is to stay indeterminate.
    private void HandleChange(ChangeEventArgs args)
    {
        if (Disabled)
        {
            DisableableLog.EventRefused(Context.Logger, Context.RuntimeId);

            return;
        }

        _isIndeterminateApplied = false;
        CurrentValue = args.Value is true;
    }

    // The browser undoes a prevented click's toggle once the click ends, so the caller is told after it: a state drawn inside the click,
    // as WebAssembly draws it, would be undone with the toggle while the component still holds it.
    private async Task HandleClickAsync(MouseEventArgs args)
    {
        // A checkbox showing its reason stays reachable, so a click on it is the reader's own, and one on any other disabled checkbox is refused.
        if (Disabled)
        {
            if (!ShowsDisabledReason)
            {
                DisableableLog.EventRefused(Context.Logger, Context.RuntimeId);
            }

            return;
        }

        if (PreventDefault)
        {
            await Task.Yield();
        }

        await OnClick.InvokeAsync(args);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_isIndeterminateApplied == Indeterminate)
        {
            return;
        }

        if (await _checkBox.SetIndeterminateAsync(RootElement, Indeterminate))
        {
            _isIndeterminateApplied = Indeterminate;
        }
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder.Add("forma-checkbox");

    /// <inheritdoc />
    protected override bool TryParseValueFromString(string? value, out bool result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        result = bool.TryParse(value, out var parsedValue) && parsedValue;
        validationErrorMessage = null;

        return true;
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _checkBox.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
