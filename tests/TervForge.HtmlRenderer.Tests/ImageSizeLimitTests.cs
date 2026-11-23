namespace TervForge.HtmlRenderer.Tests;

using System.Buffers.Binary;
using System.IO.Compression;
using TervForge.HtmlRenderer.Skia;

/// <summary>
/// Raster images are limited in pixels: a few kilobytes of PNG can describe an image that needs
/// gigabytes once decoded.
/// </summary>
public sealed class ImageSizeLimitTests
{
    [Fact]
    public void TryDecode_AnImageOfManyPixels_CountsAsBroken()
    {
        // 120 megapixels, 480 MB decoded
        var decoded = new SkiaRenderAssetLoader().TryDecode(CreatePng(12_000, 10_000), "image/png", out _);

        Assert.False(decoded);
    }

    [Fact]
    public void TryDecode_TheSamePngOfFewPixels_Decodes()
    {
        // the PNG of the test above is only rejected for its size
        var decoded = new SkiaRenderAssetLoader().TryDecode(CreatePng(4, 3), "image/png", out var image);

        Assert.True(decoded);
        Assert.Equal(4, image.Width);
        Assert.Equal(3, image.Height);
    }

    /// <summary>
    /// A PNG whose header has the given size. Its pixel data is a placeholder: reading an image's
    /// size does not decode it.
    /// </summary>
    private static byte[] CreatePng(int width, int height)
    {
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8; // bit depth
        header[9] = 6; // RGBA
        WriteChunk(png, "IHDR", header);

        using (var pixels = new MemoryStream())
        {
            using (var zlib = new ZLibStream(pixels, CompressionLevel.Fastest, leaveOpen: true))
            {
                zlib.Write(new byte[64]);
            }

            WriteChunk(png, "IDAT", pixels.ToArray());
        }

        WriteChunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void WriteChunk(Stream png, string type, byte[] data)
    {
        var typeAndData = new byte[4 + data.Length];
        System.Text.Encoding.ASCII.GetBytes(type, typeAndData);
        data.CopyTo(typeAndData, 4);

        var length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        var crc = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32(typeAndData));

        png.Write(length);
        png.Write(typeAndData);
        png.Write(crc);
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;

        foreach (var value in bytes)
        {
            crc ^= value;

            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
