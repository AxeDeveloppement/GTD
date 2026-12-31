using Microsoft.JSInterop;
using System.Text.Json;

namespace PersonalGTD.Shared.Services;

/// <summary>
/// Cache local-first (phase 2) : pont vers IndexedDB via <c>local-store.js</c>
/// (window.__gtdLocalStore). Chaque collection GTD occupe un « namespace »
/// (tasks / projects / contexts) préfixé par l'utilisateur courant, afin
/// qu'un changement de compte ne lise jamais les données d'un autre.
/// </summary>
/// <remarks>
/// Le JS avale toutes ses erreurs et renvoie vide/null : ce service ne doit
/// jamais propager d'exception — un cache indisponible équivaut à un cache vide.
/// </remarks>
public class LocalStore
{
    private readonly IJSRuntime _js;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public LocalStore(IJSRuntime js)
    {
        _js = js;
    }

    /// <summary>
    /// True si IndexedDB est joignable (Web) ; false sur Android WebView,
    /// où le script n'est pas chargé → les services locaux dégradent
    /// silencieusement vers le comportement réseau seul.
    /// </summary>
    public async Task<bool> IsAvailableAsync()
    {
        try
        {
            return await _js.InvokeAsync<bool>("__gtdLocalStore.put", "__probe__", "probe", 1);
        }
        catch { return false; }
    }

    public async Task SaveAsync<T>(string ns, T value)
    {
        try
        {
            await _js.InvokeAsync<bool>("__gtdLocalStore.put", ns, KeyOf(value), value);
        }
        catch { /* cache best-effort */ }
    }

    public async Task<List<T>> GetAllAsync<T>(string ns)
    {
        try
        {
            var values = await _js.InvokeAsync<List<T>>("__gtdLocalStore.getAll", ns);
            return values ?? new List<T>();
        }
        catch { return new List<T>(); }
    }

    public async Task RemoveAsync(string ns, Guid id)
    {
        try
        {
            await _js.InvokeAsync<bool>("__gtdLocalStore.remove", ns, id.ToString());
        }
        catch { }
    }

    /// <summary>
    /// Méta du namespace (objet libre — ex. { lastSync } pour la phase 3).
    /// </summary>
    public async Task<JsonElement?> GetMetaAsync(string ns)
    {
        try
        {
            return await _js.InvokeAsync<JsonElement?>("__gtdLocalStore.getMeta", ns);
        }
        catch { return null; }
    }

    public async Task SetMetaAsync(string ns, object meta)
    {
        try
        {
            await _js.InvokeAsync<bool>("__gtdLocalStore.setMeta", ns, meta);
        }
        catch { }
    }

    public async Task ClearNamespaceAsync(string ns)
    {
        try
        {
            await _js.InvokeAsync<bool>("__gtdLocalStore.clearNamespace", ns);
        }
        catch { }
    }

    // Clé de stockage = Id (Guid). Les modèles GTD partagent cette propriété.
    private static string KeyOf<T>(T value)
    {
        var prop = typeof(T).GetProperty("Id");
        return prop?.GetValue(value) is Guid id ? id.ToString() : Guid.NewGuid().ToString();
    }

    /// <summary>
    /// Préfixe un namespace par l'utilisateur : « tasks:{userId} ».
    /// </summary>
    public static string UserNamespace(string collection, Guid? userId) =>
        $"{collection}:{userId?.ToString() ?? "anon"}";
}