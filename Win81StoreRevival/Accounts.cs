using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Web.Http;

namespace Win81StoreRevival
{
    public class Review
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("app_id")]
        public string AppId { get; set; }

        [JsonProperty("user_id")]
        public string UserId { get; set; }

        [JsonProperty("username")]
        public string Username { get; set; }

        [JsonProperty("rating")]
        public int Rating { get; set; }

        [JsonProperty("comment")]
        public string Comment { get; set; }

        [JsonProperty("created_at")]
        public DateTime CreatedAt { get; set; }

        // Display properties
        [JsonIgnore]
        public string RatingDisplay
        {
            get { return "★" + Rating.ToString(); }
        }

        [JsonIgnore]
        public string DateDisplay
        {
            get { return CreatedAt.ToString("MMM dd, yyyy"); }
        }
    }

    public class UserAccount
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("email")]
        public string Email { get; set; }

        [JsonProperty("username")]
        public string Username { get; set; }
    }

    public class ApiResponse<T>
    {
        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("error")]
        public string Error { get; set; }

        [JsonProperty("user")]
        public T User { get; set; }

        [JsonProperty("session")]
        public SessionData Session { get; set; }

        [JsonProperty("reviews")]
        public List<Review> Reviews { get; set; }

        [JsonProperty("review")]
        public Review Review { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }

        // For bulk review stats
        [JsonProperty("stats")]
        public List<AppReviewStatsResponse> Stats { get; set; }
    }

    public class SessionData
    {
        [JsonProperty("access_token")]
        public string AccessToken { get; set; }

        [JsonProperty("refresh_token")]
        public string RefreshToken { get; set; }
    }

    public class ReviewResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public Review Review { get; set; }
    }

    // Class for bulk review stats response
    public class AppReviewStatsResponse
    {
        [JsonProperty("app_id")]
        public string AppId { get; set; }

        [JsonProperty("average_rating")]
        public double AverageRating { get; set; }

        [JsonProperty("review_count")]
        public int ReviewCount { get; set; }
    }

    // ReviewStats class to be used in StoreApp
    public class ReviewStats
    {
        public double AverageRating { get; set; }
        public int ReviewCount { get; set; }
        public string StarRatingDisplay
        {
            get
            {
                if (ReviewCount == 0) return "No ratings";
                return AverageRating.ToString("F1") + " ★ (" + ReviewCount.ToString() + ")";
            }
        }
    }

    public static class SupabaseService
    {
        private const string ApiUrl = "http://8storeauth.dankassassin368.com/index.php";
        private static ApplicationDataContainer _localSettings = ApplicationData.Current.LocalSettings;
        private static Dictionary<string, ReviewStats> _cachedReviewStats = new Dictionary<string, ReviewStats>();
        private static DateTime _lastCacheTime = DateTime.MinValue;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

        // Save credentials to isolated storage
        public static void SaveCredentials(string email, string password)
        {
            try
            {
                if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
                {
                    Debug.WriteLine("[CREDENTIALS] Cannot save - email or password empty");
                    return;
                }

                // Simple encryption for password
                byte[] passwordBytes = System.Text.Encoding.UTF8.GetBytes(password);
                string encryptedPassword = Convert.ToBase64String(passwordBytes);

                _localSettings.Values["SavedEmail"] = email;
                _localSettings.Values["SavedPassword"] = encryptedPassword;
                _localSettings.Values["CredentialsSaved"] = true;
                _localSettings.Values["SaveTime"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

                Debug.WriteLine("[CREDENTIALS] Credentials saved for: " + email);
                DebugCredentialsDebug();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[CREDENTIALS ERROR] Failed to save credentials: " + ex.Message);
            }
        }

        // Load saved credentials
        public static Tuple<string, string> LoadCredentials()
        {
            try
            {
                DebugCredentialsDebug();

                if (_localSettings.Values["CredentialsSaved"] as bool? == true)
                {
                    string email = _localSettings.Values["SavedEmail"] as string;
                    string encryptedPassword = _localSettings.Values["SavedPassword"] as string;

                    if (!string.IsNullOrEmpty(email) && !string.IsNullOrEmpty(encryptedPassword))
                    {
                        // Decrypt password
                        byte[] passwordBytes = Convert.FromBase64String(encryptedPassword);
                        string password = System.Text.Encoding.UTF8.GetString(passwordBytes, 0, passwordBytes.Length);

                        Debug.WriteLine("[CREDENTIALS] Loaded credentials for: " + email);
                        return new Tuple<string, string>(email, password);
                    }
                    else
                    {
                        Debug.WriteLine("[CREDENTIALS] Email or encrypted password is empty");
                    }
                }
                else
                {
                    Debug.WriteLine("[CREDENTIALS] CredentialsSaved flag is false or null");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[CREDENTIALS ERROR] Failed to load credentials: " + ex.Message);
            }

            return null;
        }

        // Delete saved credentials
        public static void DeleteCredentials()
        {
            try
            {
                _localSettings.Values["SavedEmail"] = null;
                _localSettings.Values["SavedPassword"] = null;
                _localSettings.Values["CredentialsSaved"] = null;
                _localSettings.Values["SaveTime"] = null;

                Debug.WriteLine("[CREDENTIALS] Credentials deleted");
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[CREDENTIALS ERROR] Failed to delete credentials: " + ex.Message);
            }
        }

        // Debug method to check credentials
        private static void DebugCredentialsDebug()
        {
            try
            {
                bool? savedFlag = _localSettings.Values["CredentialsSaved"] as bool?;
                string email = _localSettings.Values["SavedEmail"] as string;
                string encryptedPass = _localSettings.Values["SavedPassword"] as string;

                Debug.WriteLine($"[CREDENTIALS DEBUG] SavedFlag: {savedFlag}");
                Debug.WriteLine($"[CREDENTIALS DEBUG] Email saved: {(string.IsNullOrEmpty(email) ? "NO" : "YES")}");
                Debug.WriteLine($"[CREDENTIALS DEBUG] Pass saved: {(string.IsNullOrEmpty(encryptedPass) ? "NO" : "YES")}");
            }
            catch { }
        }

        // Auto-login with saved credentials
        public static async Task<bool> AutoLogin()
        {
            try
            {
                Tuple<string, string> credentials = LoadCredentials();
                if (credentials != null && !string.IsNullOrEmpty(credentials.Item1) && !string.IsNullOrEmpty(credentials.Item2))
                {
                    Debug.WriteLine("[AUTO LOGIN] Attempting auto-login for: " + credentials.Item1);

                    // Use SignIn (not SignInNoSave) to save credentials again
                    UserAccount user = await SignIn(credentials.Item1, credentials.Item2);
                    if (user != null)
                    {
                        Debug.WriteLine("[AUTO LOGIN] Successfully auto-logged in as: " + user.Username);
                        return true;
                    }
                    else
                    {
                        Debug.WriteLine("[AUTO LOGIN] Auto-login failed - invalid credentials");
                        DeleteCredentials();
                    }
                }
                else
                {
                    Debug.WriteLine("[AUTO LOGIN] No saved credentials found");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[AUTO LOGIN ERROR] Exception: " + ex.Message);
            }

            return false;
        }

        // Sign in without saving credentials (for auto-login)
        public static async Task<UserAccount> SignInNoSave(string email, string password)
        {
            try
            {
                Debug.WriteLine($"[SIGNIN NOSAVE] Starting for: {email}");

                ApiResponse<UserAccount> response = await CallApi<UserAccount>("signin", new
                {
                    email,
                    password
                });

                Debug.WriteLine($"[SIGNIN NOSAVE] Response - Success: {response.Success}, Error: {response.Error}");

                if (response.Success && response.User != null)
                {
                    SaveUserSession(response.Session?.AccessToken, response.User);

                    // IMPORTANT: Save credentials here too for auto-login
                    SaveCredentials(email, password);

                    Debug.WriteLine($"[SIGNIN NOSAVE] Success for: {response.User.Username}");
                    return response.User;
                }

                string errorMsg = response.Error ?? "Sign in failed";
                Debug.WriteLine($"[SIGNIN NOSAVE] Failed: {errorMsg}");
                return null;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SIGNIN NOSAVE ERROR] Exception: {ex.Message}");
                return null;
            }
        }

        private static async Task<ApiResponse<T>> CallApi<T>(string action, object data = null)
        {
            try
            {
                var requestData = new
                {
                    action = action,
                    data = data
                };

                string json = JsonConvert.SerializeObject(requestData);

                Debug.WriteLine($"[API CALL] Action: {action}");
                Debug.WriteLine($"[API CALL] URL: {ApiUrl}");
                Debug.WriteLine($"[API CALL] Data: {json}");

                using (HttpClient client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Add("User-Agent", "Win81StoreRevival/1.0");

                    HttpStringContent content = new HttpStringContent(
                        json,
                        Windows.Storage.Streams.UnicodeEncoding.Utf8,
                        "application/json");

                    HttpResponseMessage response = await client.PostAsync(new Uri(ApiUrl), content);

                    Debug.WriteLine($"[API RESPONSE] Status: {response.StatusCode}");

                    string responseString = await response.Content.ReadAsStringAsync();

                    Debug.WriteLine($"[API RESPONSE] Body: {responseString}");

                    if (response.IsSuccessStatusCode)
                    {
                        ApiResponse<T> apiResponse = JsonConvert.DeserializeObject<ApiResponse<T>>(responseString);

                        if (apiResponse != null)
                        {
                            return apiResponse;
                        }

                        return new ApiResponse<T>
                        {
                            Success = false,
                            Error = "Failed to parse response"
                        };
                    }
                    else
                    {
                        string errorMessage = "HTTP Error: " + response.StatusCode.ToString();

                        // Check for specific status codes
                        if (response.StatusCode == HttpStatusCode.MovedPermanently ||
                            response.StatusCode == HttpStatusCode.Found ||
                            response.StatusCode == HttpStatusCode.SeeOther)
                        {
                            errorMessage = "Server is redirecting HTTP to HTTPS.";
                        }
                        else if (response.StatusCode == HttpStatusCode.InternalServerError)
                        {
                            errorMessage = "Server error (500).";
                        }

                        // Try to extract error from response
                        try
                        {
                            var errorObj = JsonConvert.DeserializeObject<dynamic>(responseString);
                            if (errorObj != null && errorObj.error != null)
                            {
                                errorMessage = errorObj.error.ToString();
                            }
                        }
                        catch { }

                        return new ApiResponse<T>
                        {
                            Success = false,
                            Error = errorMessage
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[API ERROR] Exception: {ex.Message}");

                string errorMsg = ex.Message;
                if (ex.Message.Contains("certificate") || ex.Message.Contains("authority") || ex.Message.Contains("SSL"))
                {
                    errorMsg = "SSL Certificate Error.";
                }

                return new ApiResponse<T>
                {
                    Success = false,
                    Error = errorMsg
                };
            }
        }

        // Test connection
        public static async Task<string> TestConnection()
        {
            try
            {
                using (HttpClient client = new HttpClient())
                {
                    // Test basic connectivity
                    HttpResponseMessage response = await client.GetAsync(new Uri(ApiUrl + "?action=test"));
                    string result = await response.Content.ReadAsStringAsync();
                    return "Connection test: " + response.StatusCode + "\n" + result;
                }
            }
            catch (Exception ex)
            {
                return "Test failed: " + ex.Message;
            }
        }

        // User Authentication - REGULAR Sign Up (for user registration)
        public static async Task<UserAccount> SignUp(string email, string password, string username)
        {
            try
            {
                Debug.WriteLine($"[SIGNUP] Starting for: {email}");

                ApiResponse<UserAccount> response = await CallApi<UserAccount>("signup", new
                {
                    email,
                    password,
                    username
                });

                Debug.WriteLine($"[SIGNUP] Response - Success: {response.Success}, Error: {response.Error}");

                if (response.Success && response.User != null)
                {
                    SaveUserSession(response.Session?.AccessToken, response.User);

                    // Save credentials for auto-login
                    SaveCredentials(email, password);

                    return response.User;
                }

                string errorMsg = response.Error ?? "Sign up failed";
                throw new Exception(errorMsg);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SIGNUP ERROR] Exception: {ex.Message}");
                throw new Exception("Sign up failed: " + ex.Message);
            }
        }

        // REGULAR Sign In (for user login from UI)
        public static async Task<UserAccount> SignIn(string email, string password)
        {
            try
            {
                Debug.WriteLine($"[SIGNIN] Starting for: {email}");

                ApiResponse<UserAccount> response = await CallApi<UserAccount>("signin", new
                {
                    email,
                    password
                });

                Debug.WriteLine($"[SIGNIN] Response - Success: {response.Success}, Error: {response.Error}");

                if (response.Success && response.User != null)
                {
                    SaveUserSession(response.Session?.AccessToken, response.User);

                    // Save credentials for auto-login
                    SaveCredentials(email, password);

                    Debug.WriteLine($"[SIGNIN] Success for: {response.User.Username}");
                    return response.User;
                }

                string errorMsg = response.Error ?? "Sign in failed";
                Debug.WriteLine($"[SIGNIN] Failed: {errorMsg}");
                return null;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SIGNIN ERROR] Exception: {ex.Message}");
                return null;
            }
        }

        public static void SignOut()
        {
            _localSettings.Values["SupabaseToken"] = null;
            _localSettings.Values["UserEmail"] = null;
            _localSettings.Values["UserId"] = null;
            _localSettings.Values["Username"] = null;

            // Don't delete credentials on sign out - keep them for auto-login
            // DeleteCredentials(); // REMOVED THIS LINE
        }

        public static bool IsUserLoggedIn()
        {
            string token = _localSettings.Values["SupabaseToken"] as string;
            bool isLoggedIn = !string.IsNullOrEmpty(token);
            Debug.WriteLine($"[IS LOGGED IN] Token exists: {isLoggedIn}");
            return isLoggedIn;
        }

        public static UserAccount GetCurrentUser()
        {
            if (!IsUserLoggedIn())
            {
                Debug.WriteLine("[GET CURRENT USER] Not logged in");
                return null;
            }

            var user = new UserAccount
            {
                Id = _localSettings.Values["UserId"] as string ?? "",
                Email = _localSettings.Values["UserEmail"] as string ?? "",
                Username = _localSettings.Values["Username"] as string ?? ""
            };

            Debug.WriteLine($"[GET CURRENT USER] Found: {user.Username}");
            return user;
        }

        private static void SaveUserSession(string token, UserAccount account)
        {
            _localSettings.Values["SupabaseToken"] = token;
            _localSettings.Values["UserEmail"] = account.Email;
            _localSettings.Values["UserId"] = account.Id;
            _localSettings.Values["Username"] = account.Username;

            Debug.WriteLine($"[SAVE SESSION] Saved session for: {account.Username}");
            Debug.WriteLine($"[SAVE SESSION] Token saved: {!string.IsNullOrEmpty(token)}");
        }

        private static string GetAuthToken()
        {
            string token = _localSettings.Values["SupabaseToken"] as string;
            Debug.WriteLine($"[GET AUTH TOKEN] Token exists: {!string.IsNullOrEmpty(token)}");
            return token;
        }

        // Reviews Management
        public static async Task<List<Review>> GetReviews(string appId)
        {
            try
            {
                ApiResponse<List<Review>> response = await CallApi<List<Review>>("get-reviews", new
                {
                    appId,
                    token = GetAuthToken()
                });

                if (response.Success)
                {
                    return response.Reviews ?? new List<Review>();
                }

                return new List<Review>();
            }
            catch
            {
                return new List<Review>();
            }
        }

        public static async Task<ReviewResult> SubmitReview(string appId, int rating, string comment)
        {
            try
            {
                UserAccount user = GetCurrentUser();
                if (user == null)
                {
                    return new ReviewResult { Success = false, Error = "Not logged in" };
                }

                ApiResponse<Review> response = await CallApi<Review>("submit-review", new
                {
                    appId,
                    userId = user.Id,
                    username = user.Username,
                    rating,
                    comment,
                    token = GetAuthToken()
                });

                return new ReviewResult
                {
                    Success = response.Success,
                    Error = response.Error,
                    Review = response.Review
                };
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[SUBMIT REVIEW ERROR] " + ex.Message);
                return new ReviewResult { Success = false, Error = ex.Message };
            }
        }

        public static async Task<bool> DeleteReview(int reviewId)
        {
            try
            {
                ApiResponse<object> response = await CallApi<object>("delete-review", new
                {
                    reviewId,
                    token = GetAuthToken()
                });

                return response.Success;
            }
            catch
            {
                return false;
            }
        }

        public static async Task<List<Review>> GetUserReviews()
        {
            try
            {
                UserAccount user = GetCurrentUser();
                if (user == null) return new List<Review>();

                ApiResponse<List<Review>> response = await CallApi<List<Review>>("get-user-reviews", new
                {
                    userId = user.Id,
                    token = GetAuthToken()
                });

                if (response.Success)
                {
                    return response.Reviews ?? new List<Review>();
                }

                return new List<Review>();
            }
            catch
            {
                return new List<Review>();
            }
        }

        public static async Task<Review> GetReview(int reviewId)
        {
            try
            {
                ApiResponse<Review> response = await CallApi<Review>("get-review", new
                {
                    reviewId,
                    token = GetAuthToken()
                });

                if (response.Success)
                {
                    return response.Review;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        public static async Task<Review> GetUserReviewForApp(string appId)
        {
            try
            {
                List<Review> userReviews = await GetUserReviews().ConfigureAwait(false);

                foreach (Review review in userReviews)
                {
                    if (review.AppId == appId)
                        return review;
                }

                return null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static async Task<bool> ValidateToken()
        {
            try
            {
                string token = GetAuthToken();
                if (string.IsNullOrEmpty(token)) return false;

                ApiResponse<object> response = await CallApi<object>("validate-token", new
                {
                    token
                });

                return response.Success;
            }
            catch
            {
                return false;
            }
        }

        // Get ALL review stats in ONE API call (FAST!)
        public static async Task<Dictionary<string, ReviewStats>> GetAllReviewStats()
        {
            try
            {
                // Check cache first
                if (_lastCacheTime.Add(CacheDuration) > DateTime.Now && _cachedReviewStats.Count > 0)
                {
                    Debug.WriteLine("[REVIEW STATS] Using cached data (" + _cachedReviewStats.Count + " apps)");
                    return new Dictionary<string, ReviewStats>(_cachedReviewStats);
                }

                Debug.WriteLine("[REVIEW STATS] Fetching fresh data from API");

                ApiResponse<List<AppReviewStatsResponse>> response = await CallApi<List<AppReviewStatsResponse>>("get-all-apps-review-stats");

                if (response.Success && response.Stats != null)
                {
                    Dictionary<string, ReviewStats> statsDict = new Dictionary<string, ReviewStats>();

                    foreach (AppReviewStatsResponse stat in response.Stats)
                    {
                        statsDict[stat.AppId] = new ReviewStats
                        {
                            AverageRating = stat.AverageRating,
                            ReviewCount = stat.ReviewCount
                        };
                    }

                    // Update cache
                    _cachedReviewStats = statsDict;
                    _lastCacheTime = DateTime.Now;

                    Debug.WriteLine("[REVIEW STATS] Loaded stats for " + statsDict.Count + " apps and cached");
                    return statsDict;
                }

                Debug.WriteLine("[REVIEW STATS] No stats returned or empty");
                return new Dictionary<string, ReviewStats>();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[REVIEW STATS ERROR] Exception: " + ex.Message);
                return new Dictionary<string, ReviewStats>();
            }
        }
    }
}