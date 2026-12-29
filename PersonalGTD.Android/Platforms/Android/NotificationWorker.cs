using Android.App;
using Android.Content;
using Android.Util;
using AndroidX.Work;
using Microsoft.Maui.Storage;
using PersonalGTD.Shared;
using PersonalGTD.Shared.Models;
using Supabase;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace PersonalGTD.Android;

/// <summary>
/// Worker natif de rappels GTD (toutes les heures).
///
/// Fonctionnement :
/// 1. Lit la session Supabase persistée dans les préférences MAUI
///    (écrite par AuthService à la connexion) pour reconstruire un client
///    authentifié — les RLS ne renvoient que les tâches du propriétaire.
/// 2. Regroupe les tâches du jour / en retard PAR CONTEXTE (ex. "Ordinateur",
///    "Ville"...) et met en avant la tâche d'énergie la plus élevée (⚡),
///    pour que le rappel corresponde à l'environnement où l'utilisateur se trouve.
/// 3. Poste une notification native (id 1001) avec actions "Rappeler dans 1h"
///    et "Ne plus rappeler" (gérées par NotificationActionReceiver).
///
/// Le worker tourne dans un processus séparé de l'UI Blazor : il ne peut pas
/// résoudre les services DI (Supabase.Client, NotificationService WebView).
/// Il se construit donc son propre client Supabase.
/// </summary>
public class NotificationWorker : Worker
{
    private const int NotificationId = 1001;
    private const string ChannelId = "gtd_notifications_v2";

    public NotificationWorker(Context context, WorkerParameters workerParams) : base(context, workerParams)
    {
    }

    public override Result DoWork()
    {
        try
        {
            Log.Info("NotificationWorker", "DoWork started.");

            // Respect du choix "Ne plus rappeler aujourd'hui" (NotificationActionReceiver)
            var stopDate = Preferences.Default.Get<string>("stop_reminding_date", "");
            if (stopDate == DateTime.Now.ToString("yyyy-MM-dd"))
            {
                Log.Info("NotificationWorker", "Rappels désactivés pour aujourd'hui. Skip.");
                return Result.InvokeSuccess();
            }

            // Session persistée par AuthService (ISessionStorage → Preferences)
            var sessionJson = Preferences.Default.Get<string?>("supabase_session", null);
            if (string.IsNullOrEmpty(sessionJson))
            {
                Log.Warn("NotificationWorker", "Aucune session : utilisateur non connecté.");
                return Result.InvokeSuccess();
            }

            RunAsync(sessionJson).GetAwaiter().GetResult();
            return Result.InvokeSuccess();
        }
        catch (Exception ex)
        {
            try { Log.Error("NotificationWorker", ex.ToString()); } catch { }
            return Result.InvokeFailure();
        }
    }

