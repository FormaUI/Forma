namespace Forma.Blazor.Components.DataView;

using Forma.Framework.Css;

using Microsoft.AspNetCore.Components;

/// <summary>A data view's footer: the paginator at the inline start, the status at the inline end and the offer of the whole set.</summary>
/// <remarks>It draws again as the data view does and as the data view's state changes, the selection among it, which decides whether the whole set is offered.</remarks>
public sealed partial class FormaDataViewFooter : FormaElementBase
{
    [CascadingParameter] private IDataViewFooter Footer { get; set; } = default!;

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaDataView<>);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Footer is null)
        {
            throw new InvalidOperationException($"{nameof(FormaDataViewFooter)} must be declared inside a {nameof(FormaDataView<>)}.");
        }

        Footer.Subscribe(HandleFooterChangedAsync);
    }

    private Task HandleFooterChangedAsync()
        => InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add("forma-data-view-footer");
    }

    /// <inheritdoc />
    protected override ValueTask DisposeAsyncCore()
    {
        Footer.Unsubscribe(HandleFooterChangedAsync);

        return base.DisposeAsyncCore();
    }
}
