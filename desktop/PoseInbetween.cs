using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kunkun.Desktop;

/// <summary>Resamples adjacent drawings in the same foot-relative coordinates as the actor.</summary>
internal sealed class PoseInbetween
{
    private const int GridSize = 14;
    private const int SearchRadius = 18;
    private const int PatchRadius = 10;
    private const int PatchStep = 5;
    private const int Padding = SearchRadius + PatchRadius + 1;
    private const int IntermediateCount = 4;
    private readonly BitmapSource[] _pictures;
    private readonly Rect _bounds;

    private PoseInbetween(BitmapSource[] pictures, Rect bounds)
    {
        _pictures = pictures;
        _bounds = bounds;
    }

    internal static PoseInbetween? Create(BitmapSource fromImage, Rect from, BitmapSource toImage, Rect to)
    {
        Rect union = Rect.Union(from, to);
        if (union.Width > 280 || union.Height > 270 || Math.Abs(union.X) > 4096 || Math.Abs(union.Y) > 4096)
        {
            return null;
        }

        double left = Math.Floor(union.Left) - 2;
        double top = Math.Floor(union.Top) - 2;
        int width = (int)(Math.Ceiling(union.Right) + 2 - left);
        int height = (int)(Math.Ceiling(union.Bottom) + 2 - top);
        var bounds = new Rect(left, top, width, height);
        var first = new DrawingPixels(fromImage, from, bounds);
        var last = new DrawingPixels(toImage, to, bounds);
        Vector[] forward = Match(first, last);
        Vector[] backward = Match(last, first);
        var pictures = new BitmapSource[IntermediateCount];
        for (int i = 0; i < pictures.Length; i++)
        {
            double progress = (i + 1.0) / (IntermediateCount + 1.0);
            pictures[i] = Render(first, last, forward, backward, progress);
        }
        return new PoseInbetween(pictures, bounds);
    }

    internal void Draw(DrawingContext context, BitmapSource fromImage, Rect from, BitmapSource toImage, Rect to,
        double progress)
    {
        int nearest = (int)(progress * (IntermediateCount + 1) + 0.5);
        if (nearest <= 0)
        {
            context.DrawImage(fromImage, from);
        }
        else if (nearest > IntermediateCount)
        {
            context.DrawImage(toImage, to);
        }
        else
        {
            context.DrawImage(_pictures[nearest - 1], _bounds);
        }
    }

    private static Vector[] Match(DrawingPixels from, DrawingPixels to)
    {
        var vectors = new Vector[from.Columns * from.Rows];
        var active = new bool[vectors.Length];
        for (int row = 0; row < from.Rows; row++)
        {
            for (int column = 0; column < from.Columns; column++)
            {
                int x = column * GridSize + Padding;
                int y = row * GridSize + Padding;
                if (!from.HasCoverage(x, y))
                {
                    continue;
                }

                int bestX = 0;
                int bestY = 0;
                int bestCost = MatchCost(from, to, x, y, 0, 0);
                for (int dy = -SearchRadius; dy <= SearchRadius; dy += 6)
                {
                    for (int dx = -SearchRadius; dx <= SearchRadius; dx += 6)
                    {
                        int cost = MatchCost(from, to, x, y, dx, dy);
                        if (cost < bestCost)
                        {
                            (bestX, bestY, bestCost) = (dx, dy, cost);
                        }
                    }
                }

                int coarseX = bestX;
                int coarseY = bestY;
                for (int dy = Math.Max(-SearchRadius, coarseY - 2); dy <= Math.Min(SearchRadius, coarseY + 2); dy++)
                {
                    for (int dx = Math.Max(-SearchRadius, coarseX - 2); dx <= Math.Min(SearchRadius, coarseX + 2); dx++)
                    {
                        int cost = MatchCost(from, to, x, y, dx, dy);
                        if (cost < bestCost)
                        {
                            (bestX, bestY, bestCost) = (dx, dy, cost);
                        }
                    }
                }
                int index = row * from.Columns + column;
                vectors[index] = new Vector(bestX, bestY);
                active[index] = true;
            }
        }
        // Regularize adjacent motion samples so one ambiguous feature cannot pull an outline out of shape.
        var coherent = new Vector[vectors.Length];
        for (int row = 0; row < from.Rows; row++)
        {
            for (int column = 0; column < from.Columns; column++)
            {
                int index = row * from.Columns + column;
                Vector total = vectors[index] * 4;
                int count = active[index] ? 4 : 0;
                Include(column - 1, row);
                Include(column + 1, row);
                Include(column, row - 1);
                Include(column, row + 1);
                if (count > 0)
                {
                    coherent[index] = total / count;
                }

                void Include(int x, int y)
                {
                    int neighbor = y * from.Columns + x;
                    if ((uint)x < from.Columns && (uint)y < from.Rows && active[neighbor])
                    {
                        total += vectors[neighbor];
                        count++;
                    }
                }
            }
        }
        return coherent;
    }

