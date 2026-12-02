using System.Buffers.Binary;
using System.Text;

namespace Furniture.Output.Pdf;

/// <summary>
/// Reads a TrueType font: which glyph a character has, how wide it is, and a copy with only the glyphs that are used,
/// to embed in a PDF file.
/// </summary>
public sealed class TrueTypeFont
{
    private readonly byte[] _data;
    private readonly Dictionary<string, (int Offset, int Length)> _tables = [];
    private readonly Dictionary<int, ushort> _glyphs = [];
    private readonly ushort[] _advances;
    private readonly int[] _locations;

    private TrueTypeFont(byte[] data)
    {
        _data = data;
        int tables = U16(4);
        for (var i = 0; i < tables; i++)
        {
            var entry = 12 + 16 * i;
            _tables[Encoding.ASCII.GetString(data, entry, 4)] = ((int)U32(entry + 8), (int)U32(entry + 12));
        }

        foreach (var name in new[] { "head", "hhea", "hmtx", "maxp", "loca", "glyf" })
            if (!_tables.ContainsKey(name)) throw new InvalidDataException($"The font has no {name} table.");

        var head = Table("head");
        UnitsPerEm = U16(head + 18);
        Box = (S16(head + 36), S16(head + 38), S16(head + 40), S16(head + 42));
        var longLocations = S16(head + 50) == 1;

        var hhea = Table("hhea");
        Ascent = S16(hhea + 4);
        Descent = S16(hhea + 6);
        int metrics = U16(hhea + 34);

        GlyphCount = U16(Table("maxp") + 4);
        _advances = new ushort[GlyphCount];
        var hmtx = Table("hmtx");
        for (var g = 0; g < GlyphCount; g++) _advances[g] = U16(hmtx + 4 * Math.Min(g, metrics - 1));

        _locations = new int[GlyphCount + 1];
        var loca = Table("loca");
        for (var g = 0; g <= GlyphCount; g++)
            _locations[g] = longLocations ? (int)U32(loca + 4 * g) : U16(loca + 2 * g) * 2;

        if (_tables.TryGetValue("OS/2", out var os2))
        {
            EmbeddingFlags = U16(os2.Offset + 8);
            CapHeight = U16(os2.Offset) >= 2 ? S16(os2.Offset + 88) : Ascent;
        }
        else CapHeight = Ascent;

        ItalicAngle = _tables.TryGetValue("post", out var post) ? (int)U32(post.Offset + 4) / 65536m : 0m;
        PostScriptName = ReadName() ?? "Font";

        // An embedded subset has no characters, only glyphs.
        if (_tables.ContainsKey("cmap")) ReadCharacters();
    }

    public int UnitsPerEm { get; }

    public int GlyphCount { get; }

    public int Ascent { get; }

    public int Descent { get; }

    public int CapHeight { get; }

    public decimal ItalicAngle { get; }

    public (int XMin, int YMin, int XMax, int YMax) Box { get; }

    public string PostScriptName { get; }

    /// <summary>fsType of the font: 2 means it must not be embedded.</summary>
    public int EmbeddingFlags { get; }

    public static TrueTypeFont Load(string path) => new(File.ReadAllBytes(path));

    public static TrueTypeFont Load(byte[] data) => new(data);

    /// <summary>The glyph of a character, or 0 if the font does not have it.</summary>
    public ushort GlyphOf(int character) => _glyphs.GetValueOrDefault(character);

    /// <summary>Width in units of the font.</summary>
    public int AdvanceOf(ushort glyph) => glyph < _advances.Length ? _advances[glyph] : 0;

    /// <summary>Width of a text in millimeters, for a font size in millimeters.</summary>
    public decimal Width(string text, decimal size) =>
        Characters(text).Sum(c => (decimal)AdvanceOf(GlyphOf(c))) * size / UnitsPerEm;

