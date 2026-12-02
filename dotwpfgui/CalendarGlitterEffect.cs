using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DotWpfGui;

/// <summary>
/// Renders the 60 fps golden glitter burst, shimmer sweep, and pulsing amber glow
/// centered on today's date cell, smoothly fading out over <see cref="CalendarPopupTheme.GlitterDuration"/>.
/// Uses pre-frozen geometries/brushes and a pre-baked radial glow sprite to avoid per-frame allocations.
/// </summary>
internal sealed class CalendarGlitterEffect
{
    private readonly struct GlitterParticle
    {
        public double Angle { get; init; }
        public double StartRadius { get; init; }
        public double RadialSpeed { get; init; }
        public double UpwardDrift { get; init; }
        public double MaxRadius { get; init; }
        public double TwinkleFreq { get; init; }
        public double TwinklePhase { get; init; }
        public double BaseRotation { get; init; }
        public double SpinSpeed { get; init; }
        public int ColorIndex { get; init; }
    }

    private const int ParticleCount = 24;
    private const int GlowSpriteSize = 128;
    private const int AlphaSteps = 32;

    private static readonly Brush[,] QuantizedPaletteBrushes = CreateQuantizedPaletteBrushes();
    private static readonly Pen[] QuantizedHaloPens = CreateQuantizedHaloPens();

    private static readonly Brush ShimmerGradientBrush = CreateFrozenShimmerBrush();
    private static readonly ImageSource GlowSprite = CreateGlowSprite();
    private static readonly StreamGeometry UnitStarGeometry = CreateUnitFourPointStarGeometry();

    private readonly GlitterParticle[] _particles = new GlitterParticle[ParticleCount];
    private readonly Random _random = new();

    private Rect _cachedShimmerCellRect = Rect.Empty;
    private RectangleGeometry? _cachedShimmerClip;

    public void Reset()
    {
        for (int i = 0; i < ParticleCount; i++)
        {
            double baseAngle = (2.0 * Math.PI * i) / ParticleCount;
            double angleJitter = (_random.NextDouble() - 0.5) * 0.42;

            _particles[i] = new GlitterParticle
            {
                Angle = baseAngle + angleJitter,
                StartRadius = 8.0 + _random.NextDouble() * 18.0,
                RadialSpeed = 12.0 + _random.NextDouble() * 24.0,
                UpwardDrift = 6.0 + _random.NextDouble() * 10.0,
                MaxRadius = 3.2 + _random.NextDouble() * 5.8,
                TwinkleFreq = 7.0 + _random.NextDouble() * 8.0,
                TwinklePhase = _random.NextDouble() * Math.PI * 2.0,
                BaseRotation = _random.NextDouble() * Math.PI * 0.5,
                SpinSpeed = (_random.NextDouble() - 0.5) * 1.4,
                ColorIndex = i % 3
            };
        }
    }

    public void RenderBackGlow(DrawingContext dc, Rect cellRect, double progress)
    {
        double fadeOut = Math.Pow(Math.Clamp(1.0 - progress, 0.0, 1.0), 1.35);
        if (fadeOut <= 0.002)
        {
            return;
        }

        double cx = cellRect.Left + cellRect.Width * 0.5;
        double cy = cellRect.Top + cellRect.Height * 0.5;
        double pulse = 0.78 + 0.22 * Math.Sin(progress * Math.PI * 5.0);
        double glowAlpha = Math.Clamp((105.0 / 255.0) * fadeOut * pulse, 0.0, 1.0);

        double glowRadius = 46.0 + 18.0 * progress;
        if (glowAlpha > 0.004)
        {
            dc.PushOpacity(glowAlpha);
            dc.DrawImage(
                GlowSprite,
                new Rect(cx - glowRadius, cy - glowRadius, glowRadius * 2.0, glowRadius * 2.0));
            dc.Pop();
        }

        // Expanding golden halo ring around today's cell during the initial burst
        if (progress < 0.6)
        {
            double ringT = progress / 0.6;
            double ringFade = Math.Pow(1.0 - ringT, 1.8);
            int step = Math.Clamp((int)Math.Round(((175.0 / 255.0) * ringFade) * (AlphaSteps - 1)), 0, AlphaSteps - 1);
            if (step > 0)
            {
                double expand = 2.0 + 16.0 * (1.0 - Math.Pow(1.0 - ringT, 2.0));
                var haloRect = new Rect(
                    cellRect.Left - expand,
                    cellRect.Top - expand,
                    cellRect.Width + expand * 2.0,
                    cellRect.Height + expand * 2.0);
                double haloRadius = CalendarPopupTheme.DayPillCornerRadius + expand * 0.65;
                dc.DrawRoundedRectangle(null, QuantizedHaloPens[step], haloRect, haloRadius, haloRadius);
            }
        }
    }

