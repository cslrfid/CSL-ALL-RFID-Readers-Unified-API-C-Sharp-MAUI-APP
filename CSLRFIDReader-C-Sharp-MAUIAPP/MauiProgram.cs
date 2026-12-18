using Microsoft.Extensions.Logging;
using CSLHandheldReader_C_Sharp_MAUIAPP.Services;
using Plugin.Maui.Audio;

namespace CSLHandheldReader_C_Sharp_MAUIAPP
{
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

            builder.Services.AddSingleton<IMauiDialogService, MauiDialogService>();

            // The reader beeps (Geiger search) are played with the sounds of Resources\Music.
            // The audio manager has to be registered, otherwise IAudioManager cannot be resolved.
            builder.AddAudio();

#if DEBUG
    		builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}
