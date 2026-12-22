namespace Forma.Framework.Browser;

/// <summary>How an element stands in the browser's top layer.</summary>
public sealed record TopLayerOptions
{
    /// <summary>The revision the element is shown at, each new one showing it again above everything shown into the top layer since.</summary>
    public int Revision { get; init; }
}
