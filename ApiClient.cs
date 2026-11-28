using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security;
using System.Text;

namespace Tigrulya2000
{
    internal sealed class ApiResult
    {
        public Dictionary<string, object> Data;
        public string Error;
        public int StatusCode;

        public ApiResult(string error)
            : this(error, 0)
        {
        }

        public ApiResult(string error, int statusCode)
        {
            Error = error;
            StatusCode = statusCode;
        }

        public ApiResult(Dictionary<string, object> data, string error)
            : this(data, error, 0)
        {
        }

        public ApiResult(Dictionary<string, object> data, string error, int statusCode)
        {
            Data = data;
            Error = error;
            StatusCode = statusCode;
        }

        public bool Ok
        {
            get { return StatusCode >= 200 && StatusCode < 300 && Data != null && JsonValue.Bool(Data, "ok"); }
        }
    }

    internal static class JsonValue
    {
        public static Dictionary<string, object> Object(object value)
        {
            return value as Dictionary<string, object>;
        }

        public static ArrayListCompat Array(object value)
        {
            System.Collections.ArrayList items = value as System.Collections.ArrayList;
            return items == null ? null : new ArrayListCompat(items);
        }

        public static object Get(object value, string key)
        {
            Dictionary<string, object> dictionary = Object(value);
            object result;
            return dictionary != null && dictionary.TryGetValue(key, out result) ? result : null;
        }

        public static string String(object value, string key)
        {
            return Convert.ToString(Get(value, key), System.Globalization.CultureInfo.InvariantCulture) ?? "";
        }

        public static int Int(object value, string key)
        {
            int result;
            return Int32.TryParse(String(value, key), out result) ? result : 0;
        }

        public static bool Bool(object value, string key)
        {
            object result = Get(value, key);
            return result is bool && (bool)result;
        }
    }

    internal sealed class ArrayListCompat
    {
        private readonly System.Collections.ArrayList values;

        public ArrayListCompat(System.Collections.ArrayList items)
        {
            values = items ?? new System.Collections.ArrayList();
        }

        public int Count { get { return values.Count; } }
        public object this[int index] { get { return values[index]; } }
    }

    internal sealed class ApiClient
    {
        private readonly string baseUrl;
        private readonly string token;

        public ApiClient(string url, string sessionToken)
        {
            baseUrl = NormalizeUrl(url);
            token = sessionToken ?? "";
        }

        public static string NormalizeUrl(string value)
        {
            Uri uri;
            string normalized = (value ?? "").Trim().TrimEnd('/');
            if (!Uri.TryCreate(normalized, UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                String.IsNullOrEmpty(uri.Host) || !String.IsNullOrEmpty(uri.UserInfo) ||
                !String.IsNullOrEmpty(uri.Query) || !String.IsNullOrEmpty(uri.Fragment))
                throw new ArgumentException("Введите адрес сервера вида http://example.com:3000");
            return normalized;
        }

        public const int MaxAvatarUploadBytes = 2 * 1024 * 1024;
        private const int MaxAvatarBytes = 32 * 1024;

        public static bool IsAvatarPath(string path)
        {
            return path != null && System.Text.RegularExpressions.Regex.IsMatch(path, @"\A/api/profile/avatar/[a-f0-9]{32}\z");
        }

        public byte[] DownloadAvatar(string path)
        {
            if (!IsAvatarPath(path)) return null;
            try
            {
                HttpWebRequest request = NewRequest("GET", path);
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                {
                    if (response.StatusCode != HttpStatusCode.OK ||
                        !String.Equals(response.ContentType, "image/jpeg", StringComparison.OrdinalIgnoreCase) ||
                        response.ContentLength > MaxAvatarBytes) return null;
                    using (Stream stream = response.GetResponseStream())
                    using (MemoryStream buffer = new MemoryStream())
                    {
                        if (stream == null) return null;
                        byte[] chunk = new byte[4096];
                        int count;
                        while ((count = stream.Read(chunk, 0, chunk.Length)) != 0)
                        {
                            if (buffer.Length + count > MaxAvatarBytes) return null;
                            buffer.Write(chunk, 0, count);
                        }
                        return buffer.ToArray();
                    }
                }
            }
            catch (WebException exception) { if (exception.Response != null) exception.Response.Close(); }
            catch (IOException) { }
            catch (SecurityException) { }
            return null;
        }

        private HttpWebRequest NewRequest(string method, string path)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(baseUrl + path);
            request.Method = method;
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            request.KeepAlive = false;
            request.AllowAutoRedirect = false;
            request.UserAgent = "Tigrulya2000-Windows/1.0";
            return request;
        }

