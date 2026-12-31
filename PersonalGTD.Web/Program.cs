using Microsoft.AspNetCore.Components.Web;
using PersonalGTD.Shared.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using PersonalGTD.Web;
using System;

Console.WriteLine("🚀 Démarrage de l'application Blazor WASM...");

var builder = WebAssemblyHostBuilder.CreateDefault(args);

try 
{
    Console.WriteLine("⚙️ Configuration des composants racines...");
    builder.RootComponents.Add<App>("#app");
    builder.RootComponents.Add<HeadOutlet>("head::after");

    Console.WriteLine("💉 Injection des services...");
    builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

    // Local-first (phase 2) : cache IndexedDB + repository par utilisateur.
    builder.Services.AddScoped<LocalStore>();
    builder.Services.AddScoped<LocalGtdRepository>();
    // Sync incrémentale (phase 3) : curseur updated_at + merge last-write-wins.
    builder.Services.AddScoped<SyncEngine>();

    builder.Services.AddScoped<ITaskService, TaskService>();
    builder.Services.AddScoped<IProjectService, ProjectService>();
    builder.Services.AddScoped<IContextService, ContextService>();
    builder.Services.AddScoped<ReviewStateService>();
    builder.Services.AddScoped<AuthService>();
    builder.Services.AddScoped<ISessionStorage, WebSessionStorage>();
    builder.Services.AddScoped<NotificationService>();

    Console.WriteLine("🔗 Configuration de Supabase...");
    // MAJ-02: Valider la présence des clés de configuration au démarrage
    var supabaseUrl = builder.Configuration["Supabase:Url"];
    var supabaseKey = builder.Configuration["Supabase:Key"];
    
    if (string.IsNullOrEmpty(supabaseUrl) || string.IsNullOrEmpty(supabaseKey))
    {
        throw new InvalidOperationException(
            "Configuration Supabase manquante : 'Supabase:Url' et 'Supabase:Key' doivent être définis dans appsettings.json.");
    }
    
    var supabaseOptions = new Supabase.SupabaseOptions 
    { 
        AutoConnectRealtime = false,
        AutoRefreshToken = true
    };
    
    builder.Services.AddSingleton(provider => {
        Console.WriteLine("✨ Création du client Supabase Singleton...");
        return new Supabase.Client(supabaseUrl, supabaseKey, supabaseOptions);
    });

    Console.WriteLine("🏗️ Build de l'application...");
    var host = builder.Build();

    Console.WriteLine("🟢 Application prête, lancement du RunAsync...");
    await host.RunAsync();
}
catch (Exception ex)
{
    Console.WriteLine("❌ ERREUR FATALE LORS DU DÉMARRAGE :");
    Console.WriteLine(ex.ToString());
    
    // Tenter d'afficher l'erreur dans le DOM si possible
    try {
        // En WASM, on peut parfois utiliser JS directement ici
    } catch { }
    
    throw;
}
