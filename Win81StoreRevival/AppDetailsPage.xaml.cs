using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.System;
using Windows.UI;
using Windows.UI.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace Win81StoreRevival
{
    public sealed partial class AppDetailsPage : Page
    {
        private StoreApp currentApp;
        private HttpClient httpClient;
        private bool isDownloading = false;
        private List<StoreApp> allApps;
        private List<StoreApp> suggestedApps = new List<StoreApp>();
        private List<Review> appReviews = new List<Review>();
        private UserAccount currentUser;
        private bool showReviews = true; // Default to showing reviews

        public AppDetailsPage()
        {
            this.InitializeComponent();
            httpClient = new HttpClient();
            httpClient.Timeout = TimeSpan.FromSeconds(30);
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            showReviews = true; // Reset to default

            if (e.Parameter is StoreApp)
            {
                // Regular app from main list - show reviews
                currentApp = e.Parameter as StoreApp;
                DataContext = currentApp;
                showReviews = true;
            }
            else if (e.Parameter is AppDetailsNavigationData)
            {
                // Navigation with review visibility flag
                AppDetailsNavigationData navData = e.Parameter as AppDetailsNavigationData;
                currentApp = navData.App;
                showReviews = navData.ShowReviews;
                DataContext = currentApp;
            }

            if (currentApp != null)
            {
                Debug.WriteLine("AppDetailsPage loaded for: " + currentApp.Name + ", ShowReviews: " + showReviews);

                // Hide review section if disabled
                if (!showReviews)
                {
                    ReviewsSection.Visibility = Visibility.Collapsed;
                }
                else
                {
                    // Load reviews only if enabled
                    await LoadReviews();
                }

                // Show loading indicator
                LoadingPanel.Visibility = Visibility.Visible;

                // Load all apps and suggest 3 random ones (excluding current app)
                await LoadAllApps();
                await LoadSuggestedApps();

                // Hide loading indicator
                LoadingPanel.Visibility = Visibility.Collapsed;
            }
        }

        private async Task LoadReviews()
        {
            if (!showReviews) return; // Skip loading reviews if disabled

            try
            {
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                {
                    ReviewsLoadingProgress.IsActive = true;
                    ReviewsLoadingProgress.Visibility = Visibility.Visible;
                    ReviewsListView.Visibility = Visibility.Collapsed;
                    NoReviewsText.Visibility = Visibility.Collapsed;
                });

                // Get current user
                currentUser = SupabaseService.GetCurrentUser();

                // Load reviews
                appReviews = await SupabaseService.GetReviews(currentApp.Id);

                // Calculate average rating
                double averageRating = 0;
                if (appReviews.Count > 0)
                {
                    averageRating = Math.Round(appReviews.Average(r => r.Rating), 1);
                }

                // Update UI
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                {
                    // Update stats
                    AverageRatingText.Text = averageRating.ToString("0.0");
                    TotalReviewsText.Text = appReviews.Count + " review" + (appReviews.Count == 1 ? "" : "s");

                    // Update reviews list
                    ReviewsListView.ItemsSource = appReviews;

                    // Show/hide UI based on login state
                    if (currentUser == null)
                    {
                        LoginPrompt.Visibility = Visibility.Visible;
                        ReviewInputPanel.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        LoginPrompt.Visibility = Visibility.Collapsed;
                        ReviewInputPanel.Visibility = Visibility.Visible;

                        // Check if user already reviewed
                        Review userReview = appReviews.FirstOrDefault(r => r.UserId == currentUser.Id);
                        if (userReview != null)
                        {
                            ReviewTextBox.Text = userReview.Comment;
                            // Find and select the rating in combobox
                            foreach (ComboBoxItem item in RatingComboBox.Items)
                            {
                                if (item.Tag.ToString() == userReview.Rating.ToString())
                                {
                                    RatingComboBox.SelectedItem = item;
                                    break;
                                }
                            }
                            SubmitReviewButton.Content = "Update Review";
                        }
                        else
                        {
                            ReviewTextBox.Text = "";
                            RatingComboBox.SelectedIndex = 4; // Default to 5 stars
                            SubmitReviewButton.Content = "Submit Review";
                        }
                    }

                    // Show/hide reviews list or "no reviews" message
                    if (appReviews.Count == 0)
                    {
                        ReviewsListView.Visibility = Visibility.Collapsed;
                        NoReviewsText.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        ReviewsListView.Visibility = Visibility.Visible;
                        NoReviewsText.Visibility = Visibility.Collapsed;
                    }

                    ReviewsLoadingProgress.IsActive = false;
                    ReviewsLoadingProgress.Visibility = Visibility.Collapsed;
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Error loading reviews: " + ex.Message);

                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                {
                    ReviewsLoadingProgress.IsActive = false;
                    ReviewsLoadingProgress.Visibility = Visibility.Collapsed;
                    NoReviewsText.Text = "Error loading reviews";
                    NoReviewsText.Visibility = Visibility.Visible;
                });
            }
        }

        private async Task LoadAllApps()
        {
            try
            {
                const string AppsJsonUrl = "http://8store.dankassassin368.com/data/apps.json";

                using (HttpClient client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    client.DefaultRequestHeaders.Add("User-Agent", "Win81StoreRevival/1.0");

                    string json = await client.GetStringAsync(AppsJsonUrl);
                    allApps = Newtonsoft.Json.JsonConvert.DeserializeObject<List<StoreApp>>(json);
                    Debug.WriteLine("Loaded " + allApps.Count + " apps for suggestions");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Error loading all apps: " + ex.Message);
                allApps = new List<StoreApp>();
            }
        }

        private async Task LoadSuggestedApps()
        {
            try
            {
                suggestedApps.Clear();

                if (allApps == null || allApps.Count == 0)
                {
                    return;
                }

                // Filter out current app and get random 3 apps
                var filteredApps = allApps
                    .Where(app => app.Id != currentApp.Id)
                    .ToList();

                if (filteredApps.Count == 0)
                {
                    return;
                }

                // Get 3 random apps
                Random random = new Random();
                int count = Math.Min(3, filteredApps.Count);

                for (int i = 0; i < count; i++)
                {
                    int index = random.Next(filteredApps.Count);
                    suggestedApps.Add(filteredApps[index]);
                    filteredApps.RemoveAt(index);
                }

                // Bind to ListView
                SuggestedAppsListView.ItemsSource = suggestedApps;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Error loading suggested apps: " + ex.Message);
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            httpClient?.Dispose();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
            {
                Frame.GoBack();
            }
        }

        private void PublisherButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentApp == null || string.IsNullOrEmpty(currentApp.Publisher))
                return;

            Frame.Navigate(typeof(PublisherAppsPage), new PublisherPageData
            {
                PublisherName = currentApp.Publisher,
                PublisherApps = null
            });
        }

        private async void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentApp == null) return;

            try
            {
                DownloadButton.IsEnabled = false;
                DownloadButton.Content = "Selecting folder...";

                var downloadItem = await DownloadManager.StartDownloadWithFolderPickerAsync(
                    currentApp.DownloadUrl,
                    currentApp.Name);

                if (downloadItem != null)
                {
                    DownloadStatusText.Text = "Download started in background";
                    DownloadStatusText.Foreground = new SolidColorBrush(Colors.Green);
                }
                else
                {
                    DownloadStatusText.Text = "Download cancelled";
                    DownloadStatusText.Foreground = new SolidColorBrush(Colors.Red);
                }
            }
            catch (Exception ex)
            {
                DownloadStatusText.Text = "Error: " + ex.Message;
                DownloadStatusText.Foreground = new SolidColorBrush(Colors.Red);
            }
            finally
            {
                DownloadButton.IsEnabled = true;
                DownloadButton.Content = "DOWNLOAD";
            }
        }

        private async void ReportButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentApp == null) return;

            try
            {
                string emailAddress = "droidjacks4@gmail.com";
                string emailSubject = Uri.EscapeDataString("[Store Report] Issue - " + currentApp.Name);
                string emailBody = Uri.EscapeDataString("App: " + currentApp.Name + "\n\nIssue Description:\n[Please describe the issue here]");
                Uri mailtoUri = new Uri("mailto:" + emailAddress + "?subject=" + emailSubject + "&body=" + emailBody);
                await Launcher.LaunchUriAsync(mailtoUri);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Report error: " + ex.Message);
                var errorDialog = new MessageDialog(
                    "Please send an email to:\n\ndroidjacks4@gmail.com\n\nSubject: Issue with " + currentApp.Name,
                    "Report Issue");
                await errorDialog.ShowAsync();
            }
        }

        private void SuggestedApp_ItemClick(object sender, ItemClickEventArgs e)
        {
            var clickedApp = e.ClickedItem as StoreApp;
            if (clickedApp != null)
            {
                Frame.Navigate(typeof(AppDetailsPage), clickedApp);
            }
        }

        private void Image_ImageFailed(object sender, ExceptionRoutedEventArgs e)
        {
            Debug.WriteLine("Image failed to load: " + e.ErrorMessage);
        }

        private async Task ShowMessageDialog(string title, string message)
        {
            var dialog = new MessageDialog(message, title);
            dialog.Commands.Add(new UICommand("OK"));
            await dialog.ShowAsync();
        }

        // REVIEW METHODS
        private async void SubmitReviewButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentApp == null || !showReviews) return;

            ComboBoxItem selectedItem = RatingComboBox.SelectedItem as ComboBoxItem;
            if (selectedItem == null || selectedItem.Tag == null)
            {
                await ShowMessageDialog("Please select a rating", "Error");
                return;
            }

            int rating = int.Parse(selectedItem.Tag.ToString());
            string comment = ReviewTextBox.Text?.Trim();

            if (string.IsNullOrWhiteSpace(comment))
            {
                await ShowMessageDialog("Please enter a review comment", "Error");
                return;
            }

            try
            {
                SubmitReviewButton.IsEnabled = false;

                ReviewResult result = await SupabaseService.SubmitReview(currentApp.Id, rating, comment);

                if (result.Success)
                {
                    await ShowMessageDialog("Review submitted successfully!", "Success");
                    await LoadReviews();
                }
                else
                {
                    await ShowMessageDialog("Failed to submit review. Please try again.", "Error");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Submit review error: " + ex.Message);
                await ShowMessageDialog("Error: " + ex.Message, "Error");
            }
            finally
            {
                SubmitReviewButton.IsEnabled = true;
            }
        }

        private async void DeleteReviewButton_Click(object sender, RoutedEventArgs e)
        {
            if (!showReviews) return;

            Button button = sender as Button;
            if (button == null || button.Tag == null) return;

            int reviewId = (int)button.Tag;

            MessageDialog dialog = new MessageDialog("Are you sure you want to delete this review?", "Delete Review");
            dialog.Commands.Add(new UICommand("Delete", async (cmd) =>
            {
                try
                {
                    bool success = await SupabaseService.DeleteReview(reviewId);
                    if (success)
                    {
                        await ShowMessageDialog("Review deleted", "Success");
                        await LoadReviews();
                    }
                    else
                    {
                        await ShowMessageDialog("Failed to delete review", "Error");
                    }
                }
                catch (Exception ex)
                {
                    await ShowMessageDialog("Error: " + ex.Message, "Error");
                }
            }));
            dialog.Commands.Add(new UICommand("Cancel"));
            await dialog.ShowAsync();
        }

        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            if (!showReviews) return;
            ShowLoginPopup();
        }

        private void SignUpButton_Click(object sender, RoutedEventArgs e)
        {
            if (!showReviews) return;
            ShowSignUpPopup();
        }

        private void ShowLoginPopup()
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
                await ProcessLogin(emailBox.Text, passwordBox.Password);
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

        private async Task ProcessLogin(string email, string password)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                await ShowMessageDialog("Please enter email and password", "Error");
                return;
            }

            try
            {
                UserAccount user = await SupabaseService.SignIn(email, password);
                if (user != null)
                {
                    await ShowMessageDialog("Welcome back, " + user.Username + "!", "Success");
                    await LoadReviews();
                }
            }
            catch (Exception ex)
            {
                await ShowMessageDialog("Login failed: " + ex.Message, "Error");
            }
        }

        private void ShowSignUpPopup()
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
                await ProcessSignUp(emailBox.Text, usernameBox.Text, passwordBox.Password, confirmPasswordBox.Password);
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

        private async Task ProcessSignUp(string email, string username, string password, string confirmPassword)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                await ShowMessageDialog("Please fill all fields", "Error");
                return;
            }

            if (password != confirmPassword)
            {
                await ShowMessageDialog("Passwords don't match", "Error");
                return;
            }

            try
            {
                UserAccount user = await SupabaseService.SignUp(email, password, username);
                if (user != null)
                {
                    await ShowMessageDialog("Account created! Welcome, " + user.Username + "!", "Success");
                    await LoadReviews();
                }
            }
            catch (Exception ex)
            {
                await ShowMessageDialog("Sign up failed: " + ex.Message, "Error");
            }
        }
    }

    public class PublisherPageData
    {
        public string PublisherName { get; set; }
        public List<StoreApp> PublisherApps { get; set; }
    }
}