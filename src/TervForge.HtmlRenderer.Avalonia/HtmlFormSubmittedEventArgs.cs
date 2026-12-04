namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>Describes a form submitted by the user.</summary>
public sealed class HtmlFormSubmittedEventArgs(Uri address) : EventArgs
{
    /// <summary>Gets the form action, including the encoded query for a GET submission.</summary>
    public Uri Address { get; } = address;

    /// <summary>Gets the URL-encoded POST body, or null for a GET submission.</summary>
    public ReadOnlyMemory<byte>? PostBody { get; init; }
}
