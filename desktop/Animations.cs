using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kunkun.Desktop;

internal sealed class PetArtwork
{
    private const double FloorX = 150;
    private const double FloorY = 237;
    private const double ArtScale = 0.495;
    private const double BallSize = 49;
    private const double PoseBlendSeconds = 0.085;
    private const double BallHitOpacity = 0.18;
    private static readonly Point HeldBall = new(106, 182);
    private static readonly Brush UpperLid = FrozenBrush(251, 200, 3);
    private static readonly Brush LowerLid = FrozenBrush(243, 190, 3);
    private static readonly Pen EyelidLine = FrozenPen(52, 33, 10, 3.3);
    private static readonly Geometry LeftEye = Path(
        "M 217,97 C 197,98 192,113 192,134 C 189,151 204,162 216,163 " +
        "C 232,167 247,153 249,137 C 252,118 235,95 217,97 Z");
    private static readonly Geometry RightEye = Path(
        "M 271,97 C 255,97 246,115 248,133 C 246,148 263,163 277,162 " +
        "C 291,162 301,150 299,138 C 298,120 284,96 271,97 Z");

    private static readonly double[] BlinkTimes = [2.71, 6.44, 10.07, 10.44, 14.82, 18.31];

    private static readonly Point[] BakedAnchors =
    [
        new(236, 422), new(210, 422), new(205, 422), new(181, 417),
        new(214, 412), new(207, 411), new(195, 413), new(185, 414)
    ];

    private static readonly Point[] CharacterAnchors =
    [
        new(236, 423), new(210, 423), new(205, 423), new(181, 417),
        new(214, 412), new(207, 412), new(195, 413), new(185, 415)
    ];

    // Only the orange ball and its dark seams inside these atlas regions accept a hit.
    private static readonly Rect[] BakedBallRegions =
    [
        new(96, 259, 105, 101), new(163, 270, 105, 106),
        new(16, 281, 102, 101), new(16, 329, 101, 100),
        new(185, 328, 102, 67), new(284, 274, 101, 102),
        new(274, 78, 111, 111), new(246, 258, 101, 79)
    ];

    // Time, sprite index, lateral step, stretch, and lean on the planted foot.
    private static readonly PoseKey[] BasketballPoses =
    [
        new(0.00, 0, 0, 1.00, 1.00, 0.000),
        new(0.42, 1, 0, 1.00, 0.99, 0.005),
        new(0.97, 2, -6, 1.00, 1.01, 0.018),
        new(1.19, 3, -8, 1.02, 0.98, 0.019),
        new(1.49, 2, -8, 0.99, 1.02, 0.012),
        new(1.74, 3, -7, 1.02, 0.98, 0.023),
        new(2.00, 2, -5, 1.00, 1.01, 0.011),
        new(2.29, 4, 0, 1.01, 0.97, -0.016),
        new(2.62, 5, 6, 1.00, 1.01, -0.014),
        new(3.12, 5, 7, 1.02, 0.96, -0.023),
        new(3.47, 5, 5, 0.99, 1.03, -0.007),
        new(3.98, 6, 3, 1.00, 1.02, -0.010),
        new(4.40, 6, 4, 1.00, 1.01, -0.004),
        new(4.82, 6, 5, 1.01, 0.99, -0.015),
        new(5.24, 7, 8, 1.00, 0.98, -0.017),
        new(5.81, 7, 6, 0.97, 1.02, 0.014),
        new(6.27, 0, 0, 1.01, 0.99, 0.010),
        new(6.56, 0, 0, 1.00, 1.01, 0.000),
        new(7.00, 0, 0, 1.00, 1.00, 0.000)
    ];

