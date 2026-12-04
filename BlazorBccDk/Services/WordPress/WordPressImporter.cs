using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using BlazorBccDk.Data;
using BlazorBccDk.Models;
using Microsoft.EntityFrameworkCore;

namespace BlazorBccDk.WordPress;

public sealed record ImportFailure(string Item, string? Url, string Reason);

public sealed class ImportResult
{
    public int CategoriesCreated { get; set; }
    public int CategoriesUpdated { get; set; }
    public int PostsCreated { get; set; }
    public int PostsUpdated { get; set; }
    public int FilesDownloaded { get; set; }
    public int FilesSkipped { get; set; }
    public List<ImportFailure> Failures { get; } = [];
}

/// <summary>
/// Imports published posts, categories and referenced files from a WordPress site's REST API
/// (see specs/wordpress-import). Safe to re-run: everything is matched by its WordPress id.
/// Posts written in this blog (WordPressId == null) are never touched.
/// </summary>
public sealed partial class WordPressImporter(HttpClient http, IDbContextFactory<BlogDbContext> dbFactory, IWebHostEnvironment env)
{
    private const int PageSize = 100;

    public async Task<ImportResult> RunAsync(Uri source, IProgress<string> log, CancellationToken ct)
    {
        var result = new ImportResult();
        var probe = new WordPressHtmlCleaner(source);
        var mirror = new FileMirror(http, env);
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        // ---- Categories ----
        log.Report("Henter kategorier…");
        var wpCategories = await GetAllAsync(source, "categories", "", ct);
        var categoryByWpId = new Dictionary<int, Category>();
        foreach (var c in wpCategories.Where(c => c.GetProperty("count").GetInt32() > 0))
        {
            var wpId = c.GetProperty("id").GetInt32();
            var name = Text(c.GetProperty("name").GetString());
            var slug = c.GetProperty("slug").GetString() ?? BlogService.Slugify(name);

            var category = await db.Categories.FirstOrDefaultAsync(x => x.WordPressId == wpId, ct)
                        ?? await db.Categories.FirstOrDefaultAsync(x => x.WordPressId == null && (x.Slug == slug || x.Name == name), ct);
            if (category is null)
            {
                category = new Category();
                db.Categories.Add(category);
                result.CategoriesCreated++;
            }
            else result.CategoriesUpdated++;

            category.WordPressId = wpId;
            category.Name = Truncate(name, 100);
            category.Slug = Truncate(slug, 100);
            categoryByWpId[wpId] = category;
        }
        await db.SaveChangesAsync(ct);
        log.Report($"{categoryByWpId.Count} kategorier ({result.CategoriesCreated} nye, {result.CategoriesUpdated} opdateret).");

        // ---- Posts ----
        log.Report("Henter indlæg…");
        var wpPosts = await GetAllAsync(source, "posts", "&status=publish&_embed=wp:featuredmedia", ct);
        log.Report($"{wpPosts.Count} indlæg fundet.");

        var fixes = await FindUndatedUploadFixesAsync(source, probe, wpPosts, log, ct);
        var cleaner = new WordPressHtmlCleaner(source, fixes);

        var filesToCopy = new Dictionary<string, (Uri Url, string Post)>();
        foreach (var p in wpPosts)
        {
            ct.ThrowIfCancellationRequested();
            var title = Text(p.GetProperty("title").GetProperty("rendered").GetString());
            try
            {
                var wpId = p.GetProperty("id").GetInt32();
                var slug = Uri.UnescapeDataString(p.GetProperty("slug").GetString() ?? "");
                var date = DateTime.Parse(p.GetProperty("date").GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.None);
                var excerpt = Excerpt(p.GetProperty("excerpt").GetProperty("rendered").GetString());
                var cleaned = cleaner.Clean(p.GetProperty("content").GetProperty("rendered").GetString() ?? "");

                string? image = null;
                if (FeaturedImage(p) is { } featured && cleaner.IsUpload(featured))
                {
                    image = WordPressHtmlCleaner.LocalPath(featured);
                    filesToCopy.TryAdd(featured.AbsoluteUri, (featured, title));
                }
                foreach (var f in cleaned.Files) filesToCopy.TryAdd(f.AbsoluteUri, (f, title));

                if (await db.Posts.AnyAsync(x => x.Slug == slug && x.WordPressId != wpId, ct))
                {
                    result.Failures.Add(new(title, null, $"Et andet indlæg bruger allerede adressen \"{slug}\""));
                    continue;
                }

                var post = await db.Posts.Include(x => x.Categories).FirstOrDefaultAsync(x => x.WordPressId == wpId, ct);
                if (post is null)
                {
                    post = new Post { WordPressId = wpId, CreatedAt = DateTime.UtcNow };
                    db.Posts.Add(post);
                    result.PostsCreated++;
                }
                else result.PostsUpdated++;

                post.Title = Truncate(title, 300);
                post.Slug = Truncate(slug, 200);
                post.Date = date;
                post.Excerpt = Truncate(excerpt, 1000);
                post.Content = cleaned.Html;
                post.Image = image;
                post.IsPublished = true;
                post.UpdatedAt = DateTime.UtcNow;
                post.Categories.Clear();
                foreach (var cat in p.GetProperty("categories").EnumerateArray())
                    if (categoryByWpId.TryGetValue(cat.GetInt32(), out var category))
                        post.Categories.Add(category);

                await db.SaveChangesAsync(ct);
                log.Report($"✓ {title}");
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                db.ChangeTracker.Clear();
                result.Failures.Add(new(title, null, ex.Message));
                log.Report($"✗ {title}: {ex.Message}");
            }
        }

        // ---- Files ----
        log.Report($"Kopierer {filesToCopy.Count} filer…");
        var done = 0;
        await Parallel.ForEachAsync(filesToCopy.Values, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, async (f, token) =>
        {
            var (outcome, error) = await mirror.MirrorAsync(f.Url, token);
            lock (result)
            {
                switch (outcome)
                {
                    case FileMirror.Outcome.Downloaded: result.FilesDownloaded++; break;
                    case FileMirror.Outcome.Skipped: result.FilesSkipped++; break;
                    default: result.Failures.Add(new($"Fil i \"{f.Post}\"", f.Url.AbsoluteUri, error ?? "Ukendt fejl")); break;
                }
                if (++done % 20 == 0) log.Report($"{done}/{filesToCopy.Count} filer…");
            }
        });

        log.Report($"Færdig: {result.PostsCreated} nye og {result.PostsUpdated} opdaterede indlæg, " +
                   $"{result.FilesDownloaded} filer hentet, {result.FilesSkipped} sprunget over, {result.Failures.Count} fejl.");
        return result;
    }

