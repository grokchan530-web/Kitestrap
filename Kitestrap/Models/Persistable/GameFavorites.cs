namespace Kitestrap.Models.Persistable;

internal static class GameFavorites
{
    private static string FilePath => Path.Combine(Paths.Base, "FavoriteGames.json");

    internal static List<GameBrowserEntry> Load()
    {
        if (!File.Exists(FilePath))
            return new();

        return JsonSerializer.Deserialize<List<GameBrowserEntry>>(File.ReadAllText(FilePath))
            ?? throw new JsonException("Favorites must contain a list.");
    }

    internal static List<GameBrowserEntry> Set(GameBrowserEntry game, bool favorite)
    {
        using var fileLock = new InterProcessLock(nameof(GameFavorites), TimeSpan.FromSeconds(1));
        if (!fileLock.IsAcquired)
            throw new IOException("Favorites are being updated in another Kitestrap window.");

        var favorites = Load();
        favorites.RemoveAll(entry => entry.PlaceId == game.PlaceId);
        if (favorite)
            favorites.Add(game);

        Directory.CreateDirectory(Paths.Base);
        string temporaryPath = Path.Combine(Paths.Base, $"favorites-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(favorites));
            File.Move(temporaryPath, FilePath, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
        return favorites;
    }
}
