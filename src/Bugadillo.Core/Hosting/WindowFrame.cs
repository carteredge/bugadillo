namespace Bugadillo.Core.Hosting;

// Where a native window sits on the desktop, in physical pixels: its bounds when not maximized or minimized, and
// whether it's maximized. A window reopened from it is maximized over those bounds' screen.
public sealed record WindowFrame(int Left, int Top, int Width, int Height, bool IsMaximized);
