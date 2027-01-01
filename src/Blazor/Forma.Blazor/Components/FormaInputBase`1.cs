namespace Forma.Blazor.Components;

using Forma.Blazor.Components.Inputs;
using Forma.Framework.Browser.Interop;
using Forma.Framework.Css;
using Forma.Framework.Culture;
using Forma.Framework.JavaScript.Interop;
using Forma.Framework.Localization;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

/// <summary>The base of every Forma form input: the framework's input with the context, strings, log, host surface and disposal of any Forma component.</summary>
/// <typeparam name="TValue">The value the input binds.</typeparam>
public abstract class FormaInputBase<TValue> : InputBase<TValue>, IHandleAfterRender, IAsyncDisposable
{
    /// <summary>The root element's id.</summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>The id the input's elements derive theirs from.</summary>
    /// <remarks>The host's id when it gave one, otherwise one minted from the runtime id.</remarks>
    public string ElementId
        => Id ?? $"forma-{Context.RuntimeId:N}";

    /// <summary>The classes the host adds to the root element.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>The style the host adds to the root element.</summary>
    [Parameter] public string? Style { get; set; }

    /// <summary>The instructions shown beneath the input, which describe it.</summary>
    [Parameter] public string? Description { get; set; }

    [Inject] private IComponentContextFactory ContextFactory { get; set; } = default!;

    private ComponentContext? _context;
    private bool _isSubscribedToCultureState;
    private bool _hasRendered;
    private Func<Task<bool>>? _settleEditsAsync;
    private ValidationMessageStore? _textFaults;
    private bool _isTextFaulted;
    private string? _textFaultMessage;

    /// <summary>Whether the component has been disposed.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>The root element, once rendered.</summary>
    public virtual ElementReference RootElement { get; protected set; }

    /// <summary>The type whose locale files the component reads.</summary>
    protected virtual Type LocaleSourceType
        => GetType();

    /// <summary>The component's context: its identity, its cultures, its strings, its log and its JS environment.</summary>
    protected IComponentContext Context
        => OwnContext;

    /// <summary>The component's strings, in the culture state's UI culture.</summary>
    protected IStringLocale L
        => Context.Locale;

    /// <summary>The class written on the root element: the component's own, the host's, then the field's validation class.</summary>
    protected string? RootClass
    {
        get
        {
            var builder = new CssClassBuilder();
            BuildRootClass(builder);
            builder.Add(Class);
            builder.Add(CssClass);

            return builder.ToStringOrNull();
        }
    }

    /// <summary>The style written on the root element: the component's own, then the host's.</summary>
    protected string? RootStyle
    {
        get
        {
            var builder = new CssStyleBuilder();
            BuildRootStyle(builder);
            builder.AddDeclarations(Style);

            return builder.ToStringOrNull();
        }
    }

    /// <summary>The ids of the label, description and validation-message container of the field the input composes.</summary>
    protected FieldElementIds FieldElementIds { get; } = new();

    /// <summary>Whether the input is drawn inside its field container.</summary>
    protected virtual bool HasFieldContainer
        => true;

    /// <summary>Whether the input has instructions to show beneath it.</summary>
    protected bool HasDescription
        => !string.IsNullOrWhiteSpace(Description);

    /// <summary>Whether the input's control can take the focus, which a disabled one can't.</summary>
    protected virtual bool CanFocus
        => AdditionalAttributes?.GetValueOrDefault("disabled") is null or false;

    /// <summary>The name the input's control posts its value under from a plain form: the host's own, or the bound value's, as Blazor's own inputs write it.</summary>
    protected string? ControlName
        => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;

    /// <summary>Whether the input is disabled with a reason, which it shows as its tooltip and stays reachable for.</summary>
    /// <remarks>An input shows one where it is an <see cref="IDisableable"/> disabled with a reason: it writes <c>aria-disabled</c> and
    /// <c>readonly</c> in place of <c>disabled</c>, so its value posts as a read-only one's does, and draws <see cref="DisabledReasonTooltip"/>
    /// beside its control, which <see cref="DescribedBy"/> names.</remarks>
    protected bool ShowsDisabledReason
        => this is IDisableable disableable && DisabledReasons.IsShown(disableable);

    /// <summary>The aria-disabled the input's control writes: true while it shows its reason, else the host's own.</summary>
    protected object? AriaDisabled
        => ShowsDisabledReason ? "true" : AdditionalAttributes?.GetValueOrDefault("aria-disabled");

    /// <summary>The tooltip showing the input's reason for being disabled, which the input draws beside its control.</summary>
    protected RenderFragment? DisabledReasonTooltip
        => this is IDisableable { DisabledReason: { } reason } && ShowsDisabledReason ? RenderDisabledReasonTooltip(reason) : null;

    /// <summary>The space-separated element IDs used for the input's aria-describedby attribute.</summary>
    protected string? DescribedBy
    {
        get
        {
            List<string> ids = [];

            if (AdditionalAttributes?.GetValueOrDefault("aria-describedby")?.ToString() is { } host && !string.IsNullOrWhiteSpace(host))
            {
                ids.Add(host);
            }

            if (HasDescription)
            {
                ids.Add(FieldElementIds.DescriptionId);
            }

            BuildDescribedBy(ids);

            if (ShowsDisabledReason)
            {
                ids.Add(DisabledReasons.GetTooltipId(ElementId));
            }

            if (HasFieldContainer && EditContext is { } editContext && editContext.GetValidationMessages(FieldIdentifier).Any())
            {
                ids.Add(FieldElementIds.MessageContainerId);
            }

            return ids.Count > 0 ? string.Join(' ', ids) : null;
        }
    }

    private ComponentContext OwnContext
        => _context ??= ContextFactory.Create(GetType(), () => LocaleSourceType);

    /// <inheritdoc />
    /// <remarks>The first call makes the component's context, which initializes the user scope's culture support where its render mode does not, and subscribes the component to the context's culture state, so each change of the state renders it again. In an interactive render it also has the user scope's input router send the host's policy and routes, which reach the page ahead of the render the component is first drawn in, so a host's route answers on every interactive page that renders a Forma component from the moment one is drawn.</remarks>
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (!_isSubscribedToCultureState)
        {
            _isSubscribedToCultureState = true;
            Context.CultureState.Subscribe(HandleCultureChangedAsync);

            if (RendererInfo.IsInteractive)
            {
                _ = OwnContext.ConfigureInputRouterAsync();
            }
        }

        return base.SetParametersAsync(parameters);
    }

    /// <summary>Runs the component's after-render methods, as the renderer asks after each render in an interactive render mode.</summary>
    /// <remarks>The first also waits for the host's policy and routes, which the component sent through the user scope's input router as it was first given its parameters.</remarks>
    Task IHandleAfterRender.OnAfterRenderAsync()
    {
        var firstRender = !_hasRendered;
        _hasRendered = true;
        OnAfterRender(firstRender);
        var rendered = OnAfterRenderAsync(firstRender);

        return firstRender ? Task.WhenAll(rendered, OwnContext.ConfigureInputRouterAsync()) : rendered;
    }

    /// <summary>Focuses the input's control, answering whether the browser confirmed it.</summary>
    /// <param name="preventScroll">Whether the page stays where it is rather than scrolling the control into view.</param>
    /// <remarks>Before the input is first drawn, once it is disposed, under a static render and while it is disabled, nothing is asked and the answer is false. It is false too once the circuit is gone, and where a dropped connection cut the request short, which ends as the next connection comes up and isn't asked again.</remarks>
    public async ValueTask<bool> FocusAsync(bool preventScroll = false)
    {
        if (IsDisposed || !RendererInfo.IsInteractive || !CanFocus)
        {
            return false;
        }

        try
        {
            return await FocusControlAsync(preventScroll);
        }
        catch (JSDisconnectedException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;

        if (_isSubscribedToCultureState)
        {
            Context.CultureState.Unsubscribe(HandleCultureChangedAsync);
        }

        if (_settleEditsAsync is { } settleEditsAsync && EditContext is { } form)
        {
            form.GetTextEditScope().Remove(settleEditsAsync);
        }

        // A field that leaves takes its fault's message with it, which would otherwise keep its form from validating.
        if (_isTextFaulted && _textFaults is { } textFaults && EditContext is { } faultedForm)
        {
            textFaults.Clear();
            faultedForm.NotifyValidationStateChanged();
        }

        try
        {
            await DisposeAsyncCore();
        }
        finally
        {
            try
            {
                // The renderer calls only DisposeAsync on a component that implements it, so the framework's own cleanup runs from here.
                ((IDisposable)this).Dispose();
            }
            finally
            {
                // The component's own cleanup can still use its context, and a component that never read one has none to release.
                if (_context is not null)
                {
                    await _context.DisposeAsync();
                }
            }
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>Adds the classes the component gives its root element in its current state.</summary>
    protected virtual void BuildRootClass(CssClassBuilder builder)
    {
    }

    /// <summary>Adds the declarations the component gives its root element in its current state.</summary>
    protected virtual void BuildRootStyle(CssStyleBuilder builder)
    {
    }

    /// <summary>Takes the input's text, which <paramref name="settleEditsAsync"/> settles, into its form, which settles it with its other fields before an action reads it.</summary>
    protected void JoinForm(Func<Task<bool>> settleEditsAsync)
    {
        ArgumentNullException.ThrowIfNull(settleEditsAsync);

        _settleEditsAsync = settleEditsAsync;

        if (EditContext is { } form)
        {
            form.GetTextEditScope().Add(settleEditsAsync);
        }
    }

    /// <summary>Shows on the field, with <paramref name="message"/>, that its text can't follow the reader's edits while <paramref name="isFaulted"/>, and takes it off once it can.</summary>
    /// <remarks>The form is told only as the fault comes or goes, or its message changes, as a switch of culture changes it, so a field reporting with every edit renders it no more often.</remarks>
    protected void ReportTextFault(bool isFaulted, string message)
    {
        if (EditContext is not { } form || (isFaulted == _isTextFaulted && (!isFaulted || message == _textFaultMessage)))
        {
            return;
        }

        _isTextFaulted = isFaulted;
        _textFaultMessage = isFaulted ? message : null;
        _textFaults ??= new ValidationMessageStore(form);
        _textFaults.Clear(FieldIdentifier);

        if (isFaulted)
        {
            _textFaults.Add(FieldIdentifier, message);
        }

        form.NotifyValidationStateChanged();
    }

    private RenderFragment RenderDisabledReasonTooltip(string reason)
        => builder =>
        {
            builder.OpenComponent<Feedback.FormaTooltip>(0);
            builder.AddComponentParameter(1, nameof(Feedback.FormaTooltip.Id), DisabledReasons.GetTooltipId(ElementId));
            builder.AddComponentParameter(2, nameof(Feedback.FormaTooltip.Text), reason);
            builder.CloseComponent();
        };

    /// <summary>Adds the IDs of elements rendered by this component that describe the input.</summary>
    protected virtual void BuildDescribedBy(ICollection<string> ids)
    {
    }

    /// <summary>Focuses the element of the input that takes the focus, its root unless it says otherwise, answering whether the browser confirmed it.</summary>
    /// <param name="preventScroll">Whether the page stays where it is rather than scrolling the element into view.</param>
    protected virtual ValueTask<bool> FocusControlAsync(bool preventScroll)
        => Context.TryFocusAsync(RootElement, preventScroll);

    // A component its renderer has disposed takes no further render.
    private Task HandleCultureChangedAsync()
        => IsDisposed ? Task.CompletedTask : InvokeAsync(StateHasChanged);

    /// <summary>Releases what the component holds.</summary>
    /// <remarks>The base runs it once.</remarks>
    protected virtual ValueTask DisposeAsyncCore()
        => ValueTask.CompletedTask;
}
