namespace Forma.Framework.Culture.Blazor.Server;

using Forma.Framework.Culture.Browser.Interop;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;

/// <summary>The address the reader asked for, where the request rendering the page was re-executed: for a status code, at the path the status code pages give it, or for a failure, at the exception handler's.</summary>
internal sealed class RequestedAddressSource(IHttpContextAccessor httpContextAccessor) : IRequestedAddressSource
{
    /// <inheritdoc />
    public Uri? GetRequestedUri()
    {
        if (httpContextAccessor.HttpContext is not { } context)
        {
            return null;
        }

        var request = context.Request;

        // Status code pages set the request's path and query to their own, and the exception handler its path alone.
        if (context.Features.Get<IStatusCodeReExecuteFeature>() is { } statusCode)
        {
            return new Uri(UriHelper.BuildAbsolute(request.Scheme, request.Host, new PathString(statusCode.OriginalPathBase), new PathString(statusCode.OriginalPath), new QueryString(statusCode.OriginalQueryString)));
        }

        return context.Features.Get<IExceptionHandlerPathFeature>() is { Path: { Length: > 0 } path }
            ? new Uri(UriHelper.BuildAbsolute(request.Scheme, request.Host, request.PathBase, new PathString(path), request.QueryString))
            : null;
    }
}
