using System;
using System.Diagnostics;
using System.Collections.Generic;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Win81StoreRevival
{
    public sealed partial class DownloadsHub : Page
    {
        public DownloadsHub()
        {
            this.InitializeComponent();
            this.Loaded += DownloadsHub_Loaded;
        }

        private void DownloadsHub_Loaded(object sender, RoutedEventArgs e)
        {
            RefreshDownloadsList();

            // Subscribe to download events
            DownloadManager.DownloadProgress += DownloadManager_DownloadProgress;
            DownloadManager.DownloadCompleted += DownloadManager_DownloadCompleted;
        }

        private void DownloadManager_DownloadProgress(object sender, DownloadManager.DownloadProgressEventArgs e)
        {
            // Update UI
            RefreshDownloadsList();
        }

        private void DownloadManager_DownloadCompleted(object sender, DownloadManager.DownloadCompletedEventArgs e)
        {
            // Update UI
            RefreshDownloadsList();
        }

        private void RefreshDownloadsList()
        {
            try
            {
                List<DownloadItem> downloads = DownloadManager.GetActiveDownloads();

                if (ActiveDownloadsListView != null)
                {
                    ActiveDownloadsListView.ItemsSource = downloads;
                }

                // Show/hide empty state
                if (EmptyStatePanel != null)
                {
                    if (downloads.Count == 0)
                    {
                        EmptyStatePanel.Visibility = Visibility.Visible;
                        ActiveDownloadsListView.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        EmptyStatePanel.Visibility = Visibility.Collapsed;
                        ActiveDownloadsListView.Visibility = Visibility.Visible;
                    }
                }

                Debug.WriteLine("[DOWNLOADS HUB] Refreshed: " + downloads.Count + " downloads");
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[DOWNLOADS HUB ERROR] " + ex.Message);
            }
        }

        private void CancelDownload_Click(object sender, RoutedEventArgs e)
        {
            Button button = sender as Button;
            if (button != null && button.Tag != null)
            {
                string fileName = button.Tag.ToString();

                if (!string.IsNullOrEmpty(fileName))
                {
                    DownloadManager.CancelDownload(fileName);
                    RefreshDownloadsList();
                }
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

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            RefreshDownloadsList();
        }
    }
}