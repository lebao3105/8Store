using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.ApplicationModel.Activation;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Newtonsoft.Json;
using System.Net.Http;
using System.Collections.ObjectModel;
using System.Collections.Generic;

namespace Win81StoreRevival
{
    public sealed partial class ExtendedSplash : Page
    {
        internal Windows.Foundation.Rect splashImageRect;
        private SplashScreen splash;
        internal bool dismissed = false;

        private ObservableCollection<StoreApp> loadedApps = new ObservableCollection<StoreApp>();
        private List<StoreApp> allAppsForStats;

        public ExtendedSplash(SplashScreen splashscreen)
        {
            this.InitializeComponent();
            SetRandomSplashText();  // Add this line

            Debug.WriteLine("[ExtendedSplash] Constructor called");

            Window.Current.SizeChanged += ExtendedSplash_OnResize;

            splash = splashscreen;
            if (splash != null)
            {
                splash.Dismissed += DismissedEventHandler;
                splashImageRect = splash.ImageLocation;
                PositionImage();

                // Wait for the container to load, then position it
                this.Loaded += (s, e) =>
                {
                    PositionLoadingContainer();
                };
            }

            LoadAppData();
        }

        private void SetRandomSplashText()
        {
            try
            {
                // Array of random splash texts
                string[] splashTexts = new string[]
                {
            "Hey! welcome back! besure to download your favourite app :)",
            "Does people actually read this text?",
            "Do you know that I have 2 seconds of debut time?",
            "Check out opentracks BETA 4!! It's right on 8Store",
            ":( Your PC has just.... jk just joking haha",
            "Sup? exploring another app again?",
            "Do you know that, Windows 9 because 789?",
            "<<00111000 00100001>>",
            "newRetiled.... Interesting...",
            "BRING BACK MSN!! MICROSOFT!! ARE YOU WATCHING THIS??",
            "Google, Boogle, Hoogle :P",
            "Time to upload apps!!"
                };

                // Generate random index
                Random random = new Random();
                int randomIndex = random.Next(0, splashTexts.Length);

                // Set the random text
                splashTextBlock.Text = splashTexts[randomIndex];

                Debug.WriteLine("[ExtendedSplash] Set splash text: " + splashTextBlock.Text);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[ExtendedSplash] Error setting random text: " + ex.Message);
                // Fallback to default text
                splashTextBlock.Text = "Welcome back to 2013!";
            }
        }

        private void PositionImage()
        {
            try
            {
                extendedSplashImage.SetValue(Canvas.LeftProperty, splashImageRect.X);
                extendedSplashImage.SetValue(Canvas.TopProperty, splashImageRect.Y);
                extendedSplashImage.Height = splashImageRect.Height;
                extendedSplashImage.Width = splashImageRect.Width;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[ExtendedSplash] Error positioning image: " + ex.Message);
            }
        }

        private void PositionLoadingContainer()
        {
            try
            {
                if (loadingContainer == null) return;

                // Wait for container to have actual width
                if (loadingContainer.ActualWidth == 0)
                {
                    // Schedule repositioning for next layout cycle
                    Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                    {
                        PositionLoadingContainer();
                    });
                    return;
                }

                // Position container 32 pixels below the splash image
                double containerTop = splashImageRect.Y + splashImageRect.Height + 32;
                double containerLeft = splashImageRect.X + (splashImageRect.Width * 0.5);

                loadingContainer.SetValue(Canvas.LeftProperty, containerLeft);
                loadingContainer.SetValue(Canvas.TopProperty, containerTop);

                // Center the container by offsetting it by half its width
                var transform = new TranslateTransform();
                transform.X = -loadingContainer.ActualWidth * 0.5;
                loadingContainer.RenderTransform = transform;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[ExtendedSplash] Error positioning container: " + ex.Message);
            }
        }

        private void ExtendedSplash_OnResize(object sender, WindowSizeChangedEventArgs e)
        {
            if (splash != null)
            {
                splashImageRect = splash.ImageLocation;
                PositionImage();
                PositionLoadingContainer();
            }
        }

