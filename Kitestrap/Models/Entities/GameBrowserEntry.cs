namespace Kitestrap.Models.Entities;

public sealed record GameBrowserEntry(long PlaceId, string Name, long UniverseId = 0, string? IconUrl = null);
