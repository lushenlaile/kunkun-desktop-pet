using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kunkun.Desktop;

internal sealed class DanceClip
{
    private const double FloorX = 150;
    private const double FloorY = 237;
    private const string ActorTrack = "actor";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private static readonly Regex ActionId = new(@"^[a-z][a-z0-9]*(?:-[a-z0-9]+)*\z");
    private static readonly Regex PathSegment = new(@"^[\p{L}\p{M}\p{N}_-][\p{L}\p{M}\p{N}_. -]*\z");
    private static readonly Regex DeviceName = new(@"^(?:con|prn|aux|nul|(?:com|lpt)[1-9¹²³])(?:\.|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private readonly Frame[] _frames;
    private readonly int[] _startsMs;
    private readonly int _durationMs;
    private readonly bool _loop;
    private readonly PoseTransition?[]? _poseTransitions;

    private DanceClip(Frame[] frames, int[] startsMs, int durationMs, bool loop, int poseTweenMs)
    {
        _frames = frames;
        _startsMs = startsMs;
        _durationMs = durationMs;
        _loop = loop;
        if (poseTweenMs > 0)
        {
            _poseTransitions = BuildPoseTransitions(frames, loop, poseTweenMs);
        }
    }

    internal double DurationSeconds => _durationMs / 1000.0;

    internal static DanceClip? TryLoad(string actionDirectory)
    {
        try
        {
            return Load(actionDirectory);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException
            or InvalidDataException or JsonException or NotSupportedException or OverflowException
            or ArgumentException or ExternalException)
        {
            Trace.TraceWarning("Cannot load action package {0}: {1}", actionDirectory, error.Message);
            return null;
        }
    }

    internal static DanceClip Load(string actionDirectory)
    {
        string directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(actionDirectory));
        using var stream = OpenRegularFile(Path.Combine(directory, "action.json"));
        Manifest? manifest = JsonSerializer.Deserialize<Manifest>(stream, JsonOptions);
        if (manifest is null || manifest.SchemaVersion != 1
            || manifest.Id is null || !ActionId.IsMatch(manifest.Id) || manifest.Id != Path.GetFileName(directory)
            || string.IsNullOrWhiteSpace(manifest.Name) || manifest.Mode is not ("once" or "loop")
            || (manifest.Id == "idle" && manifest.Mode != "loop") || manifest.Frames is not { Length: > 0 } frameSpecs)
        {
            throw new InvalidDataException("Invalid action version, identity, playback mode, or frame list.");
        }

        if (manifest.SafeExitFrames is { } exits
            && (exits.Any(i => i < 0 || i >= frameSpecs.Length) || exits.Distinct().Count() != exits.Length))
        {
            throw new InvalidDataException("Safe exits must be distinct frame indices.");
        }

        if (manifest.PoseTweenMs is < 0 or > 160)
        {
            throw new InvalidDataException("Pose tween duration must be between 0 and 160 milliseconds.");
        }

        var frames = new Frame[frameSpecs.Length];
        var startsMs = new int[frames.Length];
        var images = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);
        var crops = new Dictionary<(BitmapSource Image, Int32Rect Bounds), CroppedBitmap>();
        int durationMs = 0;

        for (int i = 0; i < frameSpecs.Length; i++)
        {
            FrameSpec? spec = frameSpecs[i];
            if (spec is null || spec.DurationMs <= 0 || spec.Layers is null)
            {
                throw new InvalidDataException($"Frame {i + 1} must have a positive duration and a layer array.");
            }

            startsMs[i] = durationMs;
            durationMs = checked(durationMs + spec.DurationMs);
            var layers = new Layer[spec.Layers.Length];
            HashSet<string>? tracks = null;
            for (int j = 0; j < layers.Length; j++)
            {
                Layer layer = LoadLayer(directory, spec.Layers[j], images, crops);
                if (layer.Track is { } track && !(tracks ??= new(StringComparer.Ordinal)).Add(track))
                {
                    throw new InvalidDataException($"Frame {i + 1} repeats layer track {track}.");
                }
                layers[j] = layer;
            }
            frames[i] = new Frame(spec.DurationMs, layers, ReadMotion(spec.Motion));
        }

