using Microsoft.Extensions.Logging;
using OficinaEmpleo.Core;

namespace OficinaEmpleo.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddSingleton(new OficinaEmpleoOptions { DryRun = false });
        builder.Services.AddSingleton<IOficinaEmpleoClient>(sp => new OficinaEmpleoClient(sp.GetRequiredService<OficinaEmpleoOptions>()));
        builder.Services.AddSingleton<MainPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
