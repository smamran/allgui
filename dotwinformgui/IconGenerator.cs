using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;

namespace DotWinFormGui;

/// <summary>
/// Generates a multi-resolution PNG-compressed Windows .ico (16, 32, 48, 256) matching
/// the calendar popup visual identity, and loads sized Icon handles at runtime.
/// </summary>
internal static class IconGenerator
{
    private static readonly int[] IconSizes = [16, 32, 48, 256];

    public static void GenerateIconFile(string outputPath)
    {
        string? directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        byte[] icoBytes = BuildIconBytes();
        File.WriteAllBytes(outputPath, icoBytes);
    }

    public static (Icon SmallIcon, Icon BigIcon) LoadWindowIcons()
    {
        byte[] icoBytes = LoadEmbeddedOrGeneratedIconBytes();

        using var smallStream = new MemoryStream(icoBytes, writable: false);
        using var bigStream = new MemoryStream(icoBytes, writable: false);

        var smallIcon = new Icon(smallStream, new Size(16, 16));
        var bigIcon = new Icon(bigStream, new Size(48, 48));
        return (smallIcon, bigIcon);
    }

    private static byte[] LoadEmbeddedOrGeneratedIconBytes()
    {
        Assembly assembly = typeof(IconGenerator).Assembly;
        string? resourceName = assembly
            .GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("dotwinformgui.ico", StringComparison.OrdinalIgnoreCase));

