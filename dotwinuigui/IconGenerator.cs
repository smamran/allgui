using System.Buffers.Binary;
using System.IO.Compression;

namespace appcs11winui;

/// <summary>
/// Generates a multi-resolution (16x16, 32x32, 48x48, 256x256) PNG-compressed Windows .ico file
/// depicting a crisp miniature version of the calendar popup card.
/// </summary>
public static class IconGenerator
{
    private static readonly int[] IconSizes = [16, 32, 48, 256];

    /// <summary>
    /// Ensures the application icon exists at <paramref name="icoPath"/>, generating it if missing.
    /// </summary>
    public static void EnsureIconExists(string icoPath)
    {
        if (File.Exists(icoPath))
        {
            return;
        }

        string? dir = Path.GetDirectoryName(icoPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        WriteIco(icoPath);
    }

    /// <summary>
    /// Renders all icon frames and writes the multi-resolution .ico file to <paramref name="icoPath"/>.
    /// </summary>
    public static void WriteIco(string icoPath)
    {
        var frames = new List<(int Size, byte[] PngBytes)>(IconSizes.Length);
        foreach (int size in IconSizes)
        {
            byte[] rgba = RenderIconRgba(size);
            byte[] png = EncodePng(size, size, rgba);
            frames.Add((size, png));
        }

        using var fs = new FileStream(icoPath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var bw = new BinaryWriter(fs);

        // ICONDIR header: reserved (0), type (1 = icon), count
        bw.Write((ushort)0);
        bw.Write((ushort)1);
        bw.Write((ushort)frames.Count);

        int dataOffset = 6 + frames.Count * 16;
        foreach (var (size, png) in frames)
        {
            byte dimByte = size >= 256 ? (byte)0 : (byte)size;
            bw.Write(dimByte);            // bWidth
            bw.Write(dimByte);            // bHeight
            bw.Write((byte)0);            // bColorCount
            bw.Write((byte)0);            // bReserved
            bw.Write((ushort)1);          // wPlanes
            bw.Write((ushort)32);         // wBitCount
            bw.Write((uint)png.Length);   // dwBytesInRes
            bw.Write((uint)dataOffset);   // dwImageOffset
            dataOffset += png.Length;
        }

        foreach (var (_, png) in frames)
        {
            bw.Write(png);
        }
    }

    private static byte[] RenderIconRgba(int size)
    {
        byte[] buffer = new byte[size * size * 4];
        const int ss = 4; // 4x4 supersampling for crisp edges at every icon resolution
        const double invSamples = 1.0 / (ss * ss);

        for (int py = 0; py < size; py++)
        {
            for (int px = 0; px < size; px++)
            {
                double sumR = 0, sumG = 0, sumB = 0, sumA = 0;

                for (int sy = 0; sy < ss; sy++)
                {
                    double ny = (py + (sy + 0.5) / ss) / size;
                    for (int sx = 0; sx < ss; sx++)
                    {
                        double nx = (px + (sx + 0.5) / ss) / size;
                        SampleIconPixel(nx, ny, size, out double r, out double g, out double b, out double a);
                        sumR += r * a;
                        sumG += g * a;
                        sumB += b * a;
                        sumA += a;
                    }
                }

                double avgA = Math.Clamp(sumA * invSamples, 0.0, 1.0);
                int idx = (py * size + px) * 4;
                if (avgA > 1e-5)
                {
                    buffer[idx + 0] = (byte)Math.Clamp(Math.Round((sumR * invSamples / avgA) * 255.0), 0, 255);
                    buffer[idx + 1] = (byte)Math.Clamp(Math.Round((sumG * invSamples / avgA) * 255.0), 0, 255);
                    buffer[idx + 2] = (byte)Math.Clamp(Math.Round((sumB * invSamples / avgA) * 255.0), 0, 255);
                    buffer[idx + 3] = (byte)Math.Clamp(Math.Round(avgA * 255.0), 0, 255);
                }
            }
        }

        return buffer;
    }

    private static void SampleIconPixel(
        double nx,
        double ny,
        int size,
        out double r,
        out double g,
        out double b,
        out double a)
    {
        // Normalized 0..1 design space mirroring the 420x520 card proportions
        const double cardLeft = 0.13;
        const double cardRight = 0.87;
        const double cardTop = 0.13;
        const double cardBottom = 0.89;
        const double cardRadius = 0.085;
        const double headerBottom = 0.32;

        r = 0; g = 0; b = 0; a = 0;

        // Soft drop shadow beneath card
        double shadowSdf = RoundedRectSdf(nx, ny - 0.025, cardLeft - 0.02, cardTop, cardRight + 0.02, cardBottom + 0.02, cardRadius + 0.02);
        if (shadowSdf < 0.06)
        {
            double t = Math.Clamp(1.0 - Math.Max(0.0, shadowSdf) / 0.06, 0.0, 1.0);
            BlendOver(ref r, ref g, ref b, ref a, 0, 0, 0, t * t * 0.42);
        }

        // Main card silhouette
        double cardSdf = RoundedRectSdf(nx, ny, cardLeft, cardTop, cardRight, cardBottom, cardRadius);
        if (cardSdf <= 0)
        {
            if (ny < headerBottom)
            {
                // Red header gradient: #E53935 -> #C92320 -> #9B1513
                double ht = Math.Clamp((ny - cardTop) / (headerBottom - cardTop), 0.0, 1.0);
                var (hr, hg, hb) = ht < 0.55
                    ? LerpColor(0xE5, 0x39, 0x35, 0xC9, 0x23, 0x20, ht / 0.55)
                    : LerpColor(0xC9, 0x23, 0x20, 0x9B, 0x15, 0x13, (ht - 0.55) / 0.45);
                BlendOver(ref r, ref g, ref b, ref a, hr, hg, hb, 1.0);

                // Subtle top specular highlight
                if (cardSdf > -0.025)
                {
                    BlendOver(ref r, ref g, ref b, ref a, 1.0, 1.0, 1.0, 0.22);
                }
            }
            else
            {
                // Dark body gradient: #131418 -> #0B0C0F
                double bt = Math.Clamp((ny - headerBottom) / (cardBottom - headerBottom), 0.0, 1.0);
                var (br, bg, bb) = LerpColor(0x13, 0x14, 0x18, 0x0B, 0x0C, 0x0F, bt);
                BlendOver(ref r, ref g, ref b, ref a, br, bg, bb, 1.0);

                // Subtle inner rim
                if (cardSdf > -0.022)
                {
                    BlendOver(ref r, ref g, ref b, ref a, 1.0, 1.0, 1.0, 0.09);
                }
            }

            // Seam line at headerBottom
            if (Math.Abs(ny - headerBottom) < 0.012)
            {
                BlendOver(ref r, ref g, ref b, ref a, 0.0, 0.0, 0.0, 0.6);
            }
        }

        // Top metallic binding rings (2 bold rings at 16px for crisp readability, 4 rings at >= 32px)
        int ringCount = size <= 16 ? 2 : 4;
        double ringHalfW = size <= 16 ? 0.055 : 0.036;
        double ringTop = 0.045;
        double ringBottom = 0.215;
        double grommetY = 0.195;
        double grommetR = size <= 16 ? 0.072 : 0.050;
        double leftCx = cardLeft + (size <= 16 ? 0.20 : 0.14);
        double rightCx = cardRight - (size <= 16 ? 0.20 : 0.14);

        for (int i = 0; i < ringCount; i++)
        {
            double cx = ringCount == 1
                ? 0.5
                : leftCx + (rightCx - leftCx) * (i / (double)(ringCount - 1));

            // Grommet hole
            double distToHole = double.Hypot(nx - cx, ny - grommetY);
            if (distToHole <= grommetR)
            {
                BlendOver(ref r, ref g, ref b, ref a, 0.04, 0.01, 0.02, 0.92);
            }

            // Metallic ring capsule
            double ringSdf = RoundedRectSdf(nx, ny, cx - ringHalfW, ringTop, cx + ringHalfW, ringBottom, ringHalfW);
            if (ringSdf <= 0)
            {
                double u = Math.Clamp((nx - (cx - ringHalfW)) / (2 * ringHalfW), 0.0, 1.0);
                double v = Math.Clamp((ny - ringTop) / (ringBottom - ringTop), 0.0, 1.0);
                var (mr, mg, mb) = SampleSilverGradient(u);
                // Vertical depth shading
                double shade = 1.0 - 0.35 * v;
                BlendOver(ref r, ref g, ref b, ref a, mr * shade, mg * shade, mb * shade, 1.0);

                // Dark metallic edge outline
                if (ringSdf > -0.012)
                {
                    BlendOver(ref r, ref g, ref b, ref a, 0.07, 0.08, 0.09, 0.55);
                }
            }
        }

        // Bottom overlapping golden-yellow pill accent
        const double pillLeft = 0.27;
        const double pillRight = 0.73;
        const double pillTop = 0.80;
        const double pillBottom = 0.955;
        const double pillRadius = (pillBottom - pillTop) * 0.5;

        double pillShadowSdf = RoundedRectSdf(nx, ny - 0.02, pillLeft - 0.015, pillTop, pillRight + 0.015, pillBottom + 0.015, pillRadius + 0.015);
        if (pillShadowSdf < 0.04 && RoundedRectSdf(nx, ny, pillLeft, pillTop, pillRight, pillBottom, pillRadius) > 0)
        {
            double pt = Math.Clamp(1.0 - Math.Max(0.0, pillShadowSdf) / 0.04, 0.0, 1.0);
            BlendOver(ref r, ref g, ref b, ref a, 0, 0, 0, pt * pt * 0.45);
        }

        double pillSdf = RoundedRectSdf(nx, ny, pillLeft, pillTop, pillRight, pillBottom, pillRadius);
        if (pillSdf <= 0)
        {
            double pt = Math.Clamp((ny - pillTop) / (pillBottom - pillTop), 0.0, 1.0);
            var (pr, pg, pb) = pt < 0.48
                ? LerpColor(0xFF, 0xE2, 0x4D, 0xFF, 0xC2, 0x0E, pt / 0.48)
                : LerpColor(0xFF, 0xC2, 0x0E, 0xF5, 0x9A, 0x00, (pt - 0.48) / 0.52);
            BlendOver(ref r, ref g, ref b, ref a, pr, pg, pb, 1.0);

            if (pillSdf > -0.018 && ny < (pillTop + pillBottom) * 0.5)
            {
                BlendOver(ref r, ref g, ref b, ref a, 1.0, 1.0, 1.0, 0.42);
            }
        }
    }

    private static (double R, double G, double B) SampleSilverGradient(double u)
    {
        if (u < 0.18) return LerpColor(0x57, 0x5D, 0x66, 0xBD, 0xC5, 0xCE, u / 0.18);
        if (u < 0.36) return LerpColor(0xBD, 0xC5, 0xCE, 0xF4, 0xF7, 0xFA, (u - 0.18) / 0.18);
        if (u < 0.56) return LerpColor(0xF4, 0xF7, 0xFA, 0x9A, 0xA2, 0xAC, (u - 0.36) / 0.20);
        if (u < 0.82) return LerpColor(0x9A, 0xA2, 0xAC, 0x67, 0x6E, 0x78, (u - 0.56) / 0.26);
        return LerpColor(0x67, 0x6E, 0x78, 0x3B, 0x40, 0x48, (u - 0.82) / 0.18);
    }

    private static (double R, double G, double B) LerpColor(
        byte r0, byte g0, byte b0,
        byte r1, byte g1, byte b1,
        double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return (
            (r0 + (r1 - r0) * t) / 255.0,
            (g0 + (g1 - g0) * t) / 255.0,
            (b0 + (b1 - b0) * t) / 255.0);
    }

    private static void BlendOver(
        ref double dstR, ref double dstG, ref double dstB, ref double dstA,
        double srcR, double srcG, double srcB, double srcA)
    {
        if (srcA <= 0) return;
        double outA = srcA + dstA * (1.0 - srcA);
        if (outA <= 1e-6) return;

        dstR = (srcR * srcA + dstR * dstA * (1.0 - srcA)) / outA;
        dstG = (srcG * srcA + dstG * dstA * (1.0 - srcA)) / outA;
        dstB = (srcB * srcA + dstB * dstA * (1.0 - srcA)) / outA;
        dstA = outA;
    }

    private static double RoundedRectSdf(double x, double y, double left, double top, double right, double bottom, double radius)
    {
        double cx = (left + right) * 0.5;
        double cy = (top + bottom) * 0.5;
        double hw = (right - left) * 0.5 - radius;
        double hh = (bottom - top) * 0.5 - radius;
        double dx = Math.Abs(x - cx) - hw;
        double dy = Math.Abs(y - cy) - hh;
        double outDist = double.Hypot(Math.Max(dx, 0.0), Math.Max(dy, 0.0));
        double inDist = Math.Min(Math.Max(dx, dy), 0.0);
        return outDist + inDist - radius;
    }

    private static byte[] EncodePng(int width, int height, byte[] rgba)
    {
        using var ms = new MemoryStream();
        // PNG signature
        ms.Write([137, 80, 78, 71, 13, 10, 26, 10]);

        // IHDR
        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr[..4], width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.Slice(4, 4), height);
        ihdr[8] = 8;  // bit depth
        ihdr[9] = 6;  // RGBA
        ihdr[10] = 0; // deflate
        ihdr[11] = 0; // filter
        ihdr[12] = 0; // interlace
        WriteChunk(ms, "IHDR", ihdr);

        // IDAT (filter byte 0 per scanline + RGBA pixels)
        byte[] raw = new byte[height * (1 + width * 4)];
        int stride = width * 4;
        for (int y = 0; y < height; y++)
        {
            int dstRow = y * (1 + stride);
            raw[dstRow] = 0;
            Buffer.BlockCopy(rgba, y * stride, raw, dstRow + 1, stride);
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(raw, 0, raw.Length);
        }
        WriteChunk(ms, "IDAT", compressed.ToArray());

        // IEND
        WriteChunk(ms, "IEND", ReadOnlySpan<byte>.Empty);
        return ms.ToArray();
    }

    private static void WriteChunk(Stream output, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> lenBytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBytes, data.Length);
        output.Write(lenBytes);

        Span<byte> typeBytes = stackalloc byte[4];
        for (int i = 0; i < 4; i++)
        {
            typeBytes[i] = (byte)type[i];
        }
        output.Write(typeBytes);
        output.Write(data);

        uint crc = ComputeCrc32(typeBytes, data);
        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
        output.Write(crcBytes);
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> typeBytes, ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFF;
        crc = UpdateCrc(crc, typeBytes);
        crc = UpdateCrc(crc, data);
        return crc ^ 0xFFFFFFFF;
    }

    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int k = 0; k < 8; k++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }
        return crc;
    }
}
