using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace BlazorBccDk.WordPress;

/// <summary>
/// Turns WordPress (Gutenberg) post HTML into the plain article HTML this site renders:
/// galleries -> &lt;figure class="gallery"&gt;, YouTube -> &lt;div class="video"&gt; (no-cookie),
/// wrappers unwrapped, WordPress classes/styles removed, upload URLs and internal links rewritten.
/// </summary>
public sealed partial class WordPressHtmlCleaner(Uri source, IReadOnlyDictionary<string, Uri>? uploadFixes = null)
{
    private static readonly HtmlParser Parser = new();
    private static readonly string[] KeepAttributes = ["href", "src", "alt", "title", "target", "rel", "width", "height"];

    [GeneratedRegex(@"(?:youtube(?:-nocookie)?\.com/(?:embed/|watch\?v=|shorts/)|youtu\.be/)([A-Za-z0-9_-]{6,20})")]
    private static partial Regex YouTubeId();

    public sealed record Result(string Html, IReadOnlyList<Uri> Files);

    /// <summary>True when the URL points into the source site's upload folder (a file to copy).</summary>
    public bool IsUpload(Uri url) => IsSourceHost(url) && url.AbsolutePath.StartsWith("/wp-content/uploads/", StringComparison.OrdinalIgnoreCase);

    public Result Clean(string html)
    {
        var doc = Parser.ParseDocument("<body>" + html + "</body>");
        var body = doc.Body!;
        var files = new List<Uri>();

        ConvertTestimonials(doc, body);
        foreach (var div in body.QuerySelectorAll("div.wp-block-ub-divider, div.ub_divider").ToList())
            div.Replace(doc.CreateElement("hr"));
        ConvertGalleries(doc, body);
        ConvertVideos(doc, body);

        // Lightbox links around images (<a href="full.jpg"><img></a>) -> just the image
        foreach (var a in body.QuerySelectorAll("a").ToList())
            if (a.Children.Length == 1 && a.FirstElementChild!.LocalName == "img" && a.TextContent.Trim().Length == 0
                && TryUri(a.GetAttribute("href"), out var target) && IsUpload(target) && LooksLikeImage(target))
                a.Replace(a.FirstElementChild!);

        // Best source for every image, then rewrite to local copies
        foreach (var img in body.QuerySelectorAll("img"))
        {
            var src = BestImageSource(img);
            if (src is null) { img.Remove(); continue; }
            img.SetAttribute("src", src.ToString());
        }

        Unwrap(body, "div:not(.gallery):not(.video), span, section, article, header, footer, main, center, font");

        // Strip attributes
        foreach (var el in body.QuerySelectorAll("*"))
        {
            var keepClass = el.ClassList.Contains("gallery") ? "gallery" : el.ClassList.Contains("video") ? "video" : null;
            foreach (var attr in el.Attributes.ToList())
                if (!KeepAttributes.Contains(attr.Name) && !(el.LocalName == "iframe" && attr.Name is "allowfullscreen"))
                    el.RemoveAttribute(attr.Name);
            if (keepClass is not null) el.SetAttribute("class", keepClass);
            if (el.LocalName is not ("img" or "iframe")) { el.RemoveAttribute("width"); el.RemoveAttribute("height"); }
        }

        // Rewrite URLs: uploads -> local copy (collected for download), other source links -> relative
        foreach (var el in body.QuerySelectorAll("[src], [href]"))
        {
            var attrName = el.HasAttribute("src") ? "src" : "href";
            if (!TryUri(el.GetAttribute(attrName), out var url)) continue;
            if (IsUpload(url))
            {
                // Broken source links (missing yyyy/MM folder) -> the real file found in the media library
                if (uploadFixes is not null && uploadFixes.TryGetValue(Normalize(url).AbsoluteUri, out var fixedUrl)) url = fixedUrl;
                files.Add(Normalize(url));
                el.SetAttribute(attrName, LocalPath(url));
            }
            else if (IsSourceHost(url) && attrName == "href")
            {
                el.SetAttribute("href", RelativeLink(url));
            }
        }

        // Empty paragraphs (WordPress leaves many)
        foreach (var p in body.QuerySelectorAll("p").ToList())
            if (p.TextContent.Trim().Length == 0 && p.QuerySelector("img, iframe") is null)
                p.Remove();

        var cleaned = ArticleHtml.Sanitize(body.InnerHtml);
        cleaned = BlankLines().Replace(cleaned, "\n");
        return new Result(cleaned.Trim(), files.DistinctBy(u => u.AbsoluteUri).ToList());
    }

