using System.IO;
using System.Windows;

namespace Kunkun.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] is "--verify-timing" or "--export-frames" or "--export-dance-frames" or "--export-entrance-frames" or "--export-exit-frames")
        {
            Environment.ExitCode = PetDiagnostics.Run(args);
            return;
        }

        using var instance = new Mutex(true, @"Local\KunkunHoopsDesktopPet", out bool firstInstance);
        if (!firstInstance)
            return;

        try
        {
            using StreamWriter? phaseLog = args is ["--phase-log", string logPath]
                ? new StreamWriter(logPath) { AutoFlush = true }
                : null;
            string assetRoot = Path.Combine(AppContext.BaseDirectory, "assets");
            var art = new PetArtwork(assetRoot);
            var dances = PetDance.LoadAvailable(assetRoot);
            var lighting = dances.Count == 0
                ? null
                : new DanceLighting(Path.Combine(assetRoot, "effects", "chicken-dance-lights.json"));
            var entrance = PetEntrance.SelectRandom(assetRoot);
            var departures = PetDeparture.LoadAvailable(assetRoot);
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.Run(new PetWindow(art, dances, lighting, phaseLog, entrance, entrance?.LoadPortalLighting(assetRoot),
                departures));
        }
        catch (Exception error)
        {
            MessageBox.Show($"桌宠启动失败。请确认程序与素材文件夹放在一起。\n\n{error.Message}",
                "坤坤小黄鸡", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

internal sealed record PetEntrance(string Id, DanceClip Clip)
{
    internal const string MoonwalkId = "moonwalk-enter";
    internal const string VoidId = "void-enter";

    internal static PetEntrance? SelectRandom(string assetRoot)
    {
        PetEntrance[] available = new[] { MoonwalkId, VoidId }
            .Select(id => TryLoad(assetRoot, id))
            .OfType<PetEntrance>()
            .ToArray();
        return available.Length == 0 ? null : available[Random.Shared.Next(available.Length)];
    }

    internal static PetEntrance? TryLoad(string assetRoot, string id)
    {
        if (id is not (MoonwalkId or VoidId))
            return null;

        string actionDirectory = Path.Combine(assetRoot, "actions", id);
        return DanceClip.TryLoad(actionDirectory) is { } clip ? new PetEntrance(id, clip) : null;
    }

    internal PortalEntranceLighting? LoadPortalLighting(string assetRoot) => Id == VoidId
        ? new PortalEntranceLighting(Path.Combine(assetRoot, "effects", "void-entrance.json"))
        : null;
}

internal sealed record PetDance(string Id, DanceClip Clip)
{
    internal const string OriginalId = "chicken-dance";
    internal const string CatchId = "catch-dance";

    internal static IReadOnlyList<PetDance> LoadAvailable(string assetRoot)
    {
        var dances = new List<PetDance>(2);
        foreach (string id in new[] { OriginalId, CatchId })
        {
            string actionDirectory = Path.Combine(assetRoot, "actions", id);
            if (DanceClip.TryLoad(actionDirectory) is { } clip)
                dances.Add(new PetDance(id, clip));
        }
        return dances;
    }
}
