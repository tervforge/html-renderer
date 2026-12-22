namespace TervForge.HtmlRenderer.Rendering;

using System.Runtime.CompilerServices;
using TervForge.HtmlRenderer.HtmlParser.Io;

/// <summary>Stores response bytes while an AngleSharp resource processor owns the response.</summary>
public static class RenderImageResponseStore
{
    private static readonly ConditionalWeakTable<IResponse, CapturedImage> Captured = new();

    public static void Store(IResponse response, byte[] bytes, string mimeType)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentException.ThrowIfNullOrWhiteSpace(mimeType);
        Captured.AddOrUpdate(response, new CapturedImage(bytes, mimeType));
    }

    public static bool TryGet(IResponse response, out byte[] bytes, out string mimeType)
    {
        if (Captured.TryGetValue(response, out var captured))
        {
            bytes = captured.Bytes;
            mimeType = captured.MimeType;
            return true;
        }

        bytes = [];
        mimeType = string.Empty;
        return false;
    }

    private sealed record CapturedImage(byte[] Bytes, string MimeType);
}

