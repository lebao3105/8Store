using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

namespace Win81StoreRevival
{
    public static class HttpClientHelper
    {
        private static HttpClient _httpClient;

        public static HttpClient GetClient()
        {
            if (_httpClient == null)
            {
                try
                {
                    // Create HTTP filter
                    var filter = new HttpBaseProtocolFilter();

                    // WINDOWS 8.1 COMPATIBLE: Only these errors can be ignored
                    // ChainValidationResult enum in Windows 8.1 has limited values
                    try
                    {
                        // These are the ONLY ignorable errors in Windows 8.1
                        filter.IgnorableServerCertificateErrors.Add(
                            Windows.Security.Cryptography.Certificates.ChainValidationResult.Untrusted);

                        filter.IgnorableServerCertificateErrors.Add(
                            Windows.Security.Cryptography.Certificates.ChainValidationResult.InvalidName);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("[HTTP CLIENT] Cannot add ignorable errors: " + ex.Message);
                    }

                    // Create HttpClient with the filter
                    _httpClient = new HttpClient(filter);
                    _httpClient.DefaultRequestHeaders.Add("User-Agent", "Win81StoreRevival/1.0");

                    // Set timeout
                    _httpClient.DefaultRequestHeaders.Add("X-Timeout", "30000");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("[HTTP CLIENT ERROR] " + ex.Message);
                    // Fallback to simple HttpClient
                    _httpClient = new HttpClient();
                    _httpClient.DefaultRequestHeaders.Add("User-Agent", "Win81StoreRevival/1.0");
                }
            }

            return _httpClient;
        }

        // Simple test method
        public static async Task<bool> TestConnection(string url)
        {
            try
            {
                var client = GetClient();
                var response = await client.GetAsync(new Uri(url));
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[CONNECTION TEST ERROR] " + ex.Message);
                return false;
            }
        }
    }
}