# Spec Delta

## Purpose

Lets an administrator copy the posts, categories and files of a WordPress site (bcc.dk) into this blog so the blog can replace that site without losing content.

## ADDED Requirements

### Requirement: Administrator can start an import
The system SHALL let an authenticated administrator start an import from the admin area. The source site's address SHALL default to `https://bcc.dk`. Unauthenticated users MUST NOT be able to start or see an import.

#### Scenario: Start import from the admin area
- **WHEN** a logged-in administrator opens the import page and starts an import from `https://bcc.dk`
- **THEN** the system reads the site's posts, categories and files and shows progress until it is done

#### Scenario: Anonymous user cannot import
- **WHEN** a visitor who is not logged in requests the import page
- **THEN** the system redirects to the login page and no import runs

### Requirement: All published posts are imported
The system SHALL import every published post from the source with its title, slug, publication date, excerpt, body, featured image and categories. HTML entities in titles and excerpts MUST be decoded to plain text. Imported posts SHALL be published.

#### Scenario: Full import of bcc.dk
- **WHEN** an import of `https://bcc.dk` completes
- **THEN** the blog contains 28 published posts whose titles, slugs and dates match the source

#### Scenario: Title with typographic quotes
- **WHEN** a source title is `Statsministeren kalder på &#8221;åndelig oprustning&#8221;`
- **THEN** the imported title reads `Statsministeren kalder på ”åndelig oprustning”`

### Requirement: Categories are imported
The system SHALL import every category that has at least one post, keeping its name and slug, and SHALL link each post to all of its source categories. Empty categories (such as "Uncategorized") MUST NOT be imported.

#### Scenario: Post with several categories
- **WHEN** the source post "Kvindekonference med deltagerrekord" is in Fællesskab, Konferencer and Kristenliv
- **THEN** the imported post is linked to exactly those three categories

### Requirement: Referenced files are copied
The system SHALL download every image and file hosted under the source site's upload folder that an imported post references (featured image, inline images, gallery images, linked documents). It SHALL store them within this site and point the post at the local copies. No imported post MAY still reference the source's upload folder.

#### Scenario: Inline images point to local copies
- **WHEN** an import finishes
- **THEN** no imported post body or featured image contains a URL starting with `https://bcc.dk/wp-content/`

#### Scenario: Linked PDF
- **WHEN** a post links to a PDF in the source's upload folder
- **THEN** the PDF is copied to this site and the link points to the copy

### Requirement: Body markup is cleaned
The system SHALL reduce imported bodies to the content types allowed by article rendering, removing WordPress-specific classes, inline styles, scripts and layout wrappers. Links to other pages on the source site SHALL be rewritten to the equivalent relative address on this site.

#### Scenario: Script in source body
- **WHEN** a source body contains a `<script>` element or `on...` event attributes
- **THEN** the imported body contains neither

#### Scenario: Internal link
- **WHEN** a source body links to `https://bcc.dk/2023/01/camp-for-unge/`
- **THEN** the imported link is `/2023/01/camp-for-unge`

### Requirement: Re-running an import is safe
The system SHALL identify imported posts, categories and files by their source identity. A repeated import SHALL update existing items instead of duplicating them, and SHALL NOT re-download files that are already stored. Posts created in this blog (not imported) MUST NOT be changed or deleted by an import.

#### Scenario: Second import
- **WHEN** an administrator runs the same import twice
- **THEN** the blog still has 28 imported posts, and the second run downloads no files that were already copied

#### Scenario: Locally written post survives
- **WHEN** an administrator has written a post in the admin editor and then runs an import
- **THEN** that post is unchanged

### Requirement: Import reports its outcome
The system SHALL show, when an import ends, how many posts and categories were created or updated, how many files were downloaded, and a list of items that failed. One failing item MUST NOT abort the rest of the import.

#### Scenario: One image cannot be downloaded
- **WHEN** a single referenced image returns HTTP 404 during import
- **THEN** all other posts are still imported, and the summary lists the failed image and the post that references it
