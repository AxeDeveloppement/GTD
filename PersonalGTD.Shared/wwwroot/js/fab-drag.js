// FAB déplaçable — bouton « + » flottant repositionnable par glisser-déposer.
//
// Rôle :
//  - Sur pointer fine (desktop) : comportement inchangé (clic = ouvrir le panneau).
//  - Sur pointer grossier (mobile/tactile) : maintenir le bouton ~250 ms puis
//    déplacer le doigt fait glisser le bouton ; la position (coin : bas-droite
//    par défaut) est mémorisée dans localStorage pour la session suivante.
//  - Un drag ne déclenche JAMAIS le clic Blazor (le geste est absorbé ici) :
//    le tap simple reste « ouvrir le panneau ».
//
// Chargé via <script src="_content/PersonalGTD.Shared/js/fab-drag.js"> dans
// index.html (Web + Android). Sans JS (prérendu) : pas de drag, bouton au coin.
(function () {
    'use strict';

    var LS_KEY = 'gtd_fab_pos';
    var DRAG_DELAY = 250;   // ms de maintien avant que le drag s'arme
    var CANCEL_SLOP = 10;   // px : en dessous, c'est un tap, pas un drag
    var active = false;     // drag en cours ?

    function button() {
        return document.querySelector('.fab-button');
    }

    function clampPosition(el, x, y) {
        var margin = 8;
        var maxX = Math.max(margin, window.innerWidth - el.offsetWidth - margin);
        var maxY = Math.max(margin, window.innerHeight - el.offsetHeight - margin);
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
            var clamped = clampPosition(el, pos.x, pos.y);
            if (clamped.x !== pos.x || clamped.y !== pos.y) return; // hors écran : on garde le coin
            applyPosition(el, clamped);
        } catch (e) { /* localStorage indisponible : coin par défaut */ }
    }

    function save(el) {
        try {
            localStorage.setItem(LS_KEY, JSON.stringify({
                x: el.offsetLeft,
                y: el.offsetTop
            }));
        } catch (e) { /* ignore */ }
    }

    function attach(el) {
        if (el.dataset.fabDragInit === '1') return;
        el.dataset.fabDragInit = '1';

        var startX = 0, startY = 0, baseX = 0, baseY = 0, timer = null, dragging = false;

        el.addEventListener('pointerdown', function (e) {
            // Tactile uniquement : le desktop garde clic/hover natifs.
            if (e.pointerType !== 'touch') return;
            startX = e.clientX;
            startY = e.clientY;
            baseX = el.offsetLeft;
            baseY = el.offsetTop;
            dragging = false;
            try { el.setPointerCapture(e.pointerId); } catch (err) { }

            // Armement du drag après maintien ; annule si le doigt bouge avant.
            timer = setTimeout(function () {
                dragging = true;
                active = true;
                el.classList.add('fab-dragging');
            }, DRAG_DELAY);

            e.preventDefault(); // bloque le scroll page pendant le maintien
        });

        el.addEventListener('pointermove', function (e) {
            if (timer === null && !dragging) return;
            var dx = e.clientX - startX;
            var dy = e.clientY - startY;

            if (!dragging) {
                // Geste trop rapide ou déplacement avant l'armement → annule.
                if (Math.abs(dx) > CANCEL_SLOP || Math.abs(dy) > CANCEL_SLOP) {
                    clearTimeout(timer);
                    timer = null;
                }
                return;
            }
            e.preventDefault();
            var pos = clampPosition(el, baseX + dx, baseY + dy);
            applyPosition(el, pos);
        });

        function end(e) {
            if (timer !== null) { clearTimeout(timer); timer = null; }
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
            try { el.releasePointerCapture(e.pointerId); } catch (err) { }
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

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }

    // API utilitaire (debug éventuel).
    window.__gtdFabDrag = { isDragging: function () { return active; }, reset: function () {
        try { localStorage.removeItem(LS_KEY); } catch (e) { }
        var el = button();
        if (el) { el.style.left = ''; el.style.top = ''; el.style.right = ''; el.style.bottom = ''; }
    } };
})();