    // ---------- Broken upload links ----------

    [GeneratedRegex(@"(?:src|href)=""([^""]*/wp-content/uploads/[^""]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex UploadRefs();

    [GeneratedRegex(@"^/wp-content/uploads/\d{4}/\d{2}/", RegexOptions.IgnoreCase)]
    private static partial Regex DatedUpload();

    /// <summary>
    /// Some old bcc.dk posts link to /wp-content/uploads/name.jpg although the file lives in
    /// /wp-content/uploads/yyyy/MM/name.jpg. Look those up in the media library by file name.
    /// </summary>
    private async Task<Dictionary<string, Uri>> FindUndatedUploadFixesAsync(
        Uri source, WordPressHtmlCleaner probe, List<JsonElement> wpPosts, IProgress<string> log, CancellationToken ct)
    {
        var undated = wpPosts
            .SelectMany(p => UploadRefs().Matches(p.GetProperty("content").GetProperty("rendered").GetString() ?? ""))
            .Select(m => probe.TryUri(WebUtility.HtmlDecode(m.Groups[1].Value), out var u) ? u : null)
            .OfType<Uri>()
            .Where(u => probe.IsUpload(u) && !DatedUpload().IsMatch(u.AbsolutePath))
            .Select(probe.Normalize)
            .DistinctBy(u => u.AbsoluteUri)
            .ToList();

        var fixes = new Dictionary<string, Uri>();
        foreach (var url in undated)
        {
            var name = Path.GetFileNameWithoutExtension(Uri.UnescapeDataString(url.AbsolutePath));
            var wanted = FileKey(Uri.UnescapeDataString(Path.GetFileName(url.AbsolutePath)));
            var search = new Uri(source, $"/wp-json/wp/v2/media?per_page=20&_fields=source_url&search={Uri.EscapeDataString(name.Split('_', '-')[0])}");
            try
            {
                using var response = await Retry.SendAsync(http, () => new HttpRequestMessage(HttpMethod.Get, search),
                    HttpCompletionOption.ResponseContentRead, ct);
                if (!response.IsSuccessStatusCode) continue;
                using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                foreach (var m in json.RootElement.EnumerateArray())
                {
                    var found = m.GetProperty("source_url").GetString();
                    if (found is null || !Uri.TryCreate(found, UriKind.Absolute, out var foundUrl)) continue;
                    if (FileKey(Uri.UnescapeDataString(Path.GetFileName(foundUrl.AbsolutePath))) != wanted) continue;
                    fixes[url.AbsoluteUri] = probe.Normalize(foundUrl);
                    break;
                }
            }
            catch (HttpRequestException) { /* leave unfixed; reported as a failed file later */ }
        }
        if (undated.Count > 0) log.Report($"Rettede {fixes.Count} af {undated.Count} billedlinks uden års-/månedsmappe.");
        return fixes;
    }

    /// <summary>File-name comparison key: "Lene_og_Kåre_web.jpg" and "Lene_og_Kaare_web.jpg" match.</summary>
    private static string FileKey(string fileName) =>
        fileName.Normalize(System.Text.NormalizationForm.FormC).ToLowerInvariant()
            .Replace("å", "aa").Replace("æ", "ae").Replace("ø", "oe");

    // ---------- REST helpers ----------

    private async Task<List<JsonElement>> GetAllAsync(Uri source, string type, string extraQuery, CancellationToken ct)
    {
        var all = new List<JsonElement>();
        for (var page = 1; ; page++)
        {
            var url = new Uri(source, $"/wp-json/wp/v2/{type}?per_page={PageSize}&page={page}{extraQuery}");
            using var response = await Retry.SendAsync(http, () => new HttpRequestMessage(HttpMethod.Get, url),
                HttpCompletionOption.ResponseContentRead, ct);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"{url} svarede HTTP {(int)response.StatusCode}");

            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            all.AddRange(json.RootElement.EnumerateArray().Select(e => e.Clone()));

            var totalPages = response.Headers.TryGetValues("X-WP-TotalPages", out var v) && int.TryParse(v.FirstOrDefault(), out var n) ? n : 1;
            if (page >= totalPages) return all;
        }
    }

    /// <summary>Featured image URL: the "large" size when WordPress has one, otherwise the original.</summary>
    private static Uri? FeaturedImage(JsonElement post)
    {
        if (!post.TryGetProperty("_embedded", out var embedded) ||
            !embedded.TryGetProperty("wp:featuredmedia", out var media) ||
            media.ValueKind != JsonValueKind.Array || media.GetArrayLength() == 0)
            return null;

        var m = media[0];
        string? url = null;
        if (m.TryGetProperty("media_details", out var details) && details.TryGetProperty("sizes", out var sizes) &&
            sizes.ValueKind == JsonValueKind.Object && sizes.TryGetProperty("large", out var large))
            url = large.GetProperty("source_url").GetString();
        url ??= m.TryGetProperty("source_url", out var src) ? src.GetString() : null;
        return Uri.TryCreate(url, UriKind.Absolute, out var u) ? u : null;
    }

    // ---------- Text helpers ----------

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    /// <summary>HTML -> plain text with entities decoded (&#8221; -> ”).</summary>
    private static string Text(string? html) =>
        Spaces().Replace(WebUtility.HtmlDecode(Tags().Replace(html ?? "", " ")), " ").Trim();

    private static string Excerpt(string? html)
    {
        var text = Text(html);
        foreach (var tail in new[] { "[…]", "[...]", "[&hellip;]", "…" })
            if (text.EndsWith(tail)) text = text[..^tail.Length].TrimEnd();
        return text;
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}