        if (resourceName is not null)
        {
            using Stream? stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is not null)
            {
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                return ms.ToArray();
            }
        }

        string diskPath = Path.Combine(AppContext.BaseDirectory, "Assets", "dotwinformgui.ico");
        if (File.Exists(diskPath))
        {
            return File.ReadAllBytes(diskPath);
        }

        return BuildIconBytes();
    }

    public static byte[] BuildIconBytes()
    {
        var pngFrames = new List<(int Size, byte[] Data)>(IconSizes.Length);
        foreach (int size in IconSizes)
        {
            using Bitmap bmp = RenderIconFrame(size);
            using var pngStream = new MemoryStream();
            bmp.Save(pngStream, ImageFormat.Png);
            pngFrames.Add((size, pngStream.ToArray()));
        }

        using var outStream = new MemoryStream();
        using var writer = new BinaryWriter(outStream);

        // ICONDIR header
        writer.Write((ushort)0); // Reserved
        writer.Write((ushort)1); // Type: Icon
        writer.Write((ushort)pngFrames.Count);

        int offset = 6 + pngFrames.Count * 16;
        foreach ((int size, byte[] data) in pngFrames)
        {
            byte dim = size >= 256 ? (byte)0 : (byte)size;
            writer.Write(dim);              // bWidth
            writer.Write(dim);              // bHeight
            writer.Write((byte)0);          // bColorCount
            writer.Write((byte)0);          // bReserved
            writer.Write((ushort)1);        // wPlanes
            writer.Write((ushort)32);       // wBitCount
            writer.Write((uint)data.Length);// dwBytesInRes
            writer.Write((uint)offset);     // dwImageOffset
            offset += data.Length;
        }

        foreach ((_, byte[] data) in pngFrames)
        {
            writer.Write(data);
        }

        writer.Flush();
        return outStream.ToArray();
    }

    private static Bitmap RenderIconFrame(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;

        float s = size;
        float padX = s * 0.13f;
        float cardTop = s * 0.14f;
        float cardWidth = s - 2f * padX;
        float cardHeight = s * 0.74f;
        float cornerRadius = Math.Max(1.6f, s * 0.085f);

        var cardRect = new RectangleF(padX, cardTop, cardWidth, cardHeight);
        float headerHeight = cardHeight * 0.25f;
        var headerRect = new RectangleF(cardRect.Left, cardRect.Top, cardRect.Width, headerHeight);
        var bodyRect = new RectangleF(cardRect.Left, headerRect.Bottom, cardRect.Width, cardRect.Height - headerHeight);

        // Soft drop shadow on larger frames
        if (size >= 32)
        {
            var shadowRect = new RectangleF(
                cardRect.Left - s * 0.02f,
                cardRect.Top + s * 0.03f,
                cardRect.Width + s * 0.04f,
                cardRect.Height + s * 0.03f);
            using GraphicsPath shadowPath = CalendarPopupTheme.CreateRoundedRectPath(shadowRect, cornerRadius * 1.15f);
            using var shadowBrush = new SolidBrush(Color.FromArgb(75, 0, 0, 0));
            g.FillPath(shadowBrush, shadowPath);
        }

        // Main dark body
        using (GraphicsPath bodyPath = CalendarPopupTheme.CreateBottomRoundedRectPath(bodyRect, cornerRadius))
        using (var bodyBrush = new LinearGradientBrush(
            bodyRect,
            CalendarPopupTheme.BodyTopColor,
            CalendarPopupTheme.BodyBottomColor,
            LinearGradientMode.Vertical))
        {
            bodyBrush.WrapMode = WrapMode.TileFlipXY;
            g.FillPath(bodyBrush, bodyPath);
        }

        // Top red header
        using (GraphicsPath headerPath = CalendarPopupTheme.CreateTopRoundedRectPath(headerRect, cornerRadius))
        using (var headerBrush = new LinearGradientBrush(
            headerRect,
            CalendarPopupTheme.HeaderTopColor,
            CalendarPopupTheme.HeaderBottomColor,
            LinearGradientMode.Vertical))
        {
            headerBrush.WrapMode = WrapMode.TileFlipXY;
            headerBrush.InterpolationColors = new ColorBlend
            {
                Positions = [0.00f, 0.55f, 1.00f],
                Colors =
                [
                    CalendarPopupTheme.HeaderTopColor,
                    CalendarPopupTheme.HeaderMidColor,
                    CalendarPopupTheme.HeaderBottomColor
                ]
            };
            g.FillPath(headerBrush, headerPath);
        }

        // Crisp subtle card border
        using (GraphicsPath cardBorderPath = CalendarPopupTheme.CreateRoundedRectPath(cardRect, cornerRadius))
        using (var borderPen = new Pen(Color.FromArgb(45, 255, 255, 255), Math.Max(0.8f, s * 0.015f)))
        {
            g.DrawPath(borderPen, cardBorderPath);
        }

        // Metallic silver rings at top (2 rings at 16px for crisp readability, 4 rings at 32+px)
        int ringCount = size <= 16 ? 2 : 4;
        float ringInset = cardWidth * (ringCount == 2 ? 0.28f : 0.17f);
        float ringSpan = cardWidth - 2f * ringInset;
        float ringW = Math.Max(2.0f, s * (ringCount == 2 ? 0.11f : 0.055f));
        float ringTop = s * 0.04f;
        float ringBottom = cardTop + headerHeight * 0.52f;
        float ringH = ringBottom - ringTop;

        for (int i = 0; i < ringCount; i++)
        {
            float cx = cardRect.Left + ringInset + (ringCount == 1 ? 0f : i * (ringSpan / (ringCount - 1)));
            if (size >= 32)
            {
                float holeR = ringW * 0.85f;
                float holeY = cardTop + headerHeight * 0.44f;
                using var holeBrush = new SolidBrush(Color.FromArgb(180, 16, 5, 6));
                g.FillEllipse(holeBrush, cx - holeR, holeY - holeR, holeR * 2f, holeR * 2f);
            }

            var ringRect = new RectangleF(cx - ringW / 2f, ringTop, ringW, ringH);
            using GraphicsPath ringPath = CalendarPopupTheme.CreateRoundedRectPath(ringRect, ringW / 2f);
            using var ringBrush = new LinearGradientBrush(
                ringRect,
                Color.FromArgb(0x57, 0x5D, 0x66),
                Color.FromArgb(0x3B, 0x40, 0x48),
                LinearGradientMode.Horizontal);
            ringBrush.WrapMode = WrapMode.TileFlipXY;
            ringBrush.InterpolationColors = new ColorBlend
            {
                Positions = [0.00f, 0.35f, 0.70f, 1.00f],
                Colors =
                [
                    Color.FromArgb(0x6C, 0x73, 0x7D),
                    Color.FromArgb(0xF4, 0xF7, 0xFA),
                    Color.FromArgb(0x8E, 0x96, 0xA0),
                    Color.FromArgb(0x3B, 0x40, 0x48)
                ]
            };
            g.FillPath(ringBrush, ringPath);

            if (size >= 32)
            {
                using var ringContour = new Pen(Color.FromArgb(140, 18, 20, 24), Math.Max(0.75f, s * 0.01f));
                g.DrawPath(ringContour, ringPath);
            }
        }

        // Bottom overlapping golden-yellow pill accent
        float pillW = cardWidth * 0.54f;
        float pillH = Math.Max(3.2f, s * 0.145f);
        var pillRect = new RectangleF(
            cardRect.Left + (cardRect.Width - pillW) / 2f,
            cardRect.Bottom - pillH * 0.52f,
            pillW,
            pillH);

        using (GraphicsPath pillPath = CalendarPopupTheme.CreateRoundedRectPath(pillRect, pillH / 2f))
        using (var pillBrush = new LinearGradientBrush(
            pillRect,
            CalendarPopupTheme.PillNormalTop,
            CalendarPopupTheme.PillNormalBottom,
            LinearGradientMode.Vertical))
        {
            pillBrush.WrapMode = WrapMode.TileFlipXY;
            pillBrush.InterpolationColors = new ColorBlend
            {
                Positions = [0.00f, 0.50f, 1.00f],
                Colors =
                [
                    CalendarPopupTheme.PillNormalTop,
                    CalendarPopupTheme.PillNormalMid,
                    CalendarPopupTheme.PillNormalBottom
                ]
            };
            g.FillPath(pillBrush, pillPath);

            if (size >= 32)
            {
                using var pillBorder = new Pen(CalendarPopupTheme.PillOuterBorderColor, Math.Max(0.8f, s * 0.012f));
                g.DrawPath(pillBorder, pillPath);
            }
        }

        return bmp;
    }
}
