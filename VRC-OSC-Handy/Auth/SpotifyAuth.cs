using Newtonsoft.Json;
using SpotifyAPI.Web;
using SpotifyAPI.Web.Auth;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using VRC_OSC_Handy.Logger;

namespace VRC_OSC_Handy.Auth
{
    internal class SpotifyAuth
    {
        // Spotify rejects "localhost" redirect URIs as insecure; loopback must be the IP literal.
        private static readonly Uri RedirectUri = new Uri("http://127.0.0.1:5656/callback");

        // Static so a retried login can stop the previous attempt's server and free port 5656.
        private static EmbedIOAuthServer _server;

        AuthWindow authWindow = new AuthWindow();

        public void runAuth()
        {
            // Fire-and-forget: Auth() awaits UI-thread work (EmbedIOAuthServer.Start,
            // Dispatcher calls), so blocking here with GetResult() deadlocks the UI
            // thread that always calls runAuth(). Nothing needs the result synchronously.
            _ = Auth();
        }

        public async Task Auth()
        {
            try
            {
                await StopServer();

                // RedirectUri must be registered exactly in the Spotify app's dashboard.
                _server = new EmbedIOAuthServer(RedirectUri, RedirectUri.Port);
                await _server.Start();

                _server.AuthorizationCodeReceived += OnAuthorizationCodeReceived;
                _server.ErrorReceived += OnErrorReceived;

                var request = new LoginRequest(_server.BaseUri, MainWindow.config.SpotifyConfig.ClientID, LoginRequest.ResponseType.Code)
                {
                    Scope = new List<string> { Scopes.UserReadEmail, Scopes.AppRemoteControl, Scopes.Streaming, Scopes.UserReadPlaybackState, Scopes.UserReadCurrentlyPlaying, Scopes.UserModifyPlaybackState }
                };

                void ShowAuthWindow()
                {
                    authWindow.Show();
                    Thread.Sleep(100);
                    authWindow.AuthBrowser.LoadUrl(request.ToUri().ToString());
                }

                if (authWindow.Dispatcher.CheckAccess())
                    ShowAuthWindow();
                else
                    authWindow.Dispatcher.Invoke(ShowAuthWindow);
            }
            catch (Exception ex)
            {
                await Fail("Spotify login could not start", ex);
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

                // The authenticator refreshes the 1-hour access token by itself; a bare
                // access token would make every Spotify call fail after an hour.
                var spotify = new SpotifyClient(SpotifyClientConfig.CreateDefault().WithAuthenticator(
                    new AuthorizationCodeAuthenticator(MainWindow.config.SpotifyConfig.ClientID, MainWindow.config.SpotifyConfig.ClientSecret, tokenResponse)));

                Application.Current.Dispatcher.Invoke((Action)delegate
                {
                    authWindow.Close();
                    MainWindow.spotify = spotify;
                    MainWindow.config.SpotifyConfig.Enabled = true;
                    MainWindow mainWindow = (MainWindow)Application.Current.MainWindow;
                    mainWindow.hideSpotifyInput();
                    Config.ConfigFile.WriteAtomic(MainWindow.cfg_path + "config.json", JsonConvert.SerializeObject(MainWindow.config, Formatting.Indented));
                });
            }
            catch (Exception ex)
            {
                await Fail("Spotify token request failed", ex);
            }
        }

        private Task OnErrorReceived(object sender, string error, string state)
        {
            return Fail($"Aborting authorization, error received: {error}", null);
        }

        // Logs, frees the port, and re-enables the Connect button so the user can retry.
        private static async Task Fail(string message, Exception ex)
        {
            DebugLogger.LogError(message, ex);
            await StopServer();
            Application.Current?.Dispatcher.Invoke(() =>
                (Application.Current.MainWindow as MainWindow)?.resetSpotifyConnect());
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
