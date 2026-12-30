namespace Forma.Blazor.Components.Page;

using System.Globalization;

using Forma.Blazor.Components.Feedback;
using Forma.Framework.Localization;

using Microsoft.AspNetCore.Components;

/// <summary>The notice a page shows while its circuit is down, in place of .NET's own: as the circuit drops, while Blazor retries, when Blazor gives up, and when the server pauses the circuit, can't resume it or can't bring it back.</summary>
/// <remarks>
/// <para>
/// A host renders it once, statically, in <c>App.razor</c> after its routes, so it stands outside every circuit and works while
/// the circuit is down. Blazor finds it by its id, <c>components-reconnect-modal</c>, and hands it each state, which the browser's
/// script draws: it opens the notice as a modal dialog, shows the state's message, and runs Retry and Resume. Where the server
/// can't bring the circuit back, the notice offers Reload beside Resume, and the page reloads only as Reload is pressed.
/// </para>
/// <para>
/// A culture switched in place doesn't render the notice again, so it writes its texts once for the culture the page was
/// rendered in and once for each of <see cref="Cultures"/>, each set naming its own language and direction. As the notice shows,
/// the script shows the set of the page's language then. Blazor's own reconnection options set the retries, so the notice takes
/// no parameter for them.
/// </para>
/// </remarks>
public sealed partial class FormaReconnectNotice : FormaComponentBase
{
    /// <summary>The id Blazor finds the notice by.</summary>
    private const string NoticeId = "components-reconnect-modal";

    /// <summary>The hole the browser's script fills with the time to the next attempt, formatted in its set's language.</summary>
    private const string TimeHole = "{Time}";

    // The notice closes only as Blazor reconnects, so it takes no dismissal and offers no default action.
    private static readonly DialogOptions NoticeOptions = new()
    {
        CloseOnScrimClick = false,
        ShowCancelAction = false,
        ShowConfirmAction = false,
    };

    private IReadOnlyList<NoticeTexts> _textSets = [];

    /// <summary>The cultures the host serves its pages in, whose texts the notice carries beside those of the culture the page was rendered in, so a page switched to one of them in place shows the notice in it.</summary>
    [Parameter] public IReadOnlyList<CultureInfo>? Cultures { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Cultures?.Any(culture => culture is null) == true)
        {
            throw new ArgumentException($"{nameof(Cultures)} must hold a culture in each of its places.", nameof(Cultures));
        }

        IEnumerable<CultureInfo> cultures = [Context.CultureState.UICulture, .. Cultures ?? []];
        _textSets =
        [
            .. cultures
                .DistinctBy(culture => culture.Name, StringComparer.OrdinalIgnoreCase)
                .Select((culture, index) => new NoticeTexts(culture, L.WithCulture(culture, culture), $"{NoticeId}-heading-{index}", $"{NoticeId}-status-{index}")),
        ];
    }

    // The texts of one culture, which the script shows where the page's language is the culture's; the first set's culture is the
    // one the page was rendered in, whose heading names the notice and whose status describes it until the script shows another set,
    // and which stands in where none is the page's.
    private sealed record NoticeTexts(CultureInfo Culture, IStringLocale Locale, string HeadingId, string StatusId)
    {
        public string Direction
            => Culture.TextInfo.IsRightToLeft ? "rtl" : "ltr";
    }
}
