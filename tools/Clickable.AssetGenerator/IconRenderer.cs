using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Clickable.AssetGenerator;

/// <summary>
/// Draws the Clickable icon — a white keyboard with a musical note above it, on an indigo tile — using signed distance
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
    /// <remarks>
    /// The picture says what the app does: a small keyboard with a musical note above it. Small sizes drop
    /// detail (fewer, larger keys and a bolder note) so the shapes stay readable at 16 px in the tray.
    /// </remarks>
    private static (double R, double G, double B, double A) Shade(double u, double v, bool detailed)
    {
        // Indigo tile with a soft vertical gradient.
        if (RoundedBox(u, v, 0.5, 0.5, 0.46, 0.46, 0.2) > 0)
        {
            return (0, 0, 0, 0);
        }

        (double r, double g, double b) = Mix((0.38, 0.45, 1.0), (0.42, 0.27, 0.93), v);
        (double keyR, double keyG, double keyB) = (0.36, 0.33, 0.88); // key gaps, same family as the tile

        // A musical note above the keyboard: "this keyboard makes sound". (Arcs read as a Wi-Fi symbol.)
        if (InEighthNote(u, v, detailed))
        {
            (r, g, b) = (1.0, 1.0, 1.0);
        }

        // Keyboard body: white, with a darker lip underneath for depth.
        double top = detailed ? 0.55 : 0.58;
        double bottom = 0.84;
        double half = (bottom - top) / 2;
        if (RoundedBox(u, v, 0.5, top + half + 0.025, 0.36, half, 0.07) <= 0)
        {
            (r, g, b) = (0.80, 0.82, 0.95);
        }

        if (RoundedBox(u, v, 0.5, top + half, 0.36, half, 0.07) <= 0)
        {
            (r, g, b) = (1.0, 1.0, 1.0);

            // Keys: rows of small rounded squares and a wide space bar, drawn as indigo gaps on white.
            int rows = detailed ? 2 : 1;
            int columns = detailed ? 6 : 4;
            double left = 0.18, right = 0.82;
            double pitch = (right - left) / columns;
            double rowHeight = (bottom - top - 0.06) / (rows + 1);
            for (int row = 0; row < rows; row++)
            {
                double rowCentre = top + 0.03 + (rowHeight * (row + 0.5));
                double offset = row % 2 == 1 ? pitch * 0.25 : 0;
                for (int column = 0; column < columns; column++)
                {
                    double keyCentre = left + offset + (pitch * (column + 0.5));
                    if (keyCentre + (pitch * 0.3) > right + 0.01)
                    {
                        continue;
                    }

                    if (RoundedBox(u, v, keyCentre, rowCentre, pitch * 0.32, rowHeight * 0.32, 0.012) <= 0)
                    {
                        (r, g, b) = (keyR, keyG, keyB);
                    }
                }
            }

            double spaceCentre = top + 0.03 + (rowHeight * (rows + 0.5));
            if (RoundedBox(u, v, 0.5, spaceCentre, 0.17, rowHeight * 0.3, 0.012) <= 0)
            {
                (r, g, b) = (keyR, keyG, keyB);
            }
        }

        return (r, g, b, 1);
    }

    /// <summary>True inside an eighth note (♪): a tilted oval head, a stem and a flag.</summary>
    private static bool InEighthNote(double u, double v, bool detailed)
    {
        double scale = detailed ? 1.0 : 1.15;
        double headX = 0.45, headY = detailed ? 0.43 : 0.45;

        // Head: an ellipse tilted by about 20 degrees, like engraved music.
        const double Tilt = -0.35;
        double dx = u - headX, dy = v - headY;
        double rx = (dx * Math.Cos(Tilt)) + (dy * Math.Sin(Tilt));
        double ry = (-dx * Math.Sin(Tilt)) + (dy * Math.Cos(Tilt));
        double a = 0.085 * scale, b = 0.062 * scale;
        if (((rx * rx) / (a * a)) + ((ry * ry) / (b * b)) <= 1)
        {
            return true;
        }

        // Stem: rises from the right side of the head.
        double stemWidth = 0.034 * scale;
        double stemRight = headX + (0.078 * scale);
        double stemLeft = stemRight - stemWidth;
        double stemTop = 0.12;
        if (u >= stemLeft && u <= stemRight && v >= stemTop && v <= headY)
        {
            return true;
        }

        // Flag: a thick band sweeping down and to the right from the top of the stem.
        double fx = u - stemLeft;
        if (fx >= 0 && fx <= 0.15)
        {
            double centre = stemTop + (0.05 * scale) + (0.9 * fx) - (2.2 * fx * fx);
            if (Math.Abs(v - centre) <= 0.045 * scale * (1 - (fx / 0.25)))
            {
                return true;
            }
        }

        return false;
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
