using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace Kunkun.Desktop;

internal sealed class DepartureLighting
{
    private const string BallTrack = "basketball";
    private const double FullCircle = Math.PI * 2;
    private static readonly Geometry StageClip = Freeze(new RectangleGeometry(new Rect(0, 0, 300, 270)));
    private static readonly Geometry Spark = Freeze(Geometry.Parse(
        "M 0,-1 C .12,-.19 .22,-.12 .67,0 C .22,.12 .12,.19 0,1 C -.12,.19 -.22,.12 -.67,0 C -.22,-.12 -.12,-.19 0,-1 Z"));
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly Settings _settings;
    private readonly Brush _halo;
    private readonly Brush _sheen;
    private readonly Brush _spark;
    private readonly Pen _trailGlow;
    private readonly Pen _orbitGlow;
    private readonly Pen _orbitColor;
    private readonly Pen _orbitCore;

    internal DepartureLighting(string jsonPath)
    {
        _settings = ReadSettings(jsonPath);
        var pink = ReadColor(_settings.Pink, Color.FromRgb(240, 79, 179));
        var highlight = ReadColor(_settings.Highlight, Color.FromRgb(255, 224, 246));
        _halo = Freeze(new RadialGradientBrush(new GradientStopCollection
        {
            new(WithAlpha(pink, 0), 0),
            new(WithAlpha(pink, 39), .38),
            new(WithAlpha(pink, 154), .58),
            new(WithAlpha(pink, 52), .76),
            new(WithAlpha(pink, 0), 1)
        }));
        _sheen = Freeze(new RadialGradientBrush(new GradientStopCollection
        {
            new(WithAlpha(pink, 0), 0),
            new(WithAlpha(pink, 0), .50),
            new(WithAlpha(highlight, 77), .88),
            new(WithAlpha(pink, 104), .96),
            new(WithAlpha(pink, 0), 1)
        }));
        _spark = Freeze(new SolidColorBrush(highlight));
        _trailGlow = Stroke(pink, 60, 7.5);
        _orbitGlow = Stroke(pink, 91, 5.2);
        _orbitColor = Stroke(pink, 245, 2.1);
        _orbitCore = Stroke(highlight, 255, 0.95);
    }

    internal void DrawBehind(DrawingContext context, double seconds, DanceClip clip) =>
        Draw(context, seconds, clip, inFront: false);

    internal void DrawFront(DrawingContext context, double seconds, DanceClip clip) =>
        Draw(context, seconds, clip, inFront: true);

    private void Draw(DrawingContext context, double seconds, DanceClip clip, bool inFront)
    {
        if (!_settings.Enabled || _settings.Intensity <= 0
            || seconds <= _settings.StartSeconds || seconds >= _settings.EndSeconds
            || !clip.TryGetStageTrack(BallTrack, seconds, out var ball))
        {
            return;
        }

        var center = CenterOf(ball);
        double radius = Math.Min(ball.Width, ball.Height) / 2;
        double envelope = Ease(seconds, _settings.StartSeconds, _settings.StartSeconds + .15)
            * (1 - Ease(seconds, _settings.EndSeconds - .23, _settings.EndSeconds));
        double opacity = _settings.Intensity * envelope * Ease(radius, .5, 8);
        if (opacity <= 0)
        {
            return;
        }

        context.PushClip(StageClip);
        context.PushOpacity(opacity);
        if (inFront)
        {
            context.DrawEllipse(_sheen, null, center, radius * 1.08, radius * 1.08);
        }
        else
        {
            context.DrawEllipse(_halo, null, center, radius * 1.62 + 8, radius * 1.62 + 8);
            DrawTrail(context, seconds, clip);
        }

        DrawOrbit(context, center, radius, seconds, inFront);
        if (inFront)
        {
            double closing = Ease(seconds, _settings.ShrinkStartSeconds, _settings.ShrinkStartSeconds + .18);
            context.PushOpacity(closing);
            DrawSpark(context, center, Math.Min(radius * .59, 11), seconds * 81);
            context.Pop();
        }
        context.Pop();
        context.Pop();
    }

    private void DrawTrail(DrawingContext context, double seconds, DanceClip clip)
    {
        double retention = 1 - Ease(seconds, _settings.RecallEndSeconds, _settings.RecallEndSeconds + .17);
        if (retention <= 0
            || !clip.TryGetStageTrack(BallTrack, seconds, out var newest)
            || !clip.TryGetStageTrack(BallTrack, Math.Max(_settings.StartSeconds, seconds - .27), out var oldest))
        {
            return;
        }

        var origin = CenterOf(oldest);
        var end = CenterOf(newest);
        var travel = end - origin;
        if (travel.LengthSquared < 16)
        {
            return;
        }

        var normal = new Vector(-travel.Y, travel.X);
        normal.Normalize();
        const int trailSegments = 9;
        double span = Math.Min(.27, seconds - _settings.StartSeconds);
        Point previous = origin;
        for (int index = 1; index <= trailSegments; index++)
        {
            double progress = index / (double)trailSegments;
            double age = span * (1 - progress);
            if (!clip.TryGetStageTrack(BallTrack, seconds - age, out var ball))
            {
                continue;
            }

            double curl = 10 * Math.Sin(progress * Math.PI) * Math.Sin(progress * FullCircle + seconds * 10);
            var point = CenterOf(ball) + curl * normal;
            context.PushOpacity(retention * progress * .92);
            context.DrawLine(_trailGlow, previous, point);
            context.DrawLine(_orbitColor, previous, point);
            context.DrawLine(_orbitCore, previous, point);
            if (index is 2 or 5 or 7)
            {
                DrawSpark(context, point + (6 + index % 4) * normal, 1.5 + progress, seconds * 145 + index * 8);
            }
            context.Pop();
            previous = point;
        }
    }

