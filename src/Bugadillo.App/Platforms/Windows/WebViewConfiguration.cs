using Microsoft.Web.WebView2.Core;

namespace Bugadillo.App.Platforms.Windows;

public static class WebViewConfiguration
{
    public static void Apply(CoreWebView2Settings settings)
    {
        // WebView2 otherwise claims Ctrl+F, Ctrl+P, Ctrl+R, Ctrl+Plus/Minus and others before the app sees them.
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsZoomControlEnabled = false;
        settings.IsStatusBarEnabled = false;

#if DEBUG
        settings.AreDevToolsEnabled = true;
        settings.AreDefaultContextMenusEnabled = true;
#else
        settings.AreDevToolsEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
#endif
    }
}
