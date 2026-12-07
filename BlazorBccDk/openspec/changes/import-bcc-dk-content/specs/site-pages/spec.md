# Spec Delta

## Purpose

Defines the fixed public parts of the site (front page, static pages, navigation, footer and cookie policy) and their content, which comes from bcc.dk and is presented in the site's existing design.

## ADDED Requirements

### Requirement: Site identity is BCC i Danmark
The system SHALL use "BCC i Danmark" as the site name in page titles, the logo's alternative text and the footer copyright line. It SHALL show the BCC logo in the header and a white logo variant in the footer and in dark mode. All logo files MUST be served by this site.

#### Scenario: Page title
- **WHEN** a visitor opens `/vores-tro`
- **THEN** the browser title is "Vores tro – BCC i Danmark"

#### Scenario: No placeholder content remains
- **WHEN** any public page is rendered
- **THEN** it contains no picsum.photos images, no "BCC Danmark" placeholder name, and none of the 8 former sample posts

### Requirement: Front page shows bcc.dk's sections
The system SHALL show on the front page, in order:
1. a hero with bcc.dk's front-page photo, the title "BCC i Danmark" and a "Læs mere om os" link to `/om-os`;
2. a "Sidste nyt" carousel of the newest published posts with a "Se flere artikler" link to `/aktuelt`;
3. a block "Vil du læse mere om hvad vi tror på" with an image and a link "Se aktivkristendom" to https://aktivkristendom.dk/ that opens in a new tab.

#### Scenario: Front page content
- **WHEN** a visitor opens `/`
- **THEN** the hero reads "BCC i Danmark", the carousel heading reads "Sidste nyt", and the first card is the newest published post

### Requirement: Static pages carry bcc.dk's text
The system SHALL show these pages with the text, headings, images and links of the same-named bcc.dk page: Om os (`/om-os`), Vores tro (`/vores-tro`), Menigheder (`/menigheder`), Vores historie (`/vores-historie`) and Kontakt os (`/kontakt-os`). Files they link to that were hosted on bcc.dk (such as annual-report PDFs) MUST be served by this site.

#### Scenario: Menigheder lists both congregations
- **WHEN** a visitor opens `/menigheder`
- **THEN** the page has sections "BCC Holstebro" and "BCC København" with their addresses, meeting times and contact e-mails

#### Scenario: Annual report link
- **WHEN** a visitor follows "Læs BCC Holstebros årsberetning" on `/om-os`
- **THEN** the PDF is served from this site, not from `bcc.dk/wp-content`

#### Scenario: Contact page
- **WHEN** a visitor opens `/kontakt-os`
- **THEN** the press contacts Anders Kristensen (kobenhavn@bcc.dk) and Lise Østermark (holstebro@bcc.dk) are shown

### Requirement: Navigation matches bcc.dk
The system SHALL show in the header the menu items Aktuelt, Om os, Vores tro, Menigheder and Vores historie, plus a "Kontakt os" button linking to `/kontakt-os`. The mobile menu SHALL contain the same items.

#### Scenario: Header menu
- **WHEN** a visitor views any page on a desktop-width screen
- **THEN** the header shows Aktuelt, Om os, Vores tro, Menigheder, Vores historie and a "Kontakt os" button

### Requirement: Footer carries bcc.dk's information
The system SHALL show in the footer the logo, the text "BCC i Danmark er det nationale websted for to danske lokalmenigheder.", links to the static pages and the cookie policy, an Instagram link to https://www.instagram.com/brunstadchristianchurch/, and "© {current year} BCC i Danmark – Alle rettigheder forbeholdt". External links MUST NOT point to BCC Tønsberg or other Norwegian placeholder destinations.

#### Scenario: Footer content
- **WHEN** a visitor scrolls to the footer
- **THEN** it shows the description sentence, a link to `/cookiepolitik-eu`, the Instagram link and the copyright line with the current year

### Requirement: Cookie policy describes this site
The system SHALL publish at `/cookiepolitik-eu` a Danish cookie policy that lists only the cookies and browser storage this site actually sets (the administrator login cookie, the form-protection cookie, and the stored colour theme), and names the external services pages load content from. The policy MUST NOT name tools this site doesn't use, such as Google Analytics or Complianz.

#### Scenario: Accurate cookie list
- **WHEN** a visitor reads `/cookiepolitik-eu`
- **THEN** every cookie it lists can be observed on the site, and Google Analytics is not mentioned