        public ApiResult Request(string method, string path, object body)
        {
            return Request(method, path, body, null, null);
        }

        public ApiResult Request(string method, string path, object body, byte[] upload, string mediaType)
        {
            try
            {
                HttpWebRequest request = NewRequest(method, path);
                if (token.Length > 0) request.Headers["X-Session-Token"] = token;
                if (upload != null || body != null)
                {
                    byte[] bytes = upload ?? Encoding.UTF8.GetBytes(Json.Stringify(body));
                    request.ContentType = upload != null ? mediaType : "application/json; charset=utf-8";
                    request.ContentLength = bytes.Length;
                    using (Stream stream = request.GetRequestStream())
                        stream.Write(bytes, 0, bytes.Length);
                }

                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                    return ParseResponse(response);
            }
            catch (WebException exception)
            {
                HttpWebResponse response = exception.Response as HttpWebResponse;
                if (response != null)
                {
                    using (response) return ParseResponse(response);
                }
                if (exception.Status == WebExceptionStatus.SecureChannelFailure ||
                    exception.Status == WebExceptionStatus.TrustFailure)
                    return new ApiResult("Не удалось установить защищённое соединение. Проверьте сертификат и совместимость TLS с этой версией Windows.");
                return new ApiResult(exception.Message);
            }
            catch (IOException exception)
            {
                return new ApiResult(exception.Message);
            }
            catch (InvalidOperationException exception)
            {
                return new ApiResult(exception.Message);
            }
            catch (ArgumentException exception)
            {
                return new ApiResult(exception.Message);
            }
            catch (NotSupportedException exception)
            {
                return new ApiResult(exception.Message);
            }
            catch (FormatException exception)
            {
                return new ApiResult(exception.Message);
            }
            catch (SecurityException exception)
            {
                return new ApiResult(exception.Message);
            }
        }

        private static ApiResult ParseResponse(HttpWebResponse response)
        {
            try
            {
                int statusCode = (int)response.StatusCode;
                if (statusCode >= 300 && statusCode < 400)
                    return new ApiResult("Сервер перенаправляет запрос. Укажите конечный адрес сервера.", statusCode);
                Stream responseStream = response.GetResponseStream();
                if (responseStream == null)
                    return new ApiResult("Сервер вернул пустой ответ.", (int)response.StatusCode);
                using (Stream stream = responseStream)
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    const int maxResponseLength = 4 * 1024 * 1024;
                    StringBuilder text = new StringBuilder();
                    char[] buffer = new char[4096];
                    int count;
                    while ((count = reader.Read(buffer, 0, buffer.Length)) != 0)
                    {
                        if (text.Length + count > maxResponseLength)
                            return new ApiResult("Ответ сервера слишком большой.", statusCode);
                        text.Append(buffer, 0, count);
                    }
                    try
                    {
                        Dictionary<string, object> data = JsonValue.Object(Json.Parse(text.ToString()));
                        if (data == null)
                            return new ApiResult("Сервер вернул ответ в неожиданном формате.", (int)response.StatusCode);
                        string error = JsonValue.String(data, "error");
                        if (error.Length == 0 && (statusCode < 200 || statusCode >= 300))
                            error = "Сервер вернул ошибку HTTP " + statusCode + ".";
                        else if (!JsonValue.Bool(data, "ok") && error.Length == 0)
                            error = "Сервер отклонил запрос без описания ошибки.";
                        return new ApiResult(data, error, (int)response.StatusCode);
                    }
                    catch (FormatException exception)
                    {
                        return new ApiResult("Ошибка чтения ответа сервера: " + exception.Message, (int)response.StatusCode);
                    }
                    catch (OverflowException exception)
                    {
                        return new ApiResult("Ошибка чтения ответа сервера: " + exception.Message, (int)response.StatusCode);
                    }
                }
            }
            catch (IOException exception)
            {
                return new ApiResult("Не удалось прочитать ответ сервера: " + exception.Message, (int)response.StatusCode);
            }
        }
    }
}
