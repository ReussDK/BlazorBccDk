# Proposal

## Why

This Blazor blog is meant to replace the WordPress site at https://bcc.dk, but it still holds BCC Tønsberg-style placeholder content: 8 made-up sample posts, picsum images, and Norwegian-derived page texts. Before a domain switch can happen, the real bcc.dk content (28 articles from 2018–2026, 8 categories, about 150 images and the static pages) has to live in this app. Existing links into bcc.dk, from Google, Facebook and other sites, must keep working after the switch.

## What Changes

- **Import from bcc.dk**: a re-runnable importer, started from the admin area, reads posts, categories and media from the bcc.dk WordPress REST API (`/wp-json/wp/v2/...`). It copies every referenced image or file into this app, cleans the WordPress block markup into plain semantic HTML, and saves everything in the SQL Server database. Re-running it updates the imported posts instead of creating duplicates.
- **Multiple categories per post**: posts get a many-to-many relation to a new Category entity, replacing the single `Category` text column. The editor gets category checkboxes, and article pages show every category a post belongs to. **BREAKING** (database schema): the `Posts.Category` column is replaced by `Categories` and `PostCategories` tables, with existing values migrated.
- **bcc.dk addresses become canonical**: article URLs change from `/yyyy/MM/dd/slug` to bcc.dk's `/yyyy/MM/slug`. Static pages move to bcc.dk's slugs (`/kontakt` becomes `/kontakt-os`, and `/vores-tro`, `/menigheder`, `/vores-historie` and `/cookiepolitik-eu` are added). Trailing-slash forms and `/category/{slug}/` permanently redirect to the new addresses. **BREAKING** for links to the old `/yyyy/MM/dd/slug` form; those only ever existed on development machines.
- **Site texts replaced**: the front page (hero "BCC i Danmark", "Sidste nyt", the AktivKristendom block), the menus, the footer, the site name and the logos are replaced with bcc.dk's content. The six static pages are rewritten as hardcoded `.razor` pages with bcc.dk's text.
- **Cookie policy rewritten**: the new cookie policy describes what this app actually does. bcc.dk's policy describes Complianz and Google Site Kit, which this app doesn't use. The Archivo and IBM Plex Serif fonts become self-hosted, so public pages no longer load anything from Google.
- **Article bodies render bcc.dk content properly**: photo galleries, pull quotes and the YouTube video (using the privacy-enhanced no-cookie domain) get styles that match the theme.
- **Sample content removed**: the 8 placeholder posts and `Data/posts.json` seeding are removed.

## Capabilities

### New Capabilities
- `wordpress-import`: Importing posts, categories and files from a WordPress site's REST API into the blog, including file copying, link rewriting, markup cleanup and safe re-runs.
- `post-categorization`: Posts belong to zero or more categories. Covers category listing pages, counts, and assigning categories in the admin editor.
- `legacy-urls`: The public URL scheme matches bcc.dk (articles, pages, categories), with permanent redirects from old variants so existing inbound links keep working.
- `site-pages`: The fixed public pages and site chrome: front page sections, the static pages, primary/footer navigation, footer texts, and the cookie policy.
- `article-rendering`: How an article body is displayed: allowed content (paragraphs, headings, quotes, lists, images, galleries, embedded video) and how each is presented.

### Modified Capabilities
<!-- None: openspec/specs/ is empty, so no existing capabilities are changed. -->

## Impact

- **Database**: new EF Core migration with `Categories` and `PostCategories` tables, `Posts.WordPressId` (nullable, unique) for safe re-imports, removal of `Posts.Category`, and deletion of the 8 sample posts. The migration runs against `bcc_dk_db_MainBlog` on mssql1.unoeuro.com at app startup.
- **Code**: `Models/Post.cs`, `Data/BlogDbContext.cs`, `Services/BlogService.cs`, a new importer service, the admin pages (`AdminEditPost.razor`, `AdminPosts.razor` and a new import page), public pages (`PostPage.razor`, `Articles.razor`, `Home.razor`, `About.razor` and `Contact.razor`, plus the new static pages), `Components/Layout/Menu.cs`, `SiteFooter.razor`, `appsettings.json` (`Site` section), `wwwroot/app.css` and `Program.cs` (redirects).
- **Dependencies**: adds an HTML parsing/sanitizing library for the markup cleanup (see design).
- **Files**: imported media is stored under `wwwroot/uploads/wp/`. The fixed images (hero, logos, page images) are added under `wwwroot/images/`.
- **External systems**: reads from bcc.dk's public API during import only. Nothing is written to bcc.dk.
- **Out of scope**: the RSS feed (`/feed/`), WordPress search URLs (`/?s=`), the "Kalender" section, comments, and the actual DNS and hosting cutover.
