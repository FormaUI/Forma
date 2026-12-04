namespace Forma.Framework.Browser.Interop.Operations;

using System.Diagnostics.CodeAnalysis;

/// <summary>The label an element is read by, beside the key it carries.</summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
[SuppressMessage("Performance", "CA1812", Justification = "Constructed by JSON deserialization when JS interop returns this shape.")]
public sealed record ElementLabel
{
    /// <summary>The key the element carries.</summary>
    public string Key { get; init; } = string.Empty;

    /// <summary>The label the element is read by: its own <c>aria-label</c>, or its text without what is hidden from assistive technology.</summary>
    public string Label { get; init; } = string.Empty;
}
