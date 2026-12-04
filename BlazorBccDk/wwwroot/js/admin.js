// Rich text editor (Quill) for the admin post editor. Imported as an ES module from AdminEditPost.razor.
const QUILL_JS = 'https://cdn.jsdelivr.net/npm/quill@2.0.3/dist/quill.js';

let quill = null;
let blotsRegistered = false;

// Quill drops markup it has no format for. Imported articles contain figures (single images with
// captions and galleries), YouTube wrappers and dividers, so they are registered as non-editable
// block embeds that keep their exact HTML. Opening and saving a post therefore loses nothing.
function registerBlots(Quill) {
    if (blotsRegistered) return;
    blotsRegistered = true;
    const BlockEmbed = Quill.import('blots/block/embed');

    const parse = (html, tag) => {
        const t = document.createElement('template');
        t.innerHTML = String(html || '').trim();
        const el = t.content.firstElementChild;
        return el && el.tagName === tag ? el : null;
    };
    const copyInto = (target, source) => {
        for (const a of [...source.attributes]) target.setAttribute(a.name, a.value);
        target.innerHTML = source.innerHTML;
    };
    const outer = node => {
        const c = node.cloneNode(true);
        c.removeAttribute('contenteditable');
        return c.outerHTML;
    };

    class FigureBlot extends BlockEmbed {
        static blotName = 'figure';
        static tagName = 'FIGURE';
        static create(value) {
            const node = super.create();
            const src = parse(value, 'FIGURE');
            if (src) copyInto(node, src);
            node.setAttribute('contenteditable', 'false');
            return node;
        }
        static value(node) { return outer(node); }
    }

    class VideoBlot extends BlockEmbed {
        static blotName = 'videoembed';   // 'video' is Quill's own iframe format
        static tagName = 'DIV';
        static className = 'video';
        static create(value) {
            const node = super.create();
            const src = parse(value, 'DIV');
            if (src) copyInto(node, src);
            node.classList.add('video');
            node.setAttribute('contenteditable', 'false');
            return node;
        }
        static value(node) { return outer(node); }
    }

    class DividerBlot extends BlockEmbed {
        static blotName = 'divider';
        static tagName = 'HR';
        static value() { return true; }
    }

    Quill.register(FigureBlot, true);
    Quill.register(VideoBlot, true);
    Quill.register(DividerBlot, true);
}

function loadQuill() {
    if (window.Quill) return Promise.resolve();
    return new Promise((resolve, reject) => {
        const s = document.createElement('script');
        s.src = QUILL_JS;
        s.onload = resolve;
        s.onerror = () => reject(new Error('Kunne ikke hente editoren (Quill).'));
        document.head.appendChild(s);
    });
}

export async function initEditor(container, html) {
    await loadQuill();
    registerBlots(window.Quill);
    // Quill adds a toolbar next to its element, so give it its own wrapper inside the
    // Blazor-managed container (Blazor never renders children into that container).
    container.innerHTML = '';
    const host = document.createElement('div');
    container.appendChild(host);
    const element = document.createElement('div');
    host.appendChild(element);
    quill = new window.Quill(element, {
        theme: 'snow',
        placeholder: 'Skriv dit indlæg her…',
        modules: {
            toolbar: {
                container: [
                    [{ header: [2, 3, false] }],
                    ['bold', 'italic', 'link'],
                    ['blockquote', { list: 'ordered' }, { list: 'bullet' }],
                    ['image'],
                    ['clean']
                ],
                handlers: {
                    // Don't embed images as base64 in the database: ask for a URL instead.
                    // (Upload images in the sidebar and use "Indsæt i teksten".)
                    image: () => {
                        const url = window.prompt('Billedets adresse (URL):');
                        if (url) insertImage(url);
                    }
                }
            }
        }
    });
    if (html) quill.clipboard.dangerouslyPasteHTML(html);
}

export function getHtml() {
    if (!quill) return '';
    const html = quill.getSemanticHTML();
    // An empty editor yields "<p></p>"
    if (quill.getText().trim().length === 0 && !/<(img|figure|iframe|hr)/.test(html)) return '';
    return tidy(html.replace(/&nbsp;/g, ' '));
}

// Quill stores one line per block: a quote with several paragraphs comes back as several
// <blockquote>s, and a heading containing a line break as an extra empty heading. Undo that.
function tidy(html) {
    const t = document.createElement('template');
    t.innerHTML = html;
    const root = t.content;
    for (const h of [...root.querySelectorAll('h1,h2,h3,h4,h5,h6')])
        if (!h.textContent.trim() && !h.querySelector('img')) h.remove();
    for (const q of [...root.querySelectorAll('blockquote')]) {
        const prev = q.previousElementSibling;
        if (!prev || prev.tagName !== 'BLOCKQUOTE') continue;
        wrapLines(prev);
        wrapLines(q);
        while (q.firstChild) prev.appendChild(q.firstChild);
        q.remove();
    }
    for (const q of root.querySelectorAll('blockquote')) wrapLines(q);
    // Quill drops alt="" (= decorative image); without it screen readers read the file name.
    for (const img of root.querySelectorAll('img:not([alt])')) img.setAttribute('alt', '');
    return [...root.childNodes].map(n => n.outerHTML ?? n.textContent).join('');
}

// <blockquote>text</blockquote> -> <blockquote><p>text</p></blockquote>
function wrapLines(q) {
    if ([...q.childNodes].every(n => n.nodeType === 1 && n.tagName === 'P')) return;
    const p = document.createElement('p');
    while (q.firstChild) p.appendChild(q.firstChild);
    q.appendChild(p);
}

export function insertImage(url) {
    if (!quill) return;
    const range = quill.getSelection(true);
    const index = range ? range.index : quill.getLength();
    quill.insertEmbed(index, 'image', url, 'user');
    quill.setSelection(index + 1, 0);
}
