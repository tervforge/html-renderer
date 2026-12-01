namespace TervForge.HtmlRenderer.Tests;

using System.Buffers.Binary;

/// <summary>
/// Web fonts whose directory claims more than they hold: they are rejected before the memory they
/// claim is allocated.
/// </summary>
public sealed class WebFontDecoderTests
{
    [Fact]
    public void Woff_ClaimingAHugeTable_IsRejectedWithoutAllocatingIt()
    {
        var woff = new byte[64];
        BinaryPrimitives.WriteUInt32BigEndian(woff, 0x774F4646); // wOFF
        BinaryPrimitives.WriteUInt32BigEndian(woff.AsSpan(4), 0x00010000); // TrueType
        BinaryPrimitives.WriteUInt16BigEndian(woff.AsSpan(12), 1); // one table
        var entry = woff.AsSpan(44, 20);
        BinaryPrimitives.WriteUInt32BigEndian(entry, 0x676C7966); // glyf
        BinaryPrimitives.WriteUInt32BigEndian(entry[4..], 60); // offset
        BinaryPrimitives.WriteUInt32BigEndian(entry[8..], 4); // compressed length
        BinaryPrimitives.WriteUInt32BigEndian(entry[12..], 0x40000000); // original length: 1 GB

        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var decoded = WebFontDecoder.TryDecode(woff, out var sfnt);
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;

        Assert.False(decoded);
        Assert.Empty(sfnt);
        Assert.InRange(allocated, 0, 1024 * 1024);
    }

    [Fact]
    public void Woff2_ClaimingHugeTables_IsRejectedWithoutAllocatingThem()
    {
        // two tables of 40 MB each: 80 MB is more than a web font may have
        byte[] fortyMegabytes = [0x94, 0x80, 0x80, 0x00]; // UIntBase128 of 40 * 1024 * 1024
        var woff2 = new byte[48 + (2 * (1 + fortyMegabytes.Length))];
        BinaryPrimitives.WriteUInt32BigEndian(woff2, 0x774F4632); // wOF2
        BinaryPrimitives.WriteUInt32BigEndian(woff2.AsSpan(4), 0x00010000); // TrueType
        BinaryPrimitives.WriteUInt16BigEndian(woff2.AsSpan(12), 2); // two tables
        var position = 48;

        foreach (var knownTag in new byte[] { 1, 2 }) // head, hhea; untransformed
        {
            woff2[position++] = knownTag;
            fortyMegabytes.CopyTo(woff2, position);
            position += fortyMegabytes.Length;
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var decoded = WebFontDecoder.TryDecode(woff2, out var sfnt);
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;

        Assert.False(decoded);
        Assert.Empty(sfnt);
        Assert.InRange(allocated, 0, 1024 * 1024);
    }
}
