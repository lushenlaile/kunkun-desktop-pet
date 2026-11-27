using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace Kunkun.Desktop;

internal sealed class DanceLighting
{
    private const double FloorY = 237;
    private const double FullCircle = Math.PI * 2;
    private static readonly Geometry OuterCone = CreateCone(1);
    private static readonly Geometry InnerCone = CreateCone(0.46);
    private static readonly Brush BeamEdges = CreateBeamEdges();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly Lamp[] _lamps = [];
    private readonly LampColor[] _palette = [];
    private readonly double _intensity;
    private readonly double _pulseSeconds;
    private readonly double _colorSeconds;
    private readonly double _blendSeconds;
    private readonly double _fadeSeconds;

    internal DanceLighting(string jsonPath)
    {
        try
        {
            using var file = File.OpenRead(jsonPath);
            var settings = JsonSerializer.Deserialize<LightingSettings>(file, JsonOptions);
            if (settings?.Enabled != true)
                return;

            _pulseSeconds = Limit(settings.PulseSeconds, 0.72, 0.45, 12);
            _colorSeconds = Limit(settings.ColorSeconds, 1.36, 0.65, 20);
            _blendSeconds = Limit(settings.BlendSeconds, 0.24, 0.12, _colorSeconds);
            _fadeSeconds = Limit(settings.FadeSeconds, 0.32, 0.14, 3);
            _intensity = Limit(settings.Intensity, 0.82, 0, 1);
            _palette = ReadPalette(settings.Palette);
            _lamps = (settings.Beams ?? []).OfType<LampSettings>().Take(5).Select(Lamp.FromSettings).ToArray();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or FormatException)
        {
            Trace.TraceWarning("Dance lighting disabled: {0}", error.Message);
        }
    }

    internal void Draw(DrawingContext context, double elapsedSeconds, double durationSeconds)
    {
        if (_palette.Length == 0 || _lamps.Length == 0 || elapsedSeconds <= 0 || elapsedSeconds >= durationSeconds)
            return;

        double envelope = Smooth(Math.Min(elapsedSeconds, durationSeconds - elapsedSeconds) / _fadeSeconds);
        for (int index = 0; index < _lamps.Length; index++)
        {
            Lamp lamp = _lamps[index];
            double swing = Math.Sin(FullCircle * (elapsedSeconds / lamp.SweepSeconds + lamp.Phase));
            var target = new Point(lamp.TargetX + lamp.Sweep * swing, FloorY);
            var vector = target - lamp.Source;
            var transform = new MatrixTransform(
                lamp.Width, 0,
                vector.X, vector.Y, lamp.Source.X, lamp.Source.Y);
            double phase = (elapsedSeconds + lamp.Phase * _colorSeconds) / _colorSeconds;
            double colorTime = (phase - Math.Floor(phase)) * _colorSeconds;
            int colorIndex = ((int)phase + 2 * index) % _palette.Length;
            double blend = Smooth((colorTime - _colorSeconds + _blendSeconds) / _blendSeconds);
            double pulse = 0.5 - 0.5 * Math.Cos(FullCircle * (elapsedSeconds / _pulseSeconds + lamp.Phase));
            double opacity = _intensity * lamp.Intensity * envelope * (0.38 + 0.62 * pulse);

            DrawLamp(context, _palette[colorIndex], lamp, target, transform, opacity * (1 - blend));
            if (blend > 0)
                DrawLamp(context, _palette[(colorIndex + 1) % _palette.Length], lamp, target, transform, opacity * blend);
        }
    }

    private static void DrawLamp(DrawingContext context, LampColor color, Lamp lamp, Point target,
        MatrixTransform transform, double opacity)
    {
        if (opacity <= 0)
            return;

        context.PushOpacity(opacity);
        context.DrawEllipse(color.Halo, null, target, lamp.Width * 1.19, 14);
        context.DrawEllipse(color.Halo, null, lamp.Source, 14, 12);
        context.PushTransform(transform);
        context.PushOpacityMask(BeamEdges);
        context.DrawGeometry(color.Outer, null, OuterCone);
        context.DrawGeometry(color.Inner, null, InnerCone);
        context.Pop();
        context.Pop();
        context.Pop();
    }