    [GeneratedRegex(@"\n\s*\n+")]
    private static partial Regex BlankLines();

    // ---------- Block conversions ----------

    private static void ConvertTestimonials(IDocument doc, IElement body)
    {
        foreach (var t in body.QuerySelectorAll("div.wp-block-ub-testimonial, div.ub_testimonial").ToList())
        {
            var quote = doc.CreateElement("blockquote");
            if (t.QuerySelector(".ub_testimonial_img img") is { } img)
            {
                var p = doc.CreateElement("p");
                p.AppendChild(img.Clone());
                quote.AppendChild(p);
            }
            foreach (var text in t.QuerySelectorAll(".ub_testimonial_text"))
            {
                var p = doc.CreateElement("p");
                p.InnerHtml = text.InnerHtml;
                quote.AppendChild(p);
            }
            var author = string.Join(", ", t.QuerySelectorAll(".ub_testimonial_author, .ub_testimonial_author_role")
                .Select(e => e.TextContent.Trim()).Where(s => s.Length > 0));
            if (author.Length > 0)
            {
                var p = doc.CreateElement("p");
                var cite = doc.CreateElement("cite");
                cite.TextContent = author;
                p.AppendChild(cite);
                quote.AppendChild(p);
            }
            t.Replace(quote);
        }
    }

    /// <summary>
    /// &lt;figure class="gallery"&gt; containing one &lt;figure&gt;&lt;img&gt;&lt;figcaption?&gt;&lt;/figure&gt; per image,
    /// plus an optional gallery-level &lt;figcaption&gt;.
    /// </summary>
    private static void ConvertGalleries(IDocument doc, IElement body)
    {
        foreach (var g in body.QuerySelectorAll("figure.wp-block-gallery, div.wp-block-gallery, .gallery:not(figure.gallery)").ToList())
        {
            var gallery = doc.CreateElement("figure");
            gallery.ClassName = "gallery";
            foreach (var img in g.QuerySelectorAll("img"))
            {
                var item = doc.CreateElement("figure");
                item.AppendChild(img.Clone());
                // Caption belonging to this image: a figcaption in the image's own figure/li
                var holder = img.Closest("figure.wp-block-image, li, figure:not(.wp-block-gallery)");
                var caption = holder?.QuerySelector("figcaption");
                if (caption is not null && caption.TextContent.Trim().Length > 0 && holder != g)
                {
                    var fc = doc.CreateElement("figcaption");
                    fc.InnerHtml = caption.InnerHtml;
                    item.AppendChild(fc);
                }
                gallery.AppendChild(item);
            }
            var galleryCaption = g.Children.FirstOrDefault(c => c.LocalName == "figcaption");
            if (galleryCaption is not null && galleryCaption.TextContent.Trim().Length > 0)
            {
                var fc = doc.CreateElement("figcaption");
                fc.InnerHtml = galleryCaption.InnerHtml;
                gallery.AppendChild(fc);
            }
            if (gallery.Children.Length == 0) g.Remove(); else g.Replace(gallery);
        }
    }

