using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Windows.UI.Notifications;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

// The Blank Application template is documented at http://go.microsoft.com/fwlink/?LinkId=234227

namespace Win81StoreRevival
{
    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    sealed partial class App : Application
    {
        /// <summary>
        /// Initializes the singleton application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public static ObservableCollection<StoreApp> LoadedApps { get; set; }
        public static List<StoreApp> AllAppsForStats { get; set; }
        public App()
        {
            this.InitializeComponent();
            this.Suspending += OnSuspending;
        }

        /// <summary>
        /// Invoked when the application is launched normally by the end user.  Other entry points
        /// will be used such as when the application is launched to open a specific file.
        /// </summary>
        /// <param name="e">Details about the launch request and process.</param>
        protected override async void OnLaunched(LaunchActivatedEventArgs e)
        {

#if DEBUG
            if (System.Diagnostics.Debugger.IsAttached)
            {
                this.DebugSettings.EnableFrameRateCounter = true;
            }
#endif

            Frame rootFrame = Window.Current.Content as Frame;

            // Do not repeat app initialization when the Window already has content,
            // just ensure that the window is active
            if (rootFrame == null)
            {
                // Create a Frame to act as the navigation context and navigate to the first page
                rootFrame = new Frame();
                // Set the default language
                rootFrame.Language = Windows.Globalization.ApplicationLanguages.Languages[0];

                rootFrame.NavigationFailed += OnNavigationFailed;

                if (e.PreviousExecutionState == ApplicationExecutionState.Terminated)
                {
                    //TODO: Load state from previously suspended application
                }

                // Place the frame in the current Window
                Window.Current.Content = rootFrame;
            }

            if (rootFrame.Content == null)
            {
                // When the navigation stack isn't restored navigate to the first page,
                // configuring the new page by passing required information as a navigation
                // parameter
                rootFrame.Navigate(typeof(MainPage), e.Arguments);
            }
            // Ensure the current window is active
            Window.Current.Activate();
            await UpdateLiveTileOnStartup();
            if (e.PreviousExecutionState != ApplicationExecutionState.Running)
            {
                ExtendedSplash extendedSplash = new ExtendedSplash(e.SplashScreen);
                Window.Current.Content = extendedSplash;
            }

            bool autoLoginSuccess = await SupabaseService.AutoLogin();
            if (autoLoginSuccess)
            {
                Debug.WriteLine("[APP] Auto-login successful");
            }
            else
            {
                Debug.WriteLine("[APP] Auto-login failed or no credentials saved");
            }
        }

        private void SetupPeriodicTileUpdates()
        {
            try
            {
                // Update tile every 30 minutes from a web service
                var tileUrl = new Uri("http://droidjacks4.helioho.st/tile.xml");
                var recurrence = PeriodicUpdateRecurrence.HalfHour;

                var updater = TileUpdateManager.CreateTileUpdaterForApplication();
                updater.StartPeriodicUpdate(tileUrl, recurrence);

                Debug.WriteLine("Periodic tile updates enabled");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Periodic updates error: {ex.Message}");
                // If web tile fails, use local updates instead
                SetupLocalPeriodicUpdates();
            }
        }

        // Fallback method if web tile isn't available
        private void SetupLocalPeriodicUpdates()
        {
            try
            {
                // Update every hour if web tile fails
                var updater = TileUpdateManager.CreateTileUpdaterForApplication();

                // Schedule updates at specific times
                ScheduleDailyTileUpdate();

                Debug.WriteLine("Local periodic updates enabled");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Local periodic updates error: {ex.Message}");
            }
        }

        private void ScheduleDailyTileUpdate()
        {
            try
            {
                // Schedule update for tomorrow at 9 AM
                var tomorrow = DateTime.Now.AddDays(1);
                var updateTime = new DateTime(tomorrow.Year, tomorrow.Month, tomorrow.Day, 9, 0, 0);

                var tileXml = TileUpdateManager.GetTemplateContent(TileTemplateType.TileWide310x150Text03);
                var tileTextAttributes = tileXml.GetElementsByTagName("text");
                tileTextAttributes[0].AppendChild(tileXml.CreateTextNode("8Store"));
                tileTextAttributes[1].AppendChild(tileXml.CreateTextNode("Daily update ready"));

                var scheduledTile = new ScheduledTileNotification(tileXml, updateTime)
                {
                    Id = "DailyUpdate",
                    ExpirationTime = updateTime.AddDays(1)
                };

                TileUpdateManager.CreateTileUpdaterForApplication().AddToSchedule(scheduledTile);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Schedule error: {ex.Message}");
            }
        }

        private async System.Threading.Tasks.Task UpdateLiveTileOnStartup()
        {
            try
            {
                Debug.WriteLine("Updating Live Tile on app launch...");

                // Get current time for the tile
                string timeString = DateTime.Now.ToString("hh:mm tt");
                string dateString = DateTime.Now.ToString("MMM d");

                // Update primary tile with dynamic content
                var tileXml = TileUpdateManager.GetTemplateContent(TileTemplateType.TileWide310x150Text03);

                var tileTextAttributes = tileXml.GetElementsByTagName("text");
                tileTextAttributes[0].AppendChild(tileXml.CreateTextNode("8Store"));
                tileTextAttributes[1].AppendChild(tileXml.CreateTextNode("Loading apps..."));
                tileTextAttributes[2].AppendChild(tileXml.CreateTextNode($"Launched: {timeString}"));

                // Add medium tile template
                var squareTileXml = TileUpdateManager.GetTemplateContent(TileTemplateType.TileSquare150x150Text04);
                var squareTileTextAttributes = squareTileXml.GetElementsByTagName("text");
                squareTileTextAttributes[0].AppendChild(squareTileXml.CreateTextNode("8Store"));
                squareTileTextAttributes[1].AppendChild(squareTileXml.CreateTextNode(dateString));

                // Combine templates
                var node = tileXml.ImportNode(squareTileXml.GetElementsByTagName("binding").Item(0), true);
                tileXml.GetElementsByTagName("visual").Item(0).AppendChild(node);

                // Create and send notification
                var tileNotification = new TileNotification(tileXml);
                tileNotification.ExpirationTime = DateTimeOffset.UtcNow.AddHours(24);

                TileUpdateManager.CreateTileUpdaterForApplication().Update(tileNotification);

                Debug.WriteLine("Live Tile updated successfully on startup!");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Live Tile update error: {ex.Message}");
            }
        }

        void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            throw new Exception("Failed to load Page " + e.SourcePageType.FullName);
        }

        private void OnSuspending(object sender, Windows.ApplicationModel.SuspendingEventArgs e)
        {
            var deferral = e.SuspendingOperation.GetDeferral();
            deferral.Complete();
        }

        //live tile
    }
}
