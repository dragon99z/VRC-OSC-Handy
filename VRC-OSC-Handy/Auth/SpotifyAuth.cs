using Newtonsoft.Json;
using SpotifyAPI.Web;
using SpotifyAPI.Web.Auth;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using VRC_OSC_Handy.Config;
using VRC_OSC_Handy.Logger;

namespace VRC_OSC_Handy.Auth
{
    internal class SpotifyAuth
    {
        // Spotify rejects "localhost" redirect URIs as insecure; loopback must be the IP literal.
        private static readonly Uri RedirectUri = new Uri("http://127.0.0.1:5656/callback");

        // Static so a retried login can stop the previous attempt's server and free port 5656.
        private static EmbedIOAuthServer _server;

        // Saved login (contains the refresh token), so startup doesn't open a browser every time.
        private static string TokenPath => MainWindow.cfg_path + "spotify_token.json";

        // useSavedLogin: startup reuses the saved login; the Connect button always logs in
        // fresh, since its client ID/secret may differ from the ones the login was made with.
        public void runAuth(bool useSavedLogin)
        {
            // Fire-and-forget: the caller is the UI thread and needs no result.
            _ = Auth(useSavedLogin);
        }

        public async Task Auth(bool useSavedLogin)
        {
            try
            {
                if (useSavedLogin && await TryRestoreSavedLogin())
                    return;

                await StopServer();

                // RedirectUri must be registered exactly in the Spotify app's dashboard.
                // Local, not _server: a second click can replace _server while this one awaits.
                var server = new EmbedIOAuthServer(RedirectUri, RedirectUri.Port);
                _server = server;
                server.AuthorizationCodeReceived += OnAuthorizationCodeReceived;
                server.ErrorReceived += OnErrorReceived;
                await server.Start();

                var request = new LoginRequest(server.BaseUri, MainWindow.config.SpotifyConfig.ClientID, LoginRequest.ResponseType.Code)
                {
                    Scope = new List<string> { Scopes.UserReadEmail, Scopes.AppRemoteControl, Scopes.Streaming, Scopes.UserReadPlaybackState, Scopes.UserReadCurrentlyPlaying, Scopes.UserModifyPlaybackState }
                };

                // Default browser; the embedded server above catches the redirect.
                Process.Start(new ProcessStartInfo(request.ToUri().ToString()) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                await Fail("Spotify login could not start", ex);
            }
        }

        private static async Task<bool> TryRestoreSavedLogin()
        {
            if (!File.Exists(TokenPath))
                return false;

            try
            {
                var token = JsonConvert.DeserializeObject<AuthorizationCodeTokenResponse>(File.ReadAllText(TokenPath));
                var spotify = CreateClient(token);
                await spotify.UserProfile.Current(); // refreshes an expired token; throws if the login was revoked
                Connected(spotify);
                return true;
            }
            catch (Exception ex)
            {
                DebugLogger.LogWarning($"Saved Spotify login no longer works, logging in again: {ex.Message}");
                File.Delete(TokenPath);
                return false;
            }
        }

        private async Task OnAuthorizationCodeReceived(object sender, AuthorizationCodeResponse response)
        {
            try
            {
                await StopServer();

                var tokenResponse = await new OAuthClient(SpotifyClientConfig.CreateDefault()).RequestToken(
                  new AuthorizationCodeTokenRequest(
                    MainWindow.config.SpotifyConfig.ClientID, MainWindow.config.SpotifyConfig.ClientSecret, response.Code, RedirectUri
                  )
                );

                SaveToken(tokenResponse);
                Connected(CreateClient(tokenResponse));
            }
            catch (Exception ex)
            {
                await Fail("Spotify token request failed", ex);
            }
        }

        // The authenticator refreshes the 1-hour access token by itself; a bare
        // access token would make every Spotify call fail after an hour.
        private static SpotifyClient CreateClient(AuthorizationCodeTokenResponse token)
        {
            var authenticator = new AuthorizationCodeAuthenticator(
                MainWindow.config.SpotifyConfig.ClientID, MainWindow.config.SpotifyConfig.ClientSecret, token);
            authenticator.TokenRefreshed += (sender, refreshed) => SaveToken(refreshed);
            return new SpotifyClient(SpotifyClientConfig.CreateDefault().WithAuthenticator(authenticator));
        }

        private static void SaveToken(AuthorizationCodeTokenResponse token)
        {
            try
            {
                ConfigFile.WriteAtomic(TokenPath, JsonConvert.SerializeObject(token));
            }
            catch (Exception ex)
            {
                DebugLogger.LogWarning($"Saving the Spotify login failed: {ex.Message}");
            }
        }

        private static void Connected(SpotifyClient spotify)
        {
            Application.Current.Dispatcher.Invoke((Action)delegate
            {
                MainWindow.spotify = spotify;
                MainWindow.config.SpotifyConfig.Enabled = true;
                ((MainWindow)Application.Current.MainWindow).hideSpotifyInput();
                ConfigFile.WriteAtomic(MainWindow.cfg_path + "config.json", JsonConvert.SerializeObject(MainWindow.config, Formatting.Indented));
            });
        }

        private Task OnErrorReceived(object sender, string error, string state)
        {
            return Fail($"Aborting authorization, error received: {error}", null);
        }

        // Logs and frees the port; clicking Connect again starts a fresh attempt.
        private static async Task Fail(string message, Exception ex)
        {
            DebugLogger.LogError(message, ex);
            await StopServer();
        }

        private static async Task StopServer()
        {
            var server = _server;
            _server = null;
            if (server == null)
                return;
            try
            {
                await server.Stop();
                server.Dispose();
            }
            catch (Exception ex)
            {
                DebugLogger.LogWarning($"Stopping Spotify auth server failed: {ex.Message}");
            }
        }
    }
}
