using System.IO;

namespace Kunkun.Desktop;

internal sealed record PetDeparture(string Id, DanceClip Clip, DepartureLighting? Lighting)
{
    internal const string SaluteId = "salute-flight-exit";
    internal const string PsychicId = "psychic-ball-exit";

    internal bool ExtendsAboveStage => Id == SaluteId;

    internal static IReadOnlyList<PetDeparture> LoadAvailable(string assetRoot) => new[] { SaluteId, PsychicId }
        .Select(id => TryLoad(assetRoot, id))
        .OfType<PetDeparture>()
        .ToArray();

    internal static PetDeparture? TryLoad(string assetRoot, string id)
    {
        if (id is not (SaluteId or PsychicId)
            || DanceClip.TryLoad(Path.Combine(assetRoot, "actions", id)) is not { } clip)
            return null;

        DepartureLighting? lighting = id == PsychicId
            ? new DepartureLighting(Path.Combine(assetRoot, "effects", "psychic-departure.json"))
            : null;
        return new PetDeparture(id, clip, lighting);
    }
}
