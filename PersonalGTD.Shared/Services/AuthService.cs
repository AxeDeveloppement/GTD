using Microsoft.JSInterop;
using Supabase;
using Supabase.Gotrue;
using System.Text;
using System.Text.Json;
using System;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace PersonalGTD.Shared.Services;

public class AuthService
{
    private readonly IJSRuntime _jsRuntime;
    private readonly Supabase.Client _supabase;
    private readonly ISessionStorage _sessionStorage;
    public string? CurrentUser { get; private set; }
    public Guid? CurrentUserId { get; private set; }
    public bool IsInitialized { get; private set; }

    // Le mode démo (connexion par identifiants en dur) est défini dans
    // PersonalGTD.Shared.csproj uniquement pour la configuration Debug
    // (<DefineConstants>DEMO_MODE</DefineConstants>). L'UI MainLayout s'en
    // sert pour masquer/afficher le formulaire username/password.
    public static bool IsDemoMode =>
#if DEMO_MODE
        true;
#else
        false;
#endif

    public event Action? OnAuthStateChanged;

    public void NotifyAuthenticationStateChanged()
    {
        OnAuthStateChanged?.Invoke();
    }

    public AuthService(IJSRuntime jsRuntime, Supabase.Client supabase, ISessionStorage sessionStorage)
    {
        _jsRuntime = jsRuntime;
        _supabase = supabase;
        _sessionStorage = sessionStorage;
        
        // Listen to auth state changes (OAuth, session recovery, etc.)
        _supabase.Auth.AddStateChangedListener(OnSupabaseAuthStateChanged);
    }

