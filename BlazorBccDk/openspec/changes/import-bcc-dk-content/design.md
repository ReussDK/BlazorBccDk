# Design

## Context

The app is a .NET 11 Blazor Web App:
- **Public pages:** static server rendering. Enhanced navigation is off, and a small `site.js` handles menu, theme, search and carousel.
- **Admin pages:** interactive Server render mode, using the Quill 2 rich-text editor loaded from jsDelivr.
- **Data:** EF Core 11 with an `IDbContextFactory<BlogDbContext>` against SQL Server (`bcc_dk_db_MainBlog` on mssql1.unoeuro.com). Migrations run at startup in `BlogDbContext.InitializeAsync`, which also seeds 8 sample posts from `Data/posts.json` when the table is empty.
- **Post model:** a single `Category` string. The URL is `/{yyyy}/{MM}/{dd}/{slug}`, and post bodies are stored as HTML and rendered as `MarkupString` with no sanitising.
- **Uploads:** saved to `wwwroot/uploads/yyyy/MM` and served by `UseStaticFiles`.

Source: bcc.dk's public WordPress REST API returns 28 posts, 10 categories (8 non-empty) and 149 media items. Bodies are Gutenberg block HTML (galleries, columns, buttons, embeds). Six posts contain galleries, one contains a YouTube embed and one links a PDF.

The repository has no test project. The OpenSpec edit root is the web project folder itself.

## Goals / Non-Goals

**Goals:**
- One importer that can be run repeatedly until the domain switch and always converges to the same state.
- Imported content survives being opened and saved in the admin editor.
- Every body is sanitised when rendered, so an unsafe stored body can never reach a browser, whoever wrote it.

**Non-Goals:**
- Two-way sync or importing comments, authors, tags or revisions.
- Importing the static pages through the importer. They are transcribed by hand into `.razor` files, per the user's decision.
- Keeping local edits to imported posts across re-imports. A re-import overwrites imported posts (see Risks).

## Decisions

### 1. Data model: `Category` entity with an EF skip navigation
- `Category { Id, Name (100, unique), Slug (100, unique), WordPressId int? (unique, filtered) }`.
- `Post.Categories` is an `ICollection<Category>` mapped as a many-to-many through the join table `PostCategories (PostId, CategoryId)`.
- `Post.WordPressId int?` is unique (filtered on NOT NULL) and is the identity key used for re-imports.
- The `Posts.Category` column is dropped.

*Alternative considered:* an explicit `PostCategory` entity. Rejected because the join carries no data of its own.

**Migration** (one migration, `CategoriesAndWordPressIds`):
1. Create the `Categories` and `PostCategories` tables, and add `Posts.WordPressId`.
2. `INSERT Categories (Name, Slug) SELECT DISTINCT Category, 'tmp-' + ...` then `INSERT PostCategories` by joining on name.
3. Delete the 8 sample posts by their known slugs, only where `WordPressId IS NULL`.
4. Drop `Posts.Category`.

Proper slugs need the C# `Slugify` (æ/ø/å handling), so step 2 writes temporary `tmp-` slugs. `InitializeAsync` then re-slugs any category whose slug starts with `tmp-`.

The `Down` migration restores the column from each post's alphabetically first category.

The `Data/posts.json` seed and its seeding code are removed.

### 2. Importer: a service plus an interactive admin page
- **`WordPressImporter`** is a scoped service with a typed `HttpClient` (generic User-Agent, 30 s timeout, 3 retries with backoff on 5xx and timeouts). It runs in this order:
  1. `GET /wp-json/wp/v2/categories?per_page=100`, keeping those with `count > 0`, upserted by `WordPressId`.
  2. `GET /wp-json/wp/v2/posts?per_page=100&page=n&status=publish&_embed=wp:featuredmedia`, paging through `X-WP-TotalPages`.
  3. For each post: clean the body (Decision 3), collect the files it references, download them (Decision 4), rewrite URLs, then upsert by `WordPressId` with its category links.
- Titles and excerpts are decoded with `WebUtility.HtmlDecode` after stripping tags. Trailing `[…]` and `&hellip;` are trimmed from excerpts.
- Dates use the API's `date` field, which is site-local (Europe/Copenhagen) and matches how `Post.Date` is stored.
- Progress is reported through `IProgress<ImportProgress>`. The importer returns an `ImportResult` with created/updated counts, downloaded/skipped file counts, and failures (item, URL, reason).
- **`/admin/import`** is `[Authorize]` and InteractiveServer. It has a source-URL field (default `https://bcc.dk`), a warning that imported posts will be overwritten, a Start/Cancel button, a live log and the summary.

*Alternatives considered:*
- A command-line switch (`dotnet run -- import`): rejected because it can't run on shared hosting where `wwwroot` lives.
- A hosted background job: rejected as overkill for roughly 2 minutes of work. If the browser tab closes, the circuit's cancellation stops the import, and re-running it is safe.

### 3. HTML cleanup with AngleSharp, safety with HtmlSanitizer
- **Packages:** `HtmlSanitizer` (Ganss.Xss), which brings in AngleSharp. The exact version is pinned when implementing, choosing a release at least two weeks old.
- **`WordPressHtmlCleaner`** works on the AngleSharp DOM:
  - Converts `figure.wp-block-gallery` to `<figure class="gallery">` containing one `<figure><img><figcaption?></figure>` per image. bcc.dk captions each gallery image individually, so each image keeps its own caption, and there's an optional caption for the whole gallery.
  - Converts the Ultimate Blocks plugin's testimonial blocks to a `<blockquote>` (portrait image, text, author) and its divider blocks to `<hr>`.
  - Converts `figure.wp-block-embed-youtube` and YouTube iframes to `<div class="video"><iframe src="https://www.youtube-nocookie.com/embed/{id}" ...></div>`.
  - Unwraps `div`, `span` and column/group wrappers, turns `wp-block-button` links into plain links, and removes empty paragraphs.
  - Removes every `class` (except `gallery` and `video`), `style`, `id`, `srcset`, `sizes` and `data-*` attribute.
  - Picks each image's best source: the largest `srcset` candidate up to 2048w, otherwise `src`.
  - Rewrites `https://bcc.dk/{path}/` links to the relative `/{path}`.
- **`ArticleHtml.Sanitize`** is a shared allowlist `HtmlSanitizer` instance. It allows the tags from the article-rendering spec, `class` limited to `gallery|video`, and `iframe` only with an `src` matching `^https://www\.youtube-nocookie\.com/embed/`. It also adds `loading="lazy"` to images.
  - It runs on every render in `PostPage.razor`; the cost is about a millisecond for bodies this size.
  - It also runs on admin save and on import, so the database stays clean too.

*Alternative considered:* hand-written regexes. Rejected as fragile for nested Gutenberg markup and unsafe as a security boundary.

### 4. Files mirror the source path
- A source URL `https://bcc.dk/wp-content/uploads/2026/08/x.jpg` is stored at `wwwroot/uploads/wp/2026/08/x.jpg` and served as `/uploads/wp/2026/08/x.jpg`.
- Because the mapping is deterministic, a re-run skips files that already exist and duplicates can't occur.
- Only URLs under `{source}/wp-content/uploads/` are downloaded. Other hosts (bcc.no, YouTube) stay external.
- Featured images use the media item's `large` size when available, otherwise `source_url`.
- Downloads are capped at 20 MB each and only these types are accepted: image MIME types and `application/pdf`.

### 5. URLs: `/yyyy/MM/slug` is the article route; redirects go through `UseRewriter`
- `Post.Url` becomes `/{yyyy}/{MM}/{slug}`, and `PostPage` uses `@page "/{Year:int}/{Month:int}/{Slug}"`. Slugs are already unique, so year and month are a check, not a lookup key.
- `app.UseRewriter(...)` runs before static files and routing, with permanent (301) redirect rules. The rewriter keeps the query string, and the root path never matches.
  - `^category/([^/]+)/?$` goes to `kategori/$1`.
  - `^kontakt/?$` goes to `kontakt-os`.
  - `^(\d{4})/(\d{2})/\d{2}/([^/]+)/?$` goes to `$1/$2/$3`.
  - `^(.+)/$` goes to `$1`, excluding paths that start with `_` (`_framework`, `_blazor`).
- The rules are built in one static `LegacyUrlRules.Create()` so they can be reviewed in one place.

*Alternative considered:* serving both the slash and no-slash forms with a 200. Rejected because it creates duplicate URLs for search engines.

