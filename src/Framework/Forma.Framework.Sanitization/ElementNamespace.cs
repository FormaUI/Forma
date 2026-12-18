namespace Forma.Framework.Sanitization;

/// <summary>The namespace the HTML parser builds an element in, which decides the rules it reads the element's content and closing tag by.</summary>
internal enum ElementNamespace
{
    /// <summary>An HTML element.</summary>
    Html,

    /// <summary>An element of a drawing, which an <c>svg</c> opens.</summary>
    Svg,

    /// <summary>An element of a formula, which a <c>math</c> opens.</summary>
    MathMl,
}
