namespace BlazorBccDk.WordPress;

/// <summary>
/// Copies files from a WordPress upload folder to wwwroot/uploads/wp/... (same relative path).
/// Files that already exist are skipped, so re-imports don't download again.
/// </summary>
public sealed class FileMirror(HttpClient http, IWebHostEnvironment env)
{
    public const long MaxBytes = 20 * 1024 * 1024;

    public enum Outcome { Downloaded, Skipped, Failed }

    public async Task<(Outcome Outcome, string? Error)> MirrorAsync(Uri url, CancellationToken ct)
    {
        var localUrl = WordPressHtmlCleaner.LocalPath(url);                  // /uploads/wp/2026/08/x.jpg
        var target = Path.GetFullPath(Path.Combine(env.WebRootPath, localUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));
        var root = Path.GetFullPath(Path.Combine(env.WebRootPath, "uploads", "wp")) + Path.DirectorySeparatorChar;
        if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return (Outcome.Failed, "Ugyldig filsti");

        if (File.Exists(target) && new FileInfo(target).Length > 0)
            return (Outcome.Skipped, null);

        try
        {
            using var response = await Retry.SendAsync(http, () => new HttpRequestMessage(HttpMethod.Get, url),
                HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
                return (Outcome.Failed, $"HTTP {(int)response.StatusCode}");

            var type = response.Content.Headers.ContentType?.MediaType ?? "";
            if (!type.StartsWith("image/", StringComparison.OrdinalIgnoreCase) && type != "application/pdf")
                return (Outcome.Failed, $"Ikke tilladt filtype ({type})");
            if (response.Content.Headers.ContentLength > MaxBytes)
                return (Outcome.Failed, "Filen er større end 20 MB");

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var temp = target + ".part";
            await using (var source = await response.Content.ReadAsStreamAsync(ct))
            await using (var file = File.Create(temp))
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, ct)) > 0)
                {
                    total += read;
                    if (total > MaxBytes) throw new InvalidOperationException("Filen er større end 20 MB");
                    await file.WriteAsync(buffer.AsMemory(0, read), ct);
                }
            }
            File.Move(temp, target, overwrite: true);
            return (Outcome.Downloaded, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            try { File.Delete(target + ".part"); } catch { /* ignore */ }
            return (Outcome.Failed, ex.Message);
        }
    }
}

/// <summary>Small retry helper: 3 attempts with backoff on network errors, timeouts and 5xx.</summary>
internal static class Retry
{
    public static async Task<HttpResponseMessage> SendAsync(HttpClient http, Func<HttpRequestMessage> request,
        HttpCompletionOption option, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var response = await http.SendAsync(request(), option, ct);
                if ((int)response.StatusCode < 500 || attempt == 3) return response;
                response.Dispose();
            }
            catch (Exception ex) when (attempt < 3 && !ct.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
            {
            }
            await Task.Delay(TimeSpan.FromSeconds(attempt * 2), ct);
        }
    }
}
