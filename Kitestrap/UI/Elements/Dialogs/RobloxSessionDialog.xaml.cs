using Microsoft.Web.WebView2.Core;
using System.Runtime.InteropServices;
using System.Windows;

namespace Kitestrap.UI.Elements.Dialogs;

public partial class RobloxSessionDialog
{
    private static Task<CoreWebView2Environment>? _environment;
    private readonly string _address;
    private bool _closed;

    public RobloxSessionDialog(string address, string guidance)
    {
        InitializeComponent();
        _address = address;
        SessionStatus.Text = guidance;
        Loaded += InitializeSession;
        Closed += (_, _) =>
        {
            _closed = true;
            RobloxPage.Dispose();
        };
    }

    private async void InitializeSession(object sender, RoutedEventArgs e)
    {
        Loaded -= InitializeSession;
        try
        {
            _environment ??= CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(Paths.Base, "RobloxWebProfile"));
            var environment = await _environment;
            if (_closed)
                return;

            await RobloxPage.EnsureCoreWebView2Async(environment);
            if (_closed)
                return;

            var web = RobloxPage.CoreWebView2;
            web.Settings.AreHostObjectsAllowed = false;
            web.Settings.IsWebMessageEnabled = false;
            web.Settings.AreDevToolsEnabled = false;
            web.Settings.AreDefaultContextMenusEnabled = false;
            web.NavigationStarting += (_, args) => args.Cancel = !IsRobloxPage(args.Uri) && !IsRobloxLaunch(args.Uri);
            web.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                if (args.IsUserInitiated && IsRobloxPage(args.Uri))
                    web.Navigate(args.Uri);
            };
            web.LaunchingExternalUriScheme += (_, args) =>
            {
                args.Cancel = !IsRobloxPage(args.InitiatingOrigin) || !IsRobloxLaunch(args.Uri);
            };
            web.DownloadStarting += (_, args) => args.Cancel = true;
            web.Navigate(_address);
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            if (_environment?.IsFaulted == true)
                _environment = null;

            if (!_closed)
                SessionStatus.Text = "Roblox could not open here. Check that Microsoft Edge WebView2 Runtime is installed, then reopen this window.";
        }
    }

    private static bool IsRobloxLaunch(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme is "roblox" or "roblox-player";

    private static bool IsRobloxPage(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
        uri.Host is "www.roblox.com" or "roblox.com" or "auth.roblox.com";
}
