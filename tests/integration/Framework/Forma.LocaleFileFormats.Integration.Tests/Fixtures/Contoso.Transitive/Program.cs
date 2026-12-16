using System.Globalization;
using System.Text;

using Contoso.Transitive;

using Forma.Framework.Localization;
using Forma.Framework.Localization.Runtime;

using Microsoft.Extensions.DependencyInjection;

// Writes the Hebrew texts the program's own file of lines gives a key and the library's file gives its greeting.
Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("he");

using var services = new ServiceCollection().AddFormaLocalization().BuildServiceProvider();
var factory = services.GetRequiredService<IStringLocaleFactory>();

Console.WriteLine($"Save={factory.Create(typeof(Home))["Save"]}");
Console.WriteLine($"Hello={Contoso.Widgets.Greeter.Greet(factory)}");

namespace Contoso.Transitive
{
    /// <summary>The program's home, whose strings its locale files give.</summary>
    internal sealed class Home;
}
