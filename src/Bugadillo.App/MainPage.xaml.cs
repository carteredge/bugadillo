using Bugadillo.App.Hosting;
using Bugadillo.Core.Hosting;
using Microsoft.AspNetCore.Components.WebView;
using Microsoft.AspNetCore.Components.WebView.Maui;

namespace Bugadillo.App;

// One window's web view. Its Shell is told which window it's in, since the web view's services are created
// before anything else knows.
public partial class MainPage : ContentPage
{
    private readonly WebViewFileDrops drops;

    public MainPage(WindowStart start, WebViewFileDrops drops)
    {
        InitializeComponent();
        this.drops = drops;
        blazorWebView.RootComponents.Add(new RootComponent
        {
            Selector = "#app",
            ComponentType = typeof(UI.Shell),
            Parameters = new Dictionary<string, object?> { [nameof(UI.Shell.Window)] = start },
        });
    }

    public void Disconnect() => blazorWebView.Handler?.DisconnectHandler();

    private void OnBlazorWebViewInitialized(object? sender, BlazorWebViewInitializedEventArgs e)
    {
#if WINDOWS
        // MAUI creates the WebView2 control with AllowDrop off, so files dragged in from Explorer never reach the page.
        e.WebView.AllowDrop = true;
        Platforms.Windows.WebViewConfiguration.Apply(e.WebView.CoreWebView2.Settings);
        drops.Listen(e.WebView.CoreWebView2);
        IPlatformApplication.Current?.Services.GetService<LocalImageServer>()?.Listen(e.WebView.CoreWebView2);
#endif
    }
}
