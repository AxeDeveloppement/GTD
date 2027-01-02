// FAB déplaçable — bouton « + » flottant repositionnable par glisser-déposer.
//
// Rôle :
//  - Tap simple (desktop comme mobile) : clic = ouvrir le panneau.
//  - Mobile/tactile : glisser le bouton (sans maintien obligatoire) le
//    repositionne ; la position est mémorisée dans localStorage.
//  - Un drag ne déclenche JAMAIS le clic Blazor (le geste est absorbé ici).
//
// ⚠️ Ce script est chargé par index.html (Web + Android). La version
// pré-cachée par le service worker peut être périmée → cache-busting.
//
// Chargé via <script src="_content/PersonalGTD.Shared/js/fab-drag.js?v=N"> dans
// index.html. Sans JS (prérendu) : pas de drag, bouton au coin.
(function () {
    'use strict';

    var LS_KEY = 'gtd_fab_pos';
    var SLOP = 10;           // px : en dessous, c'est un tap, pas un drag
    var active = false;      // drag en cours ?

    function button() {
        return document.querySelector('.fab-button');
    }

    // Positionné en FIXED par rapport au viewport : on stocke/applique des
    // coordonnées client (getBoundingClientRect) — plus fiable que offsetLeft
    // (qui dépend du conteneur et de la transformation CSS).
    function clampPosition(x, y, w, h) {
        var margin = 8;
        var maxX = Math.max(margin, window.innerWidth - w - margin);
        var maxY = Math.max(margin, window.innerHeight - h - margin);
        return {
            x: Math.min(Math.max(margin, x), maxX),
            y: Math.min(Math.max(margin, y), maxY)
        };
    }

    function applyPosition(el, pos) {
        el.style.left = pos.x + 'px';
        el.style.top = pos.y + 'px';
        el.style.right = 'auto';
        el.style.bottom = 'auto';
    }

    // Restaure la position mémorisée (si encore dans le viewport).
    function restore(el) {
        try {
            var raw = localStorage.getItem(LS_KEY);
            if (!raw) return;
            var pos = JSON.parse(raw);
            if (typeof pos.x !== 'number' || typeof pos.y !== 'number') return;
            var r = el.getBoundingClientRect();
            var clamped = clampPosition(pos.x, pos.y, r.width, r.height);
            if (clamped.x !== pos.x || clamped.y !== pos.y) return; // hors écran : on garde le coin
            applyPosition(el, clamped);
        } catch (e) { /* localStorage indisponible : coin par défaut */ }
    }

    function save(el) {
        try {
            var r = el.getBoundingClientRect();
            localStorage.setItem(LS_KEY, JSON.stringify({ x: r.left, y: r.top }));
        } catch (e) { /* ignore */ }
    }

    function attach(el) {
        if (el.dataset.fabDragInit === '1') return;
        el.dataset.fabDragInit = '1';

        var startX = 0, startY = 0, baseX = 0, baseY = 0, dragging = false, pointerId = null;

        el.addEventListener('pointerdown', function (e) {
            // Tactile uniquement : le desktop garde clic/hover natifs.
            if (e.pointerType !== 'touch') return;
            startX = e.clientX;
            startY = e.clientY;
            var r = el.getBoundingClientRect();
            baseX = r.left;
            baseY = r.top;
            dragging = false;
            pointerId = e.pointerId;
            try { el.setPointerCapture(e.pointerId); } catch (err) { }
        });

        el.addEventListener('pointermove', function (e) {
            if (e.pointerType !== 'touch') return;
            if (pointerId !== null && e.pointerId !== pointerId) return;
            var dx = e.clientX - startX;
            var dy = e.clientY - startY;

            if (!dragging) {
                // Drag armé dès que le doigt dépasse le seuil — PAS de maintien
                // obligatoire (l'ancien système « maintenir 250 ms » était
                // invisible et annulait le geste dès que le doigt bougeait vite).
                if (Math.abs(dx) > SLOP || Math.abs(dy) > SLOP) {
                    dragging = true;
                    active = true;
                    el.classList.add('fab-dragging');
                } else {
                    return;
                }
            }
            e.preventDefault(); // bloque le scroll page pendant le drag
            var r = el.getBoundingClientRect();
            var pos = clampPosition(baseX + dx, baseY + dy, r.width, r.height);
            applyPosition(el, pos);
        });

        function end(e) {
            if (dragging) {
                dragging = false;
                active = false;
                el.classList.remove('fab-dragging');
                save(el);
                // Empêche le clic synthétique qui suivrait le drag.
                var swallow = function (ev) {
                    ev.stopPropagation();
                    ev.preventDefault();
                    el.removeEventListener('click', swallow, true);
                };
                el.addEventListener('click', swallow, true);
            }
            pointerId = null;
            try { if (e && e.pointerId !== undefined) el.releasePointerCapture(e.pointerId); } catch (err) { }
        }
        el.addEventListener('pointerup', end);
        el.addEventListener('pointercancel', end);
    }

    function init() {
        var el = button();
        if (!el) { retry(); return; }
        restore(el);
        attach(el);
    }

    // Le FAB est rendu par Blazor : tentative différée courte si absent.
    var attempts = 0;
    function retry() {
        attempts += 1;
        if (attempts > 40) return; // ~4 s max
        setTimeout(init, 100);
    }

    // Détection mobile « fiable » pour les pages Blazor (formulaire Inbox replié
    // par défaut sur mobile). L'interop JSRuntime exige une fonction NOMMÉE sur
    // window — d'oici ce wrapper (l'appel direct « matchMedia » échouait).
    window.__gtdFabIsMobile = function () {
        if (navigator.maxTouchPoints > 0 && window.innerWidth <= 1024) return true;
        return window.matchMedia && window.matchMedia('(max-width: 767px)').matches;
    };

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }

    // Ré-attache si Blazor recrée le bouton (navigation entre layouts).
    setInterval(function () {
        var el = button();
        if (el && el.dataset.fabDragInit !== '1') { init(); }
    }, 2000);

    // API utilitaire (debug éventuel).
    window.__gtdFabDrag = { isDragging: function () { return active; }, reset: function () {
        try { localStorage.removeItem(LS_KEY); } catch (e) { }
        var el = button();
        if (el) { el.style.left = ''; el.style.top = ''; el.style.right = ''; el.style.bottom = ''; }
    } };
})();