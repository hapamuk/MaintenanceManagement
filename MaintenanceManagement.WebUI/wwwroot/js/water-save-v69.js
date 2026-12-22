/*
 * V69 — Water Save Effect
 * Admin alanında yalnızca gerçek "Kaydet" etiketli butonlara, tıklamada efekt uygular.
 * Form event'lerini engellemez: preventDefault / stopPropagation / submit / fetch / AJAX içermez.
 * Sayfada var olan kayıt işlemi, doğrulama, yönlendirme ve yetkilendirme koduna dokunmaz.
 */
(function () {
    "use strict";

    if (window.__waterSaveV69Initialized) return;
    window.__waterSaveV69Initialized = true;

    var EFFECT_DURATION_MS = 1400;
    var SELECTOR = 'button, input[type="submit"], input[type="button"], [role="button"]';
    var pointerSeen = new WeakMap();

    function isSaveButton(button) {
        if (!button || button.disabled || button.getAttribute('aria-disabled') === 'true') return false;
        if (button.getAttribute('data-water-save') === 'false') return false;
        if (button.getAttribute('data-water-save') === 'true') return true;
        // Bir düğmenin HTML etiketi içinde "Kaydet" olmayan diğer ifadeler (örn. Vazgeç) seçilmez.
        var text = button.tagName === 'INPUT'
            ? (button.value || '')
            : (button.innerText || button.textContent || '');
        text = (text || button.getAttribute('aria-label') || button.getAttribute('title') || '')
            .replace(/\s+/g, ' ').trim();
        return /^(?:(?:değişiklikleri|bilgileri|düzenlemeleri|formu|tümünü)\s+)?kaydet(?:\s+ve\s+(?:kapat|çık|devam|devam et|yeni ekle))?$/i.test(text);
    }

    function findSaveButton(event) {
        var node = event.target;
        if (!node || node.nodeType !== 1 || typeof node.closest !== 'function') return null;
        var button = node.closest(SELECTOR);
        return isSaveButton(button) ? button : null;
    }

    function animate(button, event) {
        if (!button || window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
        var rect = button.getBoundingClientRect();
        if (rect.width < 1 || rect.height < 1) return;

        var x = rect.width / 2;
        var y = rect.height / 2;
        if (event && typeof event.clientX === 'number' && typeof event.clientY === 'number') {
            if (event.clientX >= rect.left && event.clientX <= rect.right && event.clientY >= rect.top && event.clientY <= rect.bottom) {
                x = event.clientX - rect.left;
                y = event.clientY - rect.top;
            }
        }

        var overlay = document.createElement('span');
        overlay.className = 'wsv69-overlay';
        overlay.setAttribute('aria-hidden', 'true');
        overlay.style.left = rect.left + 'px';
        overlay.style.top = rect.top + 'px';
        overlay.style.width = rect.width + 'px';
        overlay.style.height = rect.height + 'px';
        overlay.style.borderRadius = window.getComputedStyle(button).borderRadius || '7px';
        overlay.style.setProperty('--wsv69-x', x + 'px');
        overlay.style.setProperty('--wsv69-y', y + 'px');
        overlay.innerHTML = '<span class="wsv69-glow"></span>' +
            '<span class="wsv69-drop"></span>' +
            '<span class="wsv69-ring"></span>' +
            '<span class="wsv69-ring wsv69-ring-secondary"></span>';
        document.body.appendChild(overlay);
        window.setTimeout(function () { overlay.remove(); }, EFFECT_DURATION_MS);
    }

    // Mouse ve dokunmada animasyonu basma anında başlatır (click sonrası navigasyon beklenmez).
    document.addEventListener('pointerdown', function (event) {
        if (event.button !== 0 && event.pointerType === 'mouse') return;
        var button = findSaveButton(event);
        if (!button) return;
        pointerSeen.set(button, Date.now());
        animate(button, event);
    }, true);

    // Klavye (Enter/Space) ile Kaydet için erişilebilir yedek.
    document.addEventListener('click', function (event) {
        var button = findSaveButton(event);
        if (!button) return;
        var recentlyPressed = pointerSeen.get(button);
        if (!recentlyPressed || Date.now() - recentlyPressed > 800) animate(button, event);
    }, true);
})();
