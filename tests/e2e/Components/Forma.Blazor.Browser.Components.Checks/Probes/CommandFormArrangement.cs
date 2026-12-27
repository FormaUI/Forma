namespace Forma.Blazor.Browser.Components.Checks.Probes;

/// <summary>Where a command form probe places its mapping scope, relative to the section that carries its form to the outlet.</summary>
public enum CommandFormArrangement
{
    /// <summary>The scope stands where the component stands, and the form inside it goes to the outlet through a section.</summary>
    ScopeAtComponent,

    /// <summary>The section carries the scope to the outlet, with the form inside it.</summary>
    ScopeInOutlet,
}
