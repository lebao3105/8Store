using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net.Http;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.UI.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;

namespace Win81StoreRevival
{
    public sealed partial class MainPage : Page
    {
        private ObservableCollection<StoreApp> allApps = new ObservableCollection<StoreApp>();
        private ObservableCollection<StoreApp> specialPicksApps = new ObservableCollection<StoreApp>();
        private ObservableCollection<StoreApp> featuredApps = new ObservableCollection<StoreApp>();

        private const string AppsJsonUrl = "http://wp7revival.atwebpages.com/data/apps.json";

        public MainPage()
        {
            this.InitializeComponent();
            this.Loaded += MainPage_Loaded;

        }

        private async void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            Debug.WriteLine("MainPage Loaded - Starting to load apps...");
            await LoadAppsFromJson();
        }

        private async Task LoadAppsFromJson()
        {
            try
            {
                Debug.WriteLine("Loading apps from: " + AppsJsonUrl);

                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    client.DefaultRequestHeaders.Add("User-Agent", "Win81StoreRevival/1.0");

                    var json = await client.GetStringAsync(AppsJsonUrl);
                    Debug.WriteLine("Successfully loaded JSON");

                    var appList = JsonConvert.DeserializeObject<List<StoreApp>>(json);
                    Debug.WriteLine($"Successfully parsed {appList.Count} apps");

                    // Clear all collections
                    allApps.Clear();
                    specialPicksApps.Clear();
                    featuredApps.Clear();

                    // Add all apps
                    foreach (var app in appList)
                    {
                        allApps.Add(app);
                    }

                    // Organize into sections
                    OrganizeAppsIntoSections();

                    // Find and set ItemsSource for controls inside HubSections
                    await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                    {
                        // Find SpecialPicksListView inside HubSection
                        var specialPicksSection = MainHub.Sections[1] as HubSection;
                        if (specialPicksSection != null)
                        {
                            var listView = FindChild<ListView>(specialPicksSection, "SpecialPicksListView");
                            if (listView != null)
                            {
                                listView.ItemsSource = specialPicksApps;
                                Debug.WriteLine($"Set SpecialPicksListView with {specialPicksApps.Count} items");
                            }
                        }

                        // Find FeaturedGridView inside HubSection
                        var featuredSection = MainHub.Sections[2] as HubSection;
                        if (featuredSection != null)
                        {
                            var gridView = FindChild<GridView>(featuredSection, "FeaturedGridView");
                            if (gridView != null)
                            {
                                gridView.ItemsSource = featuredApps;
                                Debug.WriteLine($"Set FeaturedGridView with {featuredApps.Count} items");
                            }
                        }
                    });

                    Debug.WriteLine($"=== FINAL COUNTS ===");
                    Debug.WriteLine($"Total apps: {allApps.Count}");
                    Debug.WriteLine($"Special Picks apps: {specialPicksApps.Count}");
                    Debug.WriteLine($"Featured apps: {featuredApps.Count}");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ERROR: {ex.Message}");
                Debug.WriteLine($"StackTrace: {ex.StackTrace}");

                var messageDialog = new MessageDialog(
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
                var child = VisualTreeHelper.GetChild(parent, i);

                // Check if this is the control we're looking for
                if (child is T && ((FrameworkElement)child).Name == childName)
                {
                    return (T)child;
                }
                else
                {
                    // Recursively search child elements
                    var result = FindChild<T>(child, childName);
                    if (result != null)
                        return result;
                }
            }
            return null;
        }

