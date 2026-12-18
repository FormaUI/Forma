namespace Forma.Blazor.Components.Navigation;

/// <summary>A drop on a segment of a breadcrumb trail.</summary>
/// <param name="Value">The value of the segment the drop landed on.</param>
/// <param name="IsPageDrag">Whether the drop carries a drag the page started; a file dragged in from outside the page, or a drop after a drag the reader gave up, carries none.</param>
public sealed record BreadcrumbItemDrop<TItem>(TItem? Value, bool IsPageDrag);
