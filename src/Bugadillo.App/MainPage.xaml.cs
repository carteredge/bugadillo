using Microsoft.AspNetCore.Components.WebView;

namespace Bugadillo.App;

public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();
    }

    private void OnBlazorWebViewInitialized(object? sender, BlazorWebViewInitializedEventArgs e)
    {
#if WINDOWS
        // MAUI creates the WebView2 control with AllowDrop off, so files dragged in from Explorer never reach the page.
        e.WebView.AllowDrop = true;
        Platforms.Windows.WebViewConfiguration.Apply(e.WebView.CoreWebView2.Settings);
        IPlatformApplication.Current?.Services.GetService<Hosting.WebViewFileDrops>()?.Listen(e.WebView.CoreWebView2);
        IPlatformApplication.Current?.Services.GetService<Hosting.LocalImageServer>()?.Listen(e.WebView.CoreWebView2);
#endif
    }
}
