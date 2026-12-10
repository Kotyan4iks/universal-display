using System.IO;

internal static class SwfFixture
{
    // Original, uncompressed Flash 6 timeline. It shows a red shape and then a blue shape at four fps.
    public static void Write(string path, bool interactive = false)
    {
        const ushort width = 64 * 20;
        const ushort height = 48 * 20;
        using var body = new MemoryStream();
        using var tags = new BinaryWriter(body);
        tags.Write(Rect(width, height));
        tags.Write((ushort)(4 * 256));
        tags.Write((ushort)(interactive ? 2 : 4));

        Tag(tags, 9, [0, 0, 0]); // SetBackgroundColor
        Tag(tags, 2, DefineRectangle(1, width, height, [230, 15, 20]));
        Tag(tags, 2, DefineRectangle(2, width, height, [10, 25, 235]));
        if (interactive)
        {
            // Button character 3 uses the red shape in all states, then moves to frame two upon release.
            Tag(tags, 7, [3, 0, 0x0f, 1, 0, 1, 0, 0, 0, 0x81, 2, 0, 1, 0, 0x07, 0]);
            Tag(tags, 4, [3, 0, 1, 0, 0]);
            Tag(tags, 12, [0x07, 0]); // ActionStop
            Tag(tags, 1, []);
            Tag(tags, 5, [3, 0, 1, 0]);
        }
        else
        {
            Tag(tags, 4, [1, 0, 1, 0, 0]); // PlaceObject at depth one, identity matrix
            Tag(tags, 1, []); // ShowFrame
            Tag(tags, 1, []);
            Tag(tags, 5, [1, 0, 1, 0]); // RemoveObject from depth one
        }
        Tag(tags, 4, [2, 0, 1, 0, 0]);
        if (interactive)
            Tag(tags, 12, [0x07, 0]);
        else
            Tag(tags, 1, []);
        Tag(tags, 1, []);
        Tag(tags, 0, []); // End

        using var file = new BinaryWriter(File.Create(path));
        file.Write("FWS"u8);
        file.Write((byte)6);
        file.Write((uint)(8 + body.Length));
        file.Write(body.ToArray());
    }

    private static byte[] DefineRectangle(ushort id, ushort width, ushort height, byte[] rgb)
    {
        using var shape = new MemoryStream();
        using var writer = new BinaryWriter(shape);
        writer.Write(id);
        writer.Write(Rect(width, height));
        writer.Write((byte)1); // One solid fill
        writer.Write((byte)0);
        writer.Write(rgb);
        writer.Write((byte)0); // No stroke

        var bits = new Bits(shape);
        bits.Write(1, 4); // One bit for the fill index
        bits.Write(0, 4);
        bits.Write(0b000101, 6); // MoveTo and FillStyle1
        bits.Write(1, 5);
        bits.Write(0, 2);
        bits.Write(1, 1);
        WriteEdge(bits, width, vertical: false);
        WriteEdge(bits, height, vertical: true);
        WriteEdge(bits, -width, vertical: false);
        WriteEdge(bits, -height, vertical: true);
        bits.Write(0, 6); // EndShape
        bits.Flush();
        return shape.ToArray();
    }

    private static void WriteEdge(Bits bits, int delta, bool vertical)
    {
        bits.Write(0b11, 2); // Straight edge
        bits.Write(12 - 2, 4);
        bits.Write(0, 1); // Axis-aligned
        bits.Write(vertical ? 1 : 0, 1);
        bits.Write(delta, 12);
    }

    private static byte[] Rect(int width, int height)
    {
        using var data = new MemoryStream();
        var bits = new Bits(data);
        bits.Write(12, 5);
        bits.Write(0, 12);
        bits.Write(width, 12);
        bits.Write(0, 12);
        bits.Write(height, 12);
        bits.Flush();
        return data.ToArray();
    }

    private static void Tag(BinaryWriter writer, int code, byte[] data)
    {
        if (data.Length >= 63)
        {
            writer.Write((ushort)((code << 6) | 63));
            writer.Write(data.Length);
        }
        else
        {
            writer.Write((ushort)((code << 6) | data.Length));
        }
        writer.Write(data);
    }

    private sealed class Bits(Stream stream)
    {
        private int _byte;
        private int _count;

        public void Write(int value, int count)
        {
            for (var index = count - 1; index >= 0; index--)
            {
                _byte = (_byte << 1) | ((value >> index) & 1);
                if (++_count == 8)
                    Flush();
            }
        }

        public void Flush()
        {
            if (_count != 0)
                stream.WriteByte((byte)(_byte << (8 - _count)));
            _byte = 0;
            _count = 0;
        }
    }
}
