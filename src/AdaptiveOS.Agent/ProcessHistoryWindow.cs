// SPDX-License-Identifier: GPL-3.0-or-later
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Binding = System.Windows.Data.Binding;
using AdaptiveOS.Core;
using AdaptiveOS.Platform;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using DataGrid = System.Windows.Controls.DataGrid;

namespace AdaptiveOS.Agent;

internal sealed class ProcessHistoryWindow : Window
{
    private sealed record Choice(HistorySlot Slot)
    {
        public override string ToString() => $"{Slot.Utc.LocalDateTime:dd.MM HH:mm:ss}  ·  {Slot.WindowMs / 1000:F1} sn";
    }

    private readonly CancellationTokenSource closing = new();
    private readonly ComboBox times = new() { MinWidth = 190, Margin = new Thickness(0, 0, 10, 0) };
    private readonly Button refresh = new() { Content = "Yenile", Padding = new Thickness(12, 3, 12, 3) };
    private readonly TextBlock status = new() { Margin = new Thickness(0, 8, 0, 8) };
    private readonly DataGrid table = new() { IsReadOnly = true, AutoGenerateColumns = false, CanUserAddRows = false };

    internal ProcessHistoryWindow()
    {
        Title = "AdaptiveOS · Süreç yükü geçmişi";
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        AutomationProperties.SetAutomationId(this, "HistoryWindow");
        AutomationProperties.SetName(times, "Ölçüm zamanı");
        AutomationProperties.SetAutomationId(times, "HistoryTimes");
        AutomationProperties.SetAutomationId(table, "HistoryTable");
        AutomationProperties.SetAutomationId(refresh, "HistoryRefresh");
        Width = 800;
        Height = 460;
        MinWidth = 570;
        MinHeight = 240;
        var panel = new DockPanel { Margin = new Thickness(14) };
        var controls = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        controls.Children.Add(new TextBlock { Text = "Ölçüm", VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0) });
        controls.Children.Add(times);
        controls.Children.Add(refresh);
        DockPanel.SetDock(controls, Dock.Top);
        panel.Children.Add(controls);
        DockPanel.SetDock(status, Dock.Top);
        panel.Children.Add(status);
        Column("Süreç", "Name");
        Column("PID", "Pid");
        Column("CPU (ms)", "CpuMs", "N1");
        Column("Tek CPU (%)", "PercentOfOneLogicalCpu", "N2");
        Column("Okuma (bayt)", "IoReadBytes", "N0");
        Column("Yazma (bayt)", "IoWriteBytes", "N0");
        panel.Children.Add(table);
        Content = panel;
        Loaded += async (_, _) => await RefreshAsync();
        refresh.Click += async (_, _) => await RefreshAsync();
        times.SelectionChanged += async (_, _) => await LoadSelectionAsync();
        Closed += (_, _) => { closing.Cancel(); closing.Dispose(); };
    }

    private void Column(string title, string path, string? format = null) =>
        table.Columns.Add(new DataGridTextColumn { Header = title, Binding = new Binding(path)
            { StringFormat = format == null ? null : "{0:" + format + "}", TargetNullValue = "—" } });

    private async Task RefreshAsync()
    {
        refresh.IsEnabled = false;
        var selected = times.SelectedItem as Choice;
        bool followLatest = times.SelectedIndex <= 0;
        var result = await RequestAsync(Guid.Empty);
        while (!closing.IsCancellationRequested && result?.History is { Count: 0 })
        {
            status.Text = "İlk 15 saniyelik ölçüm alınıyor…";
            try { await Task.Delay(TimeSpan.FromSeconds(15), closing.Token); }
            catch (OperationCanceledException) { return; }
            if (closing.IsCancellationRequested) return;
            result = await RequestAsync(Guid.Empty);
        }
        if (closing.IsCancellationRequested) return;
        refresh.IsEnabled = true;
        if (result?.History == null)
        {
            times.ItemsSource = null;
            table.ItemsSource = null;
            status.Text = Error(result);
            return;
        }
        var choices = result.History.Select(slot => new Choice(slot)).ToArray();
        times.ItemsSource = choices;
        times.SelectedItem = (followLatest ? null : choices.FirstOrDefault(c => c.Slot.Id == selected?.Slot.Id))
            ?? choices.FirstOrDefault();
    }

    private async Task LoadSelectionAsync()
    {
        table.ItemsSource = null;
        if (times.SelectedItem is not Choice selected) return;
        status.Text = "Ölçüm okunuyor…";
        var result = await RequestAsync(selected.Slot.Id);
        if (closing.IsCancellationRequested || !ReferenceEquals(times.SelectedItem, selected)) return;
        if (result?.Window is not { } window) { status.Text = Error(result); return; }
        table.ItemsSource = window.Processes;
        status.Text = window.Processes.Count == 0 ? "Bu aralıkta ölçülebilen CPU veya G/Ç etkinliği yok."
            : "Bu aralıkta CPU ve G/Ç kullanımı en yüksek süreçler";
        if (result.HistoryDelayed) status.Text += " · Yeni ölçüm gecikti.";
    }

    private async Task<ServiceResponse?> RequestAsync(Guid id)
    {
        try { return await ServicePipeClient.RequestAsync(ServiceCommand.ProcessHistory, closing.Token, historyId: id); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or
            JsonException or OperationCanceledException) { return null; }
    }

    private static string Error(ServiceResponse? response) => response?.Error switch
    {
        "access-denied" => "Süreç geçmişi için yükseltilmiş Agent oturumu gerekiyor.",
        "history-expired" => "Bu ölçüm geçmişten çıktı. Listeyi yenileyin.",
        "history-unavailable" => "Servis süreç sayaçlarını okuyamadı. Ölçüm yeniden denenecek.",
        "invalid-request" => "Kurulu servis süreç geçmişini desteklemiyor.",
        _ => "Süreç geçmişi servisten alınamadı."
    };
}
