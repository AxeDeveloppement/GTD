// QuickSearch — raccourci clavier global Ctrl+K (Cmd+K sur Mac).
// Appelle MainLayout.OpenQuickSearch (méthode [JSInvokable]) via la référence
// enregistrée par MainLayout au premier rendu (window.__gtdMainLayout).
// Enregistré dans index.html (Web + Android), donc actif sur toutes les plateformes.
(function () {
    if (window.__gtdQuickSearchBound) return;
    window.__gtdQuickSearchBound = true;

    // Ferme la recherche globale avec Échap
    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') {
            var overlay = document.querySelector('.qsk-overlay');
            if (overlay) overlay.click();
        }
    });

    // Appelée par MainLayout au premier rendu pour déposer sa référence .NET
    window.__gtdSetMainLayout = function (dotNetRef) {
        window.__gtdMainLayout = dotNetRef;
    };

    document.addEventListener('keydown', function (e) {
        if ((e.ctrlKey || e.metaKey) && (e.key === 'k' || e.key === 'K')) {
            var ref = window.__gtdMainLayout;
            if (ref) {
                e.preventDefault();
                ref.invokeMethodAsync('OpenQuickSearch').catch(function () { });
            }
        }
    });
})();