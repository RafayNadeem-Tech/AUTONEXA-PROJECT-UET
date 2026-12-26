using AutoNexaBackend.Data;

namespace AutoNexaBackend.Services;

// ReminderService: server scheduler. Every 6 hours it creates in-app
// deadline / almost-full alerts and auto-cancels expired deals with
// refund requests. Admin no longer has to tap "Run Reminders".
// Phone push (Firebase) is separate and not claimed until configured.
public class ReminderService : BackgroundService
{
    private readonly DatabaseHelper db;
    public ReminderService(DatabaseHelper db) { this.db = db; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Small delay so startup/login is never blocked by reminders.
        try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }
        catch (TaskCanceledException) { return; }
        while (!stoppingToken.IsCancellationRequested)
        {
            try { db.RunReminders(); }
            catch (Exception ex)
            {
                Console.WriteLine("[Reminders] " + ex.GetType().Name + ": " + ex.Message);
            }
            try { await Task.Delay(TimeSpan.FromHours(6), stoppingToken); }
            catch (TaskCanceledException) { break; }
        }
    }
}