    // The orange seam rotation stays continuous through impacts and hand changes.
    private static readonly BallKey[] BasketballBall =
    [
        new(0.00, HeldBall.X, HeldBall.Y, 0, 1, Curve.Hold),
        new(0.17, HeldBall.X, HeldBall.Y, 0, 1, Curve.Smooth),
        new(0.48, 153, 186, 12, 1, Curve.Smooth),
        new(0.81, 117, 176, 20, 1, Curve.Smooth),
        new(0.97, 79, 186, 42, 1, Curve.Fall),
        new(1.20, 81, 213, 78, 0.88, Curve.Rise),
        new(1.43, 79, 186, 125, 1, Curve.Smooth),
        new(1.51, 79, 193, 146, 1, Curve.Fall),
        new(1.75, 85, 213, 191, 0.88, Curve.Rise),
        new(1.96, 91, 190, 225, 1, Curve.Smooth),
        new(2.09, 96, 191, 247, 1, Curve.Fall),
        new(2.38, 154, 213, 311, 0.87, Curve.Rise),
        new(2.63, 214, 190, 375, 1, Curve.Smooth),
        new(2.81, 215, 189, 403, 1, Curve.Fall),
        new(3.11, 221, 213, 452, 0.88, Curve.Rise),
        new(3.32, 214, 186, 503, 1, Curve.Smooth),
        new(3.56, 217, 164, 553, 1, Curve.Smooth),
        new(3.99, 219, 105, 638, 1, Curve.Smooth),
        new(4.38, 227, 101, 773, 1, Curve.Linear),
        new(4.62, 226, 103, 856, 1, Curve.Smooth),
        new(4.83, 223, 115, 900, 1, Curve.Smooth),
        new(5.24, 215, 172, 987, 1, Curve.Smooth),
        new(5.69, 217, 180, 1033, 1, Curve.Smooth),
        new(5.89, 188, 184, 1059, 1, Curve.Smooth),
        new(6.23, HeldBall.X, HeldBall.Y, 1080, 1, Curve.Hold),
        new(7.00, HeldBall.X, HeldBall.Y, 1080, 1, Curve.Hold)
    ];

    private readonly BitmapSource[] baked;
    private readonly BitmapSource[] character;
    private readonly CroppedBitmap? ball;
    private readonly Dictionary<BitmapSource, SpritePixels> hitPixels = new();

    internal PetArtwork(string assetRoot)
    {
        BitmapSource bakedAtlas = ReadPng(System.IO.Path.Combine(assetRoot, "basketball-keyposes.png"));
        baked = ReadTiles(bakedAtlas);
        string characterPath = System.IO.Path.Combine(assetRoot, "basketball-character-poses.png");
        if (File.Exists(characterPath))
        {
            character = ReadTiles(ReadPng(characterPath));
            // The detached ball in pose 4 leaves a complete alpha silhouette.
            var ballRegion = new Int32Rect(
                (int)Math.Round(bakedAtlas.PixelWidth * (1347.0 / 1774)),
                (int)Math.Round(bakedAtlas.PixelHeight * (330.0 / 887)),
                (int)Math.Round(bakedAtlas.PixelWidth * (99.0 / 1774)),
                (int)Math.Round(bakedAtlas.PixelHeight * (99.0 / 887)));
            ball = Crop(bakedAtlas, ballRegion);
        }
        else
        {
            character = baked;
        }
    }

    internal double BasketballDurationSeconds => BasketballPoses[^1].Time;

    internal void Draw(DrawingContext context, PetPhase phase, double elapsedSeconds)
    {
        if (phase == PetPhase.Basketball)
        {
            DrawBasketball(context, Math.Clamp(elapsedSeconds, 0, BasketballDurationSeconds));
        }
        else
        {
            DrawIdle(context, Math.Max(0, elapsedSeconds));
        }
    }

