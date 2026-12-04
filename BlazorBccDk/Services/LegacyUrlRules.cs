using Microsoft.AspNetCore.Rewrite;

namespace BlazorBccDk;

/// <summary>
/// Permanent (301) redirects that keep old bcc.dk (WordPress) addresses working.
/// Rules are applied in order; the rewriter keeps the query string and never sees "/" (the root).
/// </summary>
public static class LegacyUrlRules
{
    public static RewriteOptions Create() => new RewriteOptions()
        // WordPress category archive  -> our category page
        .AddRedirect(@"^category/([^/]+)/?$", "kategori/$1", StatusCodes.Status301MovedPermanently)
        // Retired contact page address
        .AddRedirect(@"^kontakt/?$", "kontakt-os", StatusCodes.Status301MovedPermanently)
        // Previous article format /yyyy/MM/dd/slug -> /yyyy/MM/slug
        .AddRedirect(@"^(\d{4})/(\d{2})/\d{2}/([^/]+)/?$", "$1/$2/$3", StatusCodes.Status301MovedPermanently)
        // Trailing slash -> none (WordPress used trailing slashes everywhere). Skips framework paths like _framework/.
        .AddRedirect(@"^([^_].*)/$", "$1", StatusCodes.Status301MovedPermanently);
}
