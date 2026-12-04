# Spec Delta

## Purpose

Keeps the public web addresses identical to the WordPress site at bcc.dk so that search results, bookmarks and links from other sites keep working after the domain moves to this application.

## ADDED Requirements

### Requirement: Articles live at /yyyy/MM/slug
The system SHALL serve each published post at `/{yyyy}/{MM}/{slug}`, where `yyyy` and `MM` are the year and two-digit month of its publication date. This address SHALL be used everywhere the site links to a post. A path whose year or month doesn't match the post's date SHALL return HTTP 404.

#### Scenario: Open an imported article
- **WHEN** a visitor opens `/2026/08/hvorfor-sabrina-har-valgt-at-vaere-kristen`
- **THEN** the article "Hvorfor Sabrina har valgt at være kristen" is shown with HTTP 200

#### Scenario: Wrong month
- **WHEN** a visitor opens `/2026/07/hvorfor-sabrina-har-valgt-at-vaere-kristen`
- **THEN** the response is HTTP 404

#### Scenario: Draft is not public
- **WHEN** a visitor opens the address of a post that is saved as a draft
- **THEN** the response is HTTP 404

### Requirement: Trailing-slash addresses redirect permanently
The system SHALL answer any public GET request whose path ends in `/` (other than the site root) with HTTP 301 to the same path without the trailing slash, keeping the query string.

#### Scenario: Old bcc.dk article link
- **WHEN** a visitor opens `/2026/08/hvorfor-sabrina-har-valgt-at-vaere-kristen/`
- **THEN** the response is HTTP 301 to `/2026/08/hvorfor-sabrina-har-valgt-at-vaere-kristen`

#### Scenario: Old bcc.dk page link
- **WHEN** a visitor opens `/om-os/`
- **THEN** the response is HTTP 301 to `/om-os`

### Requirement: Static pages use bcc.dk slugs
The system SHALL serve the static pages at `/om-os`, `/vores-tro`, `/menigheder`, `/vores-historie`, `/kontakt-os` and `/cookiepolitik-eu`, and the article list at `/aktuelt`.

#### Scenario: Contact page address
- **WHEN** a visitor opens `/kontakt-os`
- **THEN** the contact page is shown with HTTP 200

### Requirement: WordPress category addresses redirect
The system SHALL answer `/category/{slug}` and `/category/{slug}/` with HTTP 301 to `/kategori/{slug}`.

#### Scenario: Old category link
- **WHEN** a visitor opens `/category/born-og-unge/`
- **THEN** the response is HTTP 301 to `/kategori/born-og-unge`

### Requirement: Retired addresses redirect to their replacement
The system SHALL answer `/kontakt` with HTTP 301 to `/kontakt-os`, and `/{yyyy}/{MM}/{dd}/{slug}` (the previous article format) with HTTP 301 to `/{yyyy}/{MM}/{slug}`. If no such article exists, the redirect target answers HTTP 404.

#### Scenario: Previous article format
- **WHEN** a visitor opens `/2026/08/29/hvorfor-sabrina-har-valgt-at-vaere-kristen`
- **THEN** the response is HTTP 301 to `/2026/08/hvorfor-sabrina-har-valgt-at-vaere-kristen`

#### Scenario: Previous format for a missing article
- **WHEN** a visitor opens `/2020/01/01/findes-ikke`
- **THEN** the response is HTTP 301 to `/2020/01/findes-ikke`, which answers HTTP 404
