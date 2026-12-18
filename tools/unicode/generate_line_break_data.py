#!/usr/bin/env python3
"""Generates src/TervForge.HtmlRenderer/LineBreaker.Data.cs from the Unicode Character Database.

Usage: generate_line_break_data.py UCD_DIR [OUTPUT]

UCD_DIR holds LineBreak.txt, EastAsianWidth.txt, UnicodeData.txt and emoji-data.txt of one
Unicode version (https://www.unicode.org/Public/<version>/ucd/, emoji-data.txt is in ucd/emoji/).
Each code point gets one byte: its line break class after rule LB1 (the low 6 bits), whether it
is East Asian (East_Asian_Width F, W or H) and whether it is an unassigned Extended_Pictographic
code point. The bytes are stored as a two-stage table: the code point's block picks a block of
bytes, and identical blocks are stored once.
"""

import os
import re
import sys

# The class order of LineBreaker.Lb. CJ is kept apart and resolved when the text is read, to NS
# by the default rules or to ID in browser line breaking. QU is split by general category, because rules
# LB15a, LB15b and LB19 treat initial (Pi) and final (Pf) quotation marks differently.
CLASSES = [
    "BK", "CR", "LF", "NL", "SP", "ZW", "CM", "ZWJ", "WJ", "GL", "BA", "BB", "HY", "CB", "CL", "CP",
    "EX", "IN", "NS", "OP", "QU", "QU_Pi", "QU_Pf", "IS", "NU", "PO", "PR", "SY", "AL", "HL", "ID",
    "EB", "EM", "H2", "H3", "JL", "JV", "JT", "RI", "AK", "AP", "AS", "VF", "VI", "B2", "CJ",
]
EAST_ASIAN = 0x40
UNASSIGNED_PICTOGRAPHIC = 0x80
CODE_POINTS = 0x110000
BLOCK_BITS = 7


def ranges(path):
    """Yields (first, last, value) for every 'XXXX..YYYY ; value' line of a UCD property file."""
    with open(path, encoding="utf-8") as file:
        for line in file:
            line = line.split("#", 1)[0].strip()
            if not line:
                continue
            code_points, value = (part.strip() for part in line.split(";")[:2])
            first, _, last = code_points.partition("..")
            yield int(first, 16), int(last or first, 16), value


def general_categories(path):
    categories = {}
    range_start = None
    with open(path, encoding="utf-8") as file:
        for line in file:
            fields = line.split(";")
            if len(fields) < 3:
                continue
            code_point, name, category = int(fields[0], 16), fields[1], fields[2]
            if name.endswith(", First>"):
                range_start = code_point
                continue
            if name.endswith(", Last>") and range_start is not None:
                for value in range(range_start, code_point + 1):
                    categories[value] = category
                range_start = None
                continue
            categories[code_point] = category
    return categories


def main():
    ucd = sys.argv[1]
    output = sys.argv[2] if len(sys.argv) > 2 else os.path.join(
        os.path.dirname(__file__), "..", "..", "src", "TervForge.HtmlRenderer", "LineBreaker.Data.cs")

    version = "unknown"
    with open(os.path.join(ucd, "LineBreak.txt"), encoding="utf-8") as file:
        match = re.search(r"LineBreak-([0-9.]+)\.txt", file.readline())
        if match:
            version = match.group(1)

    line_break = ["XX"] * CODE_POINTS
    for first, last, value in ranges(os.path.join(ucd, "LineBreak.txt")):
        for code_point in range(first, last + 1):
            line_break[code_point] = value

    east_asian = bytearray(CODE_POINTS)
    for first, last, value in ranges(os.path.join(ucd, "EastAsianWidth.txt")):
        if value in ("F", "W", "H"):
            for code_point in range(first, last + 1):
                east_asian[code_point] = 1

    pictographic = bytearray(CODE_POINTS)
    for first, last, value in ranges(os.path.join(ucd, "emoji-data.txt")):
        if value == "Extended_Pictographic":
            for code_point in range(first, last + 1):
                pictographic[code_point] = 1

    categories = general_categories(os.path.join(ucd, "UnicodeData.txt"))

    values = bytearray(CODE_POINTS)
    for code_point in range(CODE_POINTS):
        name = line_break[code_point]
        category = categories.get(code_point, "Cn")

        # LB1: resolve the classes the rules do not handle
        if name in ("AI", "SG", "XX"):
            name = "AL"
        elif name == "SA":
            name = "CM" if category in ("Mn", "Mc") else "AL"
        elif name == "QU" and category in ("Pi", "Pf"):
            name = "QU_" + category

        value = CLASSES.index(name)
        if east_asian[code_point]:
            value |= EAST_ASIAN
        if pictographic[code_point] and category == "Cn":
            value |= UNASSIGNED_PICTOGRAPHIC
        values[code_point] = value

    block_size = 1 << BLOCK_BITS
    blocks = {}
    block_data = bytearray()
    index = []
    for start in range(0, CODE_POINTS, block_size):
        block = bytes(values[start:start + block_size])
        if block not in blocks:
            blocks[block] = len(blocks)
            block_data += block
        index.append(blocks[block])

    # the index is one byte per block, which holds for a block size of 128
    if len(blocks) > 0x100:
        raise SystemExit("too many distinct blocks for a byte index: raise BLOCK_BITS")

    def rows(items, per_row, width):
        lines = []
        for start in range(0, len(items), per_row):
            lines.append("        " + ", ".join(f"0x{item:0{width}X}" for item in items[start:start + per_row]) + ",")
        return "\n".join(lines)

    with open(output, "w", encoding="utf-8", newline="\n") as file:
        file.write(f"""// <auto-generated>
// Generated by tools/unicode/generate_line_break_data.py from the Unicode Character Database {version}
// (LineBreak.txt, EastAsianWidth.txt, UnicodeData.txt, emoji-data.txt). Do not edit by hand.
// Unicode data: Copyright (c) 1991-2026 Unicode, Inc., Unicode License V3, see docs/licenses/Unicode.LICENSE.
// </auto-generated>

namespace TervForge.HtmlRenderer;

internal static partial class LineBreaker
{{
    /// <summary>The Unicode version the line break data comes from.</summary>
    public const string UnicodeVersion = "{version}";

    private const int BlockShift = {BLOCK_BITS};

    private const int BlockMask = {block_size - 1};

    /// <summary>For every block of {block_size} code points, the index of its block in <see cref="Blocks"/>.</summary>
    private static ReadOnlySpan<byte> BlockIndex =>
    [
{rows(index, 32, 2)}
    ];

    /// <summary>The distinct blocks of class bytes, {block_size} per block.</summary>
    private static ReadOnlySpan<byte> Blocks =>
    [
{rows(list(block_data), 32, 2)}
    ];
}}
""")
    print(f"Unicode {version}: {len(index)} index entries, {len(blocks)} blocks, {len(index) + len(block_data)} bytes")


if __name__ == "__main__":
    main()
