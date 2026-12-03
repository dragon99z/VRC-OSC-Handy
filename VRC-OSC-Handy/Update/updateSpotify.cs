using SpotifyAPI.Web;
using System;
using System.Threading;
using System.Threading.Tasks;
using VRC_OSC_Handy.Logger;

namespace VRC_OSC_Handy.Update
{
    internal class updateSpotify
    {
        public static CurrentlyPlayingContext track;

        CancellationTokenSource updateToken;
        CancellationToken ct;

        public void run(SpotifyClient spotify)
        {
            updateToken = new CancellationTokenSource();
            ct = updateToken.Token;
            Task.Run(() => Update(), updateToken.Token);
        }

        private async Task Update()
        {
            int sleep = 5000;
            while (!ct.IsCancellationRequested)
            {
                var spotify = MainWindow.spotify; // set later by a (re)login
                if (spotify != null)
                {
                    try
                    {
                        track = await spotify.Player.GetCurrentPlayback();
                        sleep = 5000; // reset backoff after a successful call
                    }
                    catch (APITooManyRequestsException)
                    {
                        await Task.Delay(sleep);
                        sleep += 5000;
                    }
                    catch (Exception ex)
                    {
                        // Network drops etc. must not end the loop for good.
                        DebugLogger.LogWarning($"Spotify poll failed: {ex.Message}");
                    }
                }
                await Task.Delay(1000);
            }
        }

        public void stop()
        {
            updateToken?.Cancel();
        }
    }
}