    public void RenderCellShimmer(DrawingContext dc, Rect cellRect, double progress)
    {
        if (progress >= 0.75)
        {
            return;
        }

        double sweepT = progress / 0.75;
        double fade = Math.Sin(sweepT * Math.PI) * (1.0 - sweepT * 0.35);
        double opacity = Math.Clamp((115.0 / 255.0) * fade, 0.0, 1.0);
        if (opacity <= 0.004)
        {
            return;
        }

        if (_cachedShimmerClip is null || _cachedShimmerCellRect != cellRect)
        {
            _cachedShimmerCellRect = cellRect;
            _cachedShimmerClip = Freeze(new RectangleGeometry(
                cellRect,
                CalendarPopupTheme.DayPillCornerRadius,
                CalendarPopupTheme.DayPillCornerRadius));
        }

        double bandWidth = cellRect.Width * 0.64;
        double bandX = (cellRect.Left - bandWidth) + sweepT * (cellRect.Width + bandWidth);
        var bandRect = new Rect(bandX, cellRect.Top, bandWidth, cellRect.Height);

        dc.PushClip(_cachedShimmerClip);
        dc.PushOpacity(opacity);
        dc.DrawRectangle(ShimmerGradientBrush, null, bandRect);
        dc.Pop();
        dc.Pop();
    }

    public void RenderSparkles(DrawingContext dc, Rect cellRect, double elapsedSeconds, double progress)
    {
        double fadeOut = Math.Pow(Math.Clamp(1.0 - progress, 0.0, 1.0), 1.5);
        if (fadeOut <= 0.002)
        {
            return;
        }

        double appear = Math.Clamp(elapsedSeconds / 0.10, 0.0, 1.0);
        double cx = cellRect.Left + cellRect.Width * 0.5;
        double cy = cellRect.Top + cellRect.Height * 0.5;

        for (int i = 0; i < ParticleCount; i++)
        {
            GlitterParticle p = _particles[i];

            double twinkleWave = 0.5 + 0.5 * Math.Sin(p.TwinklePhase + elapsedSeconds * p.TwinkleFreq);
            double twinkle = 0.30 + 0.70 * twinkleWave;
            double alpha = (245.0 / 255.0) * appear * fadeOut * twinkle;
            int step = Math.Clamp((int)Math.Round(alpha * (AlphaSteps - 1)), 0, AlphaSteps - 1);
            if (step == 0)
            {
                continue;
            }

            double distance = p.StartRadius + p.RadialSpeed * elapsedSeconds * (1.0 - 0.32 * progress);
            double px = cx + Math.Cos(p.Angle) * distance;
            double py = cy + Math.Sin(p.Angle) * distance - p.UpwardDrift * elapsedSeconds;

            double outerR = p.MaxRadius * (0.55 + 0.45 * twinkleWave) * (0.68 + 0.32 * (1.0 - progress * 0.5));
            double rotation = p.BaseRotation + p.SpinSpeed * elapsedSeconds;
            double cos = Math.Cos(rotation) * outerR;
            double sin = Math.Sin(rotation) * outerR;

            var xform = new MatrixTransform(cos, sin, -sin, cos, px, py);
            xform.Freeze();

            dc.PushTransform(xform);
            dc.DrawGeometry(QuantizedPaletteBrushes[p.ColorIndex, step], null, UnitStarGeometry);

            if (outerR >= 5.2)
            {
                int coreStep = Math.Max(1, (int)Math.Round(step * 0.85));
                dc.DrawEllipse(QuantizedPaletteBrushes[0, coreStep], null, default, 0.18, 0.18);
            }

            dc.Pop();
        }
    }

