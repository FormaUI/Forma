namespace Forma.Framework.Browser.Interop.Presentation;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Components;

/// <summary>An element's place in the browser's top layer, where it stands above the page and every modal dialog shown before it.</summary>
public sealed class DomTopLayer
{
    private static readonly DomCapability<TopLayerOptions> Capability = new(DomRoots.Engine, "topLayer", static _ => new TopLayerDescription());

    private readonly DomWatcher _watcher;
    private readonly DomEngine? _engine;
    private readonly ElementReference _element;

    internal DomTopLayer(DomWatcher watcher, DomEngine? engine, ElementReference element)
    {
        _watcher = watcher;
        _engine = engine;
        _element = element;
    }

    /// <summary>Shows the element, a manual popover, in the top layer at the revision <paramref name="options"/> give, while <paramref name="shouldShow"/>.</summary>
    /// <param name="options">The revision the element is shown at.</param>
    /// <param name="shouldShow">Whether the element is shown.</param>
    /// <returns>The interaction, which a new revision synced to it shows again.</returns>
    /// <exception cref="InvalidOperationException">The element was got from a watcher.</exception>
    public async Task<DomInteraction<TopLayerOptions>> AttachAsync(TopLayerOptions options, bool shouldShow = true)
    {
        ArgumentNullException.ThrowIfNull(options);

        var engine = _engine ?? throw new InvalidOperationException("An element got from a watcher observes alone; get it from an engine to act on it.");
        var interaction = new DomInteraction<TopLayerOptions>(_watcher.Session, Capability, engine.IsDisposed);
        await interaction.SyncAsync(_element, options, shouldShow);

        return interaction;
    }

    /// <summary>The top layer as the browser reads it, which takes no options; a new revision shows the element again by attaching anew.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record TopLayerDescription;
}
