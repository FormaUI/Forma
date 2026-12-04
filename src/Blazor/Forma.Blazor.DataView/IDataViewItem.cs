namespace Forma.Blazor.Components.DataView;

/// <summary>The component a view draws one item through, which the data view tells to draw again when what it keeps of the item changes.</summary>
/// <remarks>
/// A view hands the component what the view decides, the item's token, its place and what every item of the view is drawn by, as values
/// a render passes on only where they changed, and the component reads its item by the token. What the data view keeps of the item,
/// whether it is selected and whether its control can act, the data view tells the component of through <see cref="Redraw"/>, so a
/// change to one item reaches that item's component alone.
/// </remarks>
public interface IDataViewItem
{
    /// <summary>The key of the item the component draws.</summary>
    object ItemKey { get; }

    /// <summary>Draws the item again where anything it is drawn by changed, in the round the data view is drawing.</summary>
    void Redraw();
}
