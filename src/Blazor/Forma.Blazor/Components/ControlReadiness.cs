namespace Forma.Blazor.Components;

/// <summary>Whether a control whose press or keys a script carries can take them yet, which the component owning the control cascades to the button drawing it.</summary>
/// <remarks>A button still attaching keeps its focus and is unavailable as one disabled with a reason is: it writes <c>aria-disabled</c> in place of
/// the <c>disabled</c> attribute, is drawn disabled and ignores its presses, until its owner cascades it ready.</remarks>
internal enum ControlReadiness
{
    /// <summary>The control takes its presses and keys, as one no owner cascades a readiness to does.</summary>
    Ready,

    /// <summary>The attach carrying the control's presses or keys hasn't answered yet.</summary>
    Attaching,
}
