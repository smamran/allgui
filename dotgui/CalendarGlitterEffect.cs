using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DotGui
{
    /// <summary>
    /// Renders a smooth ~1.8s golden glitter burst (pulsing amber glow, diagonal shimmer sweep,
    /// and twinkling 4-point star sparkles) centered on today's calendar cell.
    /// </summary>
    internal sealed class CalendarGlitterEffect
    {
        private struct SparkleParticle
        {
            public float BaseOffsetX;
            public float BaseOffsetY;
            public float VelocityX;
            public float VelocityY;
            public float MaxSize;
            public float Phase;
            public float TwinkleSpeed;
            public float RotationDeg;
            public float RotationSpeedDeg;
            public float DelayFraction;
            public Color BaseColor;
        }

        private readonly Stopwatch _stopwatch = new Stopwatch();
        private readonly SparkleParticle[] _particles;
        private RectangleF _targetPillRect;
        private bool _isActive;

        public CalendarGlitterEffect()
        {
            _particles = CreateParticles();
        }

        public bool IsActive => _isActive;

        /// <summary>
        /// Starts or restarts the glitter animation centered on the given cell pill rectangle.
        /// </summary>
        public void Start(RectangleF targetPillRect)
        {
            _targetPillRect = targetPillRect;
            _isActive = true;
            _stopwatch.Restart();
        }

        /// <summary>
        /// Stops any active glitter animation immediately.
        /// </summary>
        public void Stop()
        {
            _isActive = false;
            _stopwatch.Stop();
        }

        /// <summary>
        /// Advances the animation clock. Returns false once the ~1.8s fade-out completes.
        /// </summary>
        public bool Update()
        {
            if (!_isActive) return false;

            if (_stopwatch.Elapsed.TotalMilliseconds >= CalendarPopupTheme.GlitterDurationMs)
            {
                _isActive = false;
                _stopwatch.Stop();
                return false;
            }

            return true;
        }

        /// <summary>
        /// Paints the pulsing amber glow and diagonal shimmer sweep behind/around the cell text.
        /// </summary>
        public void PaintGlowAndShimmer(Graphics g)
        {
            if (!_isActive) return;

            double elapsedMs = _stopwatch.Elapsed.TotalMilliseconds;
            float progress = Clamp01((float)(elapsedMs / CalendarPopupTheme.GlitterDurationMs));
            if (progress >= 1f) return;

            float masterAlpha = ComputeMasterAlpha(progress);
            float cx = _targetPillRect.Left + _targetPillRect.Width * 0.5f;
            float cy = _targetPillRect.Top + _targetPillRect.Height * 0.5f;

            // 1. Soft pulsing amber radial glow
            float pulse = 0.78f + 0.22f * (float)Math.Sin(elapsedMs * 0.014);
            float glowRadius = 38f + 4f * (float)Math.Sin(elapsedMs * 0.009);
            var glowRect = new RectangleF(cx - glowRadius, cy - glowRadius, glowRadius * 2f, glowRadius * 2f);

            using (var glowPath = new GraphicsPath())
            {
                glowPath.AddEllipse(glowRect);
                using (var glowBrush = new PathGradientBrush(glowPath))
                {
                    glowBrush.CenterPoint = new PointF(cx, cy);
                    int centerAlpha = ClampByte(masterAlpha * pulse * 115f);
                    int midAlpha = ClampByte(masterAlpha * pulse * 64f);
                    glowBrush.InterpolationColors = new ColorBlend
                    {
                        Positions = new[] { 0.00f, 0.55f, 1.00f },
                        Colors = new[]
                        {
                            Color.FromArgb(0, CalendarPopupTheme.GlitterAmberColor),
                            Color.FromArgb(midAlpha, CalendarPopupTheme.GlitterBrightGoldColor),
                            Color.FromArgb(centerAlpha, CalendarPopupTheme.GlitterCreamColor)
                        }
                    };
                    g.FillPath(glowBrush, glowPath);
                }
            }

            // 2. Subtle golden shimmer sweep across today's pill
            if (progress < 0.62f)
            {
                float sweepNorm = progress / 0.62f;
                float sweepFade = (float)Math.Sin(sweepNorm * Math.PI);
                float bandCenter = -0.35f + 1.70f * sweepNorm;

                GraphicsState saved = g.Save();
                using (GraphicsPath pillPath = CalendarPopupTheme.CreateRoundedRectPath(
                    _targetPillRect,
                    CalendarPopupTheme.DayCellPillRadius))
                {
                    g.SetClip(pillPath);

                    float diagLen = _targetPillRect.Width * 1.45f;
                    var p0 = new PointF(_targetPillRect.Left - 8f, _targetPillRect.Top - 8f);
                    var p1 = new PointF(_targetPillRect.Left - 8f + diagLen, _targetPillRect.Top - 8f + diagLen);

                    float pLow = Math.Max(0.02f, Math.Min(0.96f, bandCenter - 0.22f));
                    float pMid = Math.Max(pLow + 0.01f, Math.Min(0.98f, bandCenter));
                    float pHigh = Math.Max(pMid + 0.01f, Math.Min(0.99f, bandCenter + 0.22f));

                    int shimmerAlpha = ClampByte(sweepFade * masterAlpha * 95f);
                    using (var shimmerBrush = new LinearGradientBrush(
                        p0,
                        p1,
                        Color.FromArgb(0, CalendarPopupTheme.GlitterCreamColor),
                        Color.FromArgb(0, CalendarPopupTheme.GlitterCreamColor)))
                    {
                        shimmerBrush.WrapMode = WrapMode.TileFlipXY;
                        shimmerBrush.InterpolationColors = new ColorBlend
                        {
                            Positions = new[] { 0.00f, pLow, pMid, pHigh, 1.00f },
                            Colors = new[]
                            {
                                Color.FromArgb(0, CalendarPopupTheme.GlitterBrightGoldColor),
                                Color.FromArgb(0, CalendarPopupTheme.GlitterBrightGoldColor),
                                Color.FromArgb(shimmerAlpha, CalendarPopupTheme.GlitterCreamColor),
                                Color.FromArgb(0, CalendarPopupTheme.GlitterBrightGoldColor),
                                Color.FromArgb(0, CalendarPopupTheme.GlitterBrightGoldColor)
                            }
                        };

                        g.FillPath(shimmerBrush, pillPath);
                    }
                }
                g.Restore(saved);
            }

            // 3. Pulsing luminous amber rim on today's pill
            int rimAlpha = ClampByte(masterAlpha * pulse * 210f);
            if (rimAlpha > 0)
            {
                using (GraphicsPath rimPath = CalendarPopupTheme.CreateRoundedRectPath(
                    _targetPillRect,
                    CalendarPopupTheme.DayCellPillRadius))
                using (var rimPen = new Pen(Color.FromArgb(rimAlpha, CalendarPopupTheme.GlitterBrightGoldColor), 2.0f))
                {
                    g.DrawPath(rimPen, rimPath);
                }
            }
        }

        /// <summary>
        /// Paints the twinkling 4-point star sparkles around today's cell.
        /// </summary>
        public void PaintSparkles(Graphics g)
        {
            if (!_isActive) return;

            double elapsedMs = _stopwatch.Elapsed.TotalMilliseconds;
            float progress = Clamp01((float)(elapsedMs / CalendarPopupTheme.GlitterDurationMs));
            if (progress >= 1f) return;

            float masterAlpha = ComputeMasterAlpha(progress);
            float cx = _targetPillRect.Left + _targetPillRect.Width * 0.5f;
            float cy = _targetPillRect.Top + _targetPillRect.Height * 0.5f;
            float elapsedSec = (float)(elapsedMs / 1000.0);

            for (int i = 0; i < _particles.Length; i++)
            {
                SparkleParticle p = _particles[i];
                if (progress < p.DelayFraction) continue;

                float localT = (progress - p.DelayFraction) / (1f - p.DelayFraction);
                float localEnvelope = (float)Math.Sin(Math.Min(1f, localT * 3.5f) * (Math.PI * 0.5)) * (1f - localT);
                float twinkle = 0.30f + 0.70f * (0.5f + 0.5f * (float)Math.Sin(elapsedSec * p.TwinkleSpeed + p.Phase));

                float alphaNorm = Clamp01(masterAlpha * localEnvelope * twinkle * 1.35f);
                int alpha = ClampByte(alphaNorm * 245f);
                if (alpha <= 2) continue;

                float px = cx + p.BaseOffsetX + p.VelocityX * elapsedSec;
                float py = cy + p.BaseOffsetY + p.VelocityY * elapsedSec;
                float radius = p.MaxSize * (0.55f + 0.45f * twinkle);
                float angleDeg = p.RotationDeg + p.RotationSpeedDeg * elapsedSec;

                DrawFourPointStar(g, px, py, radius, angleDeg, p.BaseColor, alpha);
            }
        }

        private static void DrawFourPointStar(
            Graphics g,
            float cx,
            float cy,
            float radius,
            float angleDeg,
            Color color,
            int alpha)
        {
            float inner = radius * 0.24f;
            double rad = angleDeg * (Math.PI / 180.0);
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);

            var pts = new PointF[8];
            for (int i = 0; i < 8; i++)
            {
                double theta = i * (Math.PI / 4.0);
                float r = (i % 2 == 0) ? radius : inner;
                float lx = (float)(Math.Cos(theta) * r);
                float ly = (float)(Math.Sin(theta) * r);
                pts[i] = new PointF(cx + lx * cos - ly * sin, cy + lx * sin + ly * cos);
            }

            using (var starPath = new GraphicsPath())
            {
                starPath.AddPolygon(pts);
                using (var starBrush = new SolidBrush(Color.FromArgb(alpha, color)))
                {
                    g.FillPath(starBrush, starPath);
                }
            }

            // Bright cream core dot
            float coreR = Math.Max(0.8f, radius * 0.22f);
            int coreAlpha = ClampByte(alpha * 0.95f);
            using (var coreBrush = new SolidBrush(Color.FromArgb(coreAlpha, CalendarPopupTheme.GlitterCreamColor)))
            {
                g.FillEllipse(coreBrush, cx - coreR, cy - coreR, coreR * 2f, coreR * 2f);
            }
        }

        private static float ComputeMasterAlpha(float progress)
        {
            if (progress <= 0f) return 0f;
            if (progress >= 1f) return 0f;

            // Fast 7% attack, smooth quadratic/cubic fade-out to 0 at 100%
            if (progress < 0.07f)
            {
                return progress / 0.07f;
            }

            float decay = (progress - 0.07f) / 0.93f;
            return (float)Math.Pow(1.0 - decay, 1.85);
        }

        private static SparkleParticle[] CreateParticles()
        {
            const int count = 22;
            var particles = new SparkleParticle[count];
            var rng = new Random(20260417);
            Color[] palette =
            {
                CalendarPopupTheme.GlitterCreamColor,
                CalendarPopupTheme.GlitterBrightGoldColor,
                CalendarPopupTheme.GlitterAmberColor
            };

            for (int i = 0; i < count; i++)
            {
                double angle = (i / (double)count) * Math.PI * 2.0 + (rng.NextDouble() - 0.5) * 0.28;
                float dist = 13f + (float)rng.NextDouble() * 14f;
                float speed = 5f + (float)rng.NextDouble() * 11f;

                particles[i] = new SparkleParticle
                {
                    BaseOffsetX = (float)Math.Cos(angle) * dist,
                    BaseOffsetY = (float)Math.Sin(angle) * dist,
                    VelocityX = (float)Math.Cos(angle) * speed,
                    VelocityY = (float)Math.Sin(angle) * speed - 4f, // gentle upward shimmer drift
                    MaxSize = 3.2f + (float)rng.NextDouble() * 4.2f,
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    TwinkleSpeed = 8f + (float)rng.NextDouble() * 11f,
                    RotationDeg = (float)(rng.NextDouble() * 45.0),
                    RotationSpeedDeg = (float)((rng.NextDouble() - 0.5) * 65.0),
                    DelayFraction = (i % 3) * 0.035f,
                    BaseColor = palette[i % palette.Length]
                };
            }

            return particles;
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }

        private static int ClampByte(float value)
        {
            if (value <= 0f) return 0;
            if (value >= 255f) return 255;
            return (int)Math.Round(value);
        }
    }
}
