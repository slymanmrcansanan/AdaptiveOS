// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using AdaptiveOS.Core;
using AdaptiveOS.Platform;
using Tray = System.Windows.Forms;
using Wpf = System.Windows;

namespace AdaptiveOS.Agent;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args is ["--debloat"])
                return new Wpf.Application().Run(new DebloatWindow());
            if (args is ["--debloat", string expectedSid, .. var selection])
            {
                using var account = System.Security.Principal.WindowsIdentity.GetCurrent();
                if (account.User?.Value == expectedSid)
                    return new Wpf.Application().Run(new DebloatWindow(selection));
                Wpf.MessageBox.Show("Kaldırma işlemi için aynı Windows hesabının yönetici onayı gerekiyor.", "AdaptiveOS");
                return 1;
            }
            var app = new Wpf.Application { ShutdownMode = Wpf.ShutdownMode.OnExplicitShutdown };
            using var tray = new TrayAgent(app);
            return app.Run();
        }
        catch (Win32Exception error)
        {
            Wpf.MessageBox.Show(error.Message, "AdaptiveOS", Wpf.MessageBoxButton.OK, Wpf.MessageBoxImage.Error);
            return 1;
        }
    }

    private sealed class TrayAgent : IDisposable
    {
        private readonly CancellationTokenSource stop = new();
        private readonly Wpf.Application app;
        private readonly Tray.ContextMenuStrip menu = new();
        private readonly Tray.NotifyIcon icon = new();
        private readonly DesktopEvents desktop;
        private SessionObservation? reported;
        private ProcessHistoryWindow? history;
        private DebloatWindow? debloat;
        private bool pending, forced, publishing, restoring;

        public TrayAgent(Wpf.Application app)
        {
            this.app = app;
            try { desktop = new DesktopEvents(QueueReport, Restore); }
            catch
            {
                icon.Dispose();
                menu.Dispose();
                stop.Dispose();
                throw;
            }

            menu.Items.Add("Durumu göster", null, (_, _) => ShowStatus());
            menu.Items.Add("Süreç yükü geçmişi", null, (_, _) => ShowHistory());
            menu.Items.Add("Yüklü uygulamalar…", null, (_, _) =>
            {
                if (debloat == null)
                {
                    debloat = new DebloatWindow();
                    debloat.Closed += (_, _) => debloat = null;
                    debloat.Show();
                }
                if (debloat.WindowState == Wpf.WindowState.Minimized) debloat.WindowState = Wpf.WindowState.Normal;
                debloat.Activate();
            });
            menu.Items.Add("Servis değişikliklerini geri al", null, (_, _) => Restore());
            menu.Items.Add("Çıkış", null, (_, _) => app.Shutdown());
            icon.Icon = System.Drawing.SystemIcons.Application;
            icon.Text = desktop.HotKeyRegistered ? "AdaptiveOS · Ctrl+Alt+Shift+R" : "AdaptiveOS · Kısayol kullanılamıyor";
            icon.ContextMenuStrip = menu;
            icon.Visible = true;
            QueueReport(true);
        }

        private void QueueReport(bool force)
        {
            pending = true;
            forced |= force;
            if (publishing) return;
            publishing = true;
            _ = app.Dispatcher.InvokeAsync(Publish, DispatcherPriority.Background);
        }

        private async void Publish()
        {
            try
            {
                while (pending && !stop.IsCancellationRequested)
                {
                    bool force = forced;
                    pending = forced = false;
                    var sample = desktop.Sample();
                    if (!force && reported is not null && (sample with { IdleMs = reported.IdleMs }) == reported)
                        continue;

                    var response = await Request(ServiceCommand.SessionUpdate, sample);
                    // The next desktop event can republish after a service restart.
                    reported = response is { Error: null } ? sample : null;
                }
            }
            finally { publishing = false; }
        }

        private async void Restore()
        {
            if (restoring) return;
            restoring = true;
            try
            {
                var response = await Request(ServiceCommand.RestoreAll);
                if (stop.IsCancellationRequested) return;
                string message = response switch
                {
                    null => "Servise ulaşılamadı. Geri alma doğrulanamadı.",
                    { Error: "restore-conflict" } => "Geri alma tamamlandı. Journal’da dışarıdan değiştirilmiş kayıtlar var.",
                    { Error: not null } => $"Geri alma tamamlanamadı ({response.Error}).",
                    _ => "Etkin servis değişiklikleri geri alındı.",
                };
                icon.ShowBalloonTip(5000, "AdaptiveOS", message,
                    response is { Error: null } ? Tray.ToolTipIcon.Info : Tray.ToolTipIcon.Warning);
            }
            finally { restoring = false; }
        }

        private async void ShowStatus()
        {
            var response = await Request(ServiceCommand.Status);
            if (stop.IsCancellationRequested) return;
            string message = response?.State is { } state
                ? $"Servis çalışıyor.\nGüvenli mod: {(state.SafeMode ? "açık" : "kapalı")}\nEtkin journal kaydı: {state.ActiveEntries}"
                : "AdaptiveOS servisine ulaşılamadı.";
            Wpf.MessageBox.Show(message, "AdaptiveOS", Wpf.MessageBoxButton.OK, Wpf.MessageBoxImage.Information);
        }

        private void ShowHistory()
        {
            if (history == null)
            {
                history = new ProcessHistoryWindow();
                history.Closed += (_, _) => history = null;
                history.Show();
            }
            else
            {
                if (history.WindowState == Wpf.WindowState.Minimized) history.WindowState = Wpf.WindowState.Normal;
                history.Activate();
            }
        }

        private async Task<ServiceResponse?> Request(ServiceCommand command, SessionObservation? sample = null)
        {
            try { return await ServicePipeClient.RequestAsync(command, stop.Token, sample); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or
                OperationCanceledException or InvalidDataException)
            {
                return null;
            }
        }

        public void Dispose()
        {
            stop.Cancel();
            desktop.Dispose();
            icon.Dispose();
            menu.Dispose();
            stop.Dispose();
        }
    }
}
