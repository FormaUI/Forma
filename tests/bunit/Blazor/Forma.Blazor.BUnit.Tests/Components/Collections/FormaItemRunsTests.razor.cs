namespace Forma.Blazor.BUnit.Tests.Components.Collections;

using Microsoft.AspNetCore.Components;

public sealed partial class FormaItemRunsTests
{
    // An item that counts each time it is drawn anew.
    public sealed class CountedItem : ComponentBase
    {
        [Parameter, EditorRequired] public int Value { get; set; }

        [Parameter, EditorRequired] public Counter Counter { get; set; } = default!;

        protected override void OnInitialized()
            => Counter.Count++;

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "li");
            builder.AddContent(1, $"Item {Value}");
            builder.CloseElement();
        }
    }

    // How many items were drawn anew.
    public sealed class Counter
    {
        public int Count { get; set; }
    }
}
