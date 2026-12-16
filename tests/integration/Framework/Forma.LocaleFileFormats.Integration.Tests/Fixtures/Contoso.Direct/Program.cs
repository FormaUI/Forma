using System.Globalization;
using System.Text;

using Contoso.Direct;

using Forma.Framework.Localization;
using Forma.Framework.Localization.Runtime;

using Microsoft.Extensions.DependencyInjection;

// Writes the Hebrew texts the program's files give two keys, one in a file of lines and one in a JSON file.
Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("he");

using var services = new ServiceCollection().AddFormaLocalization().BuildServiceProvider();
var home = services.GetRequiredService<IStringLocaleFactory>().Create(typeof(Home));

Console.WriteLine($"Save={home["Save"]}");
Console.WriteLine($"Open={home["Open"]}");

namespace Contoso.Direct
{
    /// <summary>The program's home, whose strings its locale files give.</summary>
    internal sealed class Home;
}
