using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace Kunkun.Desktop;

internal sealed class PortalEntranceLighting
{
    private static readonly Rect Stage = new(0, 0, 300, 270);
    private static readonly RectangleGeometry StageClip = Freeze(new RectangleGeometry(Stage));

    private static readonly Geometry Aperture = Freeze(Geometry.Parse(
        "M .36,-1 C .15,-.91 -.30,-.84 -.23,-.64 L -.57,-.52 -.49,-.42 -.81,-.25 " +
        "C -.92,-.10 -.99,.05 -.88,.17 L -1,.32 -.69,.42 -.76,.58 -.58,.67 " +
        "C -.50,.85 -.45,.94 -.49,1 C -.30,.91 .11,.86 .18,.71 L .43,.60 .34,.50 " +
        "C .68,.43 .88,.27 .79,.12 L .99,.01 .79,-.12 .90,-.22 .64,-.36 " +
        "C .70,-.58 .53,-.69 .46,-.78 Z"));

    private static readonly Geometry LeftLip = Freeze(Geometry.Parse(
        "M .30,-.97 C .13,-.90 -.30,-.84 -.23,-.64 L -.57,-.52 -.49,-.42 -.81,-.25 " +
        "C -.92,-.10 -.99,.05 -.88,.17 L -1,.32 -.69,.42 -.76,.58 -.58,.67 " +
        "C -.50,.85 -.45,.94 -.49,1"));

    private static readonly Geometry RightLip = Freeze(Geometry.Parse(
        "M -.44,.98 C -.26,.90 .11,.86 .18,.71 L .43,.60 .34,.50 " +
        "C .68,.43 .88,.27 .79,.12 L .99,.01 .79,-.12 .90,-.22 .64,-.36 " +
        "C .70,-.58 .53,-.69 .46,-.78 L .37,-.97"));

    private static readonly Geometry Vortex = Freeze(Geometry.Parse(
        "M -.99,-.36 C -.55,-.69 .58,-.58 .61,-.24 C .63,.05 -.24,.29 -.57,.48 " +
        "C -.84,.66 .03,.75 .72,.53 M -.97,-.17 C -.40,-.47 .59,-.42 .43,-.20 " +
        "C .35,-.05 -.19,.13 -.50,.34 M -.72,.79 C -.43,.59 .31,.64 .94,.39"));

    private static readonly Geometry Fissures = Freeze(Geometry.Parse(
        "M -.72,-.25 L -1.00,-.35 -1.16,-.61 -1.43,-.70 M -.77,-.21 L -1.09,-.02 -1.34,-.12 " +
        "-1.54,.04 M -.83,.33 L -1.24,.42 -1.33,.65 -1.62,.72 " +
        "M .66,-.19 L 1.06,-.31 1.18,-.24 1.46,-.43 M .32,.61 L .56,.79 .94,.80 1.13,.95"));

    private static readonly Geometry ShardShape = Freeze(Geometry.Parse("M 0,-1 L .54,.30 0,.68 -.44,.40 Z"));
    private static readonly Point[] Stars =
    [
        new(-.42,-.52), new(.28,-.66), new(.37,-.41), new(-.17,-.34), new(-.53,-.16),
        new(.56,-.04), new(.04,.08), new(-.59,.37), new(.17,.45), new(-.32,.65), new(.25,.27)
    ];

    private readonly Settings _settings;
    private readonly Brush _halo;
    private readonly Brush _inside;
    private readonly Brush _cyan;
    private readonly Brush _violet;
    private readonly Brush _ice = Freeze(new SolidColorBrush(Color.FromRgb(229, 249, 255)));
    private readonly Pen _edge;
    private readonly Pen _cyanRim;
    private readonly Pen _violetRim;
    private readonly Pen _film;
    private readonly Pen _fractures;