    internal bool HitsBasketball(PetPhase phase, double elapsedSeconds, Point localPoint)
    {
        if (!double.IsFinite(elapsedSeconds) || !double.IsFinite(localPoint.X) || !double.IsFinite(localPoint.Y))
            return false;

        double time = Math.Clamp(elapsedSeconds, 0, BasketballDurationSeconds);
        if (phase == PetPhase.Idle || (phase == PetPhase.Basketball && UsesRestingPose(time)))
        {
            PoseKey idle = SampleIdlePose(phase == PetPhase.Idle ? Math.Max(0, elapsedSeconds) : 0);
            Point restingPoint = Unplace(localPoint, idle);
            return SampleBakedBall(0, restingPoint).Ball >= BallHitOpacity;
        }
        if (phase != PetPhase.Basketball)
            return false;

        BasketballPose scene = SampleBasketballPose(time);
        double splitBallHit = scene.Split > 0 ? SampleBallHit(time, localPoint) * scene.Split : 0;
        if (!scene.BehindBody && splitBallHit >= BallHitOpacity)
            return true;
        if (splitBallHit == 0 && scene.Split == 1)
            return false;

        Point spritePoint = Unplace(localPoint, scene.Placement);
        PixelCoverage body = SamplePoseHit(scene.Placement.Sprite, scene.Split, spritePoint).WithOpacity(scene.Blend);
        if (scene.PreviousSprite >= 0)
        {
            PixelCoverage previous = SamplePoseHit(scene.PreviousSprite, scene.Split, spritePoint);
            body = body.Over(previous.WithOpacity(1 - scene.Blend));
        }

        var detached = new PixelCoverage(splitBallHit, splitBallHit);
        PixelCoverage visible = scene.BehindBody ? body.Over(detached) : detached.Over(body);
        return visible.Ball >= BallHitOpacity;
    }

    private static PoseKey SampleIdlePose(double time)
    {
        // Ease into motion from the exact resting pose used by the action.
        double envelope = Smooth(Math.Min(time / 0.46, 1));
        double breath = Math.Sin(time * (2 * Math.PI / 3.46)) * envelope;
        double weight = Math.Sin(time * (2 * Math.PI / 7.76)) * envelope;
        return new PoseKey(0, 0, 0, 1 - 0.0038 * breath, 1 + 0.0082 * breath, 0.0062 * weight);
    }

    private void DrawIdle(DrawingContext context, double time)
    {
        PushPoseTransform(context, SampleIdlePose(time));
        DrawSprite(context, baked[0], BakedAnchors[0]);
        double blink = BlinkAmount(time);
        if (blink > 0)
        {
            // The eye paths are authored in pixels of the first key pose.
            Point anchor = BakedAnchors[0];
            context.PushTransform(new MatrixTransform(ArtScale, 0, 0, ArtScale,
                -anchor.X * ArtScale, -anchor.Y * ArtScale));
            DrawBlink(context, LeftEye, 217, blink);
            DrawBlink(context, RightEye, 274, blink);
            context.Pop();
        }
        context.Pop();
    }

    private void DrawBasketball(DrawingContext context, double time)
    {
        if (UsesRestingPose(time))
        {
            DrawIdle(context, 0);
            return;
        }

        BasketballPose scene = SampleBasketballPose(time);
        if (scene.BehindBody)
        {
            DrawBall(context, time, scene.Split);
        }

        PushPoseTransform(context, scene.Placement);
        if (scene.PreviousSprite >= 0)
        {
            DrawPoseImage(context, scene.PreviousSprite, scene.Split, 1 - scene.Blend);
        }
        DrawPoseImage(context, scene.Placement.Sprite, scene.Split, scene.Blend);
        context.Pop();

        if (!scene.BehindBody)
        {
            DrawBall(context, time, scene.Split);
        }
    }

    private static bool UsesRestingPose(double time) => time is < 0.12 or >= 6.76;