        return new DanceClip(frames, startsMs, durationMs, manifest.Mode == "loop", manifest.PoseTweenMs);
    }

    private (int Index, Frame Current, Frame Next, double ElapsedMs) Sample(double elapsedSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(elapsedSeconds);
        if (!double.IsFinite(elapsedSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        }

        double timeMs = _loop
            ? elapsedSeconds % DurationSeconds * 1000
            : Math.Min(elapsedSeconds * 1000, _durationMs);
        int index = Array.BinarySearch(_startsMs, (int)timeMs);
        if (index < 0)
        {
            index = ~index - 1;
        }

        int nextIndex = index + 1 < _frames.Length ? index + 1 : _loop ? 0 : index;
        return (index, _frames[index], _frames[nextIndex], timeMs - _startsMs[index]);
    }

    internal bool TryGetStageTrack(string track, double elapsedSeconds, out Rect bounds)
    {
        var (_, frame, next, elapsedInFrame) = Sample(elapsedSeconds);
        foreach (Layer layer in frame.Layers)
        {
            if (layer.StageSpace && layer.Track == track)
            {
                (bounds, _) = SampleLayer(layer, next, elapsedInFrame / frame.DurationMs);
                bounds.Offset(FloorX, FloorY);
                return true;
            }
        }

        bounds = Rect.Empty;
        return false;
    }

    internal void Draw(DrawingContext context, double elapsedSeconds, double aboveStageScale = 1)
    {
        var (index, frame, next, elapsedInFrame) = Sample(elapsedSeconds);
        double t = elapsedInFrame / frame.DurationMs;
        PoseTransition? transition = _poseTransitions?[index];
        Motion motion = Motion.Between(frame.Motion, next.Motion, t * t * (3 - 2 * t));

        // Shift the posed sprite in logical pixels around the same foot origin as the base character.
        var transform = Matrix.Identity;
        transform.Scale(motion.ScaleX, motion.ScaleY);
        transform.Rotate(motion.Tilt);
        transform.Translate(FloorX + motion.X, FloorY + motion.Y);
        var bodyTransform = new MatrixTransform(transform);
        TranslateTransform? stageTransform = null;
        bool stageSpace = false;
        context.PushTransform(bodyTransform);
        foreach (Layer layer in frame.Layers)
        {
            if (layer.StageSpace != stageSpace)
            {
                context.Pop();
                stageSpace = layer.StageSpace;
                context.PushTransform(stageSpace ? stageTransform ??= new TranslateTransform(FloorX, FloorY) : bodyTransform);
            }
            if (transition is { } tween && ReferenceEquals(layer, tween.From) && elapsedInFrame > tween.StartMs)
            {
                double progress = (elapsedInFrame - tween.StartMs) / (frame.DurationMs - tween.StartMs);
                DrawLayer(context, layer, next, t, aboveStageScale, tween, progress);
            }
            else
            {
                DrawLayer(context, layer, next, t, aboveStageScale);
            }
        }
        context.Pop();
    }

    private static PoseTransition?[] BuildPoseTransitions(Frame[] frames, bool loop, int poseTweenMs)
    {
        var transitions = new PoseTransition?[frames.Length];
        var cache = new Dictionary<(Layer From, Layer To), PoseInbetween?>();
        int boundaries = loop ? frames.Length : frames.Length - 1;
        for (int i = 0; i < boundaries; i++)
        {
            Frame first = frames[i];
            Frame last = frames[(i + 1) % frames.Length];
            Layer? from = FindActorLayer(first);
            Layer? to = FindActorLayer(last);
            if (from is null || to is null || from.Track != to.Track
                || (ReferenceEquals(from.Image, to.Image) && (from.Track is not null || from.Destination == to.Destination)))
            {
                continue;
            }

            // Tracked actors use their own local coordinates, then follow the authored path as a unit.
            Rect? local = from.Track is not null
                ? new Rect(0, 0, Math.Max(from.Destination.Width, to.Destination.Width),
                    Math.Max(from.Destination.Height, to.Destination.Height))
                : null;
            if (!cache.TryGetValue((from, to), out PoseInbetween? tween))
            {
                tween = PoseInbetween.Create(from.Image, local ?? from.Destination, to.Image, local ?? to.Destination);
                cache.Add((from, to), tween);
            }

            if (tween is not null)
            {
                // Always leave room for the authored pose, including short holds.
                double duration = Math.Min(poseTweenMs, first.DurationMs * 0.6);
                transitions[i] = new PoseTransition(from, to, first.DurationMs - duration, tween, local);
            }
        }
        return transitions;
    }

    private static Layer? FindActorLayer(Frame frame)
    {
        Layer? actor = null;
        foreach (Layer layer in frame.Layers)
        {
            if (layer.StageSpace || layer.Track is not (null or ActorTrack))
            {
                continue;
            }

            if (actor is not null || layer.ClipEllipse || layer.Rotation != 0)
            {
                return null;
            }
            actor = layer;
        }
        return actor;
    }

    private static (Rect Destination, double Rotation) SampleLayer(Layer layer, Frame next, double t)
    {
        Rect destination = layer.Destination;
        double rotation = layer.Rotation;
        if (layer.Track is { } track)
        {
            foreach (Layer following in next.Layers)
            {
                if (following.Track != track || following.StageSpace != layer.StageSpace)
                {
                    continue;
                }

                double position = layer.Curve == Curve.Smooth ? t * t * (3 - 2 * t) : t;
                double height = layer.Curve switch
                {
                    Curve.Fall => t * t,
                    Curve.Rise => 1 - (1 - t) * (1 - t),
                    _ => position
                };
                Rect end = following.Destination;
                destination = new Rect(
                    Lerp(destination.X, end.X, position), Lerp(destination.Y, end.Y, height),
                    Lerp(destination.Width, end.Width, position), Lerp(destination.Height, end.Height, position));
                rotation = Lerp(rotation, following.Rotation, t);
                break;
            }
        }

        return (destination, rotation);
    }

    private static void DrawLayer(DrawingContext context, Layer layer, Frame next, double t,
        double aboveStageScale, PoseTransition? tween = null, double poseProgress = 0)
    {
        var (destination, rotation) = SampleLayer(layer, next, t);
        double stageBottom = destination.Bottom + FloorY;
        if (aboveStageScale != 1 && layer.Track is not null && stageBottom < 0)
        {
            // Map only the travel above the normal stage, leaving the displayed sprite at its original size.
            destination.Offset(0, stageBottom * (aboveStageScale - 1));
        }

        double angle = rotation % 360;
        if (angle != 0)
        {
            context.PushTransform(new RotateTransform(angle,
                destination.X + destination.Width / 2, destination.Y + destination.Height / 2));
        }
        if (layer.ClipEllipse)
        {
            context.PushClip(new EllipseGeometry(destination));
        }

        if (tween is null)
        {
            context.DrawImage(layer.Image, destination);
        }
        else if (tween.LocalBounds is { } local)
        {
            var transform = Matrix.Identity;
            transform.Scale(destination.Width / local.Width, destination.Height / local.Height);
            transform.Translate(destination.Left, destination.Top);
            context.PushTransform(new MatrixTransform(transform));
            tween.Inbetween.Draw(context, layer.Image, local, tween.To.Image, local, poseProgress);
            context.Pop();
        }
        else
        {
            tween.Inbetween.Draw(context, layer.Image, destination, tween.To.Image, tween.To.Destination, poseProgress);
        }

        if (layer.ClipEllipse)
        {
            context.Pop();
        }
        if (angle != 0)
        {
            context.Pop();
        }
    }

    private static double Lerp(double from, double to, double t) => from * (1 - t) + to * t;

    private static Motion ReadMotion(MotionSpec? spec)
    {
        if (spec is null)
        {
            return new Motion(0, 0, 1, 1, 0);
        }

        if (Math.Abs(spec.X) > 32 || Math.Abs(spec.Y) > 28 || Math.Abs(spec.Tilt) > 12
            || spec.ScaleX is < 0.75 or > 1.25 || spec.ScaleY is < 0.75 or > 1.25)
        {
            throw new InvalidDataException("Frame motion exceeds the character movement limits.");
        }

        return new Motion(spec.X, spec.Y, spec.ScaleX, spec.ScaleY, spec.Tilt);
    }

    private static Layer LoadLayer(string directory, LayerSpec? spec, Dictionary<string, BitmapSource> images,
        Dictionary<(BitmapSource Image, Int32Rect Bounds), CroppedBitmap> crops)
    {
        if (spec?.Image is not { } imageName || !imageName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            || spec.Source is not [>= 0, >= 0, > 0, > 0] source
            || spec.Destination is not [_, _, > 0, > 0] destination || destination.Any(n => !double.IsFinite(n)))
        {
            throw new InvalidDataException("A layer needs a PNG image, source crop, and positive destination size.");
        }

        if (spec.Track is not null && string.IsNullOrWhiteSpace(spec.Track) || !double.IsFinite(spec.Rotation))
        {
            throw new InvalidDataException("A named layer track and a finite rotation are required when specified.");
        }

        Curve curve = spec.Curve switch
        {
            null or "linear" => Curve.Linear,
            "fall" => Curve.Fall,
            "rise" => Curve.Rise,
            "smooth" => Curve.Smooth,
            _ => throw new InvalidDataException("A layer curve must be linear, fall, rise, or smooth.")
        };

        if (!images.TryGetValue(imageName, out BitmapSource? image))
        {
            string imagePath = directory;
            foreach (string segment in imageName.Split('/'))
            {
                if (!PathSegment.IsMatch(segment) || segment.EndsWith('.') || segment.EndsWith(' ') || DeviceName.IsMatch(segment))
                {
                    throw new InvalidDataException("Image paths must be relative paths within the action package.");
                }
                imagePath = Path.Combine(imagePath, segment);
                RejectReparsePoint(imagePath);
            }

            using var pixels = File.OpenRead(imagePath);
            image = new PngBitmapDecoder(pixels, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            image.Freeze();
            images.Add(imageName, image);
        }

        if (source[2] > image.PixelWidth - source[0] || source[3] > image.PixelHeight - source[1])
        {
            throw new InvalidDataException($"A source crop exceeds {imageName}.");
        }

        var bounds = new Int32Rect(source[0], source[1], source[2], source[3]);
        if (!crops.TryGetValue((image, bounds), out CroppedBitmap? crop))
        {
            crop = new CroppedBitmap(image, bounds);
            crop.Freeze();
            crops.Add((image, bounds), crop);
        }

        return new Layer(crop, new Rect(destination[0], destination[1], destination[2], destination[3]),
            spec.Track, spec.StageSpace, spec.Rotation, curve, spec.ClipEllipse);
    }

    private static FileStream OpenRegularFile(string path)
    {
        RejectReparsePoint(path);
        return File.OpenRead(path);
    }

    private static void RejectReparsePoint(string path)
    {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
        {
            throw new InvalidDataException("An action package may only reference local files and folders.");
        }
    }

    private sealed record PoseTransition(Layer From, Layer To, double StartMs, PoseInbetween Inbetween, Rect? LocalBounds);
    private sealed record Frame(int DurationMs, Layer[] Layers, Motion Motion);
    private sealed record Layer(BitmapSource Image, Rect Destination, string? Track, bool StageSpace,
        double Rotation, Curve Curve, bool ClipEllipse);

    private enum Curve { Linear, Fall, Rise, Smooth }

    private readonly record struct Motion(double X, double Y, double ScaleX, double ScaleY, double Tilt)
    {
        internal static Motion Between(Motion from, Motion to, double t) => new(
            Mix(from.X, to.X, t), Mix(from.Y, to.Y, t), Mix(from.ScaleX, to.ScaleX, t),
            Mix(from.ScaleY, to.ScaleY, t), Mix(from.Tilt, to.Tilt, t));

        private static double Mix(double from, double to, double t) => from + (to - from) * t;
    }

    private sealed class Manifest
    {
        public int SchemaVersion { get; init; }
        public string? Id { get; init; }
        public string? Name { get; init; }
        public string? Mode { get; init; }
        public FrameSpec?[]? Frames { get; init; }
        public int[]? SafeExitFrames { get; init; }
        public int PoseTweenMs { get; init; }
    }

    private sealed class FrameSpec
    {
        public int DurationMs { get; init; }
        public LayerSpec?[]? Layers { get; init; }
        public MotionSpec? Motion { get; init; }
    }

    private sealed class LayerSpec
    {
        public string? Image { get; init; }
        public int[]? Source { get; init; }
        public double[]? Destination { get; init; }
        public string? Track { get; init; }
        public bool StageSpace { get; init; }
        public double Rotation { get; init; }
        public string? Curve { get; init; }
        public bool ClipEllipse { get; init; }
    }

    private sealed class MotionSpec
    {
        public double X { get; init; }
        public double Y { get; init; }
        public double ScaleX { get; init; } = 1;
        public double ScaleY { get; init; } = 1;
        public double Tilt { get; init; }
    }
}
