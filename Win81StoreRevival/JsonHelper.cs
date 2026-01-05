using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Win81StoreRevival
{
    public static class JsonHelper
    {
        public static bool TryParseJson<T>(string json, out T result, out string error)
        {
            result = default(T);
            error = null;

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Empty JSON string";
                return false;
            }

            // Try MiniJSON first
            try
            {
                var dict = MiniJSON.Json.Deserialize(json) as Dictionary<string, object>;
                if (dict != null)
                {
                    Debug.WriteLine($"[JSON HELPER] Successfully parsed with MiniJSON");
                    // Convert dictionary to your type using Newtonsoft
                    var serializedDict = Newtonsoft.Json.JsonConvert.SerializeObject(dict);
                    result = Newtonsoft.Json.JsonConvert.DeserializeObject<T>(serializedDict);
                    return true;
                }
            }
            catch (Exception ex1)
            {
                Debug.WriteLine($"[JSON HELPER] MiniJSON failed: {ex1.Message}");
            }

            // Try Newtonsoft.Json
            try
            {
                result = Newtonsoft.Json.JsonConvert.DeserializeObject<T>(json);
                return true;
            }
            catch (Exception ex2)
            {
                error = ex2.Message;
                Debug.WriteLine($"[JSON HELPER] Newtonsoft failed: {ex2.Message}");
                return false;
            }
        }

        public static string CleanJsonResponse(string rawResponse)
        {
            if (string.IsNullOrEmpty(rawResponse))
                return rawResponse;

            // Remove any JavaScript/HTML code before JSON
            int jsonStart = rawResponse.IndexOf('{');
            if (jsonStart > 0)
            {
                Debug.WriteLine($"[JSON CLEANER] Found JSON at position {jsonStart}, trimming {jsonStart} chars");
                return rawResponse.Substring(jsonStart);
            }

            // Check for JSON array
            int arrayStart = rawResponse.IndexOf('[');
            if (arrayStart > 0)
            {
                Debug.WriteLine($"[JSON CLEANER] Found JSON array at position {arrayStart}, trimming {arrayStart} chars");
                return rawResponse.Substring(arrayStart);
            }

            return rawResponse;
        }

        public static bool LooksLikeHtml(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            text = text.Trim();
            return text.StartsWith("<!DOCTYPE") ||
                   text.StartsWith("<html") ||
                   text.Contains("<script>") ||
                   text.Contains("function ") ||
                   text.Contains("const ") ||
                   text.Contains("import ");
        }
    }
}