### 6. Static pages and site chrome
- The pages (`OmOs`, `VoresTro`, `Menigheder`, `VoresHistorie`, `KontaktOs`, `Cookiepolitik`) use the existing `SimplePage` component. Their text comes from the API HTML (run once through the same cleaner) and is pasted in by hand.
- Their images and the two annual-report PDFs are copied to `wwwroot/images/pages/` and `wwwroot/files/`.
- Column layouts become a small `.columns` CSS grid. Buttons use the theme's `.button outline`.
- The hero photo, the AktivKristendom block image and both logos go in `wwwroot/images/`.
- The `Site` settings change to Name "BCC i Danmark", the footer description, and the logo and hero paths. `HeroText` becomes optional and is hidden when empty.
- `Menu.cs` gets the new primary menu and footer columns:
  - **Om BCC:** Om os, Vores tro, Menigheder, Vores historie
  - **Kontakt:** Kontakt os, Cookiepolitik, Instagram
  - **Links:** AktivKristendom (aktivkristendom.dk), BCC internationalt (bcc.no)

  The columns are an assumption: bcc.dk's footer has no link columns, so this reuses its pages and external links.

### 7. Fonts are self-hosted
- The Archivo and IBM Plex Serif `woff2` files move to `wwwroot/fonts/` with `@font-face` rules, and the Google Fonts `<link>` is removed.
- This means public pages make no request to a third party on load, so the cookie policy only has to name YouTube (one article) and the jsDelivr editor script (admins only).

*Alternative considered:* keep Google Fonts and list it in the policy. Rejected because embedding Google Fonts in the EU is a known GDPR point of contention and removing it is cheap.

### 8. Categories in the admin editor
- The category text field and datalist are replaced by a checkbox list of all categories, plus a "Ny kategori" input with an Add button.
- Adding first checks for a case-insensitive name match; otherwise it creates the category immediately and ticks it.
- Saving replaces the post's category set.
- The admin post list shows a comma-separated Kategorier column.

### 9. Quill keeps galleries and videos
- Quill 2 drops markup it has no format for, so opening and saving an imported post would lose its galleries.
- `admin.js` registers three non-editable `BlockEmbed` blots. Each one's value is the element's own (already sanitised) HTML, so saving reproduces it exactly:
  - `figure`: any `<figure>`, which covers single images with captions and `figure.gallery` with its per-image captions;
  - `videoembed`: `div.video` with its YouTube iframe;
  - `divider`: `<hr>`.
- The editor's paste/load path then keeps them, and they display as non-editable blocks in the editor. The sanitiser still runs on save, so storing raw HTML in the blot value adds no risk.

*Alternative considered:* an "edit HTML" source-mode toggle. Possible later, but it doesn't remove the need to not lose content when saving normally.

## Risks / Trade-offs

- **A re-import overwrites admin edits to imported posts.** → The import page warns about this before starting. The intended workflow is to import repeatedly until cutover, then stop importing.
- **Imported files exist only on the instance that ran the import.** → Run the import in production after deploying. If it runs locally, `wwwroot/uploads/wp` must be deployed with the app; both paths are documented in the migration plan.
- **Quill custom blots could still lose some edge-case markup.** → Verification task: open and save every imported post that has a gallery or video, and confirm the stored HTML still contains `figure.gallery` and `div.video`.
- **bcc.dk could be slow, rate-limited or change before cutover.** → Retries, per-item failures that don't abort the run, and safe re-runs.
- **WordPress paging addresses (`/aktuelt/page/2/`) and feeds (`/feed/`) will return 404.** → Accepted for now; the RSS feed is listed as out of scope in the proposal.
- **No automated tests in the repository.** → Verification is scripted: HTTP status and redirect checks with curl, database counts with sqlcmd, and searching the stored HTML for `bcc.dk/wp-content`. A test project is not added in this change, because it would have to live outside the web project folder.

## Migration Plan

1. Back up `bcc_dk_db_MainBlog` (unoeuro control panel export) before deploying.
2. Deploy the build. The migration runs at startup: it creates the category tables, moves existing category values over, re-slugs the `tmp-` categories and deletes the 8 sample posts.
3. Log in to `/admin/import` on the deployed site, run the import from `https://bcc.dk`, and check the summary (28 posts, 8 categories, about 150 files, 0 failures).
4. Run the verification checks from tasks.md against the deployed site.
5. Re-run the import any time before the DNS switch, to pick up new bcc.dk articles.
6. **Rollback:** restore the database backup and redeploy the previous build. The migration's `Down` also restores a single category column if a restore isn't possible.
