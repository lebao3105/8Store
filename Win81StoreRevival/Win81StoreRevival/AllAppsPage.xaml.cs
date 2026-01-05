using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
    public sealed partial class AllAppsPage : Page
    {
        private ObservableCollection<StoreApp> allApps = new ObservableCollection<StoreApp>();
        private ObservableCollection<StoreApp> filteredApps = new ObservableCollection<StoreApp>();
        private const string AppsJsonUrl = "http://wp7revival.atwebpages.com/data/apps.json";
        private bool isSearchMode = false;

        public AllAppsPage()
        {
            this.InitializeComponent();
            this.Loaded += AllAppsPage_LoadedAsync;
            Debug.WriteLine("AllAppsPage constructor called");
        }

        private async void AllAppsPage_LoadedAsync(object sender, RoutedEventArgs e)
        {
            Debug.WriteLine("AllAppsPage_LoadedAsync called");
            await LoadAllAppsFromJsonAsync();
        }

        private async Task LoadAllAppsFromJsonAsync()
        {
            try
            {
                Debug.WriteLine("Loading all apps from: " + AppsJsonUrl);

                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    client.DefaultRequestHeaders.Add("User-Agent", "Win81StoreRevival/1.0");

                    var json = await client.GetStringAsync(AppsJsonUrl);
                    Debug.WriteLine("Successfully loaded JSON from server");

                    var appList = JsonConvert.DeserializeObject<List<StoreApp>>(json);
                    Debug.WriteLine($"Parsed {appList.Count} apps from JSON");

                    // Clear and populate collection on UI thread
                    await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                    {
                        allApps.Clear();
                        filteredApps.Clear();

                        foreach (var app in appList)
                        {
                            allApps.Add(app);
                            filteredApps.Add(app);
                            Debug.WriteLine($"Added: {app.Name}");
                        }

                        AllAppsGridView.ItemsSource = filteredApps;
                        LoadingPanel.Visibility = Visibility.Collapsed;
                        AllAppsGridView.Visibility = Visibility.Visible;
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error loading apps: {ex.Message}");
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                {
                    LoadingPanel.Visibility = Visibility.Collapsed;
                });
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
            {
                Frame.GoBack();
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
                    Debug.WriteLine($"App tapped: {selectedApp.Name}");

                    if (!selectedApp.Id.StartsWith("settings"))
                    {
                        Frame.Navigate(typeof(AppDetailsPage), selectedApp);
                    }
                }
            }
        }

        private async void Image_ImageFailed(object sender, ExceptionRoutedEventArgs e)
        {
            var image = sender as Image;
            if (image != null)
            {
                Debug.WriteLine($"Image failed to load: {e.ErrorMessage}");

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

        // Search functionality
        private void SearchButton_Click(object sender, RoutedEventArgs e)
        {
            EnterSearchMode();
        }

        private void SearchBackButton_Click(object sender, RoutedEventArgs e)
        {
            ExitSearchMode();
        }

        private void EnterSearchMode()
        {
            isSearchMode = true;
            //SearchPanel.Visibility = Visibility.Visible;

            // Push content down when search bar appears
            MainContentArea.Margin = new Thickness(0, 180, 0, 0); // Header (100) + Search (80) = 180

            SearchTextBox.Focus(FocusState.Programmatic);
        }

        private void ExitSearchMode()
        {
            isSearchMode = false;
            //SearchPanel.Visibility = Visibility.Collapsed;
            SearchTextBox.Text = "";
            //ClearSearchButton.Visibility = Visibility.Collapsed;

            // Reset content position when search bar hides
            MainContentArea.Margin = new Thickness(0, 100, 0, 0); // Just header height

            SearchResultsText.Visibility = Visibility.Collapsed;
            NoResultsPanel.Visibility = Visibility.Collapsed;

            // Reset to show all apps
            FilterApps("");
        }

        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            var searchText = SearchTextBox.Text.Trim();

            // Show/hide clear button
            //ClearSearchButton.Visibility = string.IsNullOrEmpty(searchText) ?
                //Visibility.Collapsed : Visibility.Visible;

            // Filter apps
            FilterApps(searchText);
        }

        private void SearchTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                // Hide virtual keyboard
                SearchTextBox.IsEnabled = false;
                SearchTextBox.IsEnabled = true;
            }
            else if (e.Key == Windows.System.VirtualKey.Escape)
            {
                ExitSearchMode();
            }
        }

        private void ClearSearchButton_Click(object sender, RoutedEventArgs e)
        {
            SearchTextBox.Text = "";
            SearchTextBox.Focus(FocusState.Programmatic);
        }

        private void FilterApps(string searchText)
        {
            if (string.IsNullOrWhiteSpace(searchText))
            {
                // Clear and repopulate with all apps
                filteredApps.Clear();
                foreach (var app in allApps)
                {
                    filteredApps.Add(app);
                }

                SearchResultsText.Visibility = Visibility.Collapsed;
                NoResultsPanel.Visibility = Visibility.Collapsed;
                AllAppsGridView.Visibility = Visibility.Visible;
            }
            else
            {
                // Filter apps
                var searchLower = searchText.ToLower();

                // Create new filtered list
                var newFilteredApps = allApps.Where(app =>
                    app.Name.ToLower().Contains(searchLower) ||
                    app.Publisher.ToLower().Contains(searchLower) ||
                    (app.Description != null && app.Description.ToLower().Contains(searchLower)) ||
                    (app.Version != null && app.Version.ToLower().Contains(searchLower)) ||
                    (app.Id != null && app.Id.ToLower().Contains(searchLower))
                ).ToList();

                // Update filteredApps collection
                filteredApps.Clear();
                foreach (var app in newFilteredApps)
                {
                    filteredApps.Add(app);
                }

                // Update UI
                if (filteredApps.Count > 0)
                {
                    SearchResultsText.Text = $"{filteredApps.Count} app{(filteredApps.Count == 1 ? "" : "s")} found";
                    SearchResultsText.Visibility = Visibility.Visible;
                    NoResultsPanel.Visibility = Visibility.Collapsed;
                    AllAppsGridView.Visibility = Visibility.Visible;
                }
                else
                {
                    SearchResultsText.Visibility = Visibility.Collapsed;
                    NoResultsPanel.Visibility = Visibility.Visible;
                    AllAppsGridView.Visibility = Visibility.Collapsed;
                }
            }
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            // Focus on search if coming from search activation
            if (e.Parameter is string && (string)e.Parameter == "search")
            {
                EnterSearchMode();
            }
        }
    }
}