namespace Forma.Framework.Culture.Blazor.Server.Tests;

using Forma.Framework.Culture.Browser.Interop;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

public sealed class RequestedAddressSourceTests
{
    private static Uri? GetRequestedUri(HttpContext? context)
    {
        using var provider = new ServiceCollection().AddFormaCultureServerIntegration().BuildServiceProvider();
        provider.GetRequiredService<IHttpContextAccessor>().HttpContext = context;

        return provider.GetRequiredService<IRequestedAddressSource>().GetRequestedUri();
    }

    private static DefaultHttpContext CreateContext(string pathBase, string path, string query)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("example.test");
        context.Request.PathBase = new PathString(pathBase);
        context.Request.Path = new PathString(path);
        context.Request.QueryString = new QueryString(query);

        return context;
    }

    [Theory]
    [InlineData("", "/nowhere", "?page=2", "https://example.test/nowhere?page=2")]
    [InlineData("/app", "/nowhere", "", "https://example.test/app/nowhere")]
    public void Should_be_the_address_the_status_code_pages_re_executed_the_request_from(string pathBase, string path, string query, string expected)
    {
        // Arrange
        var context = CreateContext(pathBase, "/status/404", string.Empty);
        context.Features.Set<IStatusCodeReExecuteFeature>(new StatusCodeReExecuteFeature { OriginalPathBase = pathBase, OriginalPath = path, OriginalQueryString = query });

        // Act
        var requestedUri = GetRequestedUri(context);

        // Assert
        Assert.Equal(expected, requestedUri?.AbsoluteUri);
    }

    [Fact]
    public void Should_be_the_address_the_exception_handler_re_executed_the_request_from_with_the_query_it_keeps()
    {
        // Arrange
        var context = CreateContext("/app", "/error", "?id=3");
        context.Features.Set<IExceptionHandlerPathFeature>(new ExceptionHandlerFeature { Error = new InvalidOperationException(), Path = "/orders" });

        // Act
        var requestedUri = GetRequestedUri(context);

        // Assert
        Assert.Equal("https://example.test/app/orders?id=3", requestedUri?.AbsoluteUri);
    }

    [Fact]
    public void Should_be_none_where_the_request_renders_the_page_at_its_own_address()
    {
        // Act
        var requestedUri = GetRequestedUri(CreateContext(string.Empty, "/about", "?tab=2"));

        // Assert
        Assert.Null(requestedUri);
    }

    [Fact]
    public void Should_be_none_outside_a_request()
    {
        // Act
        var requestedUri = GetRequestedUri(null);

        // Assert
        Assert.Null(requestedUri);
    }
}
