using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.Networking.BackgroundTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Win81StoreRevival
{
    public class DownloadItem
    {
        public string FileName { get; set; }
        public string AppName { get; set; }
        public double Progress { get; set; }
        public string Status { get; set; }
        public ulong BytesReceived { get; set; }
        public ulong TotalBytes { get; set; }
        public DownloadOperation Operation { get; set; }

        // For XAML binding
        public string ProgressText
        {
            get { return Progress.ToString("F1") + "%"; }
        }

        public string FileSizeText
        {
            get
            {
                if (TotalBytes > 0)
                {
                    string[] sizes = { "B", "KB", "MB", "GB", "TB" };
                    double len = (double)TotalBytes;
                    int order = 0;

                    while (len >= 1024 && order < sizes.Length - 1)
                    {
                        order++;
                        len /= 1024;
                    }

                    return string.Format("{0:0.##} {1}", len, sizes[order]);
                }
                return "Calculating...";
            }
        }
    }

    public static class DownloadManager
    {
        private static List<DownloadItem> activeDownloads = new List<DownloadItem>();
        private static Dictionary<string, DownloadOperation> downloadOperations = new Dictionary<string, DownloadOperation>();

        public static event EventHandler<DownloadProgressEventArgs> DownloadProgress;
        public static event EventHandler<DownloadCompletedEventArgs> DownloadCompleted;

        public class DownloadProgressEventArgs : EventArgs
        {
            public DownloadItem DownloadItem { get; set; }
        }

        public class DownloadCompletedEventArgs : EventArgs
        {
            public DownloadItem DownloadItem { get; set; }
            public bool Success { get; set; }
            public string Error { get; set; }
        }

        // Start download with folder picker
        public static async Task<DownloadItem> StartDownloadWithFolderPickerAsync(string downloadUrl, string appName)
        {
            try
            {
                // Let user choose download location
                FolderPicker folderPicker = new FolderPicker();
                folderPicker.SuggestedStartLocation = PickerLocationId.Downloads;
                folderPicker.FileTypeFilter.Add("*");

                StorageFolder folder = await folderPicker.PickSingleFolderAsync();

                if (folder == null)
                {
                    Debug.WriteLine("[DOWNLOAD] User cancelled folder selection");
                    return null;
                }

                // Create file
                Uri source = new Uri(downloadUrl);
                string fileName = System.IO.Path.GetFileName(source.LocalPath);

                if (string.IsNullOrEmpty(fileName))
                {
                    fileName = appName.Replace(" ", "_") + ".appx";
                }

                StorageFile file = await folder.CreateFileAsync(fileName, CreationCollisionOption.GenerateUniqueName);

                // Create download item
                DownloadItem downloadItem = new DownloadItem
                {
                    FileName = file.Name,
                    AppName = appName,
                    Progress = 0,
                    Status = "Starting...",
                    BytesReceived = 0,
                    TotalBytes = 0
                };

                // Start background download
                BackgroundDownloader downloader = new BackgroundDownloader();
                DownloadOperation download = downloader.CreateDownload(source, file);

                downloadItem.Operation = download;
                activeDownloads.Add(downloadItem);
                downloadOperations[file.Name] = download;

                // Start download
                StartDownloadProcessing(downloadItem);

                Debug.WriteLine("[DOWNLOAD MANAGER] Started: " + appName);
                return downloadItem;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[DOWNLOAD MANAGER ERROR] " + ex.Message);
                return null;
            }
        }

        private static async void StartDownloadProcessing(DownloadItem item)
        {
            try
            {
                System.Threading.CancellationTokenSource cts = new System.Threading.CancellationTokenSource();

                // Create progress callback
                var progressCallback = new Progress<DownloadOperation>(op =>
                {
                    UpdateDownloadProgress(item, op.Progress);
                });

                // Start download
                await item.Operation.StartAsync().AsTask(cts.Token, progressCallback);

                // Completed
                item.Status = "Completed";
                item.Progress = 100;

                if (DownloadCompleted != null)
                {
                    DownloadCompleted(null, new DownloadCompletedEventArgs
                    {
                        DownloadItem = item,
                        Success = true,
                        Error = null
                    });
                }

                Debug.WriteLine("[DOWNLOAD MANAGER] Completed: " + item.AppName);
            }
            catch (Exception ex)
            {
                item.Status = "Failed: " + ex.Message;

                if (DownloadCompleted != null)
                {
                    DownloadCompleted(null, new DownloadCompletedEventArgs
                    {
                        DownloadItem = item,
                        Success = false,
                        Error = ex.Message
                    });
                }

                Debug.WriteLine("[DOWNLOAD MANAGER ERROR] " + ex.Message);
            }
            finally
            {
                // Clean up
                downloadOperations.Remove(item.FileName);
            }
        }

        private static void UpdateDownloadProgress(DownloadItem item, BackgroundDownloadProgress progress)
        {
            double percent = 0;
            if (progress.TotalBytesToReceive > 0)
            {
                percent = (double)progress.BytesReceived * 100 / progress.TotalBytesToReceive;
            }

            item.Progress = percent;
            item.BytesReceived = progress.BytesReceived;
            item.TotalBytes = progress.TotalBytesToReceive;
            item.Status = GetStatusText(progress.Status, percent);

            // Notify UI
            if (DownloadProgress != null)
            {
                DownloadProgress(null, new DownloadProgressEventArgs
                {
                    DownloadItem = item
                });
            }
        }

        private static string GetStatusText(BackgroundTransferStatus status, double percent)
        {
            switch (status)
            {
                case BackgroundTransferStatus.Running:
                    return "Downloading... " + percent.ToString("F1") + "%";
                case BackgroundTransferStatus.PausedByApplication:
                    return "Paused";
                case BackgroundTransferStatus.PausedCostedNetwork:
                    return "Paused (metered network)";
                case BackgroundTransferStatus.PausedNoNetwork:
                    return "Waiting for network...";
                case BackgroundTransferStatus.Completed:
                    return "Completed";
                case BackgroundTransferStatus.Canceled:
                    return "Cancelled";
                case BackgroundTransferStatus.Error:
                    return "Error";
                default:
                    return "Unknown";
            }
        }

        // Get all active downloads
        public static List<DownloadItem> GetActiveDownloads()
        {
            return new List<DownloadItem>(activeDownloads);
        }

        // Cancel a download
        public static void CancelDownload(string fileName)
        {
            if (downloadOperations.ContainsKey(fileName))
            {
                downloadOperations[fileName].AttachAsync().Cancel();
                downloadOperations.Remove(fileName);

                // Remove from list
                DownloadItem itemToRemove = null;
                foreach (var item in activeDownloads)
                {
                    if (item.FileName == fileName)
                    {
                        itemToRemove = item;
                        break;
                    }
                }

                if (itemToRemove != null)
                {
                    activeDownloads.Remove(itemToRemove);
                }
            }
        }
    }
}