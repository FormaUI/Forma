namespace Forma.Framework.Localization.Tests;

public sealed class LocalizedFormatTests
{
    [Fact]
    public void Should_pair_values_with_the_holes_in_the_order_they_first_appear()
    {
        // Act
        var arguments = LocalizedFormat.Bind("Stored {stored} of {total}.", 3, 9);

        // Assert
        Assert.Equal([new LocalizedArgument("stored", 3), new LocalizedArgument("total", 9)], arguments);
    }

    [Fact]
    public void Should_count_a_repeated_hole_once()
    {
        // Act
        var arguments = LocalizedFormat.Bind("{count} of {count}", 4);

        // Assert
        Assert.Equal([new LocalizedArgument("count", 4)], arguments);
    }

    [Fact]
    public void Should_hold_a_lone_value_unnamed_when_the_format_names_no_hole()
    {
        // Act
        var arguments = LocalizedFormat.Bind("[$ plural; one: # file; other: # files; $]", 2);

        // Assert
        Assert.Equal([LocalizedArgument.Unnamed(2)], arguments);
    }

    [Fact]
    public void Should_pair_values_with_the_holes_and_the_expressions_arguments_in_the_order_they_first_appear()
    {
        // Act
        var arguments = LocalizedFormat.Bind("{Team}: [$ [Rider] gender; other: {Name} won; $] in {Stage}", "Azul", "female", "Ana", 3);

        // Assert
        Assert.Equal(
            [new LocalizedArgument("Team", "Azul"), new LocalizedArgument("Rider", "female"), new LocalizedArgument("Name", "Ana"), new LocalizedArgument("Stage", 3)],
            arguments);
    }

    [Fact]
    public void Should_count_an_argument_an_expression_names_once_with_its_hole()
    {
        // Act
        var arguments = LocalizedFormat.Bind("{Count} [$ [Count] plural; one: file; other: files; $] in {Folder}", 2, "Photos");

        // Assert
        Assert.Equal([new LocalizedArgument("Count", 2), new LocalizedArgument("Folder", "Photos")], arguments);
    }

    [Fact]
    public void Should_name_the_value_an_expression_names_when_the_format_has_no_hole()
    {
        // Act
        var arguments = LocalizedFormat.Bind("[$ [Rider] gender; other: Climber; $]", "female");

        // Assert
        Assert.Equal([new LocalizedArgument("Rider", "female")], arguments);
    }

    [Fact]
    public void Should_pair_nothing_for_a_format_with_neither_holes_nor_values()
        => Assert.Empty(LocalizedFormat.Bind("Save"));

    [Theory]
    [InlineData("Stored {stored} of {total}.", 1)]
    [InlineData("Stored {stored} of {total}.", 3)]
    [InlineData("Save", 2)]
    [InlineData("[$ [Rider] gender; other: {Name} won; $]", 1)]
    public void Should_reject_a_value_count_the_format_has_no_holes_for(string format, int count)
        => Assert.Throws<ArgumentException>(() => LocalizedFormat.Bind(format, new object?[count]));

    [Fact]
    public void Should_reject_a_null_format()
        => Assert.Throws<ArgumentNullException>(() => LocalizedFormat.Bind(null!, 1));

    [Fact]
    public void Should_render_a_hole_naming_an_argument_that_was_not_supplied_as_its_own_text()
    {
        // Act
        var rendered = LocalizedFormat.Render("Stored {stored} of {total}.", [new LocalizedArgument("stored", 3)], CultureInfo.InvariantCulture, CultureInfo.InvariantCulture);

        // Assert
        Assert.Equal("Stored 3 of {total}.", rendered);
    }

    [Fact]
    public void Should_render_a_hole_through_the_specifier_the_format_carries()
    {
        // Act
        var rendered = LocalizedFormat.Render("{rows:N0} rows", [new LocalizedArgument("rows", 5000)], CultureInfo.GetCultureInfo("en"), CultureInfo.GetCultureInfo("en"));

        // Assert
        Assert.Equal("5,000 rows", rendered);
    }

    [Fact]
    public void Should_pad_a_hole_to_the_alignment_the_format_carries()
    {
        // Act
        var rendered = LocalizedFormat.Render("[{label,-4}]", [new LocalizedArgument("label", "x")], CultureInfo.InvariantCulture, CultureInfo.InvariantCulture);

        // Assert
        Assert.Equal("[x   ]", rendered);
    }

    [Fact]
    public void Should_write_one_period_where_a_formatted_value_ends_in_one_and_the_text_goes_on_with_one()
    {
        // Arrange
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("es").Clone();
        culture.DateTimeFormat.AMDesignator = "a. m.";

        // Act
        var rendered = LocalizedFormat.Render("Confirmado hasta las {Time:h:mm tt}.", [new LocalizedArgument("Time", new DateTime(2026, 12, 23, 5, 19, 0, DateTimeKind.Unspecified))], culture, culture);

        // Assert
        Assert.Equal("Confirmado hasta las 5:19 a. m.", rendered);
    }

    [Fact]
    public void Should_write_one_period_where_a_text_value_ends_in_one_and_the_text_goes_on_with_one()
    {
        // Act
        var rendered = LocalizedFormat.Render("Sold to {Buyer}.", [new LocalizedArgument("Buyer", "Acme Inc.")], CultureInfo.InvariantCulture, CultureInfo.InvariantCulture);

        // Assert
        Assert.Equal("Sold to Acme Inc.", rendered);
    }

    [Theory]
    [InlineData("¿A las {Time}?", "5 p. m.", "¿A las 5 p. m.?")]
    [InlineData("Stored {Count}.", "3", "Stored 3.")]
    [InlineData("{Time} . Done", "5 p. m.", "5 p. m. . Done")]
    [InlineData("[{Time,-8}.]", "5 p. m.", "[5 p. m. .]")]
    public void Should_write_every_other_character_after_a_hole_as_it_stands(string format, string value, string expected)
    {
        // Act
        var rendered = LocalizedFormat.Render(format, [new LocalizedArgument("Time", value), new LocalizedArgument("Count", value)], CultureInfo.InvariantCulture, CultureInfo.InvariantCulture);

        // Assert
        Assert.Equal(expected, rendered);
    }

    [Fact]
    public void Should_format_a_value_by_the_culture_rather_than_a_formatter_it_offers()
    {
        // Arrange
        var culture = new CultureOfferingFormatter("en");

        // Act
        var rendered = LocalizedFormat.Render("{count} of {total:N0}, {label,3}", [new LocalizedArgument("count", 5), new LocalizedArgument("total", 5000), new LocalizedArgument("label", "x")], culture, culture);

        // Assert
        Assert.Equal("5 of 5,000,   x", rendered);
    }

    /// <summary>A culture that offers a formatter of its own, which brackets whatever it formats.</summary>
    /// <param name="name">The culture's name.</param>
    private sealed class CultureOfferingFormatter(string name) : CultureInfo(name)
    {
        /// <inheritdoc />
        public override object? GetFormat(Type? formatType)
            => formatType == typeof(ICustomFormatter) ? new BracketingFormatter() : base.GetFormat(formatType);

        /// <summary>A formatter that brackets whatever it formats.</summary>
        private sealed class BracketingFormatter : ICustomFormatter
        {
            /// <inheritdoc />
            public string Format(string? format, object? arg, IFormatProvider? formatProvider)
                => $"<{arg}>";
        }
    }
}
