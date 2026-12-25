namespace Forma.Framework.Browser.Testing.BUnit.Tests.Support;

/// <summary>An order a host's form edits: the customer who places it and the quantity it asks for.</summary>
public sealed class Order
{
    /// <summary>The customer who places the order.</summary>
    public string? Customer { get; set; }

    /// <summary>The quantity the order asks for.</summary>
    public int Quantity { get; set; }
}
