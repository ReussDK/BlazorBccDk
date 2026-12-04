# Spec Delta

## Purpose

Defines which kinds of content an article body may contain and how each kind is presented, so imported and newly written articles look consistent and stay safe to display.

## ADDED Requirements

### Requirement: Article bodies contain only allowed content
The system SHALL display article bodies made of paragraphs, level 2–4 headings, bold/italic text, links, ordered and unordered lists, quotes, images with optional captions, image galleries and embedded YouTube videos. Scripts, inline event handlers, inline styles and embeds from other sites MUST NOT reach the visitor's browser.

#### Scenario: Unsafe markup in a body
- **WHEN** a stored article body contains `<script>`, an `onclick` attribute or an `<iframe>` from a site other than YouTube
- **THEN** the rendered article contains none of them

### Requirement: Galleries display as an image grid
The system SHALL display a gallery as a grid of images: one column on narrow screens and two or more on wider screens. Every image keeps its aspect ratio and the grid never makes the page scroll sideways.

#### Scenario: Gallery on a phone
- **WHEN** a visitor opens an article with a 6-image gallery on a 400px-wide screen
- **THEN** the images are stacked in one column, fit the screen width, and the page has no horizontal scrolling

### Requirement: YouTube videos are embedded without tracking cookies
The system SHALL embed YouTube videos in a responsive 16:9 frame loaded from YouTube's privacy-enhanced domain (`youtube-nocookie.com`). The frame SHALL fill the article width.

#### Scenario: Imported video
- **WHEN** a visitor opens the article that contains a YouTube video
- **THEN** the video frame loads from `www.youtube-nocookie.com` and keeps a 16:9 shape at every screen width

### Requirement: Quotes are visually distinct
The system SHALL display quotes with the theme's quote styling (indented with a left rule and in the serif typeface), in both light and dark colour themes.

#### Scenario: Quote in dark mode
- **WHEN** a visitor using the dark theme opens an article containing a quote
- **THEN** the quote text is readable against the dark background and has the left rule

### Requirement: Images in articles are responsive and lazy-loaded
The system SHALL size article images to at most the article width and SHALL load images below the first screen only when they are about to be scrolled into view.

#### Scenario: Large photo
- **WHEN** an article contains a 2560px-wide photo
- **THEN** it is shown no wider than the article text column and is marked for lazy loading
