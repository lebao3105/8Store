using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.UI.ApplicationSettings;
using Windows.UI.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;
using Newtonsoft.Json;
using Windows.UI;
using Windows.Networking.BackgroundTransfer;
using Windows.UI.Xaml.Media.Animation;

namespace Win81StoreRevival
{
    public sealed partial class MainPage : Page
    {
        private const string CURRENT_VERSION = "3.0.0.0";
        private const string VERSION_CHECK_URL = "http://8store.dankassassin368.com/updates/version.json";
        private const string UPDATE_URL = "http://droidjacks4.helioho.st/update.appx";
        private const string AppsJsonUrl = "http://8store.dankassassin368.com/data/apps.json";

        private ObservableCollection<StoreApp> allApps = new ObservableCollection<StoreApp>();
        private ObservableCollection<StoreApp> specialPicksApps = new ObservableCollection<StoreApp>();
        private ObservableCollection<StoreApp> featuredApps = new ObservableCollection<StoreApp>();
        private List<StoreApp> allAppsForStats;

        // For tracking download progress
        private DownloadOperation downloadOperation;
        private BackgroundDownloader downloader;
        private StorageFile downloadedFile;

        public MainPage()
        {
            this.InitializeComponent();
            this.Loaded += MainPage_Loaded;
        }

        private async void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            Debug.WriteLine("[MainPage] Loaded - ExtendedSplash should have loaded everything");

            try
            {
                // ALWAYS try auto-login regardless of whether apps are loaded
                Debug.WriteLine("[MainPage] Starting auto-login check...");
                await ProcessAutoLoginWithSignOut();

                // Now check if apps are loaded
                if (allApps.Count == 0)
                {
                    Debug.WriteLine("[MainPage] WARNING: No apps loaded, loading now...");
                    await LoadAppsFromJsonAndAccount();
                }
                else
                {
                    Debug.WriteLine("[MainPage] Apps already loaded (" + allApps.Count + " apps), updating UI");
                }

                // Always update the account UI to reflect login status
                await UpdateAccountUIAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[MainPage] Error in MainPage_Loaded: " + ex.Message);
            }
        }

