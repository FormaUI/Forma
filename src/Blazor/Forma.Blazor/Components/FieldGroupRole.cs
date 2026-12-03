namespace Forma.Blazor.Components;

/// <summary>The role a field takes where its label names the group of controls it frames.</summary>
public enum FieldGroupRole
{
    /// <summary>A group of related controls.</summary>
    Group,

    /// <summary>A group of radio buttons, of which one is chosen, which carries the field's required state.</summary>
    RadioGroup,
}