    private static int MatchCost(DrawingPixels from, DrawingPixels to, int x, int y, int dx, int dy)
    {
        // Penalize motion when both drawings offer a similar match near the same part of the actor.
        int cost = 9 * (Math.Abs(dx) + Math.Abs(dy));
        for (int patchY = -PatchRadius; patchY <= PatchRadius; patchY += PatchStep)
        {
            int start = (y + patchY) * from.Stride + x - PatchRadius;
            int end = start + dy * from.Stride + dx;
            for (int patchX = 0; patchX <= PatchRadius * 2; patchX += PatchStep)
            {
                Pixel a = from.Pixels[start + patchX];
                Pixel b = to.Pixels[end + patchX];
                cost += Math.Abs(a.B - b.B) + Math.Abs(a.G - b.G) + Math.Abs(a.R - b.R)
                    + 2 * Math.Abs(a.A - b.A);
            }
        }
        return cost;
    }

    private static BitmapSource Render(DrawingPixels from, DrawingPixels to, Vector[] forward, Vector[] backward,
        double progress)
    {
        int stride = from.Width * 4;
        var pixels = new byte[stride * from.Height];
        // Details that cannot be matched are occluded by the dominant pose.
        double dominantProgress = progress <= 0.5 ? progress * 0.24 : 1 - (1 - progress) * 0.24;
        for (int y = 0; y < from.Height; y++)
        {
            for (int x = 0; x < from.Width; x++)
            {
                Vector firstMotion = At(forward, from.Columns, x, y);
                Vector lastMotion = At(backward, from.Columns, x, y);
                Sample a = from.At(x - firstMotion.X * progress, y - firstMotion.Y * progress);
                Sample b = to.At(x - lastMotion.X * (1 - progress), y - lastMotion.Y * (1 - progress));
                double difference = a.MaximumDifference(b);
                double agreement = Math.Clamp((78 - difference) / 54, 0, 1);
                double mix = dominantProgress + (progress - dominantProgress) * agreement;
                Sample mixed = Sample.Between(a, b, mix);
                if (mixed.A < 2)
                {
                    continue;
                }

                // Tighten the outline of shapes meeting in the middle while retaining antialiasing.
                double alpha = Math.Clamp((mixed.A - 44) * (255.0 / 177), 0, 255);
                double opacity = alpha / mixed.A;
                int index = y * stride + x * 4;
                pixels[index] = (byte)Math.Round(mixed.B * opacity);
                pixels[index + 1] = (byte)Math.Round(mixed.G * opacity);
                pixels[index + 2] = (byte)Math.Round(mixed.R * opacity);
                pixels[index + 3] = (byte)Math.Round(alpha);
            }
        }

        BitmapSource bitmap = BitmapSource.Create(from.Width, from.Height, 96, 96,
            PixelFormats.Pbgra32, null, pixels, stride);
        bitmap.Freeze();
        return bitmap;
    }

    private static Vector At(Vector[] grid, int columns, int x, int y)
    {
        int column = x / GridSize;
        int row = y / GridSize;
        double horizontal = (x % GridSize) / (double)GridSize;
        double vertical = (y % GridSize) / (double)GridSize;
        int start = row * columns + column;
        Vector top = grid[start] * (1 - horizontal) + grid[start + 1] * horizontal;
        Vector bottom = grid[start + columns] * (1 - horizontal) + grid[start + columns + 1] * horizontal;
        return top * (1 - vertical) + bottom * vertical;
    }

    private readonly record struct Pixel(byte B, byte G, byte R, byte A);