        private async Task ProcessAutoLoginWithSignOut()
        {
            try
            {
                Debug.WriteLine("=== MAINPAGE AUTO-LOGIN PROCESS ===");

                var credentials = SupabaseService.LoadCredentials();
                if (credentials != null)
                {
                    Debug.WriteLine("Found saved credentials for: " + credentials.Item1);

                    // 1. Always sign out first
                    SupabaseService.SignOut();
                    Debug.WriteLine("Signed out to clear stale session");

                    // 2. Try to sign in
                    try
                    {
                        Debug.WriteLine("Attempting auto-login...");
                        UserAccount user = await SupabaseService.SignInNoSave(credentials.Item1, credentials.Item2);

                        if (user != null)
                        {
                            Debug.WriteLine("Auto-login successful for: " + user.Username);
                        }
                        else
                        {
                            Debug.WriteLine("Auto-login failed - deleting invalid credentials");
                            SupabaseService.DeleteCredentials();
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("Auto-login error: " + ex.Message);
                        Debug.WriteLine("Deleting invalid credentials");
                        SupabaseService.DeleteCredentials();
                    }
                }
                else
                {
                    Debug.WriteLine("No saved credentials found");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[ProcessAutoLoginWithSignOut] Error: " + ex.Message);
            }
        }

        private async Task LoadAppsFromJsonAndAccount()
        {
            try
            {
                Debug.WriteLine("Starting to load apps...");
                await LoadAppsFromJson();
                await LoadAccountDataAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[MainPage] Error loading: " + ex.Message);
            }
        }

        private async Task LoadAppsFromJsonAndAccountWithAutoLogin()
        {
            try
            {
                Debug.WriteLine("=== AUTO-LOGIN PROCESS ===");

                // Try auto-login
                var credentials = SupabaseService.LoadCredentials();
                if (credentials != null)
                {
                    Debug.WriteLine("Found saved credentials for: " + credentials.Item1);
                    SupabaseService.SignOut(); // Clear stale session

                    try
                    {
                        Debug.WriteLine("Attempting auto-login...");
                        UserAccount user = await SupabaseService.SignInNoSave(credentials.Item1, credentials.Item2);

                        if (user != null)
                        {
                            Debug.WriteLine("Auto-login successful for: " + user.Username);
                        }
                        else
                        {
                            Debug.WriteLine("Auto-login failed - deleting invalid credentials");
                            SupabaseService.DeleteCredentials();
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("Auto-login error: " + ex.Message);
                        SupabaseService.DeleteCredentials();
                    }
                }
                else
                {
                    Debug.WriteLine("No saved credentials found");
                }

                // Load apps
                Debug.WriteLine("Starting to load apps...");
                await LoadAppsFromJson();

                // Load account section
                await LoadAccountDataAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[MainPage] Error loading: " + ex.Message);
            }
            finally
            {
                Debug.WriteLine("[MainPage] Loading complete!");
            }
        }

        private async Task CheckForUpdates()
        {
            try
            {
                Debug.WriteLine("Checking for updates from: " + VERSION_CHECK_URL);

                using (HttpClient client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    client.DefaultRequestHeaders.Add("User-Agent", "Win81StoreRevival/1.0");

                    string json = await client.GetStringAsync(VERSION_CHECK_URL);
                    Debug.WriteLine("Successfully loaded version JSON");

                    AppVersionInfo versionInfo = JsonConvert.DeserializeObject<AppVersionInfo>(json);
                    Debug.WriteLine("Latest version: " + versionInfo.LatestVersion + ", Current: " + CURRENT_VERSION);

                    // Compare versions
                    if (IsUpdateRequired(CURRENT_VERSION, versionInfo.LatestVersion))
                    {
                        Debug.WriteLine("Update available!");

                        // Show update dialog
                        await ShowUpdateDialog(versionInfo);
                    }
                    else
                    {
                        Debug.WriteLine("App is up to date.");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("ERROR checking for updates: " + ex.Message);
                // Don't show error to user for failed update check
                // Just continue loading the app
            }
        }

        private bool IsUpdateRequired(string currentVersion, string latestVersion)
        {
            try
            {
                // Simple version comparison
                string[] currentParts = currentVersion.Split('.');
                string[] latestParts = latestVersion.Split('.');

                for (int i = 0; i < Math.Min(currentParts.Length, latestParts.Length); i++)
                {
                    int currentPart = 0;
                    int latestPart = 0;

                    if (int.TryParse(currentParts[i], out currentPart) &&
                        int.TryParse(latestParts[i], out latestPart))
                    {
                        if (latestPart > currentPart)
                            return true;
                        else if (latestPart < currentPart)
                            return false;
                    }
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        private async Task ShowUpdateDialog(AppVersionInfo versionInfo)
        {
            // Create the update dialog using MessageDialog (Windows 8.1 compatible)
            MessageDialog updateDialog = new MessageDialog(
                "Update Available!\n\n" +
                "A new version (" + versionInfo.LatestVersion + ") is available.\n" +
                "Current version: " + CURRENT_VERSION + "\n\n" +
                "Release Notes:\n" + versionInfo.ReleaseNotes + "\n\n" +
                "Would you like to download and install the update now?",
                "Update Available");

            // Add buttons
            updateDialog.Commands.Add(new UICommand("Download & Install", async (command) =>
            {
                await DownloadAndInstallUpdate(versionInfo);
            }));

            updateDialog.Commands.Add(new UICommand("Later", (command) =>
            {
                // If it's a forced update, show warning
                if (versionInfo.ForceUpdate)
                {
                    // Show warning that update is required
                    ShowForceUpdateWarning(versionInfo);
                }
            }));

            // Set default command
            updateDialog.DefaultCommandIndex = 0;

            // Set cancel command
            updateDialog.CancelCommandIndex = 1;

            // Show the dialog
            await updateDialog.ShowAsync();
        }

        private async Task DownloadAndInstallUpdate(AppVersionInfo versionInfo)
        {
            try
            {
                // Get the download URL
                string downloadUrl = versionInfo.DownloadUrl ?? UPDATE_URL;

                // Create a download progress dialog
                MessageDialog progressDialog = new MessageDialog(
                    "Downloading update...\n\n" +
                    "Please wait while the update is being downloaded.\n" +
                    "Do not close the app during download.",
                    "Downloading Update");

                progressDialog.Commands.Add(new UICommand("Cancel"));
                progressDialog.DefaultCommandIndex = 0;
                progressDialog.CancelCommandIndex = 0;

                // Start download
                Uri source = new Uri(downloadUrl);
                string fileName = Path.GetFileName(source.LocalPath);

                if (string.IsNullOrEmpty(fileName))
                {
                    fileName = "update.appx";
                }

                // Create file in temporary folder
                StorageFolder tempFolder = ApplicationData.Current.TemporaryFolder;
                downloadedFile = await tempFolder.CreateFileAsync(fileName, CreationCollisionOption.ReplaceExisting);

                // Create downloader
                downloader = new BackgroundDownloader();
                downloadOperation = downloader.CreateDownload(source, downloadedFile);

                // Create a cancellation token source for user cancellation
                var cancellationTokenSource = new System.Threading.CancellationTokenSource();

                // Show progress dialog and handle cancellation
                var dialogTask = progressDialog.ShowAsync().AsTask();

                // Start download
                var downloadTask = downloadOperation.StartAsync().AsTask();

                // Wait for either dialog to be dismissed or download to complete
                var completedTask = await Task.WhenAny(dialogTask, downloadTask);

                if (completedTask == dialogTask)
                {
                    // User clicked Cancel on the dialog
                    downloadOperation.AttachAsync().Cancel();
                    await ShowMessage("Download Cancelled", "Update download was cancelled.");
                    return;
                }

                // Download completed successfully
                await downloadTask;

                // Ask to install
                await InstallUpdate();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Error downloading update: " + ex.Message);
                await ShowMessage("Download Error", "Failed to download update: " + ex.Message);
            }
        }

        private async Task InstallUpdate()
        {
            try
            {
                if (downloadedFile == null)
                {
                    await ShowMessage("Install Error", "No update file found to install.");
                    return;
                }

                // Show installation dialog
                MessageDialog installDialog = new MessageDialog(
                    "Update downloaded successfully!\n\n" +
                    "File: " + downloadedFile.Name + "\n" +
                    "Size: " + downloadedFile.DateCreated + "\n\n" +
                    "Do you want to install the update now?\n\n" +
                    "Note: The app will close during installation.",
                    "Install Update");

                installDialog.Commands.Add(new UICommand("Install Now", async (command) =>
                {
                    try
                    {
                        // Launch the appx file for installation
                        bool success = await Windows.System.Launcher.LaunchFileAsync(downloadedFile);

                        if (success)
                        {
                            // Close the app (installation will handle the rest)
                            Application.Current.Exit();
                        }
                        else
                        {
                            await ShowMessage("Install Failed", "Could not start installation. Please try installing manually.");
                        }
                    }
                    catch (Exception ex)
                    {
                        await ShowMessage("Install Error", "Installation failed: " + ex.Message);
                    }
                }));

                installDialog.Commands.Add(new UICommand("Install Later", (command) =>
                {
                    // User will install later
                    MessageDialog laterDialog = new MessageDialog(
                        "You can install the update later by:\n" +
                        "1. Go to: " + ApplicationData.Current.TemporaryFolder.Path + "\n" +
                        "2. Find: " + downloadedFile.Name + "\n" +
                        "3. Double-click to install\n\n" +
                        "The update file will be available until you restart your device.",
                        "Install Manually");
                    laterDialog.Commands.Add(new UICommand("OK"));
                    laterDialog.ShowAsync();
                }));

                installDialog.DefaultCommandIndex = 0;
                installDialog.CancelCommandIndex = 1;

                await installDialog.ShowAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Error installing update: " + ex.Message);
                await ShowMessage("Install Error", "Failed to install update: " + ex.Message);
            }
        }

        private async void ShowForceUpdateWarning(AppVersionInfo versionInfo)
        {
            MessageDialog forceDialog = new MessageDialog(
                "This update is REQUIRED to continue using the app.\n\n" +
                "You must update to continue using the application.",
                "Update Required");

            forceDialog.Commands.Add(new UICommand("Download Now", async (command) =>
            {
                await DownloadAndInstallUpdate(versionInfo);
            }));

            // No cancel option for forced updates
            await forceDialog.ShowAsync();
        }

        private async Task ShowMessage(string title, string message)
        {
            MessageDialog dialog = new MessageDialog(message, title);
            dialog.Commands.Add(new UICommand("OK"));
            await dialog.ShowAsync();
        }

        private async Task LoadAppsFromJson()
        {
            try
            {
                Debug.WriteLine("Loading apps from: " + AppsJsonUrl);

                using (HttpClient client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    client.DefaultRequestHeaders.Add("User-Agent", "Win81StoreRevival/1.0");

                    string json = await client.GetStringAsync(AppsJsonUrl);
                    Debug.WriteLine("Successfully loaded JSON");

                    List<StoreApp> appList = JsonConvert.DeserializeObject<List<StoreApp>>(json);
                    Debug.WriteLine("Successfully parsed " + appList.Count + " apps");

                    // ========== FAST METHOD ==========
                    // Get ALL review stats in ONE API call!
                    Dictionary<string, ReviewStats> reviewStatsDict = await SupabaseService.GetAllReviewStats();
                    Debug.WriteLine("Got review stats for " + reviewStatsDict.Count + " apps");

                    // Assign stats to each app
                    foreach (StoreApp app in appList)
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
                    }
                    // ========== END FAST METHOD ==========

                    // Save for stats
                    allAppsForStats = appList;

                    // Clear all collections
                    allApps.Clear();
                    specialPicksApps.Clear();
                    featuredApps.Clear();

                    // Add all apps
                    foreach (StoreApp app in appList)
                    {
                        allApps.Add(app);
                    }

                    // Organize into sections
                    OrganizeAppsIntoSections();

                    // Find and set ItemsSource for controls inside HubSections
                    await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                    {
                        // Find SpecialPicksListView inside HubSection
                        HubSection specialPicksSection = MainHub.Sections[1] as HubSection;
                        if (specialPicksSection != null)
                        {
                            ListView listView = FindChild<ListView>(specialPicksSection, "SpecialPicksListView");
                            if (listView != null)
                            {
                                listView.ItemsSource = specialPicksApps;
                                Debug.WriteLine("Set SpecialPicksListView with " + specialPicksApps.Count + " items");
                            }
                        }

                        // Find FeaturedGridView inside HubSection
                        HubSection featuredSection = MainHub.Sections[2] as HubSection;
                        if (featuredSection != null)
                        {
                            GridView gridView = FindChild<GridView>(featuredSection, "FeaturedGridView");
                            if (gridView != null)
                            {
                                gridView.ItemsSource = featuredApps;
                                Debug.WriteLine("Set FeaturedGridView with " + featuredApps.Count + " items");
                            }
                        }
                    });

                    Debug.WriteLine("=== FINAL COUNTS ===");
                    Debug.WriteLine("Total apps: " + allApps.Count);
                    Debug.WriteLine("Special Picks apps: " + specialPicksApps.Count);
                    Debug.WriteLine("Featured apps: " + featuredApps.Count);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("ERROR: " + ex.Message);
                Debug.WriteLine("StackTrace: " + ex.StackTrace);

                MessageDialog messageDialog = new MessageDialog(
                    "Error loading apps!\n\n" +
                    "Error: " + ex.Message);

                await messageDialog.ShowAsync();
            }
        }

        // Helper method to find controls in HubSection DataTemplates
        private T FindChild<T>(DependencyObject parent, string childName) where T : DependencyObject
        {
            if (parent == null) return null;

            int childrenCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childrenCount; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);

                // Check if this is the control we're looking for
                if (child is T && ((FrameworkElement)child).Name == childName)
                {
                    return (T)child;
                }
                else
                {
                    // Recursively search child elements
                    T result = FindChild<T>(child, childName);
                    if (result != null)
                        return result;
                }
            }
            return null;
        }

        // Handle Grid Tapped event - Navigate to details page
        private void AppItem_Tapped(object sender, TappedRoutedEventArgs e)
        {
            Border border = sender as Border;
            if (border != null)
            {
                StoreApp selectedApp = border.DataContext as StoreApp;
                if (selectedApp != null)
                {
                    Debug.WriteLine("App tapped: " + selectedApp.Name);

                    if (!selectedApp.Id.StartsWith("settings"))
                    {
                        Frame.Navigate(typeof(AppDetailsPage), new AppDetailsNavigationData
                        {
                            App = selectedApp,
                            ShowReviews = true
                        });
                    }
                }
            }
        }

        private async void ShowAboutDialog()
        {
            MessageDialog aboutDialog = new MessageDialog(
                "WINDOWS 8.1 STORE REVIVAL\n\n" +
                "Version: " + CURRENT_VERSION + "\n\n" +
                "© 2025 8Store Revival Project");

            await aboutDialog.ShowAsync();
        }

        private async void SubmitAppsButton_Click(object sender, RoutedEventArgs e)
        {
            await Windows.System.Launcher.LaunchUriAsync(new Uri("http://wp7revival.atwebpages.com"));
        }

        private void CollectionsButton_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(Dependencies));
        }

        private void CategoriesButton_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsPage));
        }

