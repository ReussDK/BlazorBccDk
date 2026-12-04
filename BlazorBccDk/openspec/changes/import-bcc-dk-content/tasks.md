# Tasks

## 1. Data model: categories and WordPress identity

- [x] 1.1 Add the `Category` entity, the `Post.Categories` skip navigation (join table `PostCategories`) and `Post.WordPressId`/`Category.WordPressId` (unique, filtered) in `Models/` and `BlogDbContext.OnModelCreating`. Remove `Post.Category`. Verify with `dotnet build`, which must show 0 errors.
- [x] 1.2 Create the migration `CategoriesAndWordPressIds` with `dotnet ef migrations add`, and hand-edit it to (a) copy distinct `Posts.Category` values into `Categories` with `tmp-` slugs and link the posts, (b) delete the 8 sample posts by slug where `WordPressId IS NULL`, (c) drop `Posts.Category`, and give `Down` a reverse mapping. Verify with `dotnet ef migrations script`: the SQL must contain those steps in that order.
- [x] 1.3 Remove the `Data/posts.json` seeding from `BlogDbContext.InitializeAsync`, add the `tmp-` category re-slugging step, and delete `Data/posts.json`. Verify: start the app against the database, then `sqlcmd` shows `Posts` = 0 sample slugs, `Categories` holds no `tmp-` slugs, and `Posts` has no `Category` column.
- [x] 1.4 Update `BlogService` for many-to-many: include categories, filter category pages through the join, compute category counts from published posts only, and add save-with-categories and create-category (with a case-insensitive duplicate check). Verify with `dotnet build`, then a manual check in tasks 2.3–2.4.

## 2. Category behaviour (public + admin)

- [x] 2.1 Update `Articles.razor` (category heading from the `Category` entity; unknown slug returns 404) and the sidebar counts. Verify: `curl` `/kategori/born-og-unge` returns 200 with heading "Børn og unge" after the import, and `/kategori/findes-ikke` returns 404.
- [x] 2.2 Show all categories as links in the `PostPage.razor` meta line. Verify: an article with two categories shows two links to `/kategori/{slug}`.
- [x] 2.3 Replace the category text field in `AdminEditPost.razor` with checkboxes plus a "Ny kategori" input and Add button, per design §8. Verify in the browser: untick one category and tick another, save, and reload; the selection persists. Adding "musik" when "Musik" exists selects the existing one.
- [x] 2.4 Add a Kategorier column to `AdminPosts.razor`. Verify: the admin list shows comma-separated categories for each post.

## 3. URLs and redirects

- [x] 3.1 Change `Post.Url` to `/{yyyy}/{MM}/{slug}` and `PostPage`'s route to `/{Year:int}/{Month:int}/{Slug}`, returning 404 when the year or month doesn't match or the post is a draft. Verify with `curl`: the correct path returns 200, a wrong month returns 404, and a draft's path returns 404.
- [x] 3.2 Add `LegacyUrlRules.Create()` (the rewriter rules from design §5) and `app.UseRewriter(...)` before `UseStaticFiles`. Verify with `curl -I`:
  - `/om-os/` returns 301 to `/om-os`;
  - `/category/born-og-unge/` returns 301 to `/kategori/born-og-unge`;
  - `/kontakt` returns 301 to `/kontakt-os`;
  - `/2026/08/29/x` returns 301 to `/2026/08/x`;
  - `/aktuelt/?side=2` keeps `?side=2`;
  - `/` returns 200;
  - `/_framework/blazor.web.js` is not redirected.

## 4. Article rendering and sanitising

- [x] 4.1 Add the `HtmlSanitizer` package, pinned to a release at least two weeks old. Verify that `dotnet restore` succeeds and that the package is in the `.csproj`.
- [x] 4.2 Implement `ArticleHtml.Sanitize` (allowlist per design §3, adding `loading="lazy"` to images). Use it in `PostPage.razor` at render time and in `BlogService.SaveAsync`. Verify: temporarily store a post body containing `<script>`, `onclick` and an `<iframe src="https://evil.example">` via sqlcmd. The rendered page source must contain none of them. Then remove that test post.
- [x] 4.3 Add CSS for `figure.gallery` (one column under 640px, a 2–3 column grid above), `div.video` (16:9 responsive iframe), and quotes in dark mode. Verify at 400px and 1280px widths on a gallery article and the YouTube article: no horizontal scroll, and the video stays 16:9.
- [x] 4.4 Register the `gallery` and `video` Quill blots in `wwwroot/js/admin.js` (design §9). Verify: open an imported gallery post and the YouTube post in the editor and save without changes. Stored HTML (sqlcmd) still contains `<figure class="gallery">` with the same number of images, and the `youtube-nocookie` iframe.

## 5. WordPress importer