    private static Brush CreateBeamEdges()
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
        brush.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
        brush.GradientStops.Add(new GradientStop(Colors.White, 0.18));
        brush.GradientStops.Add(new GradientStop(Colors.White, 0.82));
        brush.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        brush.Freeze();
        return brush;
    }

    private static Geometry CreateCone(double width)
    {
        var cone = new StreamGeometry();
        using (StreamGeometryContext path = cone.Open())
        {
            path.BeginFigure(new Point(-0.035 * width, 0), true, true);
            path.QuadraticBezierTo(new Point(-0.22 * width, 0.48), new Point(-width, 1), true, false);
            path.QuadraticBezierTo(new Point(0, 1.06), new Point(width, 1), true, false);
            path.QuadraticBezierTo(new Point(0.22 * width, 0.48), new Point(0.035 * width, 0), true, false);
        }
        cone.Freeze();
        return cone;
    }

    private static LampColor[] ReadPalette(string?[]? palette)
    {
        if (palette is not { Length: > 0 and <= 12 })
            throw new FormatException("The spotlight palette must contain one to twelve #RRGGBB colors.");

        return palette.Select(value =>
        {
            if (value is not { Length: 7 } || value[0] != '#' ||
                !uint.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb))
                throw new FormatException("Spotlight colors must use #RRGGBB.");

            var color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            var halo = new RadialGradientBrush();
            halo.GradientStops.Add(Stop(color, 100, 0));
            halo.GradientStops.Add(Stop(color, 55, 0.44));
            halo.GradientStops.Add(Stop(color, 0, 1));
            halo.Freeze();
            return new LampColor(BeamGradient(color, 151, 65), BeamGradient(color, 81, 28), halo);
        }).ToArray();
    }

    private static Brush BeamGradient(Color color, byte near, byte far)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
        brush.GradientStops.Add(Stop(color, near, 0));
        brush.GradientStops.Add(Stop(color, near, 0.16));
        brush.GradientStops.Add(Stop(color, far, 0.84));
        brush.GradientStops.Add(Stop(color, 0, 1));
        brush.Freeze();
        return brush;
    }

    private static GradientStop Stop(Color color, byte alpha, double offset) =>
        new(Color.FromArgb(alpha, color.R, color.G, color.B), offset);

    private static double Smooth(double fraction)
    {
        double t = Math.Clamp(fraction, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static double Limit(double value, double fallback, double min, double max) =>
        Math.Clamp(double.IsFinite(value) ? value : fallback, min, max);

    private sealed record LampColor(Brush Outer, Brush Inner, Brush Halo);

    private sealed record Lamp(Point Source, double TargetX, double Width, double Sweep,
        double SweepSeconds, double Phase, double Intensity)
    {
        internal static Lamp FromSettings(LampSettings lamp) => new(
            new Point(Limit(lamp.X, 150, 10, 290), Limit(lamp.Y, 12, 3, 100)),
            Limit(lamp.TargetX, 150, 50, 250),
            Limit(lamp.Width, 47, 15, 80),
            Limit(lamp.Sweep, 66, 0, 110),
            Limit(lamp.SweepSeconds, 4, 1.2, 30),
            Limit(lamp.Phase, 0, 0, 1),
            Limit(lamp.Intensity, 1, 0, 1));
    }

    private sealed class LightingSettings
    {
        public bool Enabled { get; init; }
        public string?[]? Palette { get; init; }
        public double Intensity { get; init; } = 0.82;
        public double PulseSeconds { get; init; } = 0.72;
        public double ColorSeconds { get; init; } = 1.36;
        public double BlendSeconds { get; init; } = 0.24;
        public double FadeSeconds { get; init; } = 0.32;
        public LampSettings?[]? Beams { get; init; }
    }

    private sealed class LampSettings
    {
        public double X { get; init; } = 150;
        public double Y { get; init; } = 12;
        public double TargetX { get; init; } = 150;
        public double Width { get; init; } = 47;
        public double Sweep { get; init; } = 66;
        public double SweepSeconds { get; init; } = 4;
        public double Phase { get; init; }
        public double Intensity { get; init; } = 1;
    }
}
