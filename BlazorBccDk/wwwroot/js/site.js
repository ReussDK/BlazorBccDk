// Small client-side behaviours for the blog theme (no framework needed).
(function () {
    'use strict';

    var body = document.body;
    var html = document.documentElement;

    function setTheme(dark) {
        html.classList.toggle('dark', dark);
        try { localStorage.setItem('theme', dark ? 'dark' : 'light'); } catch (e) { }
    }

    function openSearch(open) {
        body.classList.toggle('search-open', open);
        if (open) {
            var input = document.querySelector('[data-search-overlay] [data-search-input]');
            if (input) setTimeout(function () { input.focus(); }, 100);
        }
    }

    document.addEventListener('click', function (e) {
        var el = e.target.closest('[data-action]');

        // Click on the dimmed backdrop closes the search overlay
        if (!el && e.target.matches('[data-search-overlay]')) { openSearch(false); return; }
        if (!el) return;

        switch (el.dataset.action) {
            case 'toggle-menu':
                body.classList.toggle('menu-open');
                break;
            case 'toggle-theme':
                setTheme(!html.classList.contains('dark'));
                break;
            case 'toggle-search':
                openSearch(!body.classList.contains('search-open'));
                break;
            case 'toggle-sidebar':
                body.classList.toggle('sidebar-open');
                break;
            case 'toggle-submenu':
                e.preventDefault();
                var active = el.classList.toggle('active');
                el.setAttribute('aria-expanded', active.toString());
                break;
            case 'scroll':
                var target = document.getElementById(el.dataset.target);
                if (target) {
                    var dir = parseInt(el.dataset.dir, 10) || 1;
                    target.scrollBy({ left: dir * target.clientWidth * 0.8, behavior: 'smooth' });
                }
                break;
        }
    });

    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') {
            openSearch(false);
            body.classList.remove('menu-open');
        }
    });

    // ---- Search (calls /api/search) ----
    function escapeHtml(s) {
        return String(s || '').replace(/[&<>"']/g, function (c) {
            return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
        });
    }

    function render(container, query, items) {
        if (!query) { container.innerHTML = ''; return; }
        if (!items.length) {
            container.innerHTML = '<div class="search-empty">Ingen resultater for «' + escapeHtml(query) + '»</div>';
            return;
        }
        container.innerHTML = items.map(function (p) {
            return '<div class="search-result">' +
                (p.image ? '<img class="search-result__thumb" src="' + escapeHtml(p.image) + '" alt="">' : '') +
                '<div class="search-result__body">' +
                '<h3 class="search-result__title">' + escapeHtml(p.title) + '</h3>' +
                '<div class="search-result__excerpt line-clamp-2">' + escapeHtml(p.excerpt) + '</div>' +
                '<div class="search-result__date">' + escapeHtml(p.date) + '</div>' +
                '</div>' +
                '<a href="' + escapeHtml(p.url) + '" aria-label="' + escapeHtml(p.title) + '"></a>' +
                '</div>';
        }).join('');
    }

    var timer;
    document.addEventListener('input', function (e) {
        if (!e.target.matches('[data-search-input]')) return;
        var input = e.target;
        // Results go in the container belonging to the same search UI (overlay or mobile menu)
        var scope = input.closest('[data-search-overlay]') || input.closest('.mobile-menu');
        var container = scope && scope.querySelector('[data-search-results]');
        if (!container) return;

        var q = input.value.trim();
        clearTimeout(timer);
        timer = setTimeout(function () {
            if (!q) { render(container, '', []); return; }
            fetch('/api/search?q=' + encodeURIComponent(q))
                .then(function (r) { return r.json(); })
                .then(function (items) { if (input.value.trim() === q) render(container, q, items); })
                .catch(function () { });
        }, 200);
    });
})();