    private readonly record struct Sample(double B, double G, double R, double A)
    {
        internal Sample(Pixel color) : this(color.B, color.G, color.R, color.A) { }

        internal static Sample Between(Sample a, Sample b, double t)
        {
            double rest = 1 - t;
            return new Sample(a.B * rest + b.B * t, a.G * rest + b.G * t, a.R * rest + b.R * t, a.A * rest + b.A * t);
        }

        internal double MaximumDifference(Sample other) => Math.Max(Math.Max(Math.Abs(B - other.B), Math.Abs(G - other.G)),
            Math.Max(Math.Abs(R - other.R), Math.Abs(A - other.A)));

        internal Pixel ToPixel() => new((byte)B, (byte)G, (byte)R, (byte)A);
    }

    private static Sample ReadPixel(byte[] pixels, int width, int height, int x, int y)
    {
        if ((uint)x >= width || (uint)y >= height)
        {
            return default;
        }

        int index = (y * width + x) * 4;
        return new Sample(pixels[index], pixels[index + 1], pixels[index + 2], pixels[index + 3]);
    }

    private sealed class DrawingPixels
    {
        internal DrawingPixels(BitmapSource image, Rect destination, Rect bounds)
        {
            Width = (int)bounds.Width;
            Height = (int)bounds.Height;
            Columns = (Width + GridSize - 1) / GridSize + 1;
            Rows = (Height + GridSize - 1) / GridSize + 1;
            Stride = (Columns - 1) * GridSize + Padding * 2 + 1;
            Pixels = new Pixel[Stride * ((Rows - 1) * GridSize + Padding * 2 + 1)];
            BitmapSource source = image.Format == PixelFormats.Pbgra32
                ? image
                : new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
            int sourceWidth = source.PixelWidth;
            int sourceHeight = source.PixelHeight;
            var rgba = new byte[checked(sourceWidth * sourceHeight * 4)];
            source.CopyPixels(rgba, sourceWidth * 4, 0);
            var xStart = Math.Max(0, (int)(destination.Left - bounds.Left));
            var yStart = Math.Max(0, (int)(destination.Top - bounds.Top));
            var xEnd = Math.Min(Width, (int)Math.Ceiling(destination.Right - bounds.Left));
            var yEnd = Math.Min(Height, (int)Math.Ceiling(destination.Bottom - bounds.Top));
            for (int y = yStart; y < yEnd; y++)
            {
                double sourceY = (y + bounds.Top - destination.Top + 0.5) * sourceHeight / destination.Height - 0.5;
                int row = (int)Math.Floor(sourceY);
                double vertical = sourceY - row;
                for (int x = xStart; x < xEnd; x++)
                {
                    double sourceX = (x + bounds.Left - destination.Left + 0.5) * sourceWidth / destination.Width - 0.5;
                    int column = (int)Math.Floor(sourceX);
                    double horizontal = sourceX - column;
                    Sample upper = Sample.Between(ReadPixel(rgba, sourceWidth, sourceHeight, column, row),
                        ReadPixel(rgba, sourceWidth, sourceHeight, column + 1, row), horizontal);
                    Sample lower = Sample.Between(ReadPixel(rgba, sourceWidth, sourceHeight, column, row + 1),
                        ReadPixel(rgba, sourceWidth, sourceHeight, column + 1, row + 1), horizontal);
                    Pixels[(y + Padding) * Stride + x + Padding] = Sample.Between(upper, lower, vertical).ToPixel();
                }
            }
        }

        internal int Width { get; }
        internal int Height { get; }
        internal int Columns { get; }
        internal int Rows { get; }
        internal int Stride { get; }
        internal Pixel[] Pixels { get; }

        internal bool HasCoverage(int x, int y)
        {
            for (int dy = -PatchRadius; dy <= PatchRadius; dy += PatchStep)
            {
                for (int dx = -PatchRadius; dx <= PatchRadius; dx += PatchStep)
                {
                    if (Pixels[(y + dy) * Stride + x + dx].A > 12)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        internal Sample At(double x, double y)
        {
            int column = (int)Math.Floor(x);
            int row = (int)Math.Floor(y);
            double horizontal = x - column;
            double vertical = y - row;
            int index = (row + Padding) * Stride + column + Padding;
            Sample top = Sample.Between(new Sample(Pixels[index]), new Sample(Pixels[index + 1]), horizontal);
            Sample bottom = Sample.Between(new Sample(Pixels[index + Stride]), new Sample(Pixels[index + Stride + 1]),
                horizontal);
            return Sample.Between(top, bottom, vertical);
        }
    }
}