    private BasketballPose SampleBasketballPose(double time)
    {
        int poseIndex = FindKey(BasketballPoses, time);
        PoseKey current = BasketballPoses[poseIndex];
        PoseKey next = BasketballPoses[Math.Min(poseIndex + 1, BasketballPoses.Length - 1)];
        double poseT = next.Time > current.Time ? Smooth((time - current.Time) / (next.Time - current.Time)) : 1;
        var placement = new PoseKey(time, current.Sprite,
            Mix(current.X, next.X, poseT), Mix(current.StretchX, next.StretchX, poseT),
            Mix(current.StretchY, next.StretchY, poseT), Mix(current.Lean, next.Lean, poseT));
        double split = ball is null ? 0 : Math.Min(Smooth((time - 0.12) / 0.12), Smooth((6.76 - time) / 0.16));
        double blend = poseIndex > 0 ? Smooth((time - current.Time) / PoseBlendSeconds) : 1;
        int previousSprite = blend < 1 && BasketballPoses[poseIndex - 1].Sprite != current.Sprite
            ? BasketballPoses[poseIndex - 1].Sprite
            : -1;
        return new BasketballPose(placement, split, time is >= 2.18 and < 2.54, previousSprite,
            previousSprite >= 0 ? blend : 1);
    }

    private void DrawPoseImage(DrawingContext context, int index, double split, double opacity)
    {
        if (opacity <= 0)
        {
            return;
        }
        context.PushOpacity(opacity);
        if (split < 1)
        {
            context.PushOpacity(1 - split);
            DrawSprite(context, baked[index], BakedAnchors[index]);
            context.Pop();
        }
        if (split > 0)
        {
            context.PushOpacity(split);
            DrawSprite(context, character[index], CharacterAnchors[index]);
            context.Pop();
        }
        context.Pop();
    }

    private void DrawBall(DrawingContext context, double time, double opacity)
    {
        if (ball is null || opacity <= 0)
        {
            return;
        }

        BallPlacement placement = SampleBall(time);
        double x = placement.X;
        double y = placement.Y;
        // Scale an impact in canvas space after rotating the ball seam.
        context.PushOpacity(opacity);
        context.PushTransform(new ScaleTransform(placement.ScaleX, placement.Compression, x, y + BallSize / 2));
        context.PushTransform(new RotateTransform(placement.Angle, x, y));
        context.PushClip(new EllipseGeometry(new Point(x, y), BallSize / 2, BallSize / 2));
        context.DrawImage(ball, new Rect(x - BallSize / 2, y - BallSize / 2, BallSize, BallSize));
        context.Pop();
        context.Pop();
        context.Pop();
        context.Pop();
    }

    private static BallPlacement SampleBall(double time)
    {
        int index = FindKey(BasketballBall, time);
        BallKey current = BasketballBall[index];
        BallKey next = BasketballBall[Math.Min(index + 1, BasketballBall.Length - 1)];
        double fraction = next.Time > current.Time ? (time - current.Time) / (next.Time - current.Time) : 1;
        double yT = current.FollowingCurve switch
        {
            Curve.Hold => 0,
            Curve.Fall => fraction * fraction,
            Curve.Rise => 1 - (1 - fraction) * (1 - fraction),
            Curve.Smooth => Smooth(fraction),
            _ => fraction
        };
        double xT = current.FollowingCurve is Curve.Hold or Curve.Smooth ? yT : fraction;
        double x = Mix(current.X, next.X, xT);
        double y = Mix(current.Y, next.Y, yT);
        double angle = Mix(current.Angle, next.Angle, fraction);
        double impact = Mix(current.Compression, next.Compression, fraction);
        return new BallPlacement(x, y, angle, impact);
    }

    private double SampleBallHit(double time, Point point)
    {
        BallPlacement placement = SampleBall(time);
        if (ball is null || !placement.TryGetTexturePoint(point, out Point texture))
            return 0;
        return GetHitPixels(ball).OpacityAt(new Point(texture.X * ball.PixelWidth, texture.Y * ball.PixelHeight));
    }

    private static Matrix PoseTransform(PoseKey pose) => new(pose.StretchX, 0, pose.Lean, pose.StretchY,
        FloorX + pose.X, FloorY);

    private static void PushPoseTransform(DrawingContext context, PoseKey pose) =>
        context.PushTransform(new MatrixTransform(PoseTransform(pose)));

    private static Point Unplace(Point point, PoseKey pose)
    {
        Matrix matrix = PoseTransform(pose);
        matrix.Invert();
        return matrix.Transform(point);
    }

