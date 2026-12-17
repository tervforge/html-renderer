namespace TervForge.HtmlRenderer;

/// <summary>Keyboard data forwarded from a host to a page event listener.</summary>
/// <param name="Code">The physical key as a UI Events code value, such as KeyA or ShiftLeft; empty when unknown.</param>
/// <param name="Location">The key location: 0 standard, 1 left, 2 right, 3 numeric keypad.</param>
/// <param name="Repeat">True for a keydown the system repeats while the key is held.</param>
public sealed record HtmlKeyboardEvent(string Key, int KeyCode, bool AltKey, bool CtrlKey, bool ShiftKey, bool MetaKey,
    string Code = "", int Location = 0, bool Repeat = false);