    private async Task RunAsync(string sessionJson)
    {
        var options = new SupabaseOptions { AutoConnectRealtime = false };
        var client = new Client(SupabaseConfig.Url, SupabaseConfig.Key, options);
        await client.InitializeAsync();

        var session = JsonSerializer.Deserialize<Supabase.Gotrue.Session>(sessionJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (session == null || string.IsNullOrEmpty(session.AccessToken))
        {
            Log.Warn("NotificationWorker", "Session invalide ou vide.");
            return;
        }

        // Authentification avec le token persisté : les RLS owner_id ne renvoient
        // que les tâches de l'utilisateur connecté (pas de fuite inter-utilisateurs).
        try
        {
            await client.Auth.SetSession(session.AccessToken, session.RefreshToken ?? "");
        }
        catch (Exception ex)
        {
            // Refresh token expiré / invalide : on abandonne silencieusement,
            // la reconnexion se fera depuis l'UI.
            Log.Warn("NotificationWorker", $"Session expirée : {ex.Message}");
            return;
        }

        var tasksResponse = await client.From<GtdItem>().Get();
        var contextsResponse = await client.From<GtdContext>().Get();

        var allTasks = tasksResponse.Models ?? new List<GtdItem>();
        var contexts = contextsResponse.Models ?? new List<GtdContext>();

        var today = DateTime.Now.Date;
        var actionable = allTasks
            .Where(t => t.DueDate.HasValue
                        && t.DueDate.Value.Date <= today
                        && t.Status != GtdStatus.Done
                        && t.Status != GtdStatus.Abandoned)
            .ToList();

        var overdue = actionable.Where(t => t.DueDate!.Value.Date < today).ToList();
        var todayTasks = actionable.Where(t => t.DueDate!.Value.Date == today).ToList();

        Log.Info("NotificationWorker", $"Tâches : {allTasks.Count} total, {overdue.Count} en retard, {todayTasks.Count} aujourd'hui.");

        if (overdue.Count == 0 && todayTasks.Count == 0)
            return;

        await ShowNotificationAsync(overdue, todayTasks, contexts);
    }

    /// <summary>
    /// Construit un résumé groupé par contexte. Chaque groupe indique le nombre
    /// de tâches et la meilleure tâche à faire (énergie la plus élevée, puis
    /// durée estimée la plus courte — GTD : "à faire quand j'ai de l'énergie").
    /// </summary>
    private static string BuildContextSummary(List<GtdItem> tasks, List<GtdContext> contexts)
    {
        var nameById = contexts.ToDictionary(c => c.Id, c => c.Name);
        var groups = tasks
            .GroupBy(t => t.ContextId.HasValue && nameById.TryGetValue(t.ContextId.Value, out var n) ? n : "Sans contexte")
            .OrderByDescending(g => g.Count())
            .ToList();

        var sb = new StringBuilder();
        foreach (var group in groups.Take(4))
        {
            var best = group
                .OrderByDescending(t => t.EnergyLevel)
                .ThenBy(t => t.EstimatedTimeMinutes)
                .First();

            var energy = best.EnergyLevel > 0 ? $" ⚡{best.EnergyLevel}" : "";
            var duration = best.EstimatedTimeMinutes > 0 ? $" ({FormatDuration(best.EstimatedTimeMinutes)})" : "";
            var suffix = group.Count() > 1 ? $" +{group.Count() - 1}" : "";
            sb.AppendLine($"• {group.Key} : {best.Title}{energy}{duration}{suffix}");
        }
        if (groups.Count > 4)
            sb.AppendLine($"• … et {groups.Count - 4} autres contextes");

        return sb.ToString().TrimEnd();
    }

    private static string FormatDuration(int minutes) =>
        minutes >= 60 ? $"{minutes / 60}h{(minutes % 60 > 0 ? $"{minutes % 60}" : "")}" : $"{minutes} min";

    private Task ShowNotificationAsync(List<GtdItem> overdue, List<GtdItem> todayTasks, List<GtdContext> contexts)
    {
        var context = ApplicationContext;

        var intent = new Intent(context, typeof(MainActivity));
        intent.AddFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop);
        var pendingIntent = PendingIntent.GetActivity(context, 0, intent,
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);

        var notificationManager = (global::Android.App.NotificationManager)
            context.GetSystemService(Context.NotificationService)!;

        if (global::Android.OS.Build.VERSION.SdkInt >= global::Android.OS.BuildVersionCodes.O)
        {
            var channel = new global::Android.App.NotificationChannel(
                ChannelId, "Rappels GTD", NotificationImportance.High)
            {
                Description = "Notifications pour les tâches du jour et en retard, groupées par contexte",
                LockscreenVisibility = NotificationVisibility.Public
            };
            channel.EnableVibration(true);
            notificationManager.CreateNotificationChannel(channel);
        }

        var remindLaterIntent = new Intent(context, typeof(NotificationActionReceiver));
        remindLaterIntent.SetAction(NotificationActionReceiver.ActionRemindLater);
        var remindLaterPending = PendingIntent.GetBroadcast(context, 0, remindLaterIntent,
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);

        var stopRemindingIntent = new Intent(context, typeof(NotificationActionReceiver));
        stopRemindingIntent.SetAction(NotificationActionReceiver.ActionStopReminding);
        var stopRemindingPending = PendingIntent.GetBroadcast(context, 1, stopRemindingIntent,
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);

        var builder = new global::Android.App.Notification.Builder(context, ChannelId)
            .SetContentTitle("Mon GTD")
            .SetSmallIcon(global::Android.Resource.Mipmap.SymDefAppIcon)
            .SetAutoCancel(true)
            .SetContentIntent(pendingIntent)
            .SetVisibility(NotificationVisibility.Public)
            .SetPriority((int)NotificationPriority.High)
            .AddAction(0, "Rappeler dans 1h", remindLaterPending)
            .AddAction(0, "Ne plus rappeler", stopRemindingPending);

        // Ligne 1 : compte global ; lignes suivantes : détail groupé par contexte.
        var header = overdue.Count > 0 && todayTasks.Count > 0
            ? $"{overdue.Count} en retard · {todayTasks.Count} aujourd'hui"
            : overdue.Count > 0
                ? $"{overdue.Count} tâche(s) en retard"
                : $"{todayTasks.Count} tâche(s) aujourd'hui";

        var combined = overdue.Concat(todayTasks).ToList();
        var detail = BuildContextSummary(combined, contexts);

        builder.SetContentText(detail.Length > 0 ? detail : header);
        // Style Inbox : le titre de la notification est déjà posé via builder.SetContentTitle.
        // NB : InboxStyle n'expose PAS SetContentTitle (seule Notification.Builder le possède).
        var inboxStyle = new global::Android.App.Notification.InboxStyle();
        foreach (var line in (detail.Length > 0 ? detail : header).Split('\n'))
            inboxStyle.AddLine(line);
        builder.SetStyle(inboxStyle);

        notificationManager.Notify(NotificationId, builder.Build());
        Log.Info("NotificationWorker", "Notification envoyée.");
        return Task.CompletedTask;
    }
}
