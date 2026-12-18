namespace Forma.Blazor.DataView.BUnit.Tests.Support;

using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;

/// <summary>Renders markup as a statically rendered page does, which runs no step after it renders.</summary>
internal static class StaticRendering
{
    /// <summary>The markup <paramref name="content"/> renders to, once every component in it has finished setting its parameters.</summary>
    /// <param name="context">The test's context, whose services the components take.</param>
    /// <param name="content">The markup to render.</param>
    /// <returns>The HTML the page would send.</returns>
    public static async Task<string> RenderAsync(BunitContext context, RenderFragment content)
    {
        ArgumentNullException.ThrowIfNull(context);

        var renderer = new HtmlRenderer(context.Services, context.Services.GetRequiredService<ILoggerFactory>());

        await using (renderer.ConfigureAwait(true))
        {
            // The render runs on the renderer's own dispatcher, and stays there between its steps.
            return await renderer.Dispatcher.InvokeAsync(async () =>
            {
                // A fixed cascade stands in for a page around the markup, passing on nothing but its content.
                var parameters = new Dictionary<string, object?>
                {
                    [nameof(CascadingValue<>.Value)] = 0,
                    [nameof(CascadingValue<>.IsFixed)] = true,
                    [nameof(CascadingValue<>.ChildContent)] = content,
                };
                var root = await renderer.RenderComponentAsync<CascadingValue<int>>(ParameterView.FromDictionary(parameters)).ConfigureAwait(true);
                await root.QuiescenceTask.ConfigureAwait(true);

                return root.ToHtmlString();
            }).ConfigureAwait(true);
        }
    }
}
