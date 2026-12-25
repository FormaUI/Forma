namespace Forma.Blazor.Showcase.Features.Members;

using System.Globalization;

using Forma.Blazor.Components.Inputs;

/// <summary>The Showcase's members, too many to hand a select whole, searched as a host's database would be.</summary>
internal static class ShowcaseMemberDirectory
{
    private const int PageSize = 20;

    private static readonly TimeSpan QueryTime = TimeSpan.FromMilliseconds(250);

    private static readonly string[] GivenNames =
    [
        "Aiko", "Ana", "Andrés", "Beatriz", "Bruno", "Carlos", "Chloé", "Clara", "Daniel", "David",
        "Elena", "Emma", "Eva", "Farid", "Felipe", "Gabriel", "Grace", "Hana", "Hugo", "Inés",
        "Irene", "Isaac", "Jana", "Javier", "João", "Karim", "Lena", "Leo", "Lucía", "Marta",
        "Mateo", "Maya", "Nicolás", "Noah", "Nora", "Olivia", "Omar", "Pablo", "Paula", "Pedro",
        "Rafael", "Rosa", "Samuel", "Sara", "Sofía", "Tomás", "Valentina", "Víctor", "Yael", "Zoe",
    ];

    private static readonly string[] FamilyNames =
    [
        "Álvarez", "Benítez", "Bianchi", "Biton", "Brown", "Castro", "Cohen", "Dahan", "Díaz", "Dubois",
        "Espinosa", "Fernández", "Friedman", "García", "Gómez", "Hernández", "Iglesias", "Jiménez", "Johnson", "Katz",
        "Kim", "Levi", "López", "Martin", "Martín", "Mizrahi", "Moreno", "Müller", "Muñoz", "Navarro",
        "Núñez", "Ortega", "Peretz", "Pérez", "Ramírez", "Romero", "Rossi", "Rubio", "Sánchez", "Santos",
        "Schmidt", "Serrano", "Silva", "Smith", "Tanaka", "Taylor", "Torres", "Vargas", "Vega", "Wilson",
    ];

    // Every given name with every family name, numbered in that order.
    private static readonly IReadOnlyList<SelectOption<int>> Members =
        [.. GivenNames.SelectMany(given => FamilyNames.Select(family => $"{given} {family}")).Select((name, index) => new SelectOption<int>(index + 1, name))];

    // Every member's name, as its option labels it.
    private static readonly HashSet<string> Names = [.. Members.Select(member => member.Label)];

    /// <summary>How many members the directory holds.</summary>
    public static int Count
        => Members.Count;

    /// <summary>The members a reader chose last, shown before they type.</summary>
    public static IReadOnlyList<SelectOption<int>> Recent { get; } = [Members[0], Members[551], Members[1302]];

    /// <summary>The first members whose name holds the text, ignoring case and accents, and how many hold it in all.</summary>
    /// <param name="text">The text typed.</param>
    /// <param name="cancellationToken">Cancels the search a later edit supersedes.</param>
    public static async Task<SelectOptionMatches<int>> SearchAsync(string text, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);

        // A short pause stands for the database's query.
        await Task.Delay(QueryTime, cancellationToken).ConfigureAwait(false);

        var matching = Members
            .Where(member => CultureInfo.InvariantCulture.CompareInfo.IndexOf(member.Label, text.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
            .ToList();

        return new SelectOptionMatches<int>([.. matching.Take(PageSize)]) { TotalCount = matching.Count };
    }

    /// <summary>Whether the directory holds a member of that name.</summary>
    /// <param name="name">The name, as the member's option labels it.</param>
    public static bool Contains(string name)
        => Names.Contains(name);

    /// <summary>The name of the member a value numbers.</summary>
    /// <param name="value">The member's number.</param>
    public static string GetName(int value)
        => value >= 1 && value <= Members.Count ? Members[value - 1].Label : value.ToString(CultureInfo.InvariantCulture);
}
