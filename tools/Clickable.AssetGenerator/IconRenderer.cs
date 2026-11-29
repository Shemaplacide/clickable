using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Clickable.AssetGenerator;

/// <summary>
/// Draws the Clickable icon — a white keycap with a sound wave on an indigo tile — using signed distance
/// functions and 4×4 supersampling, then writes a multi-size .ico and a .png. No image library is needed.
/// </summary>
internal static class IconRenderer
{
    private static readonly int[] IconSizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

    public static void WriteIcon(string path)
    {
        var images = new List<(int Size, byte[] Data)>();
        foreach (int size in IconSizes)
        {
            byte[] rgba = Render(size);
            // Large sizes are stored as PNG (smaller); small sizes as classic DIBs for maximum compatibility.
            images.Add((size, size >= 128 ? EncodePng(rgba, size) : EncodeDib(rgba, size)));
        }

        using var stream = File.Create(path);
        Span<byte> header = stackalloc byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(header[2..], 1); // type: icon
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], (ushort)images.Count);
        stream.Write(header);

        int offset = 6 + (16 * images.Count);
        Span<byte> entry = stackalloc byte[16];
        foreach ((int size, byte[] data) in images)
        {
            entry.Clear();
            entry[0] = (byte)(size >= 256 ? 0 : size);
            entry[1] = (byte)(size >= 256 ? 0 : size);
            BinaryPrimitives.WriteUInt16LittleEndian(entry[4..], 1);  // colour planes
            BinaryPrimitives.WriteUInt16LittleEndian(entry[6..], 32); // bits per pixel
            BinaryPrimitives.WriteInt32LittleEndian(entry[8..], data.Length);
            BinaryPrimitives.WriteInt32LittleEndian(entry[12..], offset);
            stream.Write(entry);
            offset += data.Length;
        }

        foreach ((_, byte[] data) in images)
        {
            stream.Write(data);
        }
    }

    public static void WritePng(string path, int size) => File.WriteAllBytes(path, EncodePng(Render(size), size));

    /// <summary>Renders straight (non-premultiplied) RGBA pixels, top row first.</summary>
    private static byte[] Render(int size)
    {
        const int Supersample = 4;
        byte[] rgba = new byte[size * size * 4];
        bool detailed = size >= 32;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                double r = 0, g = 0, b = 0, a = 0;
                for (int sy = 0; sy < Supersample; sy++)
                {
                    for (int sx = 0; sx < Supersample; sx++)
                    {
                        double u = (x + ((sx + 0.5) / Supersample)) / size;
                        double v = (y + ((sy + 0.5) / Supersample)) / size;
                        (double cr, double cg, double cb, double ca) = Shade(u, v, detailed);
                        r += cr * ca;
                        g += cg * ca;
                        b += cb * ca;
                        a += ca;
                    }
                }

                int i = ((y * size) + x) * 4;
                double samples = Supersample * Supersample;
                if (a > 0)
                {
                    rgba[i] = ToByte(r / a);
                    rgba[i + 1] = ToByte(g / a);
                    rgba[i + 2] = ToByte(b / a);
                }

                rgba[i + 3] = ToByte(a / samples);
            }
        }

        return rgba;
    }

    /// <summary>Colour of the icon at (u, v) in [0,1]². Layers are composited back to front.</summary>
    private static (double R, double G, double B, double A) Shade(double u, double v, bool detailed)
    {
        // Indigo tile with a soft vertical gradient.
        if (RoundedBox(u, v, 0.5, 0.5, 0.46, 0.46, 0.2) > 0)
        {
            return (0, 0, 0, 0);
        }

        (double r, double g, double b) = Mix((0.38, 0.45, 1.0), (0.42, 0.27, 0.93), v);

        // Keycap side (a darker lip below the cap gives it depth).
        if (RoundedBox(u, v, 0.5, 0.56, 0.3, 0.27, 0.12) <= 0)
        {
            (r, g, b) = (0.80, 0.82, 0.95);
        }

        // Keycap top.
        if (RoundedBox(u, v, 0.5, 0.49, 0.3, 0.26, 0.12) <= 0)
        {
            (r, g, b) = (1.0, 1.0, 1.0);

            // Sound wave: a dot and one (or two, when there is room) arcs.
            (double wr, double wg, double wb) = (0.33, 0.30, 0.90);
            double cx = 0.38, cy = 0.49;
            double dx = u - cx, dy = v - cy;
            double distance = Math.Sqrt((dx * dx) + (dy * dy));
            double angle = Math.Atan2(dy, dx);
            bool inArcSector = Math.Abs(angle) < 0.85;
            bool dot = distance < (detailed ? 0.055 : 0.075);
            bool arc1 = inArcSector && Math.Abs(distance - (detailed ? 0.14 : 0.17)) < (detailed ? 0.03 : 0.045);
            bool arc2 = detailed && inArcSector && Math.Abs(distance - 0.235) < 0.03;
            if (dot || arc1 || arc2)
            {
                (r, g, b) = (wr, wg, wb);
            }
        }

        return (r, g, b, 1);
    }

    /// <summary>Signed distance to a rounded rectangle centred at (cx, cy) with half-size (hx, hy).</summary>
    private static double RoundedBox(double x, double y, double cx, double cy, double hx, double hy, double radius)
    {
        double qx = Math.Abs(x - cx) - hx + radius;
        double qy = Math.Abs(y - cy) - hy + radius;
        double outside = Math.Sqrt(Math.Pow(Math.Max(qx, 0), 2) + Math.Pow(Math.Max(qy, 0), 2));
        return outside + Math.Min(Math.Max(qx, qy), 0) - radius;
    }

    private static (double, double, double) Mix((double R, double G, double B) a, (double R, double G, double B) b, double t) =>
        (a.R + ((b.R - a.R) * t), a.G + ((b.G - a.G) * t), a.B + ((b.B - a.B) * t));

    private static byte ToByte(double value) => (byte)Math.Clamp(Math.Round(value * 255), 0, 255);

    /// <summary>ICO-style DIB: BITMAPINFOHEADER, bottom-up BGRA pixels, then a 1-bpp AND mask.</summary>
    private static byte[] EncodeDib(byte[] rgba, int size)
    {
        int maskStride = ((size + 31) / 32) * 4;
        byte[] dib = new byte[40 + (size * size * 4) + (maskStride * size)];
        Span<byte> h = dib;
        BinaryPrimitives.WriteInt32LittleEndian(h, 40);
        BinaryPrimitives.WriteInt32LittleEndian(h[4..], size);
        BinaryPrimitives.WriteInt32LittleEndian(h[8..], size * 2); // colour + mask
        BinaryPrimitives.WriteUInt16LittleEndian(h[12..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(h[14..], 32);
        BinaryPrimitives.WriteInt32LittleEndian(h[20..], size * size * 4);

        int pixelStart = 40;
        for (int y = 0; y < size; y++)
        {
            int sourceRow = size - 1 - y;
            for (int x = 0; x < size; x++)
            {
                int s = ((sourceRow * size) + x) * 4;
                int d = pixelStart + (((y * size) + x) * 4);
                dib[d] = rgba[s + 2];
                dib[d + 1] = rgba[s + 1];
                dib[d + 2] = rgba[s];
                dib[d + 3] = rgba[s + 3];
            }
        }

        // The AND mask stays zero: alpha in the 32-bit image already defines transparency.
        return dib;
    }

    private static byte[] EncodePng(byte[] rgba, int size)
    {
        using var raw = new MemoryStream();
        for (int y = 0; y < size; y++)
        {
            raw.WriteByte(0); // filter: none
            raw.Write(rgba, y * size * 4, size * 4);
        }

        byte[] compressed;
        using (var output = new MemoryStream())
        {
            using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
            {
                raw.Position = 0;
                raw.CopyTo(zlib);
            }

            compressed = output.ToArray();
        }

        using var png = new MemoryStream();
        png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        byte[] ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, size);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), size);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // colour type: RGBA
        WriteChunk(png, "IHDR", ihdr);
        WriteChunk(png, "IDAT", compressed);
        WriteChunk(png, "IEND", Array.Empty<byte>());
        return png.ToArray();
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        stream.Write(length);
        byte[] typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        stream.Write(typeBytes);
        stream.Write(data);
        uint crc = Crc32(typeBytes, 0xFFFFFFFF);
        crc = Crc32(data, crc) ^ 0xFFFFFFFF;
        BinaryPrimitives.WriteUInt32BigEndian(length, crc);
        stream.Write(length);
    }

    private static uint Crc32(byte[] data, uint crc)
    {
        foreach (byte value in data)
        {
            crc ^= value;
            for (int k = 0; k < 8; k++)
            {
                crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
            }
        }

        return crc;
    }
}