        private async void AccountButton_Click(object sender, RoutedEventArgs e)
        {
            MessageDialog aboutDialog = new MessageDialog(
                "Codename: 8Store Beta\n\n" +
                "Version: " + CURRENT_VERSION + "\n\n" +
                "© 2025 by ChockingNetDude | Alternative store for windows 8.1+");

            await aboutDialog.ShowAsync();
        }

        private void Image_ImageFailed(object sender, ExceptionRoutedEventArgs e)
        {
            Image image = sender as Image;
            if (image != null)
            {
                Debug.WriteLine("Image failed to load: " + e.ErrorMessage);

                try
                {
                    Uri fallbackUri = new Uri("https://cdn-icons-png.flaticon.com/512/149/149452.png");
                    BitmapImage bitmapImage = new BitmapImage(fallbackUri);
                    image.Source = bitmapImage;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Fallback image also failed: " + ex.Message);
                }
            }
        }

        private void OrganizeAppsIntoSections()
        {
            specialPicksApps.Clear();
            featuredApps.Clear();

            if (allApps.Count == 0)
            {
                Debug.WriteLine("No apps to organize");
                return;
            }

            Debug.WriteLine("Organizing " + allApps.Count + " apps into sections...");

            int specialPicksCount = 0;
            for (int i = 0; i < allApps.Count && specialPicksCount < 3; i++)
            {
                if (!allApps[i].Id.StartsWith("settings"))
                {
                    specialPicksApps.Add(allApps[i]);
                    specialPicksCount++;
                    Debug.WriteLine("Special Picks ADDED: " + allApps[i].Name);
                }
            }

            int featuredCount = 0;
            foreach (StoreApp app in allApps)
            {
                if (app.Featured && featuredCount < 12 && !app.Id.StartsWith("settings"))
                {
                    featuredApps.Add(app);
                    featuredCount++;
                    Debug.WriteLine("Featured ADDED: " + app.Name);
                }
            }

            if (featuredCount < 12)
            {
                foreach (StoreApp app in allApps)
                {
                    if (!app.Featured && !app.Id.StartsWith("settings") && featuredCount < 12)
                    {
                        bool alreadyInSpecialPicks = false;
                        foreach (StoreApp specialApp in specialPicksApps)
                        {
                            if (specialApp.Id == app.Id)
                            {
                                alreadyInSpecialPicks = true;
                                break;
                            }
                        }

                        if (!alreadyInSpecialPicks)
                        {
                            featuredApps.Add(app);
                            featuredCount++;
                            Debug.WriteLine("Featured (extra) ADDED: " + app.Name);
                        }
                    }
                }
            }
        }

