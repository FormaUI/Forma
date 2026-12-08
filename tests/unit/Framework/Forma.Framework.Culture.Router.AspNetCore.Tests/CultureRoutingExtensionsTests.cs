namespace Forma.Framework.Culture.Router.AspNetCore.Tests;

using System.Diagnostics;

using Forma.Tests.Shared;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

public sealed class CultureRoutingExtensionsTests
{
    [Theory]
    [InlineData(true, "/he/contact")]
    [InlineData(true, "/contact")]
    [InlineData(false, "/he/contact")]
    [InlineData(false, "/contact")]
    public async Task Should_reach_the_endpoint_of_the_path_without_the_culture_segment_whether_routing_runs_before_or_after_it(bool routesBefore, string address)
    {
        // Arrange
        using var fixture = new CultureFixture();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddRouting()
            .AddSingleton(_ => new DiagnosticListener("Forma.Tests"))
            .AddSingleton(new CultureRouter(new CultureRouterOptions
            {
                Prefix = CulturePrefix.ExceptDefault,
                DefaultCulture = "en",
                Routes =
                [
                    new() { Token = "en", UICulture = new("en") },
                    new() { Token = "he", UICulture = new("he") }
                ],
            }))
            .BuildServiceProvider();
        var reached = new List<string>();
        var application = new ApplicationBuilder(services);

        if (routesBefore)
        {
            application.UseRouting();
        }

        application.UseFormaCultureRouting();

        if (!routesBefore)
        {
            application.UseRouting();
        }

        application.UseEndpoints(endpoints => endpoints.Map("/contact", context =>
        {
            reached.Add(context.Request.Path.Value!);

            return Task.CompletedTask;
        }));
        var pipeline = application.Build();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = address;

        // Act
        await pipeline(context);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode),
            () => Assert.Equal(["/contact"], reached));
    }
}
