using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.System;
using Windows.UI.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Win81StoreRevival
{
    public sealed partial class AppDetailsPage : Page
    {
        private StoreApp currentApp;
        private HttpClient httpClient;
        private bool isDownloading = false;

        public AppDetailsPage()
        {
            this.InitializeComponent();
            httpClient = new HttpClient();
            httpClient.Timeout = TimeSpan.FromSeconds(30);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            // Get the app passed from MainPage
            if (e.Parameter is StoreApp)
            {
                currentApp = e.Parameter as StoreApp;
                DataContext = currentApp;

                Debug.WriteLine($"AppDetailsPage loaded for: {currentApp.Name}");
                Debug.WriteLine($"Icon URL: {currentApp.IconUrl}");
                Debug.WriteLine($"Description: {currentApp.Description}");
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            // Clean up HttpClient
            httpClient?.Dispose();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            // Go back to MainPage
            if (Frame.CanGoBack)
            {
                Frame.GoBack();
            }
        }

        private async void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentApp == null || isDownloading)
                return;

            try
            {
                isDownloading = true;
                DownloadStatusText.Text = "Starting download...";
                DownloadButton.IsEnabled = false;
                ReportButton.IsEnabled = false;

                // Show progress bar
                ProgressBarContainer.Visibility = Visibility.Visible;
                DownloadProgressBar.Value = 0;
                ProgressText.Text = "0%";

                Debug.WriteLine($"Attempting to download: {currentApp.Name}");
                Debug.WriteLine($"Download URL: {currentApp.DownloadUrl}");

                // Get the folder for saving files
                var downloadsFolder = KnownFolders.PicturesLibrary;

                // Determine filename
                string fileName = GetFileNameFromUrl(currentApp.DownloadUrl, currentApp.Name, currentApp.Version);

                // Ensure filename is safe
                fileName = MakeValidFileName(fileName);
                var file = await downloadsFolder.CreateFileAsync(fileName, CreationCollisionOption.GenerateUniqueName);

                // Download the file with progress tracking
                await DownloadFileWithProgressAsync(currentApp.DownloadUrl, file);

                // Update status
                DownloadStatusText.Text = $"Download complete!\nSaved as: {file.Name}";

                // Hide progress bar
                await Task.Delay(500); // Brief delay to show 100%
                ProgressBarContainer.Visibility = Visibility.Collapsed;

                // Show success dialog with option to open
                var successDialog = new MessageDialog(
                    "DOWNLOAD COMPLETE!\n\n" +
                    "App: " + currentApp.Name + "\n" +
                    "Publisher: " + currentApp.Publisher + "\n" +
                    "Version: " + currentApp.Version + "\n" +
                    "Saved to: " + downloadsFolder.Name + "\n" +
                    "File: " + file.Name,
                    "Download Complete");

                // Add Open button
                successDialog.Commands.Add(new UICommand("Install", async (command) =>
                {
                    try
                    {
                        // Try to open the file with default app
                        var success = await Launcher.LaunchFileAsync(file);
                        if (!success)
                        {
                            Debug.WriteLine("Could not open file with default app");

                            // Show fallback message
                            var msg = new MessageDialog(
                                "Could not open the file automatically.\n\n" +
                                "Please open it manually from:\n" +
                                downloadsFolder.Name + "\\" + file.Name,
                                "Open Failed");
                            await msg.ShowAsync();
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Error opening file: {ex.Message}");
                        var msg = new MessageDialog(
                            "Error opening file: " + ex.Message + "\n\n" +
                            "Please open it manually from:\n" +
                            downloadsFolder.Name + "\\" + file.Name,
                            "Open Failed");
                        await msg.ShowAsync();
                    }
                }));

                // Add Open Folder button
                successDialog.Commands.Add(new UICommand("Open Downloaded Folder", async (command) =>
                {
                    try
                    {
                        // For Windows 8.1, just show where the file is
                        var folderMsg = new MessageDialog(
                            "File saved to: " + downloadsFolder.Name + "\n\n" +
                            "File name: " + file.Name + "\n\n" +
                            "Please navigate to Pictures Library to find the file.",
                            "File Location");
                        await folderMsg.ShowAsync();
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Error showing folder info: {ex.Message}");
                    }
                }));

                successDialog.Commands.Add(new UICommand("OK"));

                successDialog.DefaultCommandIndex = 0;
                successDialog.CancelCommandIndex = 2;

                await successDialog.ShowAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Download error: {ex.Message}");
                DownloadStatusText.Text = $"Download failed: {ex.Message}";

                // Hide progress bar on error
                ProgressBarContainer.Visibility = Visibility.Collapsed;

                var errorDialog = new MessageDialog(
                    "DOWNLOAD FAILED!\n\n" +
                    "App: " + currentApp.Name + "\n" +
                    "Error: " + ex.Message + "\n\n" +
                    "Make sure the download URL is valid:\n" +
                    currentApp.DownloadUrl,
                    "Download Error");

                await errorDialog.ShowAsync();
            }
            finally
            {
                isDownloading = false;
                DownloadButton.IsEnabled = true;
                ReportButton.IsEnabled = true;
            }
        }

        private async Task DownloadFileWithProgressAsync(string downloadUrl, StorageFile file)
        {
            using (var response = await httpClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();

                var totalBytes = response.Content.Headers.ContentLength ?? -1L;
                var canReportProgress = totalBytes != -1;

                Debug.WriteLine($"Total file size: {(totalBytes == -1 ? "Unknown" : (totalBytes / 1024.0 / 1024.0).ToString("F2") + " MB")}");

                using (var stream = await response.Content.ReadAsStreamAsync())
                using (var fileStream = await file.OpenStreamForWriteAsync())
                {
                    var totalRead = 0L;
                    var buffer = new byte[8192];
                    var isMoreToRead = true;

                    do
                    {
                        var read = await stream.ReadAsync(buffer, 0, buffer.Length);
                        if (read == 0)
                        {
                            isMoreToRead = false;
                        }
                        else
                        {
                            await fileStream.WriteAsync(buffer, 0, read);

                            totalRead += read;

                            // Update progress if we know total size
                            if (canReportProgress)
                            {
                                var progressPercentage = (double)totalRead / totalBytes * 100;

                                // Update UI on dispatcher thread
                                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                                {
                                    DownloadProgressBar.Value = progressPercentage;
                                    ProgressText.Text = $"{progressPercentage:F1}%";

                                    // Update status text with download speed/size
                                    var mbDownloaded = totalRead / 1024.0 / 1024.0;
                                    var mbTotal = totalBytes / 1024.0 / 1024.0;
                                    DownloadStatusText.Text = $"Downloading... {mbDownloaded:F1} / {mbTotal:F1} MB";
                                });
                            }
                            else
                            {
                                // Show indeterminate progress for unknown file size
                                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                                {
                                    DownloadProgressBar.IsIndeterminate = true;
                                    var kbDownloaded = totalRead / 1024.0;
                                    DownloadStatusText.Text = $"Downloading... {kbDownloaded:F0} KB";
                                });
                            }
                        }
                    }
                    while (isMoreToRead);

                    // Ensure progress shows 100% at the end
                    await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                    {
                        DownloadProgressBar.Value = 100;
                        DownloadProgressBar.IsIndeterminate = false;
                        ProgressText.Text = "100%";
                    });
                }
            }
        }

        private string GetFileNameFromUrl(string downloadUrl, string appName, string version)
        {
            if (string.IsNullOrEmpty(downloadUrl))
                return $"{appName.Replace(" ", "_")}_{version}.download";

            try
            {
                var uri = new Uri(downloadUrl);
                var urlFileName = Path.GetFileName(uri.LocalPath);

                if (!string.IsNullOrEmpty(urlFileName) && urlFileName != "/")
                {
                    return urlFileName;
                }
            }
            catch
            {
                // If URL parsing fails, fall back to default
            }

            // Fallback: create filename based on app name
            var fileName = appName.Replace(" ", "_") + "_" + version;

            // Check if URL suggests file type
            if (downloadUrl.ToLower().Contains(".zip"))
                fileName += ".zip";
            else if (downloadUrl.ToLower().Contains(".exe"))
                fileName += ".exe";
            else if (downloadUrl.ToLower().Contains(".msi"))
                fileName += ".msi";
            else if (downloadUrl.ToLower().Contains(".appx"))
                fileName += ".appx";
            else if (downloadUrl.ToLower().Contains(".msix"))
                fileName += ".msix";
            else if (downloadUrl.ToLower().Contains(".cab"))
                fileName += ".cab";
            else
                fileName += ".download";

            return fileName;
        }

        private async void ReportButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentApp == null)
                return;

            try
            {
                // Directly open email without dialog
                await OpenEmailApp("App Issue Report", currentApp.Name);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Report error: {ex.Message}");

                // Fallback: Show email instructions
                var errorDialog = new MessageDialog(
                    "Please send an email to:\n\n" +
                    "droidjacks4@gmail.com\n\n" +
                    $"Subject: Issue with {currentApp.Name}\n\n" +
                    "Describe the problem in your email.",
                    "Report Issue");

                await errorDialog.ShowAsync();
            }
        }

        private async Task OpenEmailApp(string issueType, string appName)
        {
            try
            {
                var emailAddress = "droidjacks4@gmail.com";
                var emailSubject = Uri.EscapeDataString($"[Store Report] {issueType} - {appName}");
                var emailBody = Uri.EscapeDataString(
                    $"App: {appName}\n\n" +
                    $"Issue Type: {issueType}\n\n" +
                    $"Description:\n[Please describe the issue here]\n\n" +
                    $"---\n" +
                    $"Sent from Win81StoreRevival App");

                var mailtoUri = new Uri($"mailto:{emailAddress}?subject={emailSubject}&body={emailBody}");

                await Launcher.LaunchUriAsync(mailtoUri);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Email error: {ex.Message}");
                throw; // Re-throw to handle in calling method
            }
        }

        private string MakeValidFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return "download.bin";

            // Remove invalid characters
            var invalidChars = Path.GetInvalidFileNameChars();

            // Build valid name character by character
            var result = new System.Text.StringBuilder();
            foreach (char c in fileName)
            {
                if (!invalidChars.Contains(c))
                {
                    result.Append(c);
                }
                else
                {
                    result.Append('_'); // Replace invalid chars with underscore
                }
            }

            var validName = result.ToString();

            // Ensure it has an extension
            if (!Path.HasExtension(validName))
            {
                validName += ".download";
            }

            return validName;
        }
    }
}