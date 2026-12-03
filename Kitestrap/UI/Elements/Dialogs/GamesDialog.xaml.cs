using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Kitestrap.RobloxInterfaces;

namespace Kitestrap.UI.Elements.Dialogs;

public partial class GamesDialog
{
    private List<GameBrowserEntry> _favorites = new();
    private bool _showingFavorites;
    private CancellationTokenSource? _search;

    public GamesDialog()
    {
        InitializeComponent();
        Closed += (_, _) => _search?.Cancel();
        ShowFavorites();
    }

    private void ShowFavorites()
    {
        _search?.Cancel();
        _showingFavorites = true;
        try
        {
            _favorites = GameFavorites.Load();
            GamesList.ItemsSource = _favorites;
            StatusText.Text = _favorites.Count == 0 ? "Search for a game to add your first favorite." : "Your favorites";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            StatusText.Text = "Could not read your local favorites.";
        }
        UpdateActions();
    }

    private void Favorites_Click(object sender, RoutedEventArgs e) => ShowFavorites();

    private async void Search_Click(object sender, RoutedEventArgs e) => await SearchAsync();

    private async void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SearchAsync();
        }
    }

    private async Task SearchAsync()
    {
        string query = SearchBox.Text.Trim();
        if (query.Length == 0)
        {
            ShowFavorites();
            return;
        }

        if (query.Contains("://", StringComparison.Ordinal) || query.Contains("roblox.com/", StringComparison.OrdinalIgnoreCase))
        {
            StatusText.Text = "Search by game name. Use the private server field for invite links.";
            return;
        }

        _search?.Cancel();
        using var request = new CancellationTokenSource();
        _search = request;
        _showingFavorites = false;
        GamesList.ItemsSource = null;
        StatusText.Text = "Searching Roblox…";
        try
        {
            var results = await GameBrowser.SearchAsync(query, request.Token);
            if (request.IsCancellationRequested)
                return;

            GamesList.ItemsSource = results;
            StatusText.Text = results.Count == 0 ? "No games found. Try a different name." : $"{results.Count} games found";
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException or KeyNotFoundException or InvalidOperationException)
        {
            if (!request.IsCancellationRequested)
                StatusText.Text = "Roblox search is unavailable. Try again or open Roblox Discover.";
        }
        finally
        {
            if (ReferenceEquals(_search, request))
                _search = null;
        }
    }

    private void GamesList_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateActions();

    private void UpdateActions()
    {
        var game = GamesList.SelectedItem as GameBrowserEntry;
        OpenButton.IsEnabled = FavoriteButton.IsEnabled = game is not null;
        FavoriteButton.Content = game is not null && _favorites.Any(entry => entry.PlaceId == game.PlaceId)
            ? "Remove favorite" : "Add favorite";
    }

    private void ToggleFavorite_Click(object sender, RoutedEventArgs e)
    {
        if (GamesList.SelectedItem is not GameBrowserEntry game)
            return;

        bool add = !_favorites.Any(entry => entry.PlaceId == game.PlaceId);
        try
        {
            _favorites = GameFavorites.Set(game, add);
            if (_showingFavorites)
                GamesList.ItemsSource = _favorites;
            UpdateActions();
            StatusText.Text = add ? "Added to favorites." : "Removed from favorites.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            StatusText.Text = "Could not save your favorites. Please try again.";
        }
    }

    private void OpenGame_Click(object sender, RoutedEventArgs e)
    {
        if (GamesList.SelectedItem is GameBrowserEntry { PlaceId: > 0 } game)
            OpenRoblox($"https://www.roblox.com/games/{game.PlaceId}");
    }

    private void JoinPrivateServer_Click(object sender, RoutedEventArgs e)
    {
        string? url = GameBrowser.PrivateServerUrl(InviteBox.Text);
        if (url is null)
        {
            StatusText.Text = "Paste a valid HTTPS private server invite from roblox.com.";
            InviteBox.Focus();
            return;
        }

        if (OpenRoblox(url))
            InviteBox.Clear();
    }

    private void Discover_Click(object sender, RoutedEventArgs e) => OpenRoblox("https://www.roblox.com/discover");

    private void SwitchAccount_Click(object sender, RoutedEventArgs e)
    {
        if (OpenRoblox("https://www.roblox.com/home"))
            StatusText.Text = "On Roblox Home, open the gear menu and choose Switch Account.";
    }

    private void QuickLogin_Click(object sender, RoutedEventArgs e)
    {
        if (OpenRoblox("https://www.roblox.com/login"))
            StatusText.Text = "On Roblox’s sign-in page, choose Log In with Another Device.";
    }

    private bool OpenRoblox(string url)
    {
        try
        {
            Utilities.ShellExecute(url);
            return true;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            StatusText.Text = "Could not open Roblox in your browser.";
            return false;
        }
    }
}