    /// <summary>YouTube iframes/embed blocks -> &lt;div class="video"&gt;&lt;iframe src="youtube-nocookie"&gt;</summary>
    private static void ConvertVideos(IDocument doc, IElement body)
    {
        foreach (var el in body.QuerySelectorAll("figure.wp-block-embed, iframe").ToList())
        {
            if (el.ParentElement is null) continue; // already replaced as part of an embed figure
            var text = el.LocalName == "iframe"
                ? el.GetAttribute("src") ?? ""
                : (el.QuerySelector("iframe")?.GetAttribute("src") ?? el.TextContent);
            var m = YouTubeId().Match(text);
            if (!m.Success)
            {
                if (el.LocalName == "iframe") el.Remove(); // non-YouTube embeds are not allowed
                continue;
            }
            var wrapper = doc.CreateElement("div");
            wrapper.ClassName = "video";
            var iframe = doc.CreateElement("iframe");
            iframe.SetAttribute("src", $"https://www.youtube-nocookie.com/embed/{m.Groups[1].Value}");
            var title = el.GetAttribute("title") ?? el.QuerySelector("iframe")?.GetAttribute("title");
            if (!string.IsNullOrEmpty(title)) iframe.SetAttribute("title", title);
            iframe.SetAttribute("allowfullscreen", "");
            wrapper.AppendChild(iframe);
            (el.LocalName == "iframe" && el.ParentElement?.LocalName == "p" ? el.ParentElement : el).Replace(wrapper);
        }
    }

    private static void Unwrap(IElement root, string selector)
    {
        // Deepest first so nested wrappers collapse cleanly
        foreach (var el in root.QuerySelectorAll(selector).Reverse().ToList())
        {
            var parent = el.Parent;
            if (parent is null) continue;
            while (el.FirstChild is { } child) parent.InsertBefore(child, el);
            el.Remove();
        }
    }

    // ---------- URLs ----------

    /// <summary>Largest srcset candidate up to 2048w, otherwise src.</summary>
    private Uri? BestImageSource(IElement img)
    {
        Uri? best = null;
        var bestWidth = 0;
        foreach (var candidate in (img.GetAttribute("srcset") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = candidate.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2 || !parts[1].EndsWith('w') || !int.TryParse(parts[1].TrimEnd('w'), out var w)) continue;
            if (w <= 2048 && w > bestWidth && TryUri(parts[0], out var u)) { best = u; bestWidth = w; }
        }
        if (best is not null) return best;
        return TryUri(img.GetAttribute("src") ?? img.GetAttribute("data-src"), out var src) ? src : null;
    }

    public bool TryUri(string? value, out Uri url)
    {
        url = null!;
        if (string.IsNullOrWhiteSpace(value)) return false;
        value = value.Trim();
        if (value.StartsWith('#') || value.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) || value.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
            return false;
        if (value.StartsWith("//")) value = "https:" + value;
        if (Uri.TryCreate(value, UriKind.Absolute, out var abs) && abs.Scheme is "http" or "https") { url = abs; return true; }
        if (value.StartsWith('/') && Uri.TryCreate(source, value, out var rel)) { url = rel; return true; }
        return false;
    }

    private bool IsSourceHost(Uri url) =>
        string.Equals(StripWww(url.Host), StripWww(source.Host), StringComparison.OrdinalIgnoreCase);

    private static string StripWww(string host) => host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;

    public Uri Normalize(Uri url) => new UriBuilder(url) { Scheme = source.Scheme, Host = source.Host, Port = -1, Query = "", Fragment = "" }.Uri;

    private static bool LooksLikeImage(Uri url) =>
        Path.GetExtension(url.AbsolutePath).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp";

    /// <summary>https://bcc.dk/2023/01/camp-for-unge/?x#y -> /2023/01/camp-for-unge?x#y</summary>
    private static string RelativeLink(Uri url)
    {
        var path = url.AbsolutePath.Length > 1 ? url.AbsolutePath.TrimEnd('/') : "/";
        return path + url.Query + url.Fragment;
    }

    /// <summary>Where a source upload is stored and served: /wp-content/uploads/2026/08/x.jpg -> /uploads/wp/2026/08/x.jpg</summary>
    public static string LocalPath(Uri upload)
    {
        var rel = Uri.UnescapeDataString(upload.AbsolutePath["/wp-content/uploads/".Length..]);
        var segments = rel.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(SafeSegment)
            .Where(s => s.Length > 0 && s != "." && s != "..");
        return "/uploads/wp/" + string.Join('/', segments);
    }

    private static string SafeSegment(string s)
    {
        var chars = s.Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '-').ToArray();
        return new string(chars).Trim('.');
    }
}
