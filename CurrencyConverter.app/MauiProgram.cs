using Microsoft.Extensions.Logging;

namespace CurrencyConverter.app;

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

#if DEBUG
        builder.Logging.AddDebug();
#endif

        builder.Services.AddSingleton(new HttpClient { BaseAddress = new Uri("http://localhost:5233/") });
        builder.Services.AddSingleton<CurrencyConverter.core.Services.IRatesService, LocalRatesService>();
        builder.Services.AddSingleton<CurrencyConverter.core.ViewModels.ConverterViewModel>();
        builder.Services.AddSingleton<MainPage>();
        return builder.Build();
    }
}
