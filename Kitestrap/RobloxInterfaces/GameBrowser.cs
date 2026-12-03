using System.Web;

namespace Kitestrap.RobloxInterfaces;

internal static class GameBrowser
{
    private static readonly HttpClient SearchClient = new(new HttpClientHandler
    {
        UseCookies = false,
        AllowAutoRedirect = false
    })
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    internal static async Task<IReadOnlyList<GameBrowserEntry>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        if (long.TryParse(query, NumberStyles.None, CultureInfo.InvariantCulture, out long placeId) && placeId > 0)
            return await FindPlaceAsync(placeId, cancellationToken);

        var url = $"https://apis.roblox.com/search-api/omni-search?SearchQuery={Uri.EscapeDataString(query)}&SessionId={Guid.NewGuid():D}";
        using var document = await ReadJsonAsync(url, cancellationToken);

        var games = new Dictionary<long, GameBrowserEntry>();
        foreach (var group in document.RootElement.GetProperty("searchResults").EnumerateArray())
        {
            if (group.GetProperty("contentGroupType").GetString() != "Game")
                continue;

            foreach (var item in group.GetProperty("contents").EnumerateArray())
            {
                if (item.TryGetProperty("isSponsored", out var sponsored) && sponsored.ValueKind == JsonValueKind.True)
                    continue;

                if (!item.TryGetProperty("rootPlaceId", out var id) || !id.TryGetInt64(out long resultPlaceId) || resultPlaceId <= 0 ||
                    !item.TryGetProperty("name", out var title) || title.ValueKind != JsonValueKind.String)
                    continue;

                long universeId = item.TryGetProperty("universeId", out var universe) &&
                    universe.ValueKind == JsonValueKind.Number ? universe.GetInt64() : 0;
                var name = title.GetString();
                if (!string.IsNullOrWhiteSpace(name))
                    games.TryAdd(resultPlaceId, new GameBrowserEntry(resultPlaceId, name, universeId));
            }
        }

        return await LoadIconsAsync(games.Values.Take(30).ToArray(), cancellationToken);
    }

    private static async Task<IReadOnlyList<GameBrowserEntry>> FindPlaceAsync(long placeId, CancellationToken token)
    {
        using var lookup = await ReadJsonAsync($"https://apis.roblox.com/universes/v1/places/{placeId}/universe", token);
        if (!lookup.RootElement.TryGetProperty("universeId", out var id) ||
            id.ValueKind != JsonValueKind.Number || !id.TryGetInt64(out long universeId))
            return Array.Empty<GameBrowserEntry>();

        using var details = await ReadJsonAsync($"https://games.roblox.com/v1/games?universeIds={universeId}", token);
        var game = details.RootElement.GetProperty("data").EnumerateArray().FirstOrDefault();
        if (game.ValueKind == JsonValueKind.Undefined || game.GetProperty("name").GetString() is not string title)
            return Array.Empty<GameBrowserEntry>();

        return await LoadIconsAsync(new[] { new GameBrowserEntry(placeId, title, universeId) }, token);
    }

    private static async Task<IReadOnlyList<GameBrowserEntry>> LoadIconsAsync(GameBrowserEntry[] games, CancellationToken token)
    {
        var ids = string.Join(",", games.Select(game => game.UniverseId).Where(id => id > 0).Distinct());
        if (ids.Length == 0)
            return games;

        try
        {
            using var thumbnails = await ReadJsonAsync($"https://thumbnails.roblox.com/v1/games/icons?universeIds={ids}&size=150x150&format=Png&isCircular=false", token);
            var urls = new Dictionary<long, string>();
            foreach (var item in thumbnails.RootElement.GetProperty("data").EnumerateArray())
            {
                string? url = item.GetProperty("imageUrl").GetString();
                if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
                    uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
                    uri.Host.EndsWith(".rbxcdn.com", StringComparison.OrdinalIgnoreCase))
                    urls.TryAdd(item.GetProperty("targetId").GetInt64(), uri.AbsoluteUri);
            }
            return games.Select(game => game with { IconUrl = urls.GetValueOrDefault(game.UniverseId) }).ToArray();
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException ||
            ex is OperationCanceledException && !token.IsCancellationRequested)
        {
            return games;
        }
    }

    private static async Task<JsonDocument> ReadJsonAsync(string url, CancellationToken token)
    {
        using var response = await SearchClient.GetAsync(url, token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        return await JsonDocument.ParseAsync(stream, cancellationToken: token);
    }

    internal static string? PrivateServerUrl(string input)
    {
        if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
            (uri.Host != "www.roblox.com" && uri.Host != "roblox.com"))
            return null;

        var parameters = HttpUtility.ParseQueryString(uri.Query);
        if (uri.AbsolutePath.TrimEnd('/').Equals("/share", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(parameters["type"], "Server", StringComparison.OrdinalIgnoreCase) &&
            IsInviteCode(parameters["code"]))
            return $"https://www.roblox.com/share?type=Server&code={parameters["code"]}";

        var match = Regex.Match(uri.AbsolutePath, @"^/games/([1-9][0-9]{0,18})(?:/|$)", RegexOptions.IgnoreCase);
        if (match.Success && IsInviteCode(parameters["privateServerLinkCode"]))
            return $"https://www.roblox.com/games/{match.Groups[1].Value}?privateServerLinkCode={parameters["privateServerLinkCode"]}";

        return null;
    }

    private static bool IsInviteCode(string? code) =>
        code is not null && Regex.IsMatch(code, @"\A[A-Za-z0-9_-]{1,128}\z");
}