        private void TopAppsButton_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(AllAppsPage));
        }

        public async void RefreshData()
        {
            await LoadAppsFromJson();
        }

        private async void Border_Tapped(object sender, TappedRoutedEventArgs e)
        {
            await Windows.System.Launcher.LaunchUriAsync(new Uri("http://wp7revival.atwebpages.com"));
        }

        // SPOTLIGHT APPS - NO REVIEWS
        private void MSNNews_Tapped(object sender, TappedRoutedEventArgs e)
        {
            StoreApp app = new StoreApp
            {
                Id = "192",
                Name = "Cut The Rope Full",
                Publisher = "ZeptoLab",
                Version = "1.0.0.0",
                DownloadUrl = "https://dankassassin368.com/Stuff/APPX/Retiled%20Project/Apptravaganza!/Cut%20The%20Rope/8.1/x86/ZeptoLabUKLimited.CutTheRope_1.2.0.43_x86__sq9zxnwrk84pj.appx",
                IconUrl = "https://is2-ssl.mzstatic.com/image/thumb/Purple2/v4/57/2e/c3/572ec341-c56a-00c6-7486-fe80c30d709c/pr_source.png/0x0ss-85.jpg",
                Description = "Cut the Rope is a physics-based puzzle video game developed by ZeptoLab and published by Chillingo for iOS, Android, Windows Phone, web browsers, Nintendo DSi, and Nintendo 3DS. The game was succeeded by Cut the Rope: Experiments in 2011 while a direct sequel, Cut the Rope 2, was released in 2013.",
                Featured = false,
                ReviewStats = new ReviewStats { AverageRating = 0, ReviewCount = 0 }
            };

            Frame.Navigate(typeof(AppDetailsPage), new AppDetailsNavigationData
            {
                App = app,
                ShowReviews = false  // Spotlight app - NO reviews
            });
        }

        private void OTS_Tapped(object sender, TappedRoutedEventArgs e)
        {
            StoreApp app = new StoreApp
            {
                Id = "4",
                Name = "OpenTracks Desktop",
                Publisher = "ChockingNetDude",
                Version = "0.3.0",
                DownloadUrl = "https://dankassassin368.com//Stuff//APPX//Windows%208.1%20APPX%20Files//Apps//OpenTracks%20Desktop//OpenTracksDesktop_B3.appx",
                IconUrl = "https://i.ibb.co//Rkbr6LgC//757de76ad56f84e8eb563b9629468167.png",
                Description = "Your best Online Music App!",
                Featured = false,
                ReviewStats = new ReviewStats { AverageRating = 0, ReviewCount = 0 }
            };

            Frame.Navigate(typeof(AppDetailsPage), new AppDetailsNavigationData
            {
                App = app,
                ShowReviews = false  // Spotlight app - NO reviews
            });
        }

        private void Fresh_Tapped(object sender, TappedRoutedEventArgs e)
        {
            StoreApp app = new StoreApp
            {
                Id = "206",
                Name = "YouTube",
                Publisher = "LegacyProjects",
                Version = "1.0.0.2",
                DownloadUrl = "http://legacyprojects.ru/youtube/metro/YouTube.Windows_1.0.0.2_AnyCPU.appxbundle",
                IconUrl = "https://newvintage.org/wp-content/uploads/2021/03/youtube_web.jpeg",
                Description = "YouTube client based on YouTube API Legacy https://github.com/zemonkamin/ytapilegacy .",
                Featured = false,
                ReviewStats = new ReviewStats { AverageRating = 0, ReviewCount = 0 }
            };

            Frame.Navigate(typeof(AppDetailsPage), new AppDetailsNavigationData
            {
                App = app,
                ShowReviews = false  // Spotlight app - NO reviews
            });
        }

        private void Accu_Tapped(object sender, TappedRoutedEventArgs e)
        {
            StoreApp app = new StoreApp
            {
                Id = "180",
                Name = "Twitter (Bluetweety)",
                Publisher = "migbrunluz",
                Version = "1.1.13.8",
                DownloadUrl = "https://dankassassin368.com/Stuff/APPX/Retiled%20Project/Apptravaganza!/Twitter%20(Bluetweety)/9E2F88E3.Twitter_1.1.13.8_x86__wgeqdkkx372wm.appx",
                IconUrl = "http://images.weserv.nl/?url=https://i.ibb.co/WjnmYZz/Logo-scale-180.png",
                Description = "Twitter for Windows 8 offers a redesigned app for real-time updates and self-expression with support for multiple accounts.",
                Featured = false,
                ReviewStats = new ReviewStats { AverageRating = 0, ReviewCount = 0 }
            };

            Frame.Navigate(typeof(AppDetailsPage), new AppDetailsNavigationData
            {
                App = app,
                ShowReviews = false  // Spotlight app - NO reviews
            });
        }

        private void Border_Tapped_1(object sender, TappedRoutedEventArgs e)
        {
            Frame.Navigate(typeof(AllAppsPage));
        }

        // Add this method to manually check for updates
        public async void CheckForUpdatesManually()
        {
            await CheckForUpdates();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            SettingsPane.GetForCurrentView().CommandsRequested += OnCommandsRequested;
        }

        private void OnCommandsRequested(SettingsPane sender, SettingsPaneCommandsRequestedEventArgs args)
        {
            args.Request.ApplicationCommands.Clear();

            args.Request.ApplicationCommands.Add(
                new SettingsCommand("general", "General",
                (cmd) => OpenSettingsFlyout(typeof(GeneralSettingsFlyout))));

            args.Request.ApplicationCommands.Add(
                new SettingsCommand("about", "About",
                (cmd) => OpenSettingsFlyout(typeof(AboutSettingsFlyout))));
        }

        private void OpenSettingsFlyout(Type flyoutType)
        {
            SettingsFlyout flyout = (SettingsFlyout)Activator.CreateInstance(flyoutType);
            flyout.Show();
        }

        // ACCOUNT FUNCTIONALITY
        private async Task LoadAccountDataAsync()
        {
            try
            {
                // Load apps for stats
                const string AppsJsonUrl = "http://wp7revival.atwebpages.com/data/apps.json";
                using (HttpClient client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    string json = await client.GetStringAsync(AppsJsonUrl);
                    allAppsForStats = JsonConvert.DeserializeObject<List<StoreApp>>(json);
                }

                // Update account UI
                await UpdateAccountUIAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Error loading account data: " + ex.Message);
            }
        }

        private async Task UpdateAccountUIAsync()
        {
            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                try
                {
                    // Find account section controls
                    HubSection accountSection = MainHub.Sections[3] as HubSection;
                    if (accountSection != null)
                    {
                        // Find controls using helper method
                        StackPanel notLoggedInPanel = FindChild<StackPanel>(accountSection, "NotLoggedInPanel");
                        StackPanel loggedInPanel = FindChild<StackPanel>(accountSection, "LoggedInPanel");
                        TextBlock accountWelcomeText = FindChild<TextBlock>(accountSection, "AccountWelcomeText");
                        TextBlock accountEmailText = FindChild<TextBlock>(accountSection, "AccountEmailText");
                        TextBlock totalAppsText = FindChild<TextBlock>(accountSection, "TotalAppsText");
                        TextBlock publishersText = FindChild<TextBlock>(accountSection, "PublishersText");

                        // Update stats
                        if (totalAppsText != null && allAppsForStats != null)
                        {
                            totalAppsText.Text = allAppsForStats.Count.ToString();
                        }

                        if (publishersText != null && allAppsForStats != null)
                        {
                            int uniquePublishers = allAppsForStats
                                .Select(a => a.Publisher)
                                .Distinct()
                                .Count();
                            publishersText.Text = uniquePublishers.ToString();
                        }

                        // Update login state
                        UserAccount currentUser = SupabaseService.GetCurrentUser();

                        if (notLoggedInPanel != null && loggedInPanel != null)
                        {
                            if (currentUser == null)
                            {
                                // Not logged in
                                notLoggedInPanel.Visibility = Visibility.Visible;
                                loggedInPanel.Visibility = Visibility.Collapsed;
                            }
                            else
                            {
                                // Logged in
                                notLoggedInPanel.Visibility = Visibility.Collapsed;
                                loggedInPanel.Visibility = Visibility.Visible;

                                if (accountWelcomeText != null)
                                    accountWelcomeText.Text = "Welcome, " + currentUser.Username + "!";

                                if (accountEmailText != null)
                                    accountEmailText.Text = currentUser.Email;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Error updating account UI: " + ex.Message);
                }
            });
        }

        // Account button event handlers
        private void AccountLoginButton_Click(object sender, RoutedEventArgs e)
        {
            ShowAccountLoginPopup();
        }

        private void AccountRegisterButton_Click(object sender, RoutedEventArgs e)
        {
            ShowAccountRegisterPopup();
        }

        private async void AccountLogoutButton_Click(object sender, RoutedEventArgs e)
        {
            SupabaseService.SignOut();
            await UpdateAccountUIAsync();
        }

        private void ShowAccountLoginPopup()
        {
            // Create popup
            Popup popup = new Popup();
            popup.VerticalOffset = 100;
            popup.HorizontalOffset = 100;
            popup.IsLightDismissEnabled = true;

            // Create content
            Grid grid = new Grid();
            grid.Background = new SolidColorBrush(Colors.White);
            grid.Width = 400;
            grid.Margin = new Thickness(20);

            StackPanel stackPanel = new StackPanel();
            stackPanel.Margin = new Thickness(10);

            TextBlock title = new TextBlock();
            title.Text = "Sign In";
            title.FontSize = 24;
            title.FontWeight = Windows.UI.Text.FontWeights.Bold;
            title.Margin = new Thickness(0, 0, 0, 20);

            TextBox emailBox = new TextBox();
            emailBox.PlaceholderText = "Email";
            emailBox.Width = 300;
            emailBox.Margin = new Thickness(0, 0, 0, 10);

            PasswordBox passwordBox = new PasswordBox();
            passwordBox.PlaceholderText = "Password";
            passwordBox.Width = 300;
            passwordBox.Margin = new Thickness(0, 0, 0, 20);

            StackPanel buttonStack = new StackPanel();
            buttonStack.Orientation = Orientation.Horizontal;
            buttonStack.HorizontalAlignment = HorizontalAlignment.Right;

            Button loginButton = new Button();
            loginButton.Content = "Sign In";
            loginButton.Background = new SolidColorBrush(Color.FromArgb(255, 0, 170, 79));
            loginButton.Foreground = new SolidColorBrush(Colors.White);
            loginButton.Padding = new Thickness(20, 10, 20, 10);
            loginButton.Margin = new Thickness(5, 0, 0, 0);
            loginButton.Click += async (s, args) =>
            {
                popup.IsOpen = false;
                await ProcessAccountLogin(emailBox.Text, passwordBox.Password);
            };

            Button cancelButton = new Button();
            cancelButton.Content = "Cancel";
            cancelButton.Background = new SolidColorBrush(Colors.Transparent);
            cancelButton.Foreground = new SolidColorBrush(Colors.Black);
            cancelButton.BorderBrush = new SolidColorBrush(Colors.Gray);
            cancelButton.BorderThickness = new Thickness(1);
            cancelButton.Padding = new Thickness(20, 10, 20, 10);
            cancelButton.Click += (s, args) =>
            {
                popup.IsOpen = false;
            };

            buttonStack.Children.Add(cancelButton);
            buttonStack.Children.Add(loginButton);

            stackPanel.Children.Add(title);
            stackPanel.Children.Add(emailBox);
            stackPanel.Children.Add(passwordBox);
            stackPanel.Children.Add(buttonStack);

            grid.Children.Add(stackPanel);
            popup.Child = grid;
            popup.IsOpen = true;
        }

        private async Task ProcessAccountLogin(string email, string password)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                await ShowMessageAsync("Please enter email and password", "Error");
                return;
            }

            try
            {
                Debug.WriteLine("[LOGIN DEBUG] Starting login for: " + email);
                Debug.WriteLine("[LOGIN DEBUG] Password length: " + password.Length);

                UserAccount user = await SupabaseService.SignIn(email, password);

                if (user != null)
                {
                    Debug.WriteLine("[LOGIN SUCCESS] User: " + user.Username + ", ID: " + user.Id);
                    await ShowMessageAsync("Welcome back, " + user.Username + "!", "Success");
                    await UpdateAccountUIAsync();
                }
                else
                {
                    Debug.WriteLine("[LOGIN FAILED] User object is null");
                    await ShowMessageAsync("Login failed: No user data returned", "Error");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[LOGIN ERROR] Exception: " + ex.Message);
                Debug.WriteLine("[LOGIN ERROR] StackTrace: " + ex.StackTrace);

                // Show more detailed error message
                string errorMsg = "Login failed: " + ex.Message;
                if (ex.InnerException != null)
                {
                    errorMsg += "\nInner: " + ex.InnerException.Message;
                }

                await ShowMessageAsync(errorMsg, "Error");
            }
        }

        private async Task ProcessAccountRegister(string email, string username, string password, string confirmPassword)
        {
            Debug.WriteLine("[SIGNUP DEBUG] Starting registration...");
            Debug.WriteLine("[SIGNUP DEBUG] Email: " + email);
            Debug.WriteLine("[SIGNUP DEBUG] Username: " + username);
            Debug.WriteLine("[SIGNUP DEBUG] Password length: " + password.Length);
            Debug.WriteLine("[SIGNUP DEBUG] Confirm length: " + confirmPassword.Length);

            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                Debug.WriteLine("[SIGNUP ERROR] Missing required fields");
                await ShowMessageAsync("Please fill all fields", "Error");
                return;
            }

            if (password != confirmPassword)
            {
                Debug.WriteLine("[SIGNUP ERROR] Password mismatch");
                await ShowMessageAsync("Passwords don't match", "Error");
                return;
            }

            try
            {
                Debug.WriteLine("[SIGNUP DEBUG] Calling SupabaseService.SignUp...");

                UserAccount user = await SupabaseService.SignUp(email, password, username);

                if (user != null)
                {
                    Debug.WriteLine("[SIGNUP SUCCESS] User created: " + user.Username + ", ID: " + user.Id + ", Email: " + user.Email);
                    await ShowMessageAsync("Account created! Welcome, " + user.Username + "!", "Success");
                    await UpdateAccountUIAsync();
                }
                else
                {
                    Debug.WriteLine("[SIGNUP FAILED] User object is null");
                    await ShowMessageAsync("Sign up failed: No user data returned", "Error");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[SIGNUP ERROR] Exception: " + ex.Message);
                Debug.WriteLine("[SIGNUP ERROR] StackTrace: " + ex.StackTrace);

                // Show more detailed error message
                string errorMsg = "Sign up failed: " + ex.Message;
                if (ex.InnerException != null)
                {
                    errorMsg += "\nInner: " + ex.InnerException.Message;
                }

                await ShowMessageAsync(errorMsg, "Error");
            }
        }

        private void ShowAccountRegisterPopup()
        {
            // Create popup
            Popup popup = new Popup();
            popup.VerticalOffset = 100;
            popup.HorizontalOffset = 100;
            popup.IsLightDismissEnabled = true;

            // Create content
            Grid grid = new Grid();
            grid.Background = new SolidColorBrush(Colors.White);
            grid.Width = 400;
            grid.Margin = new Thickness(20);

            StackPanel stackPanel = new StackPanel();
            stackPanel.Margin = new Thickness(10);

            TextBlock title = new TextBlock();
            title.Text = "Create Account";
            title.FontSize = 24;
            title.FontWeight = Windows.UI.Text.FontWeights.Bold;
            title.Margin = new Thickness(0, 0, 0, 20);

            TextBox emailBox = new TextBox();
            emailBox.PlaceholderText = "Email";
            emailBox.Width = 300;
            emailBox.Margin = new Thickness(0, 0, 0, 10);

            TextBox usernameBox = new TextBox();
            usernameBox.PlaceholderText = "Username";
            usernameBox.Width = 300;
            usernameBox.Margin = new Thickness(0, 0, 0, 10);

            PasswordBox passwordBox = new PasswordBox();
            passwordBox.PlaceholderText = "Password";
            passwordBox.Width = 300;
            passwordBox.Margin = new Thickness(0, 0, 0, 10);

            PasswordBox confirmPasswordBox = new PasswordBox();
            confirmPasswordBox.PlaceholderText = "Confirm Password";
            confirmPasswordBox.Width = 300;
            confirmPasswordBox.Margin = new Thickness(0, 0, 0, 20);

            StackPanel buttonStack = new StackPanel();
            buttonStack.Orientation = Orientation.Horizontal;
            buttonStack.HorizontalAlignment = HorizontalAlignment.Right;

            Button signupButton = new Button();
            signupButton.Content = "Sign Up";
            signupButton.Background = new SolidColorBrush(Color.FromArgb(255, 0, 170, 79));
            signupButton.Foreground = new SolidColorBrush(Colors.White);
            signupButton.Padding = new Thickness(20, 10, 20, 10);
            signupButton.Margin = new Thickness(5, 0, 0, 0);
            signupButton.Click += async (s, args) =>
            {
                popup.IsOpen = false;
                await ProcessAccountRegister(emailBox.Text, usernameBox.Text, passwordBox.Password, confirmPasswordBox.Password);
            };

            Button cancelButton = new Button();
            cancelButton.Content = "Cancel";
            cancelButton.Background = new SolidColorBrush(Colors.Transparent);
            cancelButton.Foreground = new SolidColorBrush(Colors.Black);
            cancelButton.BorderBrush = new SolidColorBrush(Colors.Gray);
            cancelButton.BorderThickness = new Thickness(1);
            cancelButton.Padding = new Thickness(20, 10, 20, 10);
            cancelButton.Click += (s, args) =>
            {
                popup.IsOpen = false;
            };

            buttonStack.Children.Add(cancelButton);
            buttonStack.Children.Add(signupButton);

            stackPanel.Children.Add(title);
            stackPanel.Children.Add(emailBox);
            stackPanel.Children.Add(usernameBox);
            stackPanel.Children.Add(passwordBox);
            stackPanel.Children.Add(confirmPasswordBox);
            stackPanel.Children.Add(buttonStack);

            grid.Children.Add(stackPanel);
            popup.Child = grid;
            popup.IsOpen = true;
        }

        private async Task ShowMessageAsync(string message, string title)
        {
            MessageDialog dialog = new MessageDialog(message, title);
            await dialog.ShowAsync();
        }

        private void DownloadHubButton_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(DownloadsHub));
        }
    }

    // Update StoreApp class to include ReviewStats
    public class StoreApp
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Publisher { get; set; }
        public string Version { get; set; }
        public string DownloadUrl { get; set; }
        public string IconUrl { get; set; }
        public string Description { get; set; }
        public bool Featured { get; set; }

        // Add this:
        [JsonIgnore]
        public ReviewStats ReviewStats { get; set; }

        public override string ToString()
        {
            return Name + " by " + Publisher + " (v" + Version + ")";
        }
    }

    // New class for version information
    public class AppVersionInfo
    {
        public string LatestVersion { get; set; }
        public string DownloadUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public bool ForceUpdate { get; set; }
        public string MinimumSupportedVersion { get; set; }
    }

    // Navigation data for AppDetailsPage
    public class AppDetailsNavigationData
    {
        public StoreApp App { get; set; }
        public bool ShowReviews { get; set; } = true; // Default to showing reviews
    }
}