    private void DrawOrbit(DrawingContext context, Point center, double radius, double seconds, bool inFront)
    {
        double start = inFront ? 0 : Math.PI;
        double tilt = .30 + Math.Sin(seconds * 3.8) * .31;
        double speed = 9.4 + 3.5 * Ease(seconds, _settings.ShrinkStartSeconds, _settings.EndSeconds);
        double rotation = (seconds - _settings.StartSeconds) * speed;
        double width = radius * 1.24 + Math.Min(radius * .23, 6.5);
        double depth = radius * .54;

        for (int band = 0; band < 2; band++)
        {
            double bandTilt = band == 0 ? tilt : -.47 - tilt * .4;
            double phase = (rotation * (band == 0 ? 1 : -.74) + band * 1.6) % Math.PI;
            if (phase < 0)
                phase += Math.PI;

            const int segments = 17;
            var arc = new StreamGeometry();
            using (StreamGeometryContext path = arc.Open())
            {
                bool continuing = false;
                for (int step = 0; step <= segments; step++)
                {
                    double fraction = step / (double)segments;
                    double angle = start + Math.PI * fraction;
                    if (Math.Cos(2 * angle - 2 * phase) < -.62)
                    {
                        continuing = false;
                        continue;
                    }
                    var point = OrbitPoint(center, angle, bandTilt, width + band * radius * .11,
                        depth + band * radius * .15);
                    if (continuing)
                    {
                        path.LineTo(point, true, true);
                    }
                    else
                    {
                        path.BeginFigure(point, false, false);
                        continuing = true;
                    }
                }
            }
            context.PushOpacity(band == 0 ? 1 : .58);
            context.DrawGeometry(null, _orbitGlow, arc);
            context.DrawGeometry(null, _orbitColor, arc);
            context.DrawGeometry(null, _orbitCore, arc);
            context.Pop();
        }

        for (int index = 0; index < 6; index++)
        {
            double angle = (rotation * .63 + index * FullCircle / 6) % FullCircle;
            if ((angle < Math.PI) != inFront)
                continue;
            double size = Math.Min(radius * .16, 3.6) * (.72 + .28 * Math.Sin(angle + seconds * 5));
            var point = OrbitPoint(center, angle, tilt, width * 1.12, depth * 1.45);
            DrawSpark(context, point, size, 37 * seconds + 24 * index);
        }
    }

    private void DrawSpark(DrawingContext context, Point center, double size, double angle)
    {
        var transform = Matrix.Identity;
        transform.Scale(size, size);
        transform.Rotate(angle);
        transform.Translate(center.X, center.Y);
        context.PushTransform(new MatrixTransform(transform));
        context.DrawGeometry(_spark, null, Spark);
        context.Pop();
    }

    private static Point CenterOf(Rect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

    private static Point OrbitPoint(Point center, double angle, double tilt, double width, double depth)
    {
        double x = Math.Cos(angle) * width;
        double y = Math.Sin(angle) * depth;
        return center + new Vector(x * Math.Cos(tilt) - y * Math.Sin(tilt), x * Math.Sin(tilt) + y * Math.Cos(tilt));
    }

    private static double Ease(double value, double start, double end)
    {
        double t = Math.Clamp((value - start) / (end - start), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static Settings ReadSettings(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var settings = JsonSerializer.Deserialize<Settings>(stream, JsonOptions) ?? new Settings();
            double start = Math.Clamp(settings.StartSeconds, 0, 60);
            double recallEnd = Math.Clamp(settings.RecallEndSeconds, start + .1, start + 60);
            double shrink = Math.Clamp(settings.ShrinkStartSeconds, recallEnd + .1, recallEnd + 60);
            return settings with
            {
                StartSeconds = start,
                RecallEndSeconds = recallEnd,
                ShrinkStartSeconds = shrink,
                EndSeconds = Math.Clamp(settings.EndSeconds, shrink + .24, shrink + 60),
                Intensity = Math.Clamp(settings.Intensity, 0, 1)
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Settings();
        }
    }

    private static Color ReadColor(string value, Color fallback) =>
        value is { Length: 7 } && value[0] == '#'
        && uint.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb)
            ? Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
            : fallback;

    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static Pen Stroke(Color color, byte alpha, double width) => Freeze(new Pen(
        Freeze(new SolidColorBrush(WithAlpha(color, alpha))), width)
    {
        StartLineCap = PenLineCap.Round,
        EndLineCap = PenLineCap.Round,
        LineJoin = PenLineJoin.Round
    });

    private static T Freeze<T>(T value) where T : Freezable
    {
        value.Freeze();
        return value;
    }

    private sealed record Settings
    {
        public bool Enabled { get; init; } = true;
        public double Intensity { get; init; } = .92;
        public string Pink { get; init; } = "#F04FB3";
        public string Highlight { get; init; } = "#FFE0F6";
        public double StartSeconds { get; init; } = 1.75;
        public double RecallEndSeconds { get; init; } = 2.66;
        public double ShrinkStartSeconds { get; init; } = 3.64;
        public double EndSeconds { get; init; } = 4.25;
    }
}
