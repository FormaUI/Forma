namespace Forma.Blazor.BUnit.Tests.Features.Localization;

using Forma.Blazor.Features.Localization;
using Forma.Framework.Culture;

public sealed class FormaLanguageNoticeTests : FormaBunitContext
{
    [Theory]
    [InlineData("en-US", "For readability and in accordance with the grammatical conventions of each language, some content may use gender-specific forms. Unless the context indicates otherwise, such wording is intended to include everyone, regardless of gender.")]
    [InlineData("he", "מטעמי נוחות הקריאה ובהתאם לכללי הדקדוק של כל שפה, חלק מהתכנים עשויים להיות מנוסחים בלשון זכר או נקבה. אלא אם משתמע אחרת מההקשר, התכנים מיועדים לכל אדם, ללא הבדל מגדר.")]
    [InlineData("es-CO", "Por razones de legibilidad y de acuerdo con las convenciones gramaticales de cada idioma, algunos contenidos pueden utilizar formas gramaticales de género específico. Salvo que el contexto indique lo contrario, dichas expresiones están dirigidas a todas las personas, independientemente de su género.")]
    public async Task Should_read_in_the_language_in_force(string culture, string expected)
    {
        // Arrange
        await ChangeCultureAsync(culture);

        // Act
        var notice = Services.GetRequiredService<IStringLocaleFactory>().Localize(FormaLanguageNotice.Text, Services.GetRequiredService<ICultureState>());

        // Assert
        Assert.Equal(expected, notice.Value);
    }
}
