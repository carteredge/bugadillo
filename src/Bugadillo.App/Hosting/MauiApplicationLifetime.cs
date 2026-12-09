using Bugadillo.Core.Hosting;

namespace Bugadillo.App.Hosting;

public sealed class MauiApplicationLifetime : IApplicationLifetime
{
    public void Exit() => Application.Current?.Quit();
}