        // Handle Grid Tapped event - Navigate to details page
        private void AppItem_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var grid = sender as Grid;
            if (grid != null)
            {
                var selectedApp = grid.DataContext as StoreApp;
                if (selectedApp != null)
                {
                    Debug.WriteLine($"App tapped: {selectedApp.Name}");

                    if (!selectedApp.Id.StartsWith("settings"))
                    {
                        Frame.Navigate(typeof(AppDetailsPage), selectedApp);
                    }
                }
            }
        }

        private async void ShowAboutDialog()
        {
            var aboutDialog = new MessageDialog(
                "WINDOWS 8.1 STORE REVIVAL\n\n" +
                "Version: 1.0.0\n\n" +
                "© 2024 Store Revival Project");

            await aboutDialog.ShowAsync();
        }

        private async void SubmitAppsButton_Click(object sender, RoutedEventArgs e)
        {
            await Windows.System.Launcher.LaunchUriAsync(new Uri("http://wp7revival.atwebpages.com"));
        }

        private void CollectionsButton_Click(object sender, RoutedEventArgs e)
        {
            // Navigate to Collections page
            Frame.Navigate(typeof(Dependencies));
        }

        private void CategoriesButton_Click(object sender, RoutedEventArgs e)
        {
            // Navigate to Settings page  
            Frame.Navigate(typeof(SettingsPage));
        }

        private async void AccountButton_Click(object sender, RoutedEventArgs e)
        {
            var aboutDialog = new MessageDialog(
                "Codename: 8Store Beta\n\n" +
                "Version: 1.1.2.3\n\n" +
                "© 2025 by ChockingNetDude | Alternative store for windows 8.1+");

            await aboutDialog.ShowAsync();
        }

        // Keep ImageFailed handler
        private void Image_ImageFailed(object sender, ExceptionRoutedEventArgs e)
        {
            var image = sender as Image;
            if (image != null)
            {
                Debug.WriteLine($"Image failed to load: {e.ErrorMessage}");

                // Try to load a fallback image
                try
                {
                    var fallbackUri = new Uri("https://cdn-icons-png.flaticon.com/512/149/149452.png");
                    var bitmapImage = new BitmapImage(fallbackUri);
                    image.Source = bitmapImage;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Fallback image also failed: {ex.Message}");
                }
            }
        }

        // Update OrganizeAppsIntoSections to limit Special Picks to 3 items
        private void OrganizeAppsIntoSections()
        {
            // Clear sections
            specialPicksApps.Clear();
            featuredApps.Clear();

            if (allApps.Count == 0)
            {
                Debug.WriteLine("No apps to organize");
                return;
            }

            Debug.WriteLine($"Organizing {allApps.Count} apps into sections...");

            // SECTION 1: SPECIAL PICKS - Limit to 3 items
            int specialPicksCount = 0;
            for (int i = 0; i < allApps.Count && specialPicksCount < 3; i++)
            {
                // Skip settings apps
                if (!allApps[i].Id.StartsWith("settings"))
                {
                    specialPicksApps.Add(allApps[i]);
                    specialPicksCount++;
                    Debug.WriteLine($"Special Picks ADDED: {allApps[i].Name}");
                }
            }

            // SECTION 2: FEATURED - Apps with Featured = true, limit to 12
            int featuredCount = 0;
            foreach (var app in allApps)
            {
                if (app.Featured && featuredCount < 12 && !app.Id.StartsWith("settings"))
                {
                    featuredApps.Add(app);
                    featuredCount++;
                    Debug.WriteLine($"Featured ADDED: {app.Name}");
                }
            }

            // If not enough featured apps, add some regular ones
            if (featuredCount < 12)
            {
                foreach (var app in allApps)
                {
                    if (!app.Featured && !app.Id.StartsWith("settings") && featuredCount < 12)
                    {
                        // Check if already in special picks
                        bool alreadyInSpecialPicks = false;
                        foreach (var specialApp in specialPicksApps)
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
                            Debug.WriteLine($"Featured (extra) ADDED: {app.Name}");
                        }
                    }
                }
            }
        }

        // Add this event handler for Top Apps button
        private void TopAppsButton_Click(object sender, RoutedEventArgs e)
        {
            // Navigate to AllAppsPage
            Frame.Navigate(typeof(AllAppsPage));
        }

        // Method to refresh data (can be called from Settings page)
        public async void RefreshData()
        {
            await LoadAppsFromJson();
        }

        private async void Border_Tapped(object sender, TappedRoutedEventArgs e)
        {
            await Windows.System.Launcher.LaunchUriAsync(new Uri("http://wp7revival.atwebpages.com"));
        }

        private void MSNNews_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var app = new StoreApp
            {
                Id = "16",
                Name = "CNN for Windows 8",
                Publisher = "Discovery",
                Version = "1.2.3.0",
                DownloadUrl = "https://dankassassin368.com//Stuff//APPX//Windows%208.1%20APPX%20Files//Apps//CNN%20App%20for%20Windows//588E6FFA.CNNAppforWindows_1.2.3.0_neutral__cs8eyncph15zy.appx",
                IconUrl = "https://upload.wikimedia.org//wikipedia//commons//f//fb//Cnn_logo_red_background.png",
                Description = "Discovery and TLC content",
                Featured = false
            };

            Frame.Navigate(typeof(AppDetailsPage), app);
        }

        private void OTS_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var app = new StoreApp
            {
                Id = "1",
                Name = "OpenTracks Desktop",
                Publisher = "ChockingNetDude",
                Version = "0.3.0",
                DownloadUrl = "http://droidjacks4.helioho.st/OpenTracksDesktop_B3.appx",
                IconUrl = "https://icns-pl1.ls.olcdns.com//7ffea5b7ce28eff1a181946f2266535d.png",
                Description = "Your best Online Music App!",
                Featured = false
            };

            Frame.Navigate(typeof(AppDetailsPage), app);
        }

        private void Fresh_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var app = new StoreApp
            {
                Id = "48",
                Name = "Kindle for Windows 8",
                Publisher = "Amazon.INC",
                Version = "1.0.1.40",
                DownloadUrl = "https://dankassassin368.com//Stuff//APPX//Windows%208.1%20APPX%20Files//Apps//Kindle%20For%20Windows%208//AMZNMobileLLC.KindleforWindows8_1.0.1.40_neutral__stfe6vwa9jnbp.appx",
                IconUrl = "https://clipground.com//images//amazon-kindle-logo-png-12.png",
                Description = "Kindle for windows8",
                Featured = false
            };

            Frame.Navigate(typeof(AppDetailsPage), app);
        }

        private void Accu_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var app = new StoreApp
            {
                Id = "7",
                Name = "AccuWeather",
                Publisher = "AccuWeather",
                Version = "2.1.7.2",
                DownloadUrl = "https://dankassassin368.com//Stuff//APPX//Windows%208.1%20APPX%20Files//Apps//AccuWeather//AccuWeather.AccuWeatherforWindows8_2.1.7.2_x64__8zz2pj9h1h1d8.appx",
                IconUrl = "https://www.accuweather.com//images//components//core//base-image-color.jpg",
                Description = "Weather forecast application",
                Featured = true
            };

            Frame.Navigate(typeof(AppDetailsPage), app);
        }

        private void Border_Tapped_1(object sender, TappedRoutedEventArgs e)
        {
            Frame.Navigate(typeof(AllAppsPage));
        }
    }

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

        public override string ToString()
        {
            return $"{Name} by {Publisher} (v{Version})";
        }
    }
}