    private static Point InSprite(Point point, Point anchor) =>
        new(point.X / ArtScale + anchor.X, point.Y / ArtScale + anchor.Y);

    private PixelCoverage SamplePoseHit(int index, double split, Point point)
    {
        PixelCoverage bakedPixel = split < 1 ? SampleBakedBall(index, point).WithOpacity(1 - split) : default;
        if (split == 0)
            return bakedPixel;

        Point spritePoint = InSprite(point, CharacterAnchors[index]);
        double alpha = GetHitPixels(character[index]).OpacityAt(spritePoint) * split;
        return new PixelCoverage(alpha, 0).Over(bakedPixel);
    }

    private PixelCoverage SampleBakedBall(int index, Point point)
    {
        Point spritePoint = InSprite(point, BakedAnchors[index]);
        SpritePixels pixels = GetHitPixels(baked[index]);
        double alpha = pixels.OpacityAt(spritePoint);
        bool isBall = alpha > 0 && BakedBallRegions[index].Contains(spritePoint) && pixels.MatchesBall(spritePoint);
        return new PixelCoverage(alpha, isBall ? alpha : 0);
    }

    private SpritePixels GetHitPixels(BitmapSource sprite)
    {
        if (!hitPixels.TryGetValue(sprite, out SpritePixels? pixels))
        {
            pixels = new SpritePixels(sprite);
            hitPixels.Add(sprite, pixels);
        }
        return pixels;
    }

    private static void DrawSprite(DrawingContext context, BitmapSource sprite, Point anchor)
    {
        context.DrawImage(sprite, new Rect(
            -anchor.X * ArtScale, -anchor.Y * ArtScale, sprite.PixelWidth * ArtScale, sprite.PixelHeight * ArtScale));
    }

    private static double BlinkAmount(double time)
    {
        double repeatingTime = time % 20;
        foreach (double start in BlinkTimes)
        {
            double t = repeatingTime - start;
            if (t is >= 0 and < 0.18)
            {
                return t < 0.055 ? Smooth(t / 0.055) : 1 - Smooth((t - 0.055) / 0.125);
            }
        }
        return 0;
    }

    private static void DrawBlink(DrawingContext context, Geometry eye, double centerX, double amount)
    {
        double line = Mix(94, 135, amount);
        context.PushClip(eye);
        context.DrawRectangle(UpperLid, null, new Rect(centerX - 33, 94, 66, line - 94));
        if (amount > 0.58)
        {
            double lowerY = Mix(165, 137, (amount - 0.58) / 0.42);
            context.DrawRectangle(LowerLid, null, new Rect(centerX - 33, lowerY, 66, 167 - lowerY));
        }
        if (amount > 0.29)
        {
            var crease = new StreamGeometry();
            using (StreamGeometryContext shape = crease.Open())
            {
                shape.BeginFigure(new Point(centerX - 18, line - 0.6), false, false);
                shape.QuadraticBezierTo(new Point(centerX - 1, line + 6), new Point(centerX + 18, line - 0.6), true, false);
            }
            context.DrawGeometry(null, EyelidLine, crease);
        }
        context.Pop();
    }

    private static int FindKey<T>(T[] keys, double time) where T : ITimedKey
    {
        int index = keys.Length - 1;
        while (index > 0 && keys[index].Time > time)
        {
            index--;
        }
        return index;
    }

    private static double Mix(double from, double to, double t) => from + (to - from) * t;
    private static double Smooth(double t) => Math.Clamp(t, 0, 1) is double u ? u * u * (3 - 2 * u) : 0;

