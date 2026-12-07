// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using MessageBox = System.Windows.MessageBox;

namespace AdaptiveOS.Agent;

internal sealed class DebloatWindow : Window
{
    private sealed record Item(string? Family, string? FullName, string Label, string? Product, string? Impact,
        string State, bool Eligible, string Kind, string? Publisher, string? Version, string? AppId,
        string? Recovery, string? Previous);
    private sealed record Audit(bool Administrator, Item[] Items, string[] Unavailable);
    private sealed record Outcome(string Family, bool Removed, string Error, string? State);
    private sealed record Batch(string Status, string? Message, Outcome[] Results);

    private readonly StackPanel list = new();
    private readonly System.Windows.Controls.TextBox search = new() { MinWidth = 110, Padding = new Thickness(5, 3, 5, 3) };
    private readonly System.Windows.Controls.ComboBox filter = new() { MinWidth = 160, Margin = new Thickness(10, 0, 0, 0) };
    private readonly TextBlock count = new() { Margin = new Thickness(0, 4, 0, 8) };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 7) };
    private readonly Button apply = new() { Content = "Seçilenleri kaldır", Padding = new Thickness(12, 4, 12, 4) };
    private readonly Button refresh = new() { Content = "Yenile", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 8, 0) };
    private readonly List<(Item Item, FrameworkElement Row, CheckBox? Box)> rows = [];
    private readonly HashSet<string> initialSelection;
    private readonly Dictionary<string, string> pendingDesktop = [];
    private bool admin, writing, busy;

    internal DebloatWindow(IEnumerable<string>? selection = null)
    {
        initialSelection = new HashSet<string>(selection ?? [], StringComparer.Ordinal);
        Title = "AdaptiveOS · Yüklü uygulamalar";
        Width = 810; Height = 630; MinWidth = 550; MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        AutomationProperties.SetAutomationId(this, "DebloatWindow");
        var panel = new DockPanel { Margin = new Thickness(16) };
        var intro = new TextBlock { Text = "Yüklü uygulamalar", FontSize = 22, FontWeight = FontWeights.SemiBold };
        DockPanel.SetDock(intro, Dock.Top); panel.Children.Add(intro);
        var toolbar = new DockPanel { Margin = new Thickness(0, 12, 0, 4) };
        var searchLabel = new System.Windows.Controls.Label { Content = "_Ara", Target = search };
        toolbar.Children.Add(searchLabel);
        AutomationProperties.SetName(search, "Ad, yayıncı veya paket ara");
        AutomationProperties.SetName(filter, "Uygulama türü");
        filter.ItemsSource = new[] { "Tüm uygulamalar", "Masaüstü programları", "Paketli uygulamalar", "AdaptiveOS ile kaldırılabilenler", "Diğer paketler ve bileşenler" };
        filter.SelectedIndex = 0;
        DockPanel.SetDock(filter, Dock.Right); toolbar.Children.Add(filter);
        toolbar.Children.Add(search);
        DockPanel.SetDock(toolbar, Dock.Top); panel.Children.Add(toolbar);
        DockPanel.SetDock(count, Dock.Top); panel.Children.Add(count);
        var actions = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        actions.Children.Add(refresh); actions.Children.Add(apply);
        DockPanel.SetDock(actions, Dock.Bottom); panel.Children.Add(actions);
        DockPanel.SetDock(status, Dock.Bottom); panel.Children.Add(status);
        panel.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = panel;
        Loaded += async (_, _) =>
        {
            int expected = initialSelection.Count;
            await LoadItems();
            if (admin && expected > 0 && rows.Count(r => r.Box?.IsChecked == true) == expected)
                await RemoveSelected();
        };
        refresh.Click += async (_, _) =>
        {
            foreach (var row in rows.Where(r => r.Box?.IsChecked == true)) initialSelection.Add(row.Item.FullName!);
            await LoadItems();
        };
        apply.Click += async (_, _) => await RemoveSelected();
        search.TextChanged += (_, _) => FilterRows();
        filter.SelectionChanged += (_, _) => FilterRows();
        Closing += (_, e) => { if (writing) e.Cancel = true; };
        SetBusy(true);
    }

    private void SetBusy(bool value)
    {
        busy = value;
        list.IsEnabled = refresh.IsEnabled = filter.IsEnabled = search.IsEnabled = !busy;
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        int selected = rows.Count(r => r.Box?.IsChecked == true);
        apply.IsEnabled = !busy && selected > 0;
        apply.Content = selected > 0 ? $"Seçilenleri kaldır ({selected})" : "Seçilenleri kaldır";
    }

    private void FilterRows()
    {
        string query = search.Text.Trim();
        int shown = 0;
        bool Matches(string? value) => value?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true ||
            value?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
        foreach (var (item, row, _) in rows)
        {
            bool category = filter.SelectedIndex switch
            {
                1 => item.Kind == "Desktop", 2 => item.Kind == "Appx", 3 => item.Eligible,
                4 => item.Kind == "Component", _ => item.Kind != "Component",
            };
            bool visible = category && (Matches(item.Label) || Matches(item.Publisher) || Matches(item.Family));
            row.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (visible) shown++;
        }
        count.Text = shown == 0 ? "Bu görünümde eşleşen kayıt yok." : $"{shown} kayıt";
    }

    private async Task LoadItems()
    {
        SetBusy(true);
        status.Text = "Windows uygulama kayıtları okunuyor…";
        count.Text = "";
        rows.Clear(); list.Children.Clear();
        try
        {
            var result = await Run<Audit>("Refresh");
            admin = result.Administrator;
            foreach (var item in result.Items) AddRow(item);
            initialSelection.Clear();
            FilterRows();
            string[] missing = result.Unavailable.Select(s => s switch
            {
                "Appx" => "paketler", "StartApps" => "Başlat menüsündeki adlar", "Receipt" => "kaldırma günlüğü", _ => "masaüstü programları",
            }).ToArray();
            status.Text = missing.Length > 0 ? "Okunamayan kaynaklar: " + string.Join(", ", missing) :
                $"{result.Items.Count(i => i.Kind == "Desktop")} masaüstü programı · " +
                $"{result.Items.Count(i => i.Kind == "Appx")} paketli uygulama · {result.Items.Count(i => i.Kind == "Component")} diğer paket ve bileşen";
            if (!result.Unavailable.Contains("Desktop"))
            {
                foreach (var (family, label) in pendingDesktop.ToArray())
                {
                    bool present = result.Items.Any(item => item.Family == family);
                    status.Text += $"\n{label} · " + (present ? "Hâlâ kayıtlı" : "Kaldırıldığı doğrulandı");
                    if (!present) pendingDesktop.Remove(family);
                }
            }
        }
        catch (Exception e) { status.Text = e.GetBaseException().Message; }
        finally { SetBusy(false); }
    }

    private void AddRow(Item item)
    {
        var row = new DockPanel { Margin = new Thickness(0, 5, 8, 5) };
        bool store = !string.IsNullOrEmpty(item.Product);
        if (store || item.State == "windows")
        {
            var action = new Button { Content = store ? "Store" : "Uygulamalarda göster",
                VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(10, 0, 0, 0) };
            AutomationProperties.SetName(action, item.Label + " · " + action.Content);
            action.Click += (_, _) =>
            {
                try
                {
                    if (!store)
                        AdaptiveOS.Platform.InstalledPrograms.ShowApp(item.AppId!);
                    else
                    {
                        string uri = "ms-windows-store://pdp/?ProductId=" + Uri.EscapeDataString(item.Product!);
                        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                        var launch = new ProcessStartInfo(explorer) { UseShellExecute = false };
                        launch.ArgumentList.Add(uri);
                        Process.Start(launch)?.Dispose();
                    }
                }
                catch (Exception error) { status.Text = error.GetBaseException().Message; }
            };
            DockPanel.SetDock(action, Dock.Right); row.Children.Add(action);
        }
        var content = new StackPanel();
        string suffix = item.State switch
        {
            "absent" => " · Hesapta kayıtlı değil", "protected" => " · Korumalı",
            "no-uninstall" => " · Kaldırma eylemi bulunamadı", "ambiguous" => " · Aynı kimlikte birden fazla kayıt",
            "receipt-error" => " · Kaldırma kaydı okunamadı", _ => "",
        };
        CheckBox? box = null;
        if (item.Eligible)
        {
            box = new CheckBox { Content = item.Label, FontWeight = FontWeights.SemiBold,
                IsChecked = item.FullName != null && initialSelection.Contains(item.FullName) };
            box.Checked += (_, _) => UpdateSelection();
            box.Unchecked += (_, _) => UpdateSelection();
            content.Children.Add(box);
        }
        else content.Children.Add(new TextBlock { Text = item.Label + (item.Kind == "Component" ? "" : suffix), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        string kind = item.Kind switch { "Desktop" => "Masaüstü", "Component" => "Paket / bileşen", _ => "Paketli uygulama" };
        string detail = string.Join(" · ", new[] { kind, item.Publisher, item.Version, item.Impact }.Where(s => !string.IsNullOrWhiteSpace(s)));
        content.Children.Add(new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 2, 0, 0) });
        rows.Add((item, row, box));
        row.Children.Add(content); list.Children.Add(row);
    }

    private Dictionary<string, string>? ConfirmRemoval(Item[] chosen, string names)
    {
        if (chosen.All(i => i.Kind != "Desktop"))
            return MessageBox.Show(this, $"{names}\n\nBu hesaptan kaldırılsın mı? Yerel uygulama verileri silinebilir. Store’dan yeniden kurma bu verileri geri getirmeyebilir.",
                "Seçilen uygulamaları kaldır", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes ? new() : null;

        var dialog = new Window { Title = "Kaldırmayı onayla", Owner = this, Width = 530, Height = 410,
            MinWidth = 390, MinHeight = 260, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var layout = new DockPanel { Margin = new Thickness(15) };
        var note = new TextBlock { Text = "Masaüstü programının kendi kaldırıcısı açılır. İşlem diğer kullanıcıları da etkileyebilir. Yerel veriler silinebilir.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(note, Dock.Top); layout.Children.Add(note);
        var buttons = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        var cancel = new Button { Content = "Vazgeç", IsCancel = true, Padding = new Thickness(10, 4, 10, 4) };
        var confirm = new Button { Content = "Kaldırmayı başlat", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(8, 0, 0, 0) };
        buttons.Children.Add(cancel); buttons.Children.Add(confirm);
        DockPanel.SetDock(buttons, Dock.Bottom); layout.Children.Add(buttons);
        var fields = new Dictionary<string, System.Windows.Controls.TextBox>();
        var entries = new StackPanel();
        foreach (var item in chosen)
        {
            entries.Children.Add(new TextBlock { Text = item.Label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) });
            if (item.Kind != "Desktop") continue;
            if (item.Previous != null) entries.Children.Add(new TextBlock { Text = "Önceki kaldırma isteği kayıtlı. Açık sihirbaz varsa önce tamamla.", TextWrapping = TextWrapping.Wrap });
            var source = new System.Windows.Controls.TextBox { Text = item.Recovery ?? "", MaxLength = 1024 };
            AutomationProperties.SetName(source, item.Label + " · Yeniden kurulum kaynağı");
            entries.Children.Add(new System.Windows.Controls.Label { Content = "Yeniden kurulum kaynağı (site, kurulum dosyası veya oyun kitaplığı)", Target = source, Padding = new Thickness(0, 2, 0, 2) });
            entries.Children.Add(source);
            fields.Add(item.Family!, source);
        }
        void UpdateConfirm() => confirm.IsEnabled = fields.Values.All(field => !string.IsNullOrWhiteSpace(field.Text));
        foreach (var field in fields.Values) field.TextChanged += (_, _) => UpdateConfirm();
        UpdateConfirm();
        confirm.Click += (_, _) => dialog.DialogResult = true;
        layout.Children.Add(new ScrollViewer { Content = entries, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        dialog.Content = layout;
        return dialog.ShowDialog() == true ? fields.ToDictionary(pair => pair.Key, pair => pair.Value.Text.Trim()) : null;
    }

    private async Task RemoveSelected()
    {
        var chosen = rows.Where(r => r.Box?.IsChecked == true && r.Item.Eligible).Select(r => r.Item).ToArray();
        if (chosen.Length == 0) return;
        if (!admin)
        {
            try
            {
                var entry = Path.Combine(AppContext.BaseDirectory, "AdaptiveOS.Agent.exe");
                using var account = System.Security.Principal.WindowsIdentity.GetCurrent();
                var start = new ProcessStartInfo(entry) { UseShellExecute = true, Verb = "runas" };
                start.ArgumentList.Add("--debloat");
                start.ArgumentList.Add(account.User!.Value);
                foreach (var item in chosen) start.ArgumentList.Add(item.FullName!);
                Process.Start(start)?.Dispose();
                Close();
            }
            catch (System.ComponentModel.Win32Exception e) { status.Text = e.Message; }
            return;
        }
        var names = string.Join("\n", chosen.Select(i => "• " + i.Label));
        var recovery = ConfirmRemoval(chosen, names);
        if (recovery == null) return;
        writing = true;
        SetBusy(true);
        try
        {
            var items = chosen.Select(i => new { i.Kind, i.Family, i.FullName, i.Previous, Source = recovery.GetValueOrDefault(i.Family!) }).ToArray();
            status.Text = "Geri yükleme noktası oluşturuluyor ve seçilen uygulamalar doğrulanıyor…";
            var result = await Run<Batch>("Apply", new { Items = items, AllowNoCheckpoint = false });
            if (result.Status == "checkpoint-unavailable")
            {
                if (MessageBox.Show(this, $"Windows geri yükleme noktası oluşturamadı.\n{result.Message}\n\n{names}\n\nBu uygulamalar geri yükleme noktası olmadan kaldırılsın mı?",
                    "Geri yükleme noktası", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                { status.Text = "İşlem iptal edildi."; return; }
                result = await Run<Batch>("Apply", new { Items = items, AllowNoCheckpoint = true });
            }
            var lines = new List<string>();
            foreach (var outcome in result.Results)
            {
                var item = chosen.First(i => i.Family == outcome.Family);
                if (outcome.State == "deferred") initialSelection.Add(item.FullName!);
                if (outcome.State == "submitted") pendingDesktop[item.Family!] = item.Label;
                string detail = outcome.State switch
                {
                    "submitted" => "Kaldırma istendi. Sihirbazı tamamladıktan sonra Yenile’ye bas.",
                    "deferred" => "Sırada bekliyor. Devam etmek için seçili bırakıldı.",
                    _ => outcome.Removed ? "Kaldırıldığı doğrulandı" : outcome.Error,
                };
                lines.Add(item.Label + " · " + detail);
            }
            await LoadItems();
            MessageBox.Show(this, string.Join("\n", lines), "Kaldırma sonucu", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception e) { status.Text = e.GetBaseException().Message; }
        finally { writing = false; SetBusy(false); }
    }

    private static async Task<T> Run<T>(string action, object? request = null)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            WorkingDirectory = Environment.SystemDirectory, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (string arg in new[] { "-NoProfile", "-NonInteractive", "-File", Path.Combine(AppContext.BaseDirectory, "Debloat.ps1"), "-Action", action })
            info.ArgumentList.Add(arg);
        using var process = Process.Start(info) ?? throw new IOException("Paket aracı başlatılamadı.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (request != null) await process.StandardInput.WriteAsync(JsonSerializer.Serialize(request));
        process.StandardInput.Close();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new IOException((await stderr).Trim());
        return JsonSerializer.Deserialize<T>(await stdout) ?? throw new InvalidDataException("Paket aracı boş sonuç verdi.");
    }
}
