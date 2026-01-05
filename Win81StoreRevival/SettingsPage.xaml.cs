using System;
using System.Diagnostics;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;
using Windows.Storage;
using System.Threading.Tasks;
using Windows.UI.Xaml.Media.Imaging;

namespace Win81StoreRevival
{
    public sealed partial class SettingsPage : Page
    {
        private ApplicationDataContainer localSettings;

        public SettingsPage()
        {
            this.InitializeComponent();
            localSettings = ApplicationData.Current.LocalSettings;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            LoadSettings();
        }

        private void LoadSettings()
        {
            // Load last refresh time
            if (localSettings.Values.ContainsKey("LastRefreshTime"))
            {
                var lastRefresh = (DateTimeOffset)localSettings.Values["LastRefreshTime"];
                LastUpdatedText.Text = lastRefresh.ToString("g");
            }
            else
            {
                LastUpdatedText.Text = "Never";
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            // Navigate back to MainPage
            Frame.Navigate(typeof(MainPage));
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await RefreshAppsAsync();
        }

        private void Image_ImageFailed(object sender, Windows.UI.Xaml.ExceptionRoutedEventArgs e)
        {
            var image = sender as Windows.UI.Xaml.Controls.Image;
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

        private async Task RefreshAppsAsync()
        {
            try
            {
                // Show loading
                LoadingPanel.Visibility = Visibility.Visible;
                RefreshButton.IsEnabled = false;
                StatusMessage.Visibility = Visibility.Collapsed;

                Debug.WriteLine("Refreshing apps from settings page...");

                // Simulate refresh delay (remove in production)
                await Task.Delay(1000);

                // Navigate to MainPage to trigger refresh
                Frame.Navigate(typeof(MainPage), "refresh");

                // Update last refresh time
                var now = DateTimeOffset.Now;
                localSettings.Values["LastRefreshTime"] = now;
                LastUpdatedText.Text = now.ToString("g");

                // Show success message
                StatusMessage.Text = "Apps refreshed successfully!";
                StatusMessage.Foreground = new Windows.UI.Xaml.Media.SolidColorBrush(
                    Windows.UI.Color.FromArgb(255, 0, 170, 79)); // #00AA4F
                StatusMessage.Visibility = Visibility.Visible;

                // Auto-hide message after 3 seconds
                var timer = new DispatcherTimer();
                timer.Interval = TimeSpan.FromSeconds(3);
                timer.Tick += (s, args) =>
                {
                    StatusMessage.Visibility = Visibility.Collapsed;
                    timer.Stop();
                };
                timer.Start();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error refreshing apps: {ex.Message}");

                // Show error message
                StatusMessage.Text = $"Error: {ex.Message}";
                StatusMessage.Foreground = new Windows.UI.Xaml.Media.SolidColorBrush(
                    Windows.UI.Color.FromArgb(255, 255, 0, 0)); // Red
                StatusMessage.Visibility = Visibility.Visible;
            }
            finally
            {
                // Hide loading
                LoadingPanel.Visibility = Visibility.Collapsed;
                RefreshButton.IsEnabled = true;
            }
        }

        private void SettingsItem_Tapped(object sender, Windows.UI.Xaml.Input.TappedRoutedEventArgs e)
        {
            // Handle settings item taps if needed
        }
    }
}