    private static BitmapSource ReadPng(string path)
    {
        using var file = File.OpenRead(path);
        BitmapSource image = BitmapFrame.Create(file, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        image.Freeze();
        return image;
    }

    private static BitmapSource[] ReadTiles(BitmapSource image)
    {
        var frames = new BitmapSource[8];
        for (int i = 0; i < frames.Length; i++)
        {
            int column = i % 4;
            int row = i / 4;
            int x = image.PixelWidth * column / 4;
            int y = image.PixelHeight * row / 2;
            int width = image.PixelWidth * (column + 1) / 4 - x;
            int height = image.PixelHeight * (row + 1) / 2 - y;
            frames[i] = Crop(image, new Int32Rect(x, y, width, height));
        }
        return frames;
    }

    private static CroppedBitmap Crop(BitmapSource image, Int32Rect rectangle)
    {
        var crop = new CroppedBitmap(image, rectangle);
        crop.Freeze();
        return crop;
    }

    private static Geometry Path(string data)
    {
        Geometry path = Geometry.Parse(data);
        path.Freeze();
        return path;
    }

    private static SolidColorBrush FrozenBrush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(byte red, byte green, byte blue, double width)
    {
        var pen = new Pen(FrozenBrush(red, green, blue), width)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        pen.Freeze();
        return pen;
    }

    private interface ITimedKey
    {
        double Time { get; }
    }

    private enum Curve { Hold, Smooth, Fall, Rise, Linear }
    private readonly record struct PoseKey(double Time, int Sprite, double X, double StretchX, double StretchY, double Lean) : ITimedKey;
    private readonly record struct BallKey(double Time, double X, double Y, double Angle, double Compression, Curve FollowingCurve) : ITimedKey;
    private readonly record struct BasketballPose(PoseKey Placement, double Split, bool BehindBody, int PreviousSprite, double Blend);

    private readonly record struct BallPlacement(double X, double Y, double Angle, double Compression)
    {
        internal double ScaleX => 1 + 0.45 * (1 - Compression);

        internal bool TryGetTexturePoint(Point point, out Point texture)
        {
            double radius = BallSize / 2;
            double x = (point.X - X) / ScaleX;
            double y = (point.Y - Y - radius) / Compression + radius;
            if (x * x + y * y > radius * radius)
            {
                texture = default;
                return false;
            }

            var inverseRotation = Matrix.Identity;
            inverseRotation.Rotate(-Angle);
            Point sample = inverseRotation.Transform(new Point(x, y));
            texture = new Point((sample.X + radius) / BallSize, (sample.Y + radius) / BallSize);
            return true;
        }
    }

    private readonly record struct PixelCoverage(double Alpha, double Ball)
    {
        internal PixelCoverage WithOpacity(double opacity) => new(Alpha * opacity, Ball * opacity);

        internal PixelCoverage Over(PixelCoverage below) =>
            new(Alpha + (1 - Alpha) * below.Alpha, Ball + (1 - Alpha) * below.Ball);
    }

    private sealed class SpritePixels
    {
        private readonly int _width;
        private readonly int _height;
        private readonly byte[] _pixels;

        internal SpritePixels(BitmapSource source)
        {
            if (source.Format != PixelFormats.Bgra32)
                source = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            _width = source.PixelWidth;
            _height = source.PixelHeight;
            _pixels = new byte[_width * _height * 4];
            source.CopyPixels(_pixels, _width * 4, 0);
        }

        internal double OpacityAt(Point point)
        {
            int index = IndexOf((int)Math.Floor(point.X), (int)Math.Floor(point.Y));
            return index < 0 ? 0 : _pixels[index + 3] / 255.0;
        }

        internal bool MatchesBall(Point point)
        {
            const int seam = 5;
            int x = (int)point.X;
            int y = (int)point.Y;
            return IsOrange(x, y)
                || (IsOrange(x - seam, y) && IsOrange(x + seam, y))
                || (IsOrange(x, y - seam) && IsOrange(x, y + seam));
        }

        private bool IsOrange(int x, int y)
        {
            int index = IndexOf(x, y);
            if (index < 0 || _pixels[index + 3] < 128)
                return false;

            int blue = _pixels[index];
            int green = _pixels[index + 1];
            int red = _pixels[index + 2];
            return red > 116 && green is > 38 and < 180 && red - green > 35 && green - blue > 26;
        }

        private int IndexOf(int x, int y) =>
            x >= 0 && x < _width && y >= 0 && y < _height ? (x + y * _width) * 4 : -1;
    }
}
