namespace Forma.Framework.Localization;

using System.Globalization;
using System.Runtime.CompilerServices;

using Forma.Framework.Culture;
using Forma.Framework.Localization.Language;
using Forma.Framework.Localization.Parser;
using Forma.Framework.Localization.Parser.Syntax;

/// <summary>Renders a composite format whose holes name their arguments.</summary>
public static class LocalizedFormat
{
    // How many characters a rendering writes on the stack before it moves to a pooled buffer.
    private const int StackLength = 256;

    // How many characters a value written through its hole's format takes on the stack before it is written to a string instead.
    private const int FormattedLength = 128;

    // The widest alignment a hole pads its value to, which composite formatting allows below.
    private const int AlignmentLimit = 1_000_000;

    // The names a format uses, read once for as long as the format lives.
    private static readonly ConditionalWeakTable<string, string[]> FormatNames = [];

    /// <summary>Pairs values with the names a format uses, its holes and the arguments its expressions name, in the order each name first appears.</summary>
    /// <param name="format">The format the names are read from.</param>
    /// <param name="values">The values to pair, one per distinct name.</param>
    /// <remarks>A format naming nothing takes a single value, which an expression without a name reads.</remarks>
    public static LocalizedArgument[] Bind(string format, params ReadOnlySpan<object?> values)
    {
        ArgumentNullException.ThrowIfNull(format);

        var names = GetNames(format);
        if (names.Length == 0)
        {
            return values.Length switch
            {
                0 => [],
                1 => [LocalizedArgument.Unnamed(values[0])],
                _ => throw new ArgumentException(
                    $"'{format}' names no hole or argument, so it takes at most one value, but {values.Length} were supplied.",
                    nameof(values)),
            };
        }

        if (values.Length != names.Length)
        {
            throw new ArgumentException(
                $"'{format}' names {names.Length} hole(s) and argument(s) but {values.Length} value(s) were supplied.",
                nameof(values));
        }

        var arguments = new LocalizedArgument[names.Length];
        for (var index = 0; index < names.Length; index++)
        {
            arguments[index] = new LocalizedArgument(names[index], values[index]);
        }

        return arguments;
    }

    /// <summary>Renders a format, writing each hole's argument in the cultures supplied.</summary>
    /// <param name="format">The composite format, whose holes name their arguments.</param>
    /// <param name="arguments">The values the holes name.</param>
    /// <param name="culture">The culture the values are rendered in.</param>
    /// <param name="uiCulture">The UI culture in force while a value that takes no culture of its own writes itself.</param>
    /// <remarks>
    /// A hole naming an argument that was not supplied is written as its own text. Where the text a hole writes ends in
    /// a period and the format's text right after the hole starts with one, the two are written as one period, as a
    /// sentence ending in a time on a 12-hour clock, "5:19 a. m.", ends.
    /// </remarks>
    /// <exception cref="FormatException">A value refuses its hole's format specifier, or a hole pads its value past the million characters composite formatting allows.</exception>
    public static string Render(string format, IReadOnlyList<LocalizedArgument> arguments, CultureInfo culture, CultureInfo uiCulture)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(uiCulture);

        if (!format.AsSpan().ContainsAny('{', '}'))
        {
            return format;
        }

        // Each value is formatted in the culture before it is written, so the builder is given none to format with.
        var builder = new DefaultInterpolatedStringHandler(0, 0, null, stackalloc char[StackLength]);
        var holeEndsInPeriod = false;

        foreach (var segment in LocalizedSegment.Parse(format))
        {
            if (!segment.IsHole)
            {
                builder.AppendFormatted(holeEndsInPeriod && segment.Text.StartsWith('.') ? segment.Text[1..] : segment.Text);
                holeEndsInPeriod = false;

                continue;
            }

            holeEndsInPeriod = Append(ref builder, segment, arguments, culture, uiCulture);
        }

        return builder.ToStringAndClear();
    }

    private static string[] GetNames(string format)
        => format.AsSpan().ContainsAny('{', '}') || format.Contains(LocaleExpressionParser.OpeningDelimiter, StringComparison.Ordinal)
            ? FormatNames.GetValue(format, static text => [.. ReadNames(text)])
            : [];

    // The holes and the expressions' arguments are each read in order, and merged by where their names stand.
    private static List<string> ReadNames(string format)
    {
        var names = new List<string>();
        var expressions = LocaleExpressionParser.Parse(format, LocaleExpressionEvaluator.Keywords).Expressions;
        var expressionIndex = 0;

        foreach (var segment in LocalizedSegment.Parse(format))
        {
            if (!segment.IsHole)
            {
                continue;
            }

            _ = format.AsSpan().Overlaps(segment.Name, out var position);
            expressionIndex = AddArguments(format, expressions, expressionIndex, position, names);
            Add(names, segment.Name.ToString());
        }

        AddArguments(format, expressions, expressionIndex, format.Length, names);

        return names;
    }

    // The arguments named before the position are added, and the index of the first expression after it returned.
    private static int AddArguments(string format, IReadOnlyList<LocaleExpression> expressions, int index, int position, List<string> names)
    {
        for (; index < expressions.Count && expressions[index].Span.Start < position; index++)
        {
            if (!expressions[index].NameSpan.IsEmpty)
            {
                Add(names, expressions[index].NameSpan.Slice(format).ToString());
            }
        }

        return index;
    }

    private static void Add(List<string> names, string name)
    {
        if (!names.Contains(name, StringComparer.Ordinal))
        {
            names.Add(name);
        }
    }

    // A value is written in the culture it is rendered in, padded to the hole's alignment, and whether what the hole
    // wrote ends in a period returned.
    private static bool Append(ref DefaultInterpolatedStringHandler builder, LocalizedSegment segment, IReadOnlyList<LocalizedArgument> arguments, CultureInfo culture, CultureInfo uiCulture)
    {
        if (!TryFind(segment.Name, arguments, out var value))
        {
            Restate(ref builder, segment);

            return false;
        }

        if (segment.Alignment is >= AlignmentLimit or <= -AlignmentLimit)
        {
            throw new FormatException($"The hole {{{segment.Name}}} pads its value to {segment.Alignment} characters, and composite formatting allows fewer than {AlignmentLimit}.");
        }

        return value switch
        {
            null or string => AppendText(ref builder, (string?)value, segment.Alignment),
            ISpanFormattable formattable => AppendFormatted(ref builder, formattable, segment, culture),
            IFormattable formattable => AppendText(ref builder, formattable.ToString(GetFormat(segment), culture), segment.Alignment),

            // A value that takes no culture, such as a record printing its members, reads the ambient one.
            _ => AppendText(ref builder, AmbientCulture.Run(culture, uiCulture, () => value.ToString()), segment.Alignment),
        };
    }

    // A value is formatted where the hole writes it, through the hole's format, so it needs no string of its own.
    private static bool AppendFormatted(ref DefaultInterpolatedStringHandler builder, ISpanFormattable value, LocalizedSegment segment, CultureInfo culture)
    {
        Span<char> formatted = stackalloc char[FormattedLength];

        if (!value.TryFormat(formatted, out var charsWritten, segment.Format, culture))
        {
            return AppendText(ref builder, value.ToString(GetFormat(segment), culture), segment.Alignment);
        }

        builder.AppendFormatted(formatted[..charsWritten], segment.Alignment);

        return EndsInPeriod(formatted[..charsWritten], segment.Alignment);
    }

    private static bool AppendText(ref DefaultInterpolatedStringHandler builder, string? text, int alignment)
    {
        builder.AppendFormatted(text ?? string.Empty, alignment);

        return EndsInPeriod(text, alignment);
    }

    // A negative alignment pads a shorter value on its right, so what the hole writes ends in a space.
    private static bool EndsInPeriod(ReadOnlySpan<char> text, int alignment)
        => text.EndsWith('.') && (alignment >= 0 || text.Length >= -alignment);

    private static string? GetFormat(LocalizedSegment segment)
        => segment.Format.IsEmpty ? null : segment.Format.ToString();

    private static bool TryFind(ReadOnlySpan<char> name, IReadOnlyList<LocalizedArgument> arguments, out object? value)
    {
        for (var index = 0; index < arguments.Count; index++)
        {
            if (name.SequenceEqual(arguments[index].Name))
            {
                value = arguments[index].Value;

                return true;
            }
        }

        value = null;

        return false;
    }

    private static void Restate(ref DefaultInterpolatedStringHandler builder, LocalizedSegment segment)
    {
        builder.AppendLiteral("{");
        builder.AppendFormatted(segment.Name);

        if (segment.Alignment != 0)
        {
            builder.AppendLiteral(",");
            builder.AppendLiteral(segment.Alignment.ToString(CultureInfo.InvariantCulture));
        }

        if (!segment.Format.IsEmpty)
        {
            builder.AppendLiteral(":");
            builder.AppendFormatted(segment.Format);
        }

        builder.AppendLiteral("}");
    }
}
