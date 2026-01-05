using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;

namespace Win81StoreRevival
{
    public sealed partial class PublisherAppsPage : Page
    {
        private string publisherName;
        private List<StoreApp> allApps;

        public PublisherAppsPage()
        {
            this.InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (e.Parameter is string)
            {
                publisherName = e.Parameter as string;
                PublisherTitle.Text = $"{publisherName}";
                await LoadAndFilterApps();
            }
            else if (e.Parameter is PublisherPageData)
            {
                var pageData = e.Parameter as PublisherPageData;
                publisherName = pageData.PublisherName;
                PublisherTitle.Text = $"{publisherName}";
                await LoadAndFilterApps();
            }
        }

        private async Task LoadAndFilterApps()
        {
            try
            {
                // Show loading
                AppsGridView.ItemsSource = null;
                LoadingPanel.Visibility = Visibility.Visible;
                NoAppsPanel.Visibility = Visibility.Collapsed;
                AppsGridView.Visibility = Visibility.Collapsed;

                // Load all apps from JSON
                const string AppsJsonUrl = "http://8store.dankassassin368.com/data/apps.json";

                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    client.DefaultRequestHeaders.Add("User-Agent", "Win81StoreRevival/1.0");

                    var json = await client.GetStringAsync(AppsJsonUrl);
                    allApps = Newtonsoft.Json.JsonConvert.DeserializeObject<List<StoreApp>>(json);

                    Debug.WriteLine($"Loaded {allApps.Count} total apps");
                    Debug.WriteLine($"Looking for publisher: '{publisherName}'");

                    // Filter apps by publisher (case-insensitive)
                    var publisherApps = allApps
                        .Where(app => app.Publisher != null &&
                               app.Publisher.Equals(publisherName, StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    Debug.WriteLine($"Found {publisherApps.Count} apps for publisher: {publisherName}");

                    // Update UI
                    AppsGridView.ItemsSource = publisherApps;
                    LoadingPanel.Visibility = Visibility.Collapsed;

                    if (publisherApps.Count > 0)
                    {
                        AppsGridView.Visibility = Visibility.Visible;
                        NoAppsPanel.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        NoAppsText.Text = $"No apps found for publisher: {publisherName}";
                        AppsGridView.Visibility = Visibility.Collapsed;
                        NoAppsPanel.Visibility = Visibility.Visible;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error loading apps: {ex.Message}");
                LoadingPanel.Visibility = Visibility.Collapsed;
                NoAppsText.Text = $"Error loading apps: {ex.Message}";
                AppsGridView.Visibility = Visibility.Collapsed;
                NoAppsPanel.Visibility = Visibility.Visible;
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
            {
                Frame.GoBack();
            }
            else
            {
                Frame.Navigate(typeof(MainPage));
            }
        }

        private void AppItem_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var grid = sender as Grid;
            if (grid != null)
            {
                var selectedApp = grid.DataContext as StoreApp;
                if (selectedApp != null)
                {
                    // Navigate to app details page
                    Frame.Navigate(typeof(AppDetailsPage), selectedApp);
                }
            }
        }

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

        public class PublisherPageData
        {
            public string PublisherName { get; set; }
            public List<StoreApp> PublisherApps { get; set; }
        }
    }
}