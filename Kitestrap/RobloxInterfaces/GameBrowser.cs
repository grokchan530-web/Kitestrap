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
        var url = $"https://apis.roblox.com/search-api/omni-search?SearchQuery={Uri.EscapeDataString(query)}&SessionId={Guid.NewGuid():D}";
        using var response = await SearchClient.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        var games = new Dictionary<long, GameBrowserEntry>();
        foreach (var group in document.RootElement.GetProperty("searchResults").EnumerateArray())
        {
            if (group.GetProperty("contentGroupType").GetString() != "Game")
                continue;

            foreach (var item in group.GetProperty("contents").EnumerateArray())
            {
                if (item.TryGetProperty("isSponsored", out var sponsored) && sponsored.ValueKind == JsonValueKind.True)
                    continue;

                if (!item.TryGetProperty("rootPlaceId", out var id) || !id.TryGetInt64(out long placeId) || placeId <= 0 ||
                    !item.TryGetProperty("name", out var title) || title.ValueKind != JsonValueKind.String)
                    continue;

                var name = title.GetString();
                if (!string.IsNullOrWhiteSpace(name))
                    games.TryAdd(placeId, new GameBrowserEntry(placeId, name));
            }
        }

        return games.Values.Take(30).ToArray();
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