    internal PortalEntranceLighting(string jsonPath)
    {
        _settings = LoadSettings(jsonPath);
        var cyan = ParseColor(_settings.Cyan, Color.FromRgb(107, 216, 255));
        var violet = ParseColor(_settings.Violet, Color.FromRgb(166, 110, 255));
        _cyan = Freeze(new SolidColorBrush(cyan));
        _violet = Freeze(new SolidColorBrush(violet));

        _halo = Freeze(new RadialGradientBrush(
            new GradientStopCollection
            {
                new(WithAlpha(violet, 119), 0),
                new(WithAlpha(violet, 69), .47),
                new(WithAlpha(cyan, 28), .72),
                new(WithAlpha(cyan, 0), 1)
            }));

        _inside = Freeze(new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromRgb(83, 41, 161), 0),
                new(Color.FromRgb(31, 18, 74), .25),
                new(Color.FromRgb(15, 11, 39), .55),
                new(Color.FromRgb(28, 21, 76), .80),
                new(Color.FromRgb(43, 79, 142), 1)
            },
            new Point(.10, .16), new Point(.90, .82)));

        _edge = MakePen(Freeze(new SolidColorBrush(WithAlpha(violet, 106))), 8);
        _cyanRim = MakePen(_cyan, 2.35);
        _violetRim = MakePen(_violet, 2.85);
        _film = MakePen(Freeze(new SolidColorBrush(WithAlpha(cyan, 113))), 1.05);
        _fractures = MakePen(_violet, 1.35);
    }

    internal void DrawBehind(DrawingContext context, double elapsedSeconds, double durationSeconds)
    {
        if (!IsVisible(elapsedSeconds, durationSeconds))
        {
            return;
        }

        var pose = GetPose(elapsedSeconds, durationSeconds);
        var center = new Point(_settings.CenterX, _settings.CenterY);
        context.PushClip(StageClip);
        context.PushOpacity(pose.Opacity);
        context.DrawEllipse(_halo, null, center, pose.RadiusX * 1.39 + 17, pose.RadiusY * 1.25);
        var aperture = Place(Aperture, pose);
        context.DrawGeometry(_inside, null, aperture);
        context.PushClip(aperture);
        context.PushOpacity(.29 + pose.Tear * .28);
        context.DrawGeometry(null, _film, Place(Vortex, pose));
        for (var index = 0; index < Stars.Length; index++)
        {
            var star = Stars[index];
            var point = new Point(
                center.X + (star.X + .06 * Math.Sin(elapsedSeconds * 2 + index)) * pose.RadiusX,
                center.Y + (star.Y - .04 * Math.Sin(elapsedSeconds + index)) * pose.RadiusY);
            var radius = index % 3 == 0 ? 1.4 : .8;
            context.DrawEllipse(index % 2 == 0 ? _cyan : _violet, null, point, radius, radius);
        }
        context.Pop();
        context.Pop();

        context.PushOpacity(pose.Tear * (1 - .65 * Smooth(elapsedSeconds, 2.46, 2.94)));
        context.DrawGeometry(null, _fractures, Place(Fissures, pose));
        context.Pop();

        DrawRim(context, elapsedSeconds, pose, behind: true);
        context.Pop();
        context.Pop();
    }

    internal void DrawFront(DrawingContext context, double elapsedSeconds, double durationSeconds)
    {
        if (!IsVisible(elapsedSeconds, durationSeconds))
        {
            return;
        }

        var pose = GetPose(elapsedSeconds, durationSeconds);
        context.PushClip(StageClip);
        context.PushOpacity(pose.Opacity);

        DrawRim(context, elapsedSeconds, pose, behind: false);
        DrawShards(context, elapsedSeconds, pose);
        context.Pop();
        context.Pop();
    }

    private void DrawRim(DrawingContext context, double time, Pose pose, bool behind)
    {
        // As the chick emerges to the left, move the near lip behind its face first.
        var edgeBehind = Smooth(time, 2.22, 2.46);
        var leftBehind = Smooth(time, 2.19, 2.41);
        var rightBehind = Smooth(time, 2.29, 2.55);
        var leftOpacity = .89 - .58 * Smooth(time, 2.32, 2.75);

        DrawStroke(Aperture, _edge, .35 + .36 * pose.Tear, edgeBehind);
        DrawStroke(LeftLip, _cyanRim, leftOpacity, leftBehind);
        DrawStroke(RightLip, _violetRim, 1, rightBehind);

        void DrawStroke(Geometry shape, Pen pen, double opacity, double backWeight)
        {
            var layerWeight = behind ? backWeight : 1 - backWeight;
            if (layerWeight <= 0)
            {
                return;
            }

            context.PushOpacity(opacity * layerWeight);
            context.DrawGeometry(null, pen, Place(shape, pose));
            context.Pop();
        }
    }

    private void DrawShards(DrawingContext context, double time, Pose pose)
    {
        for (var index = 0; index < 18; index++)
        {
            var age = time - (2.16 + .031 * (index % 8));
            var life = .53 + .085 * (index % 7);
            if (age <= 0 || age >= life)
            {
                continue;
            }

            var angle = index * 2.39996323;
            var progress = age / life;
            var speed = 44 + index * 11 % 94;
            var distance = speed * (age - .30 * age * progress);
            var x = _settings.CenterX + Math.Cos(angle) * (31 + distance);
            var y = _settings.CenterY + Math.Sin(angle) * (54 + distance) + 29 * age * age;
            var size = (2.7 + index % 5) * (1 - .55 * progress);
            var rotation = (angle + age * (index % 2 == 0 ? -2.2 : 2.2)) * 180 / Math.PI;

            context.PushOpacity(Smooth(age, 0, .09) * (1 - Smooth(progress, .28, 1)));
            var transform = Matrix.Identity;
            transform.Scale(size * .62, size);
            transform.Rotate(rotation);
            transform.Translate(x, y);
            context.PushTransform(new MatrixTransform(transform));
            context.DrawGeometry(index % 3 == 0 ? _ice : index % 2 == 0 ? _cyan : _violet, null, ShardShape);
            context.Pop();
            context.Pop();
        }

        // Small drifting sparks follow the opening rim before the larger shards break away.
        for (var index = 0; index < 7; index++)
        {
            var phase = (time * .85 + index * .19) % 1;
            var angle = index * 2.4 + time * .31;
            var x = _settings.CenterX + Math.Cos(angle) * (pose.RadiusX + 7 + 16 * phase);
            var y = _settings.CenterY + Math.Sin(angle) * (pose.RadiusY + 6) - 10 * phase;
            var alpha = Math.Sin(Math.PI * phase) * Smooth(time, .23, .70) * .74;
            context.PushOpacity(alpha);
            context.DrawEllipse(index % 2 == 0 ? _cyan : _ice, null, new Point(x, y), 1.05, 1.55);
            context.Pop();
        }
    }

    private bool IsVisible(double time, double duration) =>
        _settings.Enabled && _settings.Intensity > 0 && time >= 0 && time < duration && time < 4.2;

    private Pose GetPose(double time, double duration)
    {
        var opening = Smooth(time, .21, .94);
        var closure = Smooth(time, 3.15, 4.12);
        var tear = Smooth(time, 1.91, 2.42);
        var rebound = Smooth(time, 2.46, 2.91);
        var pulse = Math.Sin(time * 6.8) * .9;
        var radiusX = 1 + (25 * opening + 23 * tear - 5 * rebound + pulse * opening) * (1 - closure);
        var radiusY = 13 + (48 * Smooth(time, .04, .68) + 15 * tear - 6 * rebound) * (1 - closure);
        var opacity = Smooth(time, 0, .24) * (1 - Smooth(time, 3.38, Math.Min(duration, 4.2)));
        return new Pose(radiusX, radiusY, opacity * _settings.Intensity, tear);
    }

    private Geometry Place(Geometry shape, Pose pose)
    {
        var matrix = new Matrix(pose.RadiusX, 0, 0, pose.RadiusY, _settings.CenterX, _settings.CenterY);
        var placed = shape.Clone();
        placed.Transform = new MatrixTransform(matrix);
        return placed;
    }

    private static double Smooth(double value, double start, double end)
    {
        var progress = Math.Clamp((value - start) / Math.Max(.001, end - start), 0, 1);
        return progress * progress * (3 - 2 * progress);
    }

    private static Color ParseColor(string? value, Color fallback) =>
        value is { Length: 7 } && value[0] == '#' &&
        uint.TryParse(value.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out var rgb)
            ? Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
            : fallback;

    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static Pen MakePen(Brush brush, double width) => Freeze(new Pen(brush, width)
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

    private static Settings LoadSettings(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var settings = JsonSerializer.Deserialize<Settings>(stream, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new Settings();
            return settings with
            {
                CenterX = Math.Clamp(settings.CenterX, 35, 265),
                CenterY = Math.Clamp(settings.CenterY, 70, 200),
                Intensity = Math.Clamp(settings.Intensity, 0, 1)
            };
        }
        catch (IOException)
        {
            return new Settings();
        }
        catch (UnauthorizedAccessException)
        {
            return new Settings();
        }
        catch (JsonException)
        {
            return new Settings();
        }
    }

    private readonly record struct Pose(double RadiusX, double RadiusY, double Opacity, double Tear);

    private sealed record Settings
    {
        public bool Enabled { get; init; } = true;
        public double CenterX { get; init; } = 212;
        public double CenterY { get; init; } = 136;
        public double Intensity { get; init; } = .95;
        public string? Cyan { get; init; }
        public string? Violet { get; init; }
    }
}
