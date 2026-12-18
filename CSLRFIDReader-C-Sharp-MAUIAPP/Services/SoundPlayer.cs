using Microsoft.Maui.Storage;
using Plugin.Maui.Audio;
using System;
using System.IO;
using System.Threading.Tasks;

namespace CSLHandheldReader_C_Sharp_MAUIAPP.Services
{
    public enum SoundSelect
    {
        BEEP3S,
        BEEPHIGH,
        BEEPLOW
    }

    /// <summary>
    /// Plays the sounds of the reader.
    ///
    /// Notes:
    /// - The sounds are the files of Resources\Music, they are packaged as raw assets, therefore
    ///   they are opened with <see cref="FileSystem"/> and not with a file path.
    /// - The player of a sound is created the first time the sound is played and is reused
    ///   afterwards, so that a beep does not have to open its file again.
    /// - The legacy Xamarin.Forms application stopped the other sounds before it started a new
    ///   one, the same is done here.
    /// </summary>
    public static class SoundPlayer
    {
        private static IAudioPlayer? PlayerBeep3s;

        private static IAudioPlayer? PlayerBeepHigh;

        private static IAudioPlayer? PlayerBeepLow;

        /// <summary>
        /// Plays a sound of the reader.
        /// </summary>
        /// <param name="manager">The audio manager that creates the player of the sound.</param>
        /// <param name="select">The sound that is played.</param>
        public static async Task PlaySound(IAudioManager manager, SoundSelect select)
        {
            try
            {
                var player = await GetPlayerAsync(manager, select);

                if (player == null)
                    return;

                // The playback is started on the UI thread: the platform players expect to be
                // driven from the thread of the application.
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    try
                    {
                        StopOthers(select);

                        if (player.IsPlaying)
                            player.Stop();

                        player.Play();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Playing the sound error: {ex.Message}");
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"PlaySound error: {ex.Message}");
            }
        }

        /// <summary>
        /// Stops every sound that is played.
        /// </summary>
        public static void StopAll()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    StopPlayer(PlayerBeep3s);
                    StopPlayer(PlayerBeepHigh);
                    StopPlayer(PlayerBeepLow);
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"StopAll error: {ex.Message}");
            }
        }

        /// <summary>
        /// The player of a sound, it is created when it does not exist yet.
        /// </summary>
        private static async Task<IAudioPlayer?> GetPlayerAsync(IAudioManager manager, SoundSelect select)
        {
            switch (select)
            {
                case SoundSelect.BEEP3S:
                    if (PlayerBeep3s == null)
                        PlayerBeep3s = await CreatePlayerAsync(manager, "beep3s1khz.mp3");

                    return PlayerBeep3s;

                case SoundSelect.BEEPHIGH:
                    if (PlayerBeepHigh == null)
                        PlayerBeepHigh = await CreatePlayerAsync(manager, "beephigh.mp3");

                    return PlayerBeepHigh;

                case SoundSelect.BEEPLOW:
                    if (PlayerBeepLow == null)
                        PlayerBeepLow = await CreatePlayerAsync(manager, "beeplow.mp3");

                    return PlayerBeepLow;

                default:
                    return null;
            }
        }

        private static async Task<IAudioPlayer?> CreatePlayerAsync(IAudioManager manager, string fileName)
        {
            try
            {
                Stream stream = await FileSystem.Current.OpenAppPackageFileAsync(fileName);

                return manager.CreatePlayer(stream);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Opening the sound {fileName} error: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Stops the sounds that are not the given one, the legacy application did the same
        /// before it started a new sound.
        /// </summary>
        private static void StopOthers(SoundSelect select)
        {
            if (select != SoundSelect.BEEP3S)
                StopPlayer(PlayerBeep3s);

            if (select != SoundSelect.BEEPHIGH)
                StopPlayer(PlayerBeepHigh);

            if (select != SoundSelect.BEEPLOW)
                StopPlayer(PlayerBeepLow);
        }

        private static void StopPlayer(IAudioPlayer? player)
        {
            if (player == null)
                return;

            try
            {
                if (player.IsPlaying)
                    player.Stop();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Stopping the sound error: {ex.Message}");
            }
        }
    }
}
