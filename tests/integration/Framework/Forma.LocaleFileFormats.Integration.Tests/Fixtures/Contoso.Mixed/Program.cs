using System.Globalization;
using System.Text;

using Contoso.Mixed;

using Forma.Framework.Localization;
using Forma.Framework.Localization.Runtime;

// Writes the Hebrew texts the Web App's files give two keys, one in a file of lines and one in a JSON file, and the
// library's file gives its greeting.
Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("he");

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddFormaLocalization();
await using var application = builder.Build();
var factory = application.Services.GetRequiredService<IStringLocaleFactory>();
var home = factory.Create(typeof(Home));

Console.WriteLine($"Save={home["Save"]}");
Console.WriteLine($"Open={home["Open"]}");
Console.WriteLine($"Hello={Contoso.Widgets.Greeter.Greet(factory)}");

namespace Contoso.Mixed
{
    /// <summary>The Web App's home, whose strings its locale files give.</summary>
    internal sealed class Home;
}
