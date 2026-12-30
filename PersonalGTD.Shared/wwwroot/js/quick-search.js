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
})();