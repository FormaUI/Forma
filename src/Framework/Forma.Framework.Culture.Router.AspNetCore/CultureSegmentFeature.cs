namespace Forma.Framework.Culture.Router.AspNetCore;

using Microsoft.AspNetCore.Http;

/// <summary>The culture segment the culture routing middleware removed from the request's path, which a page renders under.</summary>
/// <param name="segment">The segment, such as <c>/he</c>.</param>
internal sealed class CultureSegmentFeature(PathString segment)
{
    /// <summary>The segment, such as <c>/he</c>.</summary>
    public PathString Segment { get; } = segment;
}