- [x] 5.1 Implement `WordPressHtmlCleaner` (design §3: galleries, YouTube, unwrap wrappers, strip attributes, best image source, internal link rewrite) and have it return the list of source-upload URLs it found. Verify: run it on the cached bcc.dk post JSON for "Camp for unge" and one gallery post. Output has no `wp-block` or `class` attributes other than gallery/video, and internal links are relative.
- [x] 5.2 Implement file mirroring (design §4: path mapping to `wwwroot/uploads/wp/...`, skip if the file exists, 20 MB cap, image or PDF types only). Verify: running it twice on the same URL downloads only once (the second run reports "skipped").
- [x] 5.3 Implement `WordPressImporter` (typed `HttpClient` with retries; categories, then paged posts with `_embed`; decode titles and excerpts; upsert by `WordPressId`; per-item failure collection; `IProgress` reporting) and register it in `Program.cs`. Verify with `dotnet build`, then task 5.5.
- [x] 5.4 Add the `/admin/import` page (`[Authorize]`, InteractiveServer): source URL field, overwrite warning, Start/Cancel, live log and summary. Link it from the admin bar. Verify: anonymous `curl /admin/import` returns 302 to the login page; logged in, the page loads.
- [x] 5.5 Run the import from `https://bcc.dk` locally. Verify with sqlcmd and HTTP:
  - 28 posts with `WordPressId`, 8 categories, 0 failures in the summary;
  - `SELECT COUNT(*) FROM Posts WHERE Content LIKE '%bcc.dk/wp-content%' OR Image LIKE '%bcc.dk/wp-content%'` returns 0;
  - "Kvindekonference med deltagerrekord" has 3 categories;
  - titles show `”` rather than entities.
- [x] 5.6 Run the import a second time. Verify: still 28 imported posts, the summary shows 0 created, 28 updated and 0 files downloaded. A post created in the admin beforehand is unchanged.

## 6. Site chrome and static pages

- [x] 6.1 Download the hero photo, the AktivKristendom block image, both logos, the static pages' images and the two annual-report PDFs from bcc.dk into `wwwroot/images/`, `wwwroot/images/pages/` and `wwwroot/files/`. Verify: each file opens and is non-empty.
- [x] 6.2 Self-host the Archivo and IBM Plex Serif `woff2` fonts in `wwwroot/fonts/` with `@font-face`, and remove the Google Fonts `<link>` from `App.razor`. Verify: the browser network tab on `/` shows no requests to `fonts.googleapis.com` or `fonts.gstatic.com`, and the text still renders in Archivo.
- [x] 6.3 Update the `Site` section in `appsettings.json` (Name "BCC i Danmark", footer description, logo and hero paths, empty `HeroText`). Make `HeroText` optional in `Home.razor`. Verify: the title of `/` contains "BCC i Danmark", and the header and footer show the logos (white variant in dark mode).
- [x] 6.4 Update the front page: hero ("BCC i Danmark" and "Læs mere om os"), the "Sidste nyt" carousel with "Se flere artikler", and one AktivKristendom block that opens in a new tab. Verify against the site-pages spec scenario "Front page content".
- [x] 6.5 Update `Menu.cs` (primary menu: Aktuelt, Om os, Vores tro, Menigheder, Vores historie; the "Kontakt os" button goes to `/kontakt-os`; footer columns per design §6) and `SiteFooter.razor` (Instagram link, copyright text "Alle rettigheder forbeholdt"). Verify: no links to bcc.no/om-oss, buk.no, aktivkristendom.no or `/kategori/aktuelt` remain (`grep`).
- [x] 6.6 Create `OmOs.razor`, `VoresTro.razor`, `Menigheder.razor`, `VoresHistorie.razor` and `KontaktOs.razor` with bcc.dk's text, images and links (cleaned, with the `.columns` grid and theme buttons). Remove `About.razor` and `Contact.razor`. Verify: each route returns 200, `/menigheder` shows both congregations, the årsberetning links point to `/files/...`, and `grep -r "bcc.dk/wp-content" Components` finds nothing.
- [x] 6.7 Write `Cookiepolitik.razor` at `/cookiepolitik-eu` listing only `blog_admin`, the antiforgery cookie, the `theme` localStorage key, YouTube (no-cookie, one article) and jsDelivr (admin editor only). Verify: browse `/`, an article, the login page and the admin area while comparing the browser's stored cookies and storage with the policy. Every observed item is listed and nothing else is.

## 7. End-to-end verification

- [x] 7.1 Run a scripted `curl` sweep over `/`, `/aktuelt`, every category page, all 28 article URLs, the six static pages and the redirect cases from 3.2. Verify that all expected 200/301/404 codes match, and that no response body contains `picsum.photos`, `BCC Danmark` (without "i") or `bcctonsberg`.
- [x] 7.2 Check in the browser at phone width (400px) and desktop width, in both light and dark theme: front page, an article with a gallery, the YouTube article, `/menigheder` and the admin editor. Verify: no horizontal scroll, the images load, and the menus and search work.

## Workflow follow-up

- Before deploying: back up `bcc_dk_db_MainBlog`, deploy, and run the import on the production site (design: Migration Plan).
- Archive the change after review with `/openspec-archive-change import-bcc-dk-content`.