    private void OnSupabaseAuthStateChanged(object sender, Supabase.Gotrue.Constants.AuthState state)
    {
        // Fire-and-forget sécurisé pour éviter de bloquer le thread UI
        // (async void sur un event handler peut causer des blocages sur BlazorWebView Android)
        try
        {
            _ = HandleAuthStateChangedAsync(state);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AuthService] Auth state change handler error (ignored): {ex.Message}");
        }
    }

    private async Task HandleAuthStateChangedAsync(Supabase.Gotrue.Constants.AuthState state)
    {
        try
        {
            if (state == Supabase.Gotrue.Constants.AuthState.SignedIn || state == Supabase.Gotrue.Constants.AuthState.TokenRefreshed)
            {
                var session = _supabase.Auth.CurrentSession;
                if (session != null)
                {
                    // Persister la session Supabase via ISessionStorage
                    var sessionJson = JsonSerializer.Serialize(session);
                    try { await _sessionStorage.SetItemAsync("supabase_session", sessionJson).ConfigureAwait(false); } catch { }

                    var user = session.User;
                    if (user != null)
                    {
                        var userId = user.Id;
                        if (!string.IsNullOrEmpty(userId))
                        {
                            CurrentUser = user.Email;
                            CurrentUserId = Guid.TryParse(userId, out var parsed) ? parsed : (Guid?)null;
                            try { await _sessionStorage.SetItemAsync("gtd_user_id", userId!).ConfigureAwait(false); } catch { }
                        }
                    }
                }
                NotifyAuthenticationStateChanged();
            }
            else if (state == Supabase.Gotrue.Constants.AuthState.SignedOut)
            {
                // Uniquement si on est vraiment déconnecté
                if (_supabase.Auth.CurrentSession == null)
                {
                    CurrentUser = null;
                    CurrentUserId = null;
                    try { await _sessionStorage.RemoveItemAsync("supabase_session").ConfigureAwait(false); } catch { }
                    try { await _sessionStorage.RemoveItemAsync("gtd_user").ConfigureAwait(false); } catch { }
                    try { await _sessionStorage.RemoveItemAsync("gtd_user_id").ConfigureAwait(false); } catch { }
                    NotifyAuthenticationStateChanged();
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AuthService] Auth state change handler error: {ex.Message}");
        }
    }

    public async Task InitializeAsync()
    {
        if (IsInitialized) return;
        
        try
        {
            // 1. Initialiser le client Supabase avec un timeout strict de 2 secondes (optimisé mobile)
            // Un timeout plus court évite que l'app reste bloquée sur "Chargement en cours..."
            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            var initTask = _supabase.InitializeAsync();
            var timeoutTask = Task.Delay(TimeSpan.FromSeconds(2), cts.Token);
            
            var completedTask = await Task.WhenAny(initTask, timeoutTask);
            if (completedTask == initTask)
            {
                try { await initTask; } catch { /* Ignore init errors */ }
            }
            else
            {
                Console.WriteLine("[AuthService] Supabase initialization timed out (2s), continuing with cached session");
                // Abort the hanging task to prevent memory leaks
                cts.Cancel();
                try { initTask.Dispose(); } catch { }
            }

            // 2. Tenter de récupérer un token capturé (Cas Redirect)
            var capturedHash = await _sessionStorage.GetItemAsync("supabase_auth_token");
            if (!string.IsNullOrEmpty(capturedHash))
            {
                await ProcessHashFragment(capturedHash);
                await _sessionStorage.RemoveItemAsync("supabase_auth_token");
            }

            // 3. Charger l'identifiant Supabase persisté (owner_id) via ISessionStorage.
            // ⚠️ Uniquement si une session Supabase valide est présente : sinon un
            // « gtd_user_id » orphelin (ex. session demo GUID 00…01, ou résidu d'un
            // logout) rendrait l'app « connectée » en UI tout en envoyant le JWT anon
            // → 42501 sur les écritures. Le cas demo est géré explicitement plus bas.
            var savedSessionJson0 = await _sessionStorage.GetItemAsync("supabase_session");
            var hasSupabaseSession = !string.IsNullOrEmpty(savedSessionJson0);

            var savedUserId = await _sessionStorage.GetItemAsync("gtd_user_id");
            if (!string.IsNullOrEmpty(savedUserId) && hasSupabaseSession)
            {
                if (Guid.TryParse(savedUserId, out var parsedId))
                {
                    CurrentUserId = parsedId;
                }
                // Restaurer aussi le nom d'utilisateur : sinon après un rechargement
                // de page, CurrentUser reste null (notamment en mode demo) et l'app
                // rebascule sur l'écran de connexion alors qu'un utilisateur est persisté.
                var savedUserName = await _sessionStorage.GetItemAsync("gtd_user");
                if (string.IsNullOrEmpty(CurrentUser) && !string.IsNullOrEmpty(savedUserName))
                {
                    CurrentUser = savedUserName;
                }
                NotifyAuthenticationStateChanged();
            }
            else if (!string.IsNullOrEmpty(savedUserId) && !hasSupabaseSession)
            {
                // Session Supabase absente mais identité persistée : résidu demo ou
                // logout incomplet. On purge l'identité pour éviter le faux « connecté ».
                Console.WriteLine($"[AuthService] gtd_user_id orphelin sans session Supabase — purge ({savedUserId}).");
                CurrentUserId = null;
                try { await _sessionStorage.RemoveItemAsync("gtd_user_id"); } catch { }
                try { await _sessionStorage.RemoveItemAsync("gtd_user"); } catch { }
            }

            var savedSessionJson = await _sessionStorage.GetItemAsync("supabase_session");
            if (string.IsNullOrEmpty(savedSessionJson))
            {
                // Fallback : aucun fallback natif ici, rely on platform-specific ISessionStorage implementation
            }

            if (!string.IsNullOrEmpty(savedSessionJson))
            {
                try
                {
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    var session = JsonSerializer.Deserialize<Session>(savedSessionJson, options);
                    if (session != null && !string.IsNullOrEmpty(session.AccessToken))
                    {
                        // ⚠️ SetSession du SDK (gotrue-csharp 6.0.3) LÈVE une exception si
                        // accessToken OU refreshToken est vide (ou si le JWT est invalide).
                        // Sans refreshToken (ex. session restaurée d'un JSON incomplet), un
                        // simple catch { } tuait silencieusement la restauration : CurrentSession
                        // restait null → le SDK envoyait la clé anon en Authorization →
                        // 401/42501 sur toutes les écritures. On purge donc la session
                        // non-restaurable ET l'identité associée pour repartir proprement.
                        if (string.IsNullOrEmpty(session.RefreshToken))
                        {
                            Console.WriteLine("[AuthService] Session restaurée sans refreshToken — impossible à restaurer, purge.");
                            try { await _sessionStorage.RemoveItemAsync("supabase_session"); } catch { }
                            try { await _sessionStorage.RemoveItemAsync("gtd_user_id"); } catch { }
                            try { await _sessionStorage.RemoveItemAsync("gtd_user"); } catch { }
                        }
                        else
                        {
                            await _supabase.Auth.SetSession(session.AccessToken, session.RefreshToken);

                            // Garde anti-token-périmé : si le JWT restauré est expiré (ou
                            // sans claim exp — cas du JWT anon mal restauré), tenter un
                            // refresh explicite. Si le refresh échoue, PURGER la session
                            // corrompue : sinon l'app reste « connectée » en UI tout en
                            // envoyant un JWT invalide → 401/42501 sur tous les appels REST.
                            if (IsTokenExpired(session.AccessToken))
                            {
                                Console.WriteLine("[AuthService] Session restaurée expirée — tentative de refresh...");
                                try
                                {
                                    var refreshed = await _supabase.Auth.RefreshSession();
                                    Console.WriteLine("[AuthService] Refresh session réussi.");
                                    if (refreshed != null)
                                    {
                                        var freshJson = JsonSerializer.Serialize(refreshed);
                                        try { await _sessionStorage.SetItemAsync("supabase_session", freshJson); } catch { }
                                    }
                                }
                                catch (Exception refreshEx)
                                {
                                    Console.WriteLine($"[AuthService] Refresh échoué ({refreshEx.Message}) — purge de la session corrompue, reconnexion requise.");
                                    try { await _sessionStorage.RemoveItemAsync("supabase_session"); } catch { }
                                    try { await _supabase.Auth.SignOut(); } catch { }
                                }
                            }
                        }
                    }
                }
                catch (Exception restoreEx)
                {
                    // Ne jamais avaler l'erreur silencieusement : une session non
                    // restaurable (JWT invalide, SetSession en exception) doit être
                    // PURGÉE, sinon l'UI peut rester « connectée » via gtd_user_id
                    // alors que le SDK n'a aucune session → JWT anon en Authorization.
                    Console.WriteLine($"[AuthService] Restauration de session échouée ({restoreEx.Message}) — purge de la session stockée.");
                    try { await _sessionStorage.RemoveItemAsync("supabase_session"); } catch { }
                    try { await _sessionStorage.RemoveItemAsync("gtd_user_id"); } catch { }
                    try { await _sessionStorage.RemoveItemAsync("gtd_user"); } catch { }
                    try { await _supabase.Auth.SignOut(); } catch { }
                    CurrentUserId = null;
                    CurrentUser = null;
                }
            }

            // 4. Vérification finale — supprimé le Task.Delay(300) qui ralentissait le démarrage Android
            var currentSession = _supabase.Auth.CurrentSession;
            var user = currentSession?.User ?? _supabase.Auth.CurrentUser;

            if (user != null)
            {
                // Suppression du mapping d'emails codés en dur (MapEmailToUsername) :
                // l'identité de possession est désormais l'Id Supabase (owner_id).
                var userId = user.Id;
                if (!string.IsNullOrEmpty(userId))
                {
                    CurrentUser = user.Email;
                    if (Guid.TryParse(userId, out var parsedId))
                    {
                        CurrentUserId = parsedId;
                    }
                    try { await _sessionStorage.SetItemAsync("gtd_user_id", userId!); } catch { }

                    if (currentSession != null)
                    {
                        var sessionJson = JsonSerializer.Serialize(currentSession);
                        try { await _sessionStorage.SetItemAsync("supabase_session", sessionJson); } catch { }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Auth initialization error: {ex.Message}");
        }
        finally
        {
            // Journal de bord obligatoire : sans lui, un échec de restauration est
            // invisible à distance (l'utilisateur ne voit que le 401). On dumpe
            // l'état du SDK ET du storage pour diagnostiquer sans DevTools.
            try
            {
                var session = _supabase.Auth.CurrentSession;
                var saved = await _sessionStorage.GetItemAsync("supabase_session");
                var savedUserId = await _sessionStorage.GetItemAsync("gtd_user_id");
                Console.WriteLine($"[AuthService] InitializeAsync terminé — CurrentSession={(session == null ? "NULL" : "présente")} user={(session?.User?.Email ?? "(inconnu)")} CurrentUserId={CurrentUserId?.ToString() ?? "null"} supabase_session={(string.IsNullOrEmpty(saved) ? "absent" : "présent (" + saved.Length + " octets)")} gtd_user_id={(string.IsNullOrEmpty(savedUserId) ? "absent" : savedUserId)}");
            }
            catch (Exception logEx)
            {
                Console.WriteLine($"[AuthService] Journal de bord impossible : {logEx.Message}");
            }
            IsInitialized = true;
            NotifyAuthenticationStateChanged();
        }
    }

    /// <summary>
    /// Décode le claim « exp » d'un JWT (base64url) et renvoie true si le token est
    /// expiré ou si le payload est illisible (cas d'un JWT anon non-utilisable par
    /// PostgREST en tant qu'utilisateur).
    /// </summary>
    private static bool IsTokenExpired(string accessToken)
    {
        try
        {
            var parts = accessToken.Split('.');
            if (parts.Length != 3) return true;

            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            switch (payload.Length % 4)
            {
                case 2: payload += "=="; break;
                case 3: payload += "="; break;
            }
            var json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(payload));
            using var doc = JsonDocument.Parse(json);

            // Un JWT « anon » (role=anon) n'est jamais un token utilisateur : toujours invalide.
            if (doc.RootElement.TryGetProperty("role", out var role) &&
                role.ValueKind == JsonValueKind.String &&
                role.GetString() == "anon")
            {
                return true;
            }

            if (!doc.RootElement.TryGetProperty("exp", out var exp) ||
                exp.ValueKind != JsonValueKind.Number)
            {
                return true;
            }

            var expSeconds = exp.GetInt64();
            var expUtc = DateTimeOffset.FromUnixTimeSeconds(expSeconds);
            // Marge de 60 s : préférer rafraîchir un peu avant l'expiration réelle.
            return expUtc <= DateTimeOffset.UtcNow.AddSeconds(60);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AuthService] IsTokenExpired — impossible de décoder le JWT: {ex.Message}");
            return true;
        }
    }

    private async Task ProcessHashFragment(string hash)
    {
        try
        {
            // Nettoyer le #
            var cleanHash = hash.TrimStart('#');
            var parts = cleanHash.Split('&');
            string? accessToken = null;
            string? refreshToken = null;

            foreach (var part in parts)
            {
                // Split avec limite 2 : un JWT peut légitimement contenir des caractères
                // '=' (base64). Split('=') sans limite produirait des morceaux de
                // longueur != 2 et le token serait SILENCIEusement ignoré → aucune
                // session → JWT anon en Authorization → 401/42501 (cause racine n°2).
                var kvp = part.Split('=', 2);
                if (kvp.Length != 2) continue;

                if (kvp[0] == "access_token") accessToken = kvp[1];
                if (kvp[0] == "refresh_token") refreshToken = kvp[1];
            }

            if (!string.IsNullOrEmpty(accessToken) && !string.IsNullOrEmpty(refreshToken))
            {
                await _supabase.Auth.SetSession(accessToken, refreshToken);
                Console.WriteLine($"[AuthService] Fragment OAuth traité : session établie pour {(_supabase.Auth.CurrentUser?.Email ?? "(utilisateur inconnu)")}.");
            }
            else
            {
                // Le SetSession du SDK exige accessToken ET refreshToken non vides.
                // Si l'un manque, la session OAuth serait jetée silencieusement →
                // le SDK repartirait sans session et enverrait le JWT anon en
                // Authorization (401/42501). On loggue explicitement.
                Console.WriteLine($"[AuthService] Fragment OAuth ignoré : accessToken={(string.IsNullOrEmpty(accessToken) ? "manquant" : "ok")}, refreshToken={(string.IsNullOrEmpty(refreshToken) ? "manquant" : "ok")} — reconnexion nécessaire.");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AuthService] ProcessHashFragment error: {ex.Message}");
        }
    }

    public async Task<string?> GetOAuthSignInUrl(Supabase.Gotrue.Constants.Provider provider, string callbackUrl)
    {
        try
        {
            // Détection Android pour utiliser le scheme personnalisé
            var isAndroid = RuntimeInformation.IsOSPlatform(OSPlatform.Create("ANDROID")) ||
                           RuntimeInformation.OSDescription.Contains("android", StringComparison.OrdinalIgnoreCase);
            
            if (isAndroid)
            {
                callbackUrl = "gtdapp://auth";
            }

            var options = new SignInOptions
            {
                RedirectTo = callbackUrl,
                // Scopes OpenID + email + profile : sans « email », Microsoft ne
                // renvoie pas l'adresse dans l'ID token et GoTrue échoue sur
                // « Error getting user email from external provider ».
                Scopes = "openid email profile",
                // « prompt=select_account » force Microsoft à afficher le choix
                // du compte : évite qu'un compte déjà connecté dans le navigateur
                // (souvent un compte pro sans e-mail public) ne soit utilisé en
                // silence et ne fasse échouer GoTrue.
                QueryParams = new Dictionary<string, string> { ["prompt"] = "select_account" }
            };
            // Provider passé en chaîne : le SDK accepte n'importe quel nom de
            // provider GoTrue (« google », « azure »…). NB : l'enum Provider du
            // SDK v1.1.1 ne contient pas Azure — d'où le passage littéral.
            var result = await _supabase.Auth.SignIn(provider, options);
            return result?.Uri?.ToString();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error getting sign in URL for provider: {ex.Message}");
            return null;
        }
    }

    public Task<string?> GetGoogleSignInUrl(string callbackUrl) =>
        GetOAuthSignInUrl(Supabase.Gotrue.Constants.Provider.Google, callbackUrl);

    /// <summary>
    /// URL d'authentification Microsoft. Le provider GoTrue s'appelle « azure ».
    /// Le SDK n'expose pas de overload Acceptant une chaîne : on construit donc
    /// le type enum à partir de son nom (« Azure ») — s'il n'existe pas dans la
    /// version du SDK, Exception → renvoyé null par GetOAuthSignInUrl (try/catch).
    /// </summary>
    public Task<string?> GetMicrosoftSignInUrl(string callbackUrl) =>
        GetOAuthSignInUrl((Supabase.Gotrue.Constants.Provider)Enum.Parse(typeof(Supabase.Gotrue.Constants.Provider), "Azure", true), callbackUrl);

    public async Task ProcessDeepLink(string url)
    {
        if (string.IsNullOrEmpty(url)) return;

        try
        {
            // S'assurer que Supabase est initialisé
            if (!IsInitialized)
            {
                await InitializeAsync();
            }

            var uri = new Uri(url);
            var fragment = uri.Fragment;
            
            if (string.IsNullOrEmpty(fragment) && url.Contains("#"))
            {
                fragment = url.Substring(url.IndexOf('#'));
            }

            if (!string.IsNullOrEmpty(fragment))
            {
                await ProcessHashFragment(fragment);
                NotifyAuthenticationStateChanged();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error processing deep link: {ex.Message}");
        }
    }

    public async Task<bool> HandleCallbackAsync()
    {
        try
        {
            var session = _supabase.Auth.CurrentSession;
            if (session?.User != null)
            {
                var userId = session.User.Id;
                if (!string.IsNullOrEmpty(userId))
                {
                    CurrentUser = session.User.Email;
                    if (Guid.TryParse(userId, out var parsedId))
                    {
                        CurrentUserId = parsedId;
                    }
                    await _sessionStorage.SetItemAsync("gtd_user_id", userId!);
                    NotifyAuthenticationStateChanged();
                    return true;
                }
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    // DEMO_MODE est défini dans toutes les configurations (csproj) : la session
    // demo démarre en 1 clic, sans identifiants (route /demo + bouton « Accès démo »).
    /// <summary>
    /// Démarre la session demo SANS identifiants (route publique /demo, vitrine services IT).
    /// GUID fixe + persistance session ; l'overlay mémoire est réinitialisé.
    /// </summary>
    public async Task StartDemoSessionAsync(string username = "demo")
    {
        // La session démo ne doit JAMAIS coexister avec une session Supabase réelle :
        // sinon CurrentUserId pointe vers le GUID démo alors que le client émet le
        // JWT de l'utilisateur connecté (ou l'inverse) → INSERTs avec owner_id erroné
        // → 42501. On ferme donc la session Supabase avant de basculer en démo.
        try { await _supabase.Auth.SignOut(); } catch { }
        try { await _sessionStorage.RemoveItemAsync("supabase_session"); } catch { }

        CurrentUser = username;
        CurrentUserId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        // Nouvelle session démo → on repart d'un jeu de données vierge :
        // les overlays mémoire (démo vivante) ne survivent pas au rechargement.
        TaskService.ResetDemoOverlay();
        ProjectService.ResetProjectOverlay();
        try
        {
            await _sessionStorage.SetItemAsync("gtd_user", username);
            await _sessionStorage.SetItemAsync("gtd_user_id", CurrentUserId.ToString());
        }
        catch { }
        NotifyAuthenticationStateChanged();
    }

    private LocalGtdRepository? _localRepository;

    /// <summary>
    /// Injecté après construction (les services locaux dépendent de l'auth ;
    /// l'injection inverse ici évite un cycle de dépendances au resolve DI).
    /// </summary>
    public void SetLocalRepository(LocalGtdRepository local) => _localRepository = local;

    public async Task LogoutAsync()
    {
        var previousUserId = CurrentUserId;
        CurrentUser = null;
        CurrentUserId = null;
        try
        {
            await _supabase.Auth.SignOut();
            await _sessionStorage.RemoveItemAsync("supabase_session");
            await _sessionStorage.RemoveItemAsync("gtd_user");
            await _sessionStorage.RemoveItemAsync("gtd_user_id");
        }
        catch { }
        // Purge du cache local-first de l'utilisateur sortant (phase 2) :
        // un autre compte sur le même appareil ne doit jamais lire ces données.
        if (previousUserId != null && _localRepository != null)
        {
            try { await _localRepository.ClearUserAsync(previousUserId.Value); }
            catch { }
        }
        NotifyAuthenticationStateChanged();
    }
}
