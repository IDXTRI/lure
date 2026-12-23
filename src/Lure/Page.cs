using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lure.App;

/// <summary>
/// The window: one page, served only to this PC. Every request except the page itself needs a key that is made new each time,
/// so another web page cannot read it or press its buttons.
/// </summary>
public sealed class Page : IDisposable
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };
    readonly HttpListener _web = new();
    readonly string _key = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    readonly Func<object> _state; readonly Func<string, string?, bool> _press;
    readonly byte[] _html;
    long _lastSeen;
    public string Address { get; }

    public Page(int port, Func<object> state, Func<string, string?, bool> press)
    {
        _state = state; _press = press;
        using (var s = typeof(Page).Assembly.GetManifestResourceStream("page.html")!) using (var m = new MemoryStream()) { s.CopyTo(m); _html = m.ToArray(); }
        _web.Prefixes.Add($"http://127.0.0.1:{port}/"); // Windows turns away any other host name
        _web.Start();
        Address = $"http://127.0.0.1:{port}/#{_key}";
        _ = Task.Run(Serve);
    }

    /// <summary>Is a window showing this page right now?</summary>
    public bool Watched => Environment.TickCount64 - Volatile.Read(ref _lastSeen) < 3000 && _lastSeen != 0;
    public void Show() { if (!Watched) Process.Start(new ProcessStartInfo(Address) { UseShellExecute = true }); }

    async Task Serve()
    {
        while (_web.IsListening)
        {
            HttpListenerContext c;
            try { c = await _web.GetContextAsync(); } catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { return; }
            try { Answer(c); } catch (Exception e) when (e is HttpListenerException or IOException or InvalidOperationException) { }
        }
    }

    void Answer(HttpListenerContext c)
    {
        var (q, r) = (c.Request, c.Response);
        r.Headers["Cache-Control"] = "no-store"; r.Headers["X-Content-Type-Options"] = "nosniff"; r.Headers["X-Frame-Options"] = "DENY";
        string path = q.Url!.AbsolutePath;
        if (path == "/" && q.HttpMethod == "GET")
        {
            r.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; img-src data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
            Send(r, _html, "text/html; charset=utf-8"); return;
        }
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(q.Headers["X-Lure-Key"] ?? ""), Encoding.ASCII.GetBytes(_key))) { r.StatusCode = 403; r.Close(); return; }
        if (path == "/state" && q.HttpMethod == "GET") { Volatile.Write(ref _lastSeen, Environment.TickCount64); Send(r, JsonSerializer.SerializeToUtf8Bytes(_state(), Json), "application/json"); return; }
        if (path == "/press" && q.HttpMethod == "POST") { r.StatusCode = _press(q.QueryString["what"] ?? "", q.QueryString["id"]) ? 204 : 404; r.Close(); return; }
        r.StatusCode = 404; r.Close();
    }
    static void Send(HttpListenerResponse r, byte[] b, string type) { r.ContentType = type; r.ContentLength64 = b.Length; r.OutputStream.Write(b); r.Close(); }
    public void Dispose() { _web.Stop(); _web.Close(); }
}
