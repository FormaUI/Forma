using System.Globalization;
using System.Text;

using Contoso.Excluded;

using Forma.Framework.Localization;
using Forma.Framework.Localization.Runtime;

using Microsoft.Extensions.DependencyInjection;

// Writes the Hebrew text the program's file of lines gives a key.
Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("he");

using var services = new ServiceCollection().AddFormaLocalization().BuildServiceProvider();

Console.WriteLine($"Save={services.GetRequiredService<IStringLocaleFactory>().Create(typeof(Home))["Save"]}");

namespace Contoso.Excluded
{
    /// <summary>The program's home, whose strings its locale files give.</summary>
    internal sealed class Home;
}
