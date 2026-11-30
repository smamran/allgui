using System.Windows;
using System.Windows.Media;

namespace DotWpfGui;

/// <summary>
/// Renders the 60 fps golden glitter burst, shimmer sweep, and pulsing amber glow
/// centered on today's date cell, smoothly fading out over <see cref="CalendarPopupTheme.GlitterDuration"/>.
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
        public Color BaseColor { get; init; }
    }

    private const int ParticleCount = 24;
    private readonly GlitterParticle[] _particles = new GlitterParticle[ParticleCount];
    private readonly Random _random = new();

    public void Reset()
    {
        Color[] palette =
        [
            CalendarPopupTheme.TodayCreamWhiteColor,
            CalendarPopupTheme.TodayBrightGoldColor,
            CalendarPopupTheme.TodayAccentColor
        ];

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
                BaseColor = palette[i % palette.Length]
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
        double glowAlpha = fadeOut * pulse;

        double glowRadius = 46.0 + 18.0 * progress;
        byte centerAlpha = (byte)Math.Round(105.0 * glowAlpha);
        byte midAlpha = (byte)Math.Round(48.0 * glowAlpha);

        if (centerAlpha > 0)
        {
            var glowBrush = new RadialGradientBrush(
                new GradientStopCollection
                {
                    new(WithAlpha(CalendarPopupTheme.TodayBrightGoldColor, centerAlpha), 0.00),
                    new(WithAlpha(CalendarPopupTheme.TodayAccentColor, midAlpha), 0.52),
                    new(WithAlpha(CalendarPopupTheme.TodayAccentColor, 0), 1.00)
                });
            glowBrush.Freeze();
            dc.DrawEllipse(glowBrush, null, new Point(cx, cy), glowRadius, glowRadius);
        }

        // Expanding golden halo ring around today's cell during the initial burst
        if (progress < 0.6)
        {
            double ringT = progress / 0.6;
            double ringFade = Math.Pow(1.0 - ringT, 1.8);
            byte ringAlpha = (byte)Math.Round(175.0 * ringFade);
            if (ringAlpha > 0)
            {
                double expand = 2.0 + 16.0 * (1.0 - Math.Pow(1.0 - ringT, 2.0));
                var haloRect = new Rect(
                    cellRect.Left - expand,
                    cellRect.Top - expand,
                    cellRect.Width + expand * 2.0,
                    cellRect.Height + expand * 2.0);
                double haloRadius = CalendarPopupTheme.DayPillCornerRadius + expand * 0.65;
                var haloBrush = new SolidColorBrush(WithAlpha(CalendarPopupTheme.TodayBrightGoldColor, ringAlpha));
                haloBrush.Freeze();
                var haloPen = new Pen(haloBrush, 1.8 - 0.8 * ringT);
                haloPen.Freeze();
                dc.DrawRoundedRectangle(null, haloPen, haloRect, haloRadius, haloRadius);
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
        byte peakAlpha = (byte)Math.Round(115.0 * fade);
        if (peakAlpha == 0)
        {
            return;
        }

        var clipGeom = new RectangleGeometry(
            cellRect,
            CalendarPopupTheme.DayPillCornerRadius,
            CalendarPopupTheme.DayPillCornerRadius);
        clipGeom.Freeze();

        double bandX = -0.35 + sweepT * 1.70;
        var shimmerBrush = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(WithAlpha(CalendarPopupTheme.TodayCreamWhiteColor, 0), Math.Clamp(bandX - 0.30, 0.0, 1.0)),
                new(WithAlpha(CalendarPopupTheme.TodayCreamWhiteColor, peakAlpha), Math.Clamp(bandX, 0.0, 1.0)),
                new(WithAlpha(CalendarPopupTheme.TodayBrightGoldColor, (byte)(peakAlpha * 0.65)), Math.Clamp(bandX + 0.14, 0.0, 1.0)),
                new(WithAlpha(CalendarPopupTheme.TodayBrightGoldColor, 0), Math.Clamp(bandX + 0.34, 0.0, 1.0))
            },
            new Point(0.0, 0.2),
            new Point(1.0, 0.8));
        shimmerBrush.Freeze();

        dc.PushClip(clipGeom);
        dc.DrawRectangle(shimmerBrush, null, cellRect);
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
            double alphaFactor = appear * fadeOut * twinkle;
            byte alpha = (byte)Math.Round(245.0 * alphaFactor);
            if (alpha < 3)
            {
                continue;
            }

            double distance = p.StartRadius + p.RadialSpeed * elapsedSeconds * (1.0 - 0.32 * progress);
            double px = cx + Math.Cos(p.Angle) * distance;
            double py = cy + Math.Sin(p.Angle) * distance - p.UpwardDrift * elapsedSeconds;

            double outerR = p.MaxRadius * (0.55 + 0.45 * twinkleWave) * (0.68 + 0.32 * (1.0 - progress * 0.5));
            double innerR = outerR * 0.22;
            double rotation = p.BaseRotation + p.SpinSpeed * elapsedSeconds;

            Geometry starGeom = CreateFourPointStarGeometry(px, py, outerR, innerR, rotation);
            var starBrush = new SolidColorBrush(WithAlpha(p.BaseColor, alpha));
            starBrush.Freeze();
            dc.DrawGeometry(starBrush, null, starGeom);

            if (outerR >= 5.2)
            {
                byte coreAlpha = (byte)Math.Round(alpha * 0.85);
                var coreBrush = new SolidColorBrush(WithAlpha(CalendarPopupTheme.TodayCreamWhiteColor, coreAlpha));
                coreBrush.Freeze();
                dc.DrawEllipse(coreBrush, null, new Point(px, py), outerR * 0.18, outerR * 0.18);
            }
        }
    }

    private static StreamGeometry CreateFourPointStarGeometry(
        double cx,
        double cy,
        double outerRadius,
        double innerRadius,
        double rotation)
    {
        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            for (int i = 0; i < 8; i++)
            {
                double angle = rotation + i * (Math.PI * 0.25);
                double r = (i & 1) == 0 ? outerRadius : innerRadius;
                var pt = new Point(cx + Math.Cos(angle) * r, cy + Math.Sin(angle) * r);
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

    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}
