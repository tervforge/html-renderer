using Avalonia;
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Avalonia;

public sealed class HtmlDocumentEventArgs(IElement element, string type, bool cancelable) : EventArgs
{
    public IElement Element { get; } = element;
    public string Type { get; } = type;
    public bool Cancelable { get; } = cancelable;

    /// <summary>Keyboard data for keydown and keyup events.</summary>
    public HtmlKeyboardEvent? Keyboard { get; init; }

    /// <summary>
    /// For a click made with the pointer, where it was in the viewport (the clientX and clientY
    /// of the event).
    /// </summary>
    public Point? ClientPoint { get; init; }

    /// <summary>For an input event the user's editing fired, what the edit was.</summary>
    public HtmlTextInput? TextInput { get; init; }

    /// <summary>The mouse buttons held, as in the buttons of a mouse event.</summary>
    public int Buttons { get; init; }

    /// <summary>
    /// Not null for the mouse events other than click and for what dragging a slider fires: the control does not wait for them. A host that
    /// dispatches the event later sets <see cref="IsDeferred"/> and calls this on the UI thread then,
    /// with false to suppress the default action.
    /// </summary>
    public Action<bool>? Completed { get; init; }

    /// <summary>Set to true by a host that calls <see cref="Completed"/> itself.</summary>
    public bool IsDeferred { get; set; }

    /// <summary>Set to true to suppress the default action of a cancelable event.</summary>
    public bool Handled { get; set; }
}

/// <summary>
/// An edit of a text field, as the inputType and data of its input event (Input Events 2).
/// </summary>
public sealed record HtmlTextInput(string InputType, string? Data);
