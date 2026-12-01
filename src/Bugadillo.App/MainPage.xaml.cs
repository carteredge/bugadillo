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
        Platforms.Windows.WebViewConfiguration.Apply(e.WebView.CoreWebView2.Settings);
#endif
    }
}
