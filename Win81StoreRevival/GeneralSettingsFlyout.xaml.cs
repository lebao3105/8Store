using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

// The Settings Flyout item template is documented at http://go.microsoft.com/fwlink/?LinkId=273769

namespace Win81StoreRevival
{
    public sealed partial class GeneralSettingsFlyout : SettingsFlyout
    {
        public GeneralSettingsFlyout()
        {
            this.InitializeComponent();
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await RefreshAppsAsync();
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
                //Frame.Navigate(typeof(MainPage), "refresh");

                // Update last refresh time
                var now = DateTimeOffset.Now;
                //localSettings.Values["LastRefreshTime"] = now;
                //LastUpdatedText.Text = now.ToString("g");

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
    }
}
