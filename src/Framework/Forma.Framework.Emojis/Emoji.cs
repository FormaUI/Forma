namespace Forma.Framework.Emojis;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

/// <summary>One emoji, named by the Unicode sequence that is it.</summary>
public readonly record struct Emoji
{
    // Past the longest sequence Unicode names, a family of four in skin tones at 19, with room for sequences to come.
    private const int MaximumLength = 64;

    /// <summary>Names an emoji by its sequence.</summary>
    /// <param name="sequence">The scalar values, one or more, that together form the emoji.</param>
    /// <exception cref="ArgumentException">The sequence is empty, is more than one character, or is longer than 64 UTF-16 code units.</exception>
    public Emoji(string sequence)
    {
        ArgumentException.ThrowIfNullOrEmpty(sequence);

        if (!IsOneCharacter(sequence))
        {
            throw new ArgumentException("An emoji is a single character, as one or more scalar values, of at most 64 UTF-16 code units.", nameof(sequence));
        }

        Sequence = sequence;
    }

    /// <summary>The scalar values, one or more, that together form the emoji.</summary>
    public string Sequence { get; }

    /// <summary>Attempts to name an emoji by a sequence.</summary>
    /// <param name="sequence">The scalar values to name the emoji by.</param>
    /// <param name="emoji">The emoji named.</param>
    /// <returns>Whether the sequence names an emoji.</returns>
    public static bool TryCreate([NotNullWhen(true)] string? sequence, out Emoji emoji)
    {
        if (!string.IsNullOrEmpty(sequence) && IsOneCharacter(sequence))
        {
            emoji = new(sequence);
            return true;
        }

        emoji = default;
        return false;
    }

    /// <summary>Takes a sequence as the emoji it names.</summary>
    /// <param name="sequence">The scalar values, one or more, that together form the emoji.</param>
    public static implicit operator Emoji(string sequence)
    {
        return new(sequence);
    }

    private static bool IsOneCharacter(string sequence)
        => sequence.Length <= MaximumLength && new StringInfo(sequence).LengthInTextElements == 1;
}