    private static Brush[,] CreateQuantizedPaletteBrushes()
    {
        Color[] palette =
        [
            CalendarPopupTheme.TodayCreamWhiteColor,
            CalendarPopupTheme.TodayBrightGoldColor,
            CalendarPopupTheme.TodayAccentColor
        ];
        var result = new Brush[palette.Length, AlphaSteps];
        for (int c = 0; c < palette.Length; c++)
        {
            for (int s = 0; s < AlphaSteps; s++)
            {
                byte a = (byte)Math.Round((s / (double)(AlphaSteps - 1)) * 255.0);
                result[c, s] = Freeze(new SolidColorBrush(WithAlpha(palette[c], a)));
            }
        }
        return result;
    }

    private static Pen[] CreateQuantizedHaloPens()
    {
        var result = new Pen[AlphaSteps];
        for (int s = 0; s < AlphaSteps; s++)
        {
            byte a = (byte)Math.Round((s / (double)(AlphaSteps - 1)) * 255.0);
            result[s] = Freeze(new Pen(
                Freeze(new SolidColorBrush(WithAlpha(CalendarPopupTheme.TodayBrightGoldColor, a))),
                1.5));
        }
        return result;
    }

    private static Brush CreateFrozenShimmerBrush()
    {
        return Freeze(new LinearGradientBrush(
            new GradientStopCollection
            {
                new(WithAlpha(CalendarPopupTheme.TodayCreamWhiteColor, 0), 0.00),
                new(CalendarPopupTheme.TodayCreamWhiteColor, 0.50),
                new(WithAlpha(CalendarPopupTheme.TodayBrightGoldColor, 165), 0.70),
                new(WithAlpha(CalendarPopupTheme.TodayBrightGoldColor, 0), 1.00)
            },
            new Point(0.0, 0.2),
            new Point(1.0, 0.8)));
    }

    private static ImageSource CreateGlowSprite()
    {
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            var glowBrush = Freeze(new RadialGradientBrush(
                new GradientStopCollection
                {
                    new(CalendarPopupTheme.TodayBrightGoldColor, 0.00),
                    new(WithAlpha(CalendarPopupTheme.TodayAccentColor, 117), 0.52),
                    new(WithAlpha(CalendarPopupTheme.TodayAccentColor, 0), 1.00)
                }));
            double half = GlowSpriteSize * 0.5;
            dc.DrawEllipse(glowBrush, null, new Point(half, half), half, half);
        }

        var rtb = new RenderTargetBitmap(GlowSpriteSize, GlowSpriteSize, 96.0, 96.0, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        return rtb;
    }

    private static StreamGeometry CreateUnitFourPointStarGeometry()
    {
        const double outerRadius = 1.0;
        const double innerRadius = 0.22;
        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            for (int i = 0; i < 8; i++)
            {
                double angle = i * (Math.PI * 0.25);
                double r = (i & 1) == 0 ? outerRadius : innerRadius;
                var pt = new Point(Math.Cos(angle) * r, Math.Sin(angle) * r);
                if (i == 0)
                {
                    ctx.BeginFigure(pt, true, true);
                }
                else
                {
                    ctx.LineTo(pt, true, false);
                }
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        if (freezable.CanFreeze)
        {
            freezable.Freeze();
        }
        return freezable;
    }

    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}
