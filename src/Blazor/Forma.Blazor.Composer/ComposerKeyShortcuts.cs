namespace Forma.Blazor.Components.Composer;

/// <summary>The keys the input router binds each of a composer's commands to on its root, the host's bindings in force, in <c>aria-keyshortcuts</c> notation.</summary>
internal sealed record ComposerKeyShortcuts(IReadOnlyDictionary<string, string> KeysByCommand)
{
    /// <summary>The keys <paramref name="command"/> is bound to, an empty text where no key raises it, or <see langword="null"/> for a command the router wasn't asked about.</summary>
    public string? Find(string command)
        => KeysByCommand.GetValueOrDefault(command);
}
