using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Athena.IntegrationTests;

/// <summary>Cookie-Verwaltung, die Tests lesen und gezielt veraendern koennen (anders als der Standard-Handler).</summary>
public sealed class CookieJarHandler(CookieContainer jar) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        var cookieHeader = jar.GetCookieHeader(uri);
        if (cookieHeader.Length > 0)
        {
            request.Headers.Remove("Cookie");
            request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
        }

        var response = await base.SendAsync(request, cancellationToken);

        if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            foreach (var setCookie in setCookies)
            {
                jar.SetCookies(uri, setCookie);
            }
        }

        return response;
    }
}

/// <summary>
/// HTTP-Client fuer die API mit eigenem Cookie-Speicher. Zustandsaendernde Anfragen holen vorher
/// automatisch ein CSRF-Token (das an den aktuellen Anmeldezustand gebunden ist).
/// </summary>
public sealed class TestClient(HttpClient http, CookieContainer jar)
{
    private static readonly Uri Origin = new("http://localhost/");

    public CookieContainer Jar => jar;

    public Task<HttpResponseMessage> GetAsync(string path) => http.GetAsync(path);

    public Task<byte[]> GetByteArrayAsync(string path) => http.GetByteArrayAsync(path);

    /// <summary>Beliebige Anfrage ohne CSRF-Token (z. B. GET mit Range-Header).</summary>
    public Task<HttpResponseMessage> SendRawAsync(HttpRequestMessage request) => http.SendAsync(request);

    public async Task<HttpResponseMessage> PostAsync(
        string path, object? body = null, bool withCsrf = true, Action<HttpRequestMessage>? configure = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        return await SendWithCsrfAsync(request, withCsrf, configure);
    }

    /// <summary>Datei-Upload (multipart/form-data) mit CSRF-Token.</summary>
    public async Task<HttpResponseMessage> PostFileAsync(
        string path, string fieldName, string fileName, string contentType, byte[] content, bool withCsrf = true)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        form.Add(file, fieldName, fileName);

        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = form };
        return await SendWithCsrfAsync(request, withCsrf, configure: null);
    }

    public async Task<HttpResponseMessage> PutAsync(string path, object? body = null, bool withCsrf = true)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        return await SendWithCsrfAsync(request, withCsrf, configure: null);
    }

    public async Task<HttpResponseMessage> DeleteAsync(string path, bool withCsrf = true, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        return await SendWithCsrfAsync(request, withCsrf, configure: null);
    }

    public string? CookieValue(string name, string path = "/") =>
        jar.GetCookies(new Uri(Origin, path)).FirstOrDefault(c => c.Name == name)?.Value;

    public void SetCookie(string name, string value, string path) =>
        jar.Add(new Cookie(name, value, path, "localhost"));

    private async Task<HttpResponseMessage> SendWithCsrfAsync(
        HttpRequestMessage request, bool withCsrf, Action<HttpRequestMessage>? configure)
    {
        if (withCsrf)
        {
            request.Headers.Add("X-XSRF-TOKEN", await FetchCsrfTokenAsync());
        }

        configure?.Invoke(request);
        return await http.SendAsync(request);
    }

    private async Task<string> FetchCsrfTokenAsync()
    {
        var response = await http.GetAsync("/api/auth/csrf");
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("token").GetString()!;
    }
}
