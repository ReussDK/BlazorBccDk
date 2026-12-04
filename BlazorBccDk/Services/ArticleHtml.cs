using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Ganss.Xss;

namespace BlazorBccDk;

/// <summary>
/// The single allowlist for article bodies (see specs/article-rendering).
/// Used when rendering, when saving from the admin editor, and when importing.
/// </summary>
public static partial class ArticleHtml
{
    // Removed together with their contents (everything else that is not allowed is unwrapped, keeping its text).
    private static readonly string[] DropEntirely =
        ["script", "style", "noscript", "template", "object", "embed", "applet", "form", "input", "button",
         "select", "textarea", "svg", "math", "link", "meta", "base", "frame", "frameset"];

    [GeneratedRegex(@"^https://www\.youtube-nocookie\.com/embed/[A-Za-z0-9_-]{6,20}(\?[^""'<>]*)?$")]
    private static partial Regex YouTubeEmbed();

    private static readonly HtmlParser Parser = new();
    private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

    public static bool IsAllowedVideoUrl(string? src) => src is not null && YouTubeEmbed().IsMatch(src);

    /// <summary>
    /// The excerpt to show as an intro under the article title, or null. Like bcc.dk, only a hand-written
    /// excerpt is shown: one that merely repeats the start of the body (WordPress' automatic excerpt) is not.
    /// </summary>
    public static string? Intro(string? excerpt, string? content)
    {
        var intro = Letters(excerpt);
        if (intro.Length == 0) return null;
        var body = Letters(Parser.ParseDocument("<body>" + content + "</body>").Body!.TextContent);
        return body.StartsWith(intro[..Math.Min(intro.Length, 80)], StringComparison.Ordinal) ? null : excerpt!.Trim();
    }

    /// <summary>Lower-cased letters and digits only, so markup, spacing and punctuation don't affect comparisons.</summary>
    private static string Letters(string? text) =>
        string.Concat((text ?? "").Where(char.IsLetterOrDigit)).ToLowerInvariant();

    public static string Sanitize(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";

        // 1. Remove dangerous elements (with contents) and foreign iframes.
        var doc = Parser.ParseDocument("<body>" + html + "</body>");
        var body = doc.Body!;
        foreach (var el in body.QuerySelectorAll(string.Join(",", DropEntirely)).ToList()) el.Remove();
        foreach (var frame in body.QuerySelectorAll("iframe").ToList())
            if (!IsAllowedVideoUrl(frame.GetAttribute("src"))) frame.Remove();

        // 2. Allowlist (tags, attributes, classes, URL schemes).
        return Sanitizer.Sanitize(body.InnerHtml);
    }

    private static HtmlSanitizer CreateSanitizer()
    {
        var s = new HtmlSanitizer { KeepChildNodes = true };

        s.AllowedTags.Clear();
        foreach (var t in new[] { "p", "br", "hr", "h2", "h3", "h4", "strong", "b", "em", "i", "u", "s", "sub", "sup",
                                  "a", "ul", "ol", "li", "blockquote", "cite", "figure", "figcaption", "img", "iframe", "div" })
            s.AllowedTags.Add(t);

        s.AllowedAttributes.Clear();
        foreach (var a in new[] { "href", "src", "alt", "title", "width", "height", "target", "rel", "class",
                                  "loading", "decoding", "allow", "allowfullscreen", "frameborder", "referrerpolicy" })
            s.AllowedAttributes.Add(a);

        s.AllowedClasses.Clear();
        s.AllowedClasses.Add("gallery");
        s.AllowedClasses.Add("video");

        s.AllowedCssProperties.Clear();
        s.AllowedAtRules.Clear();

        s.AllowedSchemes.Clear();
        foreach (var scheme in new[] { "http", "https", "mailto", "tel" }) s.AllowedSchemes.Add(scheme);

        s.PostProcessNode += (_, e) =>
        {
            if (e.Node is not IElement el) return;
            switch (el.LocalName)
            {
                case "img":
                    el.SetAttribute("loading", "lazy");
                    el.SetAttribute("decoding", "async");
                    break;
                case "a" when el.GetAttribute("target") == "_blank":
                    el.SetAttribute("rel", "noopener");
                    break;
                case "iframe":
                    if (!IsAllowedVideoUrl(el.GetAttribute("src"))) { el.Remove(); break; }
                    el.SetAttribute("loading", "lazy");
                    el.SetAttribute("allowfullscreen", "");
                    el.SetAttribute("referrerpolicy", "strict-origin-when-cross-origin");
                    el.SetAttribute("allow", "accelerometer; encrypted-media; gyroscope; picture-in-picture");
                    break;
            }
        };
        return s;
    }
}
