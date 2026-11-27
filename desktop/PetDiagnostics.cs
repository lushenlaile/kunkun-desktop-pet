using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kunkun.Desktop;

internal static class PetDiagnostics
{
    internal static int Run(string[] args)
    {
        try
        {
            switch (args)
            {
                case ["--verify-timing"]:
                    VerifyTiming();
                    break;
                case ["--export-frames", string outputDirectory]:
                    ExportFrames(outputDirectory);
                    break;
                case ["--export-dance-frames", string outputDirectory]:
                    ExportDanceFrames(outputDirectory, PetDance.OriginalId, []);
                    break;
                case ["--export-dance-frames", string outputDirectory, string danceId, .. var samples]:
                    ExportDanceFrames(outputDirectory, danceId, samples);
                    break;
                case ["--export-entrance-frames", string outputDirectory, string entranceId, .. var samples]:
                    ExportEntranceFrames(outputDirectory, entranceId, samples);
                    break;
                case ["--export-exit-frames", string outputDirectory, string departureId, .. var samples]:
                    ExportExitFrames(outputDirectory, departureId, samples);
                    break;
                default:
                    throw new ArgumentException("Expected --verify-timing, --export-frames <directory>, "
                        + "--export-dance-frames <directory> [action-id] [milliseconds ...], "
                        + "--export-entrance-frames <directory> <action-id> [milliseconds ...] or "
                        + "--export-exit-frames <directory> <action-id> [milliseconds ...].");
            }
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void VerifyTiming()
    {
        var clock = new PetPlayback(7);
        Check(clock.Tick(0), PetPhase.Idle, 0);
        Check(clock.Tick(19.999), PetPhase.Idle, 19.999);
        Check(clock.Tick(20), PetPhase.Basketball, 0);
        Check(clock.Tick(26.999), PetPhase.Basketball, 6.999);
        Check(clock.Tick(27), PetPhase.Idle, 0);
        Check(clock.Tick(47), PetPhase.Basketball, 0);

        clock.RestartIdle(47.5);
        Check(clock.Tick(47.5), PetPhase.Idle, 0);
        Check(clock.Tick(67.5), PetPhase.Basketball, 0);
        Check(clock.Tick(120), PetPhase.Idle, 0);
        Check(clock.Tick(145), PetPhase.Basketball, 0);

        CheckDanceRequest(clock, 146, expected: false);
        VerifyAlternation(firstIsDance: false);
        VerifyAlternation(firstIsDance: true);
        VerifyClickAtIdleDeadline();
        VerifyEntranceTiming(2.625);
        VerifyEntranceTiming(3.75);
        VerifyDepartureTiming(4.25);
        VerifyWindowInteractions();

        Console.WriteLine("Startup, 20-second automatic alternation, basketball click, departure menu and completion, "
            + "drag reset, delayed samples and duplicate requests passed.");
    }

    private static void VerifyClickAtIdleDeadline()
    {
        var clock = new PetPlayback(7, [12, 7.25], originalDanceIndex: 0, clickedDanceIndex: 1, firstAutomaticIsDance: true);
        Check(clock.Tick(0), PetPhase.Idle, 0);
        Check(clock.Tick(20.05, allowAutomatic: false), PetPhase.Idle, 20.05);
        CheckDanceRequest(clock, 20.05, expected: true);
        Check(clock.Tick(20.05), PetPhase.Dance, 0, danceIndex: 1);
        Check(clock.Tick(28), PetPhase.Idle, 0);
        Check(clock.Tick(48), PetPhase.Dance, 0, danceIndex: 0);
    }

    private static void VerifyAlternation(bool firstIsDance)
    {
        var clock = new PetPlayback(7, [12, 7.25], originalDanceIndex: 0, clickedDanceIndex: 1,
            firstAutomaticIsDance: firstIsDance);
        Check(clock.Tick(0), PetPhase.Idle, 0);
        Check(clock.Tick(19.999), PetPhase.Idle, 19.999);
        bool expectDance = firstIsDance;
        double time = 20;

        for (int cycle = 0; cycle < 4; cycle++)
        {
            Check(clock.Tick(time), expectDance ? PetPhase.Dance : PetPhase.Basketball, 0, expectDance ? 0 : -1);
            if (expectDance)
            {
                CheckDanceRequest(clock, time + 1, expected: false);
                Check(clock.Tick(time + 11.999), PetPhase.Dance, 11.999, danceIndex: 0);
                time += 12;
            }
            else
            {
                time += 1;
                CheckDanceRequest(clock, time, expected: true);
                Check(clock.Tick(time), PetPhase.Dance, 0, danceIndex: 1);
                CheckDanceRequest(clock, time + 1, expected: false);
                Check(clock.Tick(time + 7.249), PetPhase.Dance, 7.249, danceIndex: 1);
                time += 7.25;
            }

            Check(clock.Tick(time), PetPhase.Idle, 0);
            Check(clock.Tick(time + 19.999), PetPhase.Idle, 19.999);
            time += 20;
            expectDance = !expectDance;
        }

        CheckDanceRequest(clock, time - 1, expected: true);
        clock.RestartIdle(time);
        Check(clock.Tick(time), PetPhase.Idle, 0);
        Check(clock.Tick(time + 20), expectDance ? PetPhase.Dance : PetPhase.Basketball, 0, expectDance ? 0 : -1);
    }

    private static void VerifyEntranceTiming(double duration)
    {
        const double launchAt = 5;
        double idleAt = launchAt + duration;
        double basketballAt = idleAt + PetPlayback.IdleDurationSeconds;
        var clock = new PetPlayback(7, [12, 7.25], duration, 0, 1, firstAutomaticIsDance: false);
        CheckDanceRequest(clock, launchAt, expected: false);
        Check(clock.Tick(launchAt), PetPhase.Entrance, 0);
        Check(clock.Tick(idleAt - 0.001), PetPhase.Entrance, duration - 0.001);
        CheckDanceRequest(clock, idleAt - 0.001, expected: false);
        Check(clock.Tick(idleAt), PetPhase.Idle, 0);
        Check(clock.Tick(basketballAt - 0.001), PetPhase.Idle, 19.999);
        Check(clock.Tick(basketballAt), PetPhase.Basketball, 0);
        Check(clock.Tick(basketballAt + 7), PetPhase.Idle, 0);
        CheckDanceRequest(clock, 60, expected: true);
        Check(clock.Tick(60), PetPhase.Dance, 0, danceIndex: 1);
        Check(clock.Tick(67.25), PetPhase.Idle, 0);
        clock.RestartIdle(85);
        Check(clock.Tick(85), PetPhase.Idle, 0);
        Check(clock.Tick(105), PetPhase.Dance, 0, danceIndex: 0);
    }

    private static void VerifyDepartureTiming(double duration)
    {
        var clock = new PetPlayback(7, [12, 7.25], 3.5, 0, 1, firstAutomaticIsDance: true);
        Check(clock.Tick(0), PetPhase.Entrance, 0);
        if (!clock.TryStartDeparture(1, duration) || clock.TryStartDeparture(1.5, duration))
            throw new InvalidOperationException("Departure must interrupt the current action exactly once.");
        Check(clock.Tick(1), PetPhase.Departure, 0);
        CheckDanceRequest(clock, 2, expected: false);
        clock.RestartIdle(2);
        Check(clock.Tick(duration + 0.999), PetPhase.Departure, duration - 0.001);
        Check(clock.Tick(duration + 1), PetPhase.Finished, 0);
        if (clock.TryStartDeparture(duration + 2, duration))
            throw new InvalidOperationException("A finished departure cannot restart.");
        clock.RestartIdle(duration + 2);
        Check(clock.Tick(duration + 2), PetPhase.Finished, 1);
    }

    private static void CheckDanceRequest(PetPlayback clock, double now, bool expected)
    {
        if (clock.TryStartClickedDance(now) != expected)
            throw new InvalidOperationException($"Basketball click at {now:F3}s should be accepted: {expected}.");
    }

    private static void Check(PetFrame frame, PetPhase phase, double seconds, int danceIndex = -1)
    {
        if (frame.Phase != phase || frame.DanceIndex != danceIndex || Math.Abs(frame.Seconds - seconds) > 0.000_001)
            throw new InvalidOperationException($"Expected {phase} at {seconds:F3}s with dance index {danceIndex}, sampled {frame}.");
    }

    private static void ExportFrames(string directory)
    {
        Directory.CreateDirectory(directory);
        var artwork = new PetArtwork(Path.Combine(AppContext.BaseDirectory, "assets"));
        (string Name, double Seconds)[] idleFrames = [("start", 0), ("breathe", 1.2), ("blink", 2.765)];
        foreach (var frame in idleFrames)
            Export(directory, "idle-" + frame.Name, context => artwork.Draw(context, PetPhase.Idle, frame.Seconds));

        for (int percent = 0; percent <= 100; percent += 10)
        {
            double seconds = artwork.BasketballDurationSeconds * percent / 100;
            Export(directory, $"basketball-{percent:D3}", context => artwork.Draw(context, PetPhase.Basketball, seconds));
        }

        Console.WriteLine($"Rendered 14 frames into {Path.GetFullPath(directory)}");
    }

    private static void ExportDanceFrames(string directory, string danceId, string[] samples)
    {
        string assetRoot = Path.Combine(AppContext.BaseDirectory, "assets");
        var dances = PetDance.LoadAvailable(assetRoot);
        DanceClip dance = dances.SingleOrDefault(item => item.Id == danceId)?.Clip
            ?? throw new InvalidDataException($"Dance action '{danceId}' could not be loaded.");
        var points = GetSamplePoints(samples, dance.DurationSeconds, "Dance");
        var lighting = new DanceLighting(Path.Combine(assetRoot, "effects", "chicken-dance-lights.json"));
        Directory.CreateDirectory(directory);

        foreach (var (label, seconds) in points)
        {
            void DrawActor(DrawingContext context) => dance.Draw(context, seconds);
            void DrawLights(DrawingContext context) => lighting.Draw(context, seconds, dance.DurationSeconds);

            Export(directory, $"dance-actor-{label}", DrawActor);
            Export(directory, $"dance-lights-{label}", DrawLights);
            Export(directory, $"dance-{label}", context =>
            {
                DrawLights(context);
                DrawActor(context);
            });
        }

        Console.WriteLine($"Rendered {points.Length} {danceId} samples with separate actor and lighting captures into {Path.GetFullPath(directory)}");
    }

    private static void ExportEntranceFrames(string directory, string entranceId, string[] samples)
    {
        string assetRoot = Path.Combine(AppContext.BaseDirectory, "assets");
        PetEntrance entrance = PetEntrance.TryLoad(assetRoot, entranceId)
            ?? throw new InvalidDataException($"Entrance action '{entranceId}' could not be loaded.");
        double duration = entrance.Clip.DurationSeconds;
        var points = GetSamplePoints(samples, duration, "Entrance");
        var lighting = entrance.LoadPortalLighting(assetRoot);
        Directory.CreateDirectory(directory);

        foreach (var (label, seconds) in points)
        {
            void DrawActor(DrawingContext context) => entrance.Clip.Draw(context, seconds);
            void DrawBehind(DrawingContext context) => lighting?.DrawBehind(context, seconds, duration);
            void DrawFront(DrawingContext context) => lighting?.DrawFront(context, seconds, duration);

            Export(directory, $"entrance-actor-{label}", DrawActor);
            if (lighting is not null)
            {
                Export(directory, $"entrance-behind-{label}", DrawBehind);
                Export(directory, $"entrance-front-{label}", DrawFront);
            }

            Export(directory, $"entrance-{label}", context =>
            {
                DrawBehind(context);
                DrawActor(context);
                DrawFront(context);
            });
        }

        Console.WriteLine($"Rendered {points.Length} {entranceId} samples into {Path.GetFullPath(directory)}");
    }

    private static void ExportExitFrames(string directory, string departureId, string[] samples)
    {
        string assetRoot = Path.Combine(AppContext.BaseDirectory, "assets");
        PetDeparture departure = PetDeparture.TryLoad(assetRoot, departureId)
            ?? throw new InvalidDataException($"Departure action '{departureId}' could not be loaded.");
        var points = GetSamplePoints(samples, departure.Clip.DurationSeconds, "Departure");
        int lift = departure.ExtendsAboveStage ? 480 : 0;
        int height = lift + 270;
        double travelScale = departure.ExtendsAboveStage ? lift / 620.0 : 1;
        Directory.CreateDirectory(directory);

        foreach (var (label, seconds) in points)
        {
            void DrawActor(DrawingContext context)
            {
                context.PushTransform(new TranslateTransform(0, lift));
                departure.Clip.Draw(context, seconds, travelScale);
                context.Pop();
            }

            void DrawBehind(DrawingContext context) => departure.Lighting?.DrawBehind(context, seconds, departure.Clip);
            void DrawFront(DrawingContext context) => departure.Lighting?.DrawFront(context, seconds, departure.Clip);

            Export(directory, $"exit-actor-{label}", DrawActor, height);
            if (departure.Lighting is not null)
            {
                Export(directory, $"exit-behind-{label}", DrawBehind, height);
                Export(directory, $"exit-front-{label}", DrawFront, height);
            }

            Export(directory, $"exit-{label}", context =>
            {
                DrawBehind(context);
                DrawActor(context);
                DrawFront(context);
            }, height);
        }

        Console.WriteLine($"Rendered {points.Length} {departureId} samples into {Path.GetFullPath(directory)}");
    }

    private static (string Label, double Seconds)[] GetSamplePoints(string[] samples, double duration, string clipType) =>
        samples.Length == 0
            ? Enumerable.Range(0, 11).Select(step => ($"{step * 10:D3}", duration * step / 10)).ToArray()
            : samples.Select(sample => ParseSample(sample, duration, clipType)).ToArray();

    private static (string Label, double Seconds) ParseSample(string sample, double duration, string clipType)
    {
        if (!int.TryParse(sample, NumberStyles.None, CultureInfo.InvariantCulture, out int milliseconds)
            || milliseconds / 1000.0 > duration)
            throw new ArgumentException($"{clipType} sample '{sample}' is outside the clip duration in milliseconds.");

        return ($"{milliseconds:D6}ms", milliseconds / 1000.0);
    }

    private static void VerifyWindowInteractions()
    {
        string assetRoot = Path.Combine(AppContext.BaseDirectory, "assets");
        var art = new PetArtwork(assetRoot);
        var dances = PetDance.LoadAvailable(assetRoot);
        var departures = PetDeparture.LoadAvailable(assetRoot);
        var lighting = new DanceLighting(Path.Combine(assetRoot, "effects", "chicken-dance-lights.json"));
        using var phaseLog = new StringWriter();
        var window = new PetWindow(art, dances, lighting, phaseLog, departures: departures);
        bool closed = false;
        window.Closed += (_, _) => closed = true;
        try
        {
            var stage = (Grid)window.Content;
            var actor = stage.Children.OfType<FrameworkElement>().Single(element => element.ContextMenu is not null);
            if (stage.Children.OfType<FrameworkElement>().Any(element => element != actor && element.IsHitTestVisible))
                throw new InvalidOperationException("Effect surfaces must pass pointer input through.");
            if (actor.ContextMenu.Items.Count != 1 || actor.ContextMenu.Items[0] is not MenuItem menu
                || !Equals(menu.Header, "回去练习"))
                throw new InvalidOperationException("Expected exactly one '回去练习' menu item.");

            PetFrame idle = window.CurrentFrame;
            if (window.TryClickBasketball(new Point(150, 70), idle, 1))
                throw new InvalidOperationException("A click outside the basketball started a dance.");

            for (int index = 0; index < dances.Count; index++)
            {
                if (dances[index].Id != PetDance.CatchId)
                    continue;
                if (!window.TryClickBasketball(new Point(106, 182), idle, 1))
                    throw new InvalidOperationException("A click on the basketball did not start the new dance.");
                Check(window.CurrentFrame, PetPhase.Dance, 0, danceIndex: index);
            }

            menu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            if (departures.Count == 0)
            {
                if (!closed)
                    throw new InvalidOperationException("Missing departure assets must still allow exit.");
                return;
            }

            Check(window.CurrentFrame, PetPhase.Departure, 0);
            if (closed || menu.IsEnabled || !phaseLog.ToString().TrimEnd().EndsWith("\tDeparture", StringComparison.Ordinal))
                throw new InvalidOperationException("The menu must run the departure before closing the window.");
            menu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(window.CurrentFrame, PetPhase.Departure, 0);
        }
        finally
        {
            if (!closed)
                window.Close();
        }
    }

    private static void Export(string directory, string name, Action<DrawingContext> draw, int height = 270)
    {
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var drawing = visual.RenderOpen())
            draw(drawing);

        var bitmap = new RenderTargetBitmap(300, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(directory, name + ".png"));
        encoder.Save(stream);
    }
}
