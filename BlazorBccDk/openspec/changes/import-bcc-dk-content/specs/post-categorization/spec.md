# Spec Delta

## Purpose

Lets posts be grouped into any number of named categories so readers can browse related articles and administrators can organise content.

## ADDED Requirements

### Requirement: A post belongs to zero or more categories
The system SHALL allow each post to be linked to any number of categories, including none. Each category SHALL have a unique name and a unique URL slug.

#### Scenario: Post in three categories
- **WHEN** a post is linked to Fællesskab, Konferencer and Kristenliv
- **THEN** the post appears on all three category pages

#### Scenario: Post without category
- **WHEN** a published post has no categories
- **THEN** it still appears on the article list and on the front page, and on no category page

### Requirement: Category pages list their posts
The system SHALL show, at `/kategori/{slug}`, the published posts linked to that category, newest first, using the same layout and paging as the article list. The heading SHALL be the category name. An unknown slug SHALL return the not-found page with HTTP 404.

#### Scenario: Browse a category
- **WHEN** a visitor opens `/kategori/born-og-unge`
- **THEN** the page is titled "Børn og unge" and lists only published posts in that category, newest first

#### Scenario: Unknown category
- **WHEN** a visitor opens `/kategori/findes-ikke`
- **THEN** the response is HTTP 404 with the not-found page

### Requirement: Category list shows counts of published posts
The system SHALL list every category that has at least one published post in the article list's category sidebar, alphabetically, with the number of published posts in each. Drafts MUST NOT be counted.

#### Scenario: Draft does not count
- **WHEN** a category has 4 published posts and 1 draft
- **THEN** the sidebar shows the category with the count 4

### Requirement: Article page shows all its categories
The system SHALL show every category of a post in the article's meta line, each linking to its category page.

#### Scenario: Multiple category links
- **WHEN** a visitor opens a post in Børn og unge and Frivillighed
- **THEN** the meta line shows both names, each linking to `/kategori/born-og-unge` and `/kategori/frivillighed`

### Requirement: Administrator assigns categories in the editor
The system SHALL let an administrator pick any number of existing categories for a post in the post editor, and create a new category by name from the editor. Saving SHALL store exactly the selected set.

#### Scenario: Change categories
- **WHEN** an administrator unticks Fester, ticks Fællesskab and saves
- **THEN** the post belongs to Fællesskab and no longer to Fester

#### Scenario: New category from the editor
- **WHEN** an administrator types "Musik" as a new category, ticks it and saves
- **THEN** a category "Musik" with slug `musik` exists and the post belongs to it

#### Scenario: Duplicate category name
- **WHEN** an administrator tries to create a category whose name already exists (ignoring case)
- **THEN** no duplicate is created and the existing category is selected instead

### Requirement: Existing category data is preserved on upgrade
The system SHALL, when upgrading from the single-category model, turn each distinct existing category value into a category and link every existing post to it.

#### Scenario: Upgrade with a post written in the admin
- **WHEN** the database holds a post with category "Aktuelt" before the upgrade
- **THEN** after the upgrade a category "Aktuelt" exists and that post is linked to it
