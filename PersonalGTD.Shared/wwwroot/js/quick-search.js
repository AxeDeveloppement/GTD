// QuickSearch — raccourci clavier global Ctrl+K (Cmd+K sur Mac).
// Appelle MainLayout.OpenQuickSearch (méthode [JSInvokable]) via la référence
// enregistrée par MainLayout au premier rendu (window.__gtdMainLayout).
// Enregistré dans index.html (Web + Android), donc actif sur toutes les plateformes.
//
// Passe UX/UI n°4 — micro-ergonomie clavier :
//  - Ctrl+K ouvre la recherche ET focus immédiat sur le champ
//    (le panneau n'existe qu'après le rendu Blazor → on réessaie quelques frames).
//  - Échap ferme QuickSearch, puis le panneau du FAB de capture.
(function () {
    if (window.__gtdQuickSearchBound) return;
    window.__gtdQuickSearchBound = true;

    // Focus le champ QuickSearch une fois le panneau rendu (quelques frames max).
    function focusQuickSearchInput() {
        var attempts = 0;
        (function tryFocus() {
            var input = document.querySelector('.qsk-input');
            if (input) { input.focus(); return; }
            if (++attempts < 15) requestAnimationFrame(tryFocus);
        })();
    }

    // Ferme la recherche globale avec Échap ; sinon ferme le panneau du FAB.
    // `dispatchingEsc` évite la récursion : l'Échap synthétique rebondit sur
    // ce même listener document (bubbles) et ne doit pas relancer la cascade.
    var dispatchingEsc = false;
    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape' || dispatchingEsc) return;
        var overlay = document.querySelector('.qsk-overlay');
        if (overlay) { overlay.click(); return; }
        // FAB de capture ouvert : click() est untrusted en JS → dispatch d'un
        // KeyboardEvent natif que FabCapture intercepte via @onkeydown.
        var fabClose = document.querySelector('.fab-button.expanded');
        if (fabClose) {
            dispatchingEsc = true;
            fabClose.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
            dispatchingEsc = false;
            return;
        }
        // Repli : clic sur l'overlay du FAB (ToggleFab).
        var fabOverlay = document.querySelector('.fab-overlay');
        if (fabOverlay) fabOverlay.click();
    });

    // Appelée par MainLayout au premier rendu pour déposer sa référence .NET
    window.__gtdSetMainLayout = function (dotNetRef) {
        window.__gtdMainLayout = dotNetRef;
    };

    // Passe UX/UI n°5 — palette de commandes : la commande « Nouvelle tâche »
    // clique le bouton FAB une fois la palette fermée (clic direct, sans passer
    // par le raccourci « N » qui exige qu'aucun panneau ne soit ouvert).
    window.__gtdClickFab = function () {
        var fab = document.querySelector('.fab-button:not(.expanded)');
        if (fab) fab.click();
    };

    // Raccourci « N » — ouvre le panneau de capture rapide du FAB (si aucun
    // autre panneau n'est ouvert). FabCapture écoute ensuite sa propre touche.
    document.addEventListener('keydown', function (e) {
        if (e.defaultPrevented || e.ctrlKey || e.metaKey || e.altKey) return;
        var tag = (e.target && e.target.tagName) || '';
        if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;
        if (e.target && e.target.isContentEditable) return;
        if (e.key !== 'n' && e.key !== 'N') return;
        if (document.querySelector('.qsk-overlay, .fab-overlay')) return;
        var fab = document.querySelector('.fab-button:not(.expanded)');
        if (fab) { e.preventDefault(); fab.click(); }
    });

    // Passe UX/UI n°4 — drag & drop « carte → barre latérale » :
    // une carte de tâche (HTML5 draggable) est lâchée sur une entrée de nav
    // pour changer son statut GTD (le tri inbox classique, en un geste).
    // Chaque carte dépose sa paire (référence .NET + statut courant) via
    // __gtdSetDragCard ; le statut est re-vérifié au drop (la carte doit
    // toujours être visible dans la page — anti obsolescence).
    window.__gtdDragCard = null;
    window.__gtdSetDragCard = function (dotNetRef, status) {
        window.__gtdDragCard = { ref: dotNetRef, status: status };
    };
    window.__gtdClearDragCard = function (dotNetRef) {
        if (window.__gtdDragCard && window.__gtdDragCard.ref === dotNetRef) window.__gtdDragCard = null;
    };

    function navItemFrom(target) {
        return target && target.closest ? target.closest('.nav-item[data-drop-status]') : null;
    }

    document.addEventListener('dragover', function (e) {
        if (!window.__gtdDragCard || !window.__gtdDragCard.ref) return;
        var navItem = navItemFrom(e.target);
        if (!navItem) return;
        // Cible pertinente uniquement si le statut visé diffère du statut courant.
        if (navItem.getAttribute('data-drop-status') === window.__gtdDragCard.status) return;
        e.preventDefault(); // autorise le drop
        e.dataTransfer.dropEffect = 'move';
        navItem.classList.add('drop-target');
    });

    document.addEventListener('dragleave', function (e) {
        var navItem = navItemFrom(e.target);
        if (navItem) navItem.classList.remove('drop-target');
    });

    document.addEventListener('drop', function (e) {
        var navItem = navItemFrom(e.target);
        if (navItem) {
            e.preventDefault();
            navItem.classList.remove('drop-target');
        }
        if (!window.__gtdDragCard || !navItem) return;
        e.preventDefault();
        var status = navItem.getAttribute('data-drop-status');
        var drag = window.__gtdDragCard;
        // Anti obsolescence : ne appliquer que si le statut de la carte n'a pas changé.
        if (drag.status === status) return;
        var ref = drag.ref;
        window.__gtdDragCard = null;
        Promise.resolve(ref.invokeMethodAsync('ApplyDropAsync', status))['catch'](function () { });
    });

    document.addEventListener('dragend', function () {
        window.__gtdDragCard = null;
        document.querySelectorAll('.nav-item.drop-target').forEach(function (el) {
            el.classList.remove('drop-target');
        });
    });

    document.addEventListener('keydown', function (e) {
        if ((e.ctrlKey || e.metaKey) && (e.key === 'k' || e.key === 'K')) {
            // Ignorer si un panneau de saisie est déjà ouvert (Échap le refermera).
            if (document.querySelector('.qsk-overlay')) return;
            var ref = window.__gtdMainLayout;
            if (ref) {
                e.preventDefault();
                ref.invokeMethodAsync('OpenQuickSearch').catch(function () { });
                focusQuickSearchInput();
            }
        }
    });

    // ---- Thème sombre / clair ----
    // Le choix est persisté dans localStorage (« gtd-theme ») et appliqué via
    // data-theme sur <html>. Le script anti-FOUC de index.html le pose déjà
    // avant le démarrage de Blazor ; ces fonctions gèrent le toggle runtime.

    window.__gtdSetTheme = function (theme) {
        document.documentElement.setAttribute('data-theme', theme);
        try { localStorage.setItem('gtd-theme', theme); } catch (e) { }
    };

    window.__gtdIsLightTheme = function () {
        var stored = null;
        try { stored = localStorage.getItem('gtd-theme'); } catch (e) { }
        if (stored === 'light') return true;
        if (stored === 'dark') return false;
        return window.matchMedia && window.matchMedia('(prefers-color-scheme: light)').matches;
    };
})();