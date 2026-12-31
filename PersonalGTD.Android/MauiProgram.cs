using Microsoft.Extensions.Logging;
using PersonalGTD.Shared.Services;
using PersonalGTD.Shared;
using PersonalGTD.Android.Services;

namespace PersonalGTD.Android;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
			});

		builder.Services.AddMauiBlazorWebView();

#if DEBUG
		builder.Services.AddBlazorWebViewDeveloperTools();
		builder.Logging.AddDebug();
#endif

		// Local-first (phase 2) : cache IndexedDB + repository par utilisateur.
		// WebView Android fournit indexedDB → le script local-store.js doit être
		// référencé dans PersonalGTD.Android/wwwroot/index.html.
		builder.Services.AddScoped<LocalStore>();
		builder.Services.AddScoped<LocalGtdRepository>();

		// Sync incrémentale (phase 3) : curseur updated_at + merge last-write-wins.
		builder.Services.AddScoped<SyncEngine>();

		builder.Services.AddScoped<ITaskService, TaskService>();
		builder.Services.AddScoped<IProjectService, ProjectService>();
		builder.Services.AddScoped<IContextService, ContextService>();
		builder.Services.AddScoped<ReviewStateService>();
		builder.Services.AddScoped<AuthService>();
		builder.Services.AddScoped<ISessionStorage, Services.MobileSessionStorage>();
		builder.Services.AddScoped<NotificationService>();

		// Configuration Supabase
		var supabaseOptions = new Supabase.SupabaseOptions { AutoConnectRealtime = false };
		builder.Services.AddSingleton(provider => new Supabase.Client(SupabaseConfig.Url, SupabaseConfig.Key, supabaseOptions));

		return builder.Build();
	}
}
