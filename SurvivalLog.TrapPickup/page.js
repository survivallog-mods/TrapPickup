(function () {
    if (document.readyState === 'loading' || !document.body || document.getElementById('tpCss')) return;

    var CSS = ''
        + '.tp-btn.is-idle{opacity:0.45;cursor:default;}'
        + '.trap-toggle-row.is-expanded .tp-btn .entry-tip{display:none;}';

    function syncClickThrough() {
        try {
            if (typeof core !== 'undefined' && core.clickThrough && core.clickThrough.syncNowAfterReflow) core.clickThrough.syncNowAfterReflow();
        } catch (e) { }
    }

    function sync() {
        var row = document.querySelector('.trap-toggle-row');
        if (!row) return;
        var btn = document.getElementById('tpPickupBtn');
        var chev = row.querySelector('.trap-toggle-chevron');
        if (!btn || btn.parentNode !== row) {
            btn = document.createElement('span');
            btn.id = 'tpPickupBtn';
            btn.className = 'tp-btn mature-patrol-btn has-entry-tip';
            btn.setAttribute('data-interactive', '');
            btn.setAttribute('role', 'button');
            btn.setAttribute('aria-label', '一键拾取');
            btn.innerHTML = '<svg viewBox="0 0 16 16" fill="currentColor" aria-hidden="true">'
                + '<ellipse cx="8" cy="10.6" rx="3.4" ry="2.9"></ellipse>'
                + '<ellipse cx="3.2" cy="7.2" rx="1.5" ry="2" transform="rotate(-18 3.2 7.2)"></ellipse>'
                + '<ellipse cx="6.3" cy="4.6" rx="1.5" ry="2.1"></ellipse>'
                + '<ellipse cx="9.7" cy="4.6" rx="1.5" ry="2.1"></ellipse>'
                + '<ellipse cx="12.8" cy="7.2" rx="1.5" ry="2" transform="rotate(18 12.8 7.2)"></ellipse>'
                + '</svg>'
                + '<div class="entry-tip tip-below"><div class="entry-tip-title">一键拾取</div></div>';
            btn.addEventListener('click', function (ev) {
                ev.stopPropagation();
                window.parent.postMessage({ type: 'TP_PICKUP', data: {}, sourcePageId: 'CoreUI1' }, '*');
            });
            row.insertBefore(btn, chev);
            syncClickThrough();
        } else if (chev && btn.nextElementSibling !== chev) {
            row.insertBefore(btn, chev);
            syncClickThrough();
        }
        btn.classList.toggle('is-idle', !row.querySelector('.trap-toggle-badge'));
        var plant = document.querySelector('.mature-toggle-row');
        var width = null;
        if (!plant) width = '';
        else if (plant.offsetWidth > 0) {
            var cs = getComputedStyle(row);
            var extra = (parseFloat(cs.paddingLeft) || 0) + (parseFloat(cs.paddingRight) || 0)
                + (parseFloat(cs.borderLeftWidth) || 0) + (parseFloat(cs.borderRightWidth) || 0);
            width = Math.max(0, plant.offsetWidth - extra) + 'px';
        }
        if (width !== null && row.style.minWidth !== width) row.style.minWidth = width;
    }

    var css = document.createElement('style');
    css.id = 'tpCss';
    css.textContent = CSS;
    (document.head || document.documentElement).appendChild(css);
    new MutationObserver(sync).observe(document.body, { childList: true, subtree: true });
    window.addEventListener('resize', sync);
    sync();
})();