    public static IEnumerable<int> Characters(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                yield return char.ConvertToUtf32(text[i], text[i + 1]);
                i++;
            }
            else yield return text[i];
        }
    }

    /// <summary>
    /// A font with the same glyph numbers, in which only the given glyphs (and the parts they are made of) have an
    /// outline. It has only the tables a PDF reader needs.
    /// </summary>
    public byte[] Subset(IEnumerable<ushort> used)
    {
        var keep = new HashSet<ushort> { 0 };
        var todo = new Stack<ushort>(used.Where(g => g < GlyphCount));
        while (todo.Count > 0)
        {
            var glyph = todo.Pop();
            if (!keep.Add(glyph)) continue;
            foreach (var part in ComponentsOf(glyph)) if (!keep.Contains(part)) todo.Push(part);
        }

        var glyf = new MemoryStream();
        var loca = new byte[4 * (GlyphCount + 1)];
        var glyfStart = Table("glyf");
        for (var g = 0; g < GlyphCount; g++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(loca.AsSpan(4 * g), (uint)glyf.Length);
            if (!keep.Contains((ushort)g)) continue;
            glyf.Write(_data, glyfStart + _locations[g], _locations[g + 1] - _locations[g]);
            while (glyf.Length % 4 != 0) glyf.WriteByte(0);
        }

        BinaryPrimitives.WriteUInt32BigEndian(loca.AsSpan(4 * GlyphCount), (uint)glyf.Length);

        var head = Copy("head");
        BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(8), 0); // checkSumAdjustment, set below
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(50), 1); // long locations

        var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["glyf"] = glyf.ToArray(), ["head"] = head, ["hhea"] = Copy("hhea"), ["hmtx"] = Copy("hmtx"),
            ["loca"] = loca, ["maxp"] = Copy("maxp"),
        };
        foreach (var name in new[] { "cvt ", "fpgm", "prep" })
            if (_tables.ContainsKey(name)) tables[name] = Copy(name);

        var font = Assemble(tables);
        var adjustment = 0xB1B0AFBAu - Checksum(font);
        var headOffset = (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(12 + 16 * tables.Keys.ToList().IndexOf("head") + 8));
        BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(headOffset + 8), adjustment);
        return font;
    }

    private static byte[] Assemble(SortedDictionary<string, byte[]> tables)
    {
        var count = tables.Count;
        var power = 1;
        var log = 0;
        while (power * 2 <= count)
        {
            power *= 2;
            log++;
        }

        var directory = 12 + 16 * count;
        var size = directory + tables.Values.Sum(t => (t.Length + 3) / 4 * 4);
        var font = new byte[size];
        BinaryPrimitives.WriteUInt32BigEndian(font, 0x00010000);
        BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(4), (ushort)count);
        BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(6), (ushort)(power * 16));
        BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(8), (ushort)log);
        BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(10), (ushort)(count * 16 - power * 16));

        var offset = directory;
        var index = 0;
        foreach (var (name, table) in tables)
        {
            var entry = 12 + 16 * index++;
            Encoding.ASCII.GetBytes(name, font.AsSpan(entry));
            var padded = new byte[(table.Length + 3) / 4 * 4];
            table.CopyTo(padded, 0);
            BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(entry + 4), Checksum(padded));
            BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(entry + 8), (uint)offset);
            BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(entry + 12), (uint)table.Length);
            padded.CopyTo(font, offset);
            offset += padded.Length;
        }

        return font;
    }

    private static uint Checksum(byte[] data)
    {
        uint sum = 0;
        for (var i = 0; i + 3 < data.Length; i += 4) sum += BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(i));
        return sum;
    }

    /// <summary>The glyphs a composite glyph is made of.</summary>
    private IEnumerable<ushort> ComponentsOf(ushort glyph)
    {
        var start = Table("glyf") + _locations[glyph];
        if (_locations[glyph + 1] - _locations[glyph] < 10 || S16(start) >= 0) yield break;

        var at = start + 10;
        while (true)
        {
            int flags = U16(at);
            yield return U16(at + 2);
            at += 4 + ((flags & 0x1) != 0 ? 4 : 2);
            if ((flags & 0x8) != 0) at += 2;
            else if ((flags & 0x40) != 0) at += 4;
            else if ((flags & 0x80) != 0) at += 8;
            if ((flags & 0x20) == 0) yield break;
        }
    }

    /// <summary>Characters from the Unicode table of Windows (3,10 or 3,1).</summary>
    private void ReadCharacters()
    {
        var cmap = Table("cmap");
        int count = U16(cmap + 2);
        int? best = null;
        var bestRank = 0;
        for (var i = 0; i < count; i++)
        {
            var entry = cmap + 4 + 8 * i;
            var (platform, encoding, offset) = (U16(entry), U16(entry + 2), (int)U32(entry + 4));
            var format = U16(cmap + offset);
            var rank = (platform, encoding, format) switch
            {
                (3, 10, 12) => 3,
                (3, 1, 4) => 2,
                (0, _, 4) => 1,
                _ => 0,
            };
            if (rank > bestRank) (best, bestRank) = (cmap + offset, rank);
        }

        if (best is not { } table) throw new InvalidDataException("The font has no Unicode characters.");
        if (U16(table) == 12)
        {
            var groups = U32(table + 12);
            for (var g = 0; g < groups; g++)
            {
                var at = table + 16 + 12 * g;
                var (first, last, glyph) = (U32(at), U32(at + 4), U32(at + 8));
                for (var c = first; c <= last && c <= 0x10FFFF; c++) _glyphs[(int)c] = (ushort)(glyph + c - first);
            }

            return;
        }

        int segments = U16(table + 6) / 2;
        var ends = table + 14;
        var starts = ends + 2 * segments + 2;
        var deltas = starts + 2 * segments;
        var ranges = deltas + 2 * segments;
        for (var s = 0; s < segments; s++)
        {
            int end = U16(ends + 2 * s), begin = U16(starts + 2 * s), delta = S16(deltas + 2 * s), range = U16(ranges + 2 * s);
            for (var c = begin; c <= end && c != 0xFFFF; c++)
            {
                int glyph;
                if (range == 0) glyph = (c + delta) & 0xFFFF;
                else
                {
                    var at = ranges + 2 * s + range + 2 * (c - begin);
                    glyph = U16(at);
                    if (glyph != 0) glyph = (glyph + delta) & 0xFFFF;
                }

                if (glyph != 0) _glyphs[c] = (ushort)glyph;
            }
        }
    }

    /// <summary>The PostScript name (name 6), without characters a PDF name cannot have.</summary>
    private string? ReadName()
    {
        if (!_tables.TryGetValue("name", out var table)) return null;
        var t = table.Offset;
        int count = U16(t + 2), strings = t + U16(t + 4);
        for (var i = 0; i < count; i++)
        {
            var entry = t + 6 + 12 * i;
            if (U16(entry + 6) != 6) continue;
            var (platform, length, offset) = (U16(entry), U16(entry + 8), U16(entry + 10));
            var text = platform is 0 or 3
                ? Encoding.BigEndianUnicode.GetString(_data, strings + offset, length)
                : Encoding.ASCII.GetString(_data, strings + offset, length);
            var clean = new string(text.Where(c => c is > ' ' and < '\u007f' && !"[](){}<>/%#".Contains(c)).ToArray());
            if (clean.Length > 0) return clean;
        }

        return null;
    }

    private int Table(string name) => _tables[name].Offset;

    private byte[] Copy(string name) => _data.AsSpan(_tables[name].Offset, _tables[name].Length).ToArray();

    private ushort U16(int at) => BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(at));

    private short S16(int at) => BinaryPrimitives.ReadInt16BigEndian(_data.AsSpan(at));

    private uint U32(int at) => BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(at));
}