        private void DismissedEventHandler(SplashScreen sender, object e)
        {
            dismissed = true;
            Debug.WriteLine("[ExtendedSplash] System splash screen dismissed");
        }

        private async void LoadAppData()
        {
            Debug.WriteLine("[ExtendedSplash] Starting app data loading...");

            try
            {
                // 1. Check for updates
                await CheckForUpdates();

                // 2. Auto-login process
                await ProcessAutoLogin();

                // 3. Load apps from JSON
                await LoadAppsFromJson();

                // 4. Navigate to MainPage
                DismissExtendedSplash();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[ExtendedSplash] Error loading data: " + ex.Message);
                DismissExtendedSplash();
            }
        }

        private async Task CheckForUpdates()
        {
            try
            {
                Debug.WriteLine("[ExtendedSplash] Checking for updates...");

                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    string json = await client.GetStringAsync("http://wp7revival.atwebpages.com/updates/version.json");
                    var versionInfo = JsonConvert.DeserializeObject<AppVersionInfo>(json);
                    Debug.WriteLine("[ExtendedSplash] Latest version: " + versionInfo.LatestVersion);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[ExtendedSplash] Update check error: " + ex.Message);
            }
        }

        private async Task ProcessAutoLogin()
        {
            try
            {
                var credentials = SupabaseService.LoadCredentials();
                if (credentials != null)
                {
                    Debug.WriteLine("[ExtendedSplash] Attempting auto-login...");

                    // CRITICAL: Always sign out first!
                    SupabaseService.SignOut();
                    Debug.WriteLine("[ExtendedSplash] Signed out stale session");

                    try
                    {
                        UserAccount user = await SupabaseService.SignInNoSave(credentials.Item1, credentials.Item2);
                        if (user != null)
                        {
                            Debug.WriteLine("[ExtendedSplash] Auto-login successful for: " + user.Username);
                        }
                        else
                        {
                            Debug.WriteLine("[ExtendedSplash] Auto-login failed");
                            SupabaseService.DeleteCredentials();
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("[ExtendedSplash] Auto-login error: " + ex.Message);
                        SupabaseService.DeleteCredentials();
                    }
                }
                else
                {
                    Debug.WriteLine("[ExtendedSplash] No saved credentials found");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[ExtendedSplash] Auto-login error: " + ex.Message);
                SupabaseService.DeleteCredentials();
            }
        }

        private async Task LoadAppsFromJson()
        {
            try
            {
                Debug.WriteLine("[ExtendedSplash] Loading apps...");

                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    string json = await client.GetStringAsync("http://wp7revival.atwebpages.com/data/apps.json");
                    var appList = JsonConvert.DeserializeObject<List<StoreApp>>(json);

                    var reviewStatsDict = await SupabaseService.GetAllReviewStats();

                    foreach (var app in appList)
                    {
                        ReviewStats stats;
                        if (reviewStatsDict.TryGetValue(app.Id, out stats))
                        {
                            app.ReviewStats = stats;
                        }
                        else
                        {
                            app.ReviewStats = new ReviewStats { AverageRating = 0, ReviewCount = 0 };
                        }

                        loadedApps.Add(app);
                    }

                    allAppsForStats = appList;
                    Debug.WriteLine("[ExtendedSplash] Loaded " + loadedApps.Count + " apps");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[ExtendedSplash] Error loading apps: " + ex.Message);
            }
        }

        private void DismissExtendedSplash()
        {
            Debug.WriteLine("[ExtendedSplash] Navigating to MainPage...");

            // Store loaded data in static App properties
            App.LoadedApps = loadedApps;
            App.AllAppsForStats = allAppsForStats;

            // Create a frame for navigation
            var rootFrame = new Frame();
            rootFrame.Navigate(typeof(MainPage));

            // Set the frame as window content
            Window.Current.Content = rootFrame;

            Debug.WriteLine("[ExtendedSplash] Navigation complete");
        }
    }
}