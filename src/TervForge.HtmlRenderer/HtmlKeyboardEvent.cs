namespace TervForge.HtmlRenderer;

/// <summary>Keyboard data forwarded from a host to a page event listener.</summary>
public sealed record HtmlKeyboardEvent(string Key, int KeyCode, bool AltKey, bool CtrlKey, bool ShiftKey, bool MetaKey);
