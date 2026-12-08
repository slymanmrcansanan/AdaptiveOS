// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using GroupBox = System.Windows.Controls.GroupBox;
using ListBox = System.Windows.Controls.ListBox;
using MessageBox = System.Windows.MessageBox;

namespace AdaptiveOS.Agent;

internal sealed class DebloatWindow : Window
{
    private sealed record Item(string? Family, string? FullName, string Label, string? Product, string? Impact,
        string State, bool Eligible, string Kind, string? Publisher, string? Version, string? AppId,
        string? Recovery, string? Previous, string? Reason);
    private sealed record Audit(bool Administrator, Item[] Items, string[] Unavailable);
    private sealed record Outcome(string Family, bool Removed, string Error, string? State);
    private sealed record Batch(string Status, string? Message, Outcome[] Results);
    private sealed record RemovalResult(string Label, string Detail, string? Recovery, bool AwaitingDesktop, int BatchNumber);

    private readonly ListBox list = new() { SelectionMode = System.Windows.Controls.SelectionMode.Extended };
    private readonly System.Windows.Controls.TextBox search = new() { MinWidth = 110, Padding = new Thickness(5, 3, 5, 3) };
    private readonly System.Windows.Controls.ComboBox filter = new() { MinWidth = 160, Margin = new Thickness(10, 0, 0, 0) };
    private readonly TextBlock count = new() { Margin = new Thickness(0, 4, 0, 8) };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 7) };
    private readonly TextBlock selectionInfo = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) };
    private readonly System.Windows.Controls.TextBox results = new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 100, Padding = new Thickness(6, 3, 6, 3) };
    private readonly GroupBox resultPanel = new() { Header = "Kaldırma sonuçları", Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0) };
    private readonly Button apply = new() { Content = "Seçilenleri kaldır", Padding = new Thickness(12, 4, 12, 4) };
    private readonly Button refresh = new() { Content = "Yenile", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button relatedAction = new() { Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(8, 0, 0, 0) };
    private readonly Dictionary<string, RemovalResult> outcomes = [];
    private int batchNumber;
    private bool admin, writing, busy;

    internal DebloatWindow(IEnumerable<string>? selection = null)
    {
        Title = "AdaptiveOS · Yüklü uygulamalar";
        Width = 910; Height = 680; MinWidth = 570; MinHeight = 480;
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
        AutomationProperties.SetAutomationId(list, "InstalledApps");
        AutomationProperties.SetName(list, "Yüklü uygulamalar");
        AutomationProperties.SetAutomationId(selectionInfo, "RemovalReason");
        AutomationProperties.SetAutomationId(apply, "RemoveSelection");
        AutomationProperties.SetAutomationId(refresh, "RefreshApps");
        AutomationProperties.SetAutomationId(results, "RemovalResults");
        AutomationProperties.SetName(results, "Kaldırma sonuçları");
        resultPanel.Content = results;
        DockPanel.SetDock(resultPanel, Dock.Bottom); panel.Children.Add(resultPanel);
        var actions = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        actions.Children.Add(refresh); actions.Children.Add(apply); actions.Children.Add(relatedAction);
        DockPanel.SetDock(actions, Dock.Bottom); panel.Children.Add(actions);
        DockPanel.SetDock(selectionInfo, Dock.Bottom); panel.Children.Add(selectionInfo);
        DockPanel.SetDock(status, Dock.Top); panel.Children.Add(status);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        panel.Children.Add(list);
        Content = panel;
        Loaded += async (_, _) =>
        {
            var expected = (selection ?? []).ToHashSet(StringComparer.Ordinal);
            await LoadItems(expected);
            if (IsVisible && admin && expected.Count > 0)
            {
                if (apply.IsEnabled && expected.SetEquals(SelectedItems().Select(i => i.FullName!)))
                    await RemoveSelected();
                else status.Text += "\nSeçim Windows'ta değişti. Kaldırmak istediğiniz uygulamaları yeniden seçin.";
            }
        };
        refresh.Click += async (_, _) => await RefreshSelection();
        Activated += async (_, _) =>
        {
            if (!busy && !writing && outcomes.Values.Any(r => r.AwaitingDesktop)) await RefreshSelection();
        };
        list.SelectionChanged += (_, _) => UpdateSelection();
        apply.Click += async (_, _) => await RemoveSelected();
        relatedAction.Click += (_, _) => OpenRelatedApp();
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

    private Item[] SelectedItems() => list.SelectedItems.Cast<ListBoxItem>().Select(row => (Item)row.Tag).ToArray();

    private Task RefreshSelection() => LoadItems(SelectedItems().Where(i => i.FullName != null)
        .Select(i => i.FullName!).ToHashSet(StringComparer.Ordinal));

    private static string Describe(Item item) => item.Eligible
        ? item.Kind == "Desktop" ? "Programın kendi kaldırıcısı açılır." : "Bu Store uygulaması mevcut Windows hesabından kaldırılabilir."
        : item.Reason switch
        {
            "protected" => "Bu program AdaptiveOS’un koruma listesinde.",
            "modify-only" => "Windows bu program için Değiştir eylemi sunuyor. Desteklenen bir Kaldır eylemi bulunamadı.",
            "no-uninstall" => "Windows bu program için desteklenen bir Kaldır eylemi bildirmedi.",
            "ambiguous" => "Aynı kimlikle birden çok kayıt var. Kaldırılacak kayıt ayırt edilemiyor.",
            "receipt-error" => "Önceki kaldırma kaydı okunamadığı için yeni işlem başlatılamıyor.",
            "dependency" => "Başka bir paket bu uygulamaya bağımlı.",
            "non-removable" => "Windows bu paketi kaldırılamaz olarak işaretledi.",
            "support-package" => "Bu paket bir çalışma zamanı, kaynak veya isteğe bağlı bileşen.",
            "not-store-release" => "AdaptiveOS yalnızca Store imzalı yayımlanmış paketleri kaldırabiliyor.",
            "package-not-ready" => "Windows paket kaydını eksik veya sorunlu bildiriyor.",
            "not-in-catalog" => "Bu paket AdaptiveOS’un desteklediği kaldırma kataloğunda yer almıyor.",
            "absent" => "Bu uygulama artık bu Windows hesabında kayıtlı değil.",
            _ => "Bu kayıt için desteklenen bir kaldırma işlemi yok.",
        };

    private void UpdateSelection()
    {
        var chosen = SelectedItems();
        var blocked = chosen.FirstOrDefault(i => !i.Eligible);
        apply.IsEnabled = !busy && chosen.Length > 0 && blocked == null;
        apply.Content = chosen.Length > 1 ? $"Seçilenleri kaldır ({chosen.Length})" : "Kaldır";
        var single = chosen.Length == 1 ? chosen[0] : null;
        bool store = !string.IsNullOrEmpty(single?.Product);
        relatedAction.Visibility = store || single is { State: "windows", AppId: not null } ? Visibility.Visible : Visibility.Collapsed;
        relatedAction.Content = store ? "Store" : "Uygulamalarda göster";
        relatedAction.IsEnabled = !busy;
        selectionInfo.Text = chosen.Length switch
        {
            0 => "Bir uygulama seçin. Birden çok uygulama seçmek için Ctrl veya Shift kullanın.",
            1 => $"{chosen[0].Label} · {Describe(chosen[0])}",
            _ when blocked != null => $"{blocked.Label} · {Describe(blocked)} Devam etmek için bu kaydı seçimden çıkarın.",
            _ => $"{chosen.Length} uygulama seçildi. Onay ekranında uygulama adlarını görebilirsiniz.",
        };
    }

    private void FilterRows()
    {
        string query = search.Text.Trim();
        int shown = 0;
        bool Matches(string? value) => value?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true ||
            value?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
        foreach (ListBoxItem row in list.Items)
        {
            var item = (Item)row.Tag;
            bool category = filter.SelectedIndex switch
            {
                1 => item.Kind == "Desktop", 2 => item.Kind == "Appx", 3 => item.Eligible,
                4 => item.Kind == "Component", _ => item.Kind != "Component",
            };
            bool visible = category && (Matches(item.Label) || Matches(item.Publisher) || Matches(item.Family));
            if (!visible) row.IsSelected = false;
            row.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (visible) shown++;
        }
        count.Text = shown == 0 ? "Bu görünümde eşleşen kayıt yok." : $"{shown} kayıt";
    }

    private async Task LoadItems(HashSet<string> selection)
    {
        SetBusy(true);
        status.Text = "Windows uygulama kayıtları okunuyor…";
        count.Text = "";
        list.Items.Clear();
        try
        {
            var result = await Run<Audit>("Refresh");
            admin = result.Administrator;
            foreach (var item in result.Items) AddRow(item, item.FullName != null && selection.Contains(item.FullName));
            FilterRows();
            string[] missing = result.Unavailable.Select(s => s switch
            {
                "Appx" => "paketler", "StartApps" => "Başlat menüsündeki adlar", "Receipt" => "kaldırma günlüğü", _ => "masaüstü programları",
            }).ToArray();
            status.Text = missing.Length > 0 ? "Okunamayan kaynaklar: " + string.Join(", ", missing) :
                $"{result.Items.Count(i => i.Kind == "Desktop")} masaüstü programı · " +
                $"{result.Items.Count(i => i.Kind == "Appx")} paketli uygulama · {result.Items.Count(i => i.Kind == "Component")} diğer paket ve bileşen";
            foreach (var (family, previous) in outcomes.Where(pair => pair.Value.AwaitingDesktop).ToArray())
            {
                bool available = !result.Unavailable.Contains("Desktop");
                bool removed = available && !result.Items.Any(item => item.Family == family);
                string detail = !available ? "Masaüstü kayıtları okunamadı. Sonucu kontrol etmek için Yenile’ye basın."
                    : removed ? "Kaldırıldığı Windows kayıtlarından doğrulandı."
                    : "Kaldırıcı başlatıldı. Program hâlâ kayıtlı. Sihirbaz bitince Yenile ile tekrar kontrol edebilirsiniz.";
                outcomes[family] = previous with { Detail = detail, AwaitingDesktop = !removed };
            }
            ShowResults();
        }
        catch (Exception e) { status.Text = e.GetBaseException().Message; }
        finally { SetBusy(false); }
    }

    private void OpenRelatedApp()
    {
        if (SelectedItems() is not [var item]) return;
        try
        {
            if (!string.IsNullOrEmpty(item.Product))
            {
                var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                var launch = new ProcessStartInfo(explorer) { UseShellExecute = false };
                launch.ArgumentList.Add("ms-windows-store://pdp/?ProductId=" + Uri.EscapeDataString(item.Product));
                Process.Start(launch)?.Dispose();
            }
            else if (item.State == "windows" && item.AppId != null) AdaptiveOS.Platform.InstalledPrograms.ShowApp(item.AppId);
        }
        catch (Exception error) { status.Text = error.GetBaseException().Message; }
    }

    private void AddRow(Item item, bool selected)
    {
        var content = new StackPanel { Margin = new Thickness(3, 4, 3, 4) };
        content.Children.Add(new TextBlock { Text = item.Label, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        string kind = item.Kind switch { "Desktop" => "Masaüstü", "Component" => "Paket / bileşen", _ => "Paketli uygulama" };
        string detail = string.Join(" · ", new[] { kind, item.Publisher, item.Version, item.Impact }.Where(s => !string.IsNullOrWhiteSpace(s)));
        content.Children.Add(new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 2, 0, 0) });
        var entry = new ListBoxItem { Content = content, Tag = item, HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch };
        AutomationProperties.SetName(entry, item.Label);
        list.Items.Add(entry);
        if (selected) entry.IsSelected = true;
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
        AutomationProperties.SetAutomationId(confirm, "ConfirmRemoval");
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
        var chosen = SelectedItems();
        if (busy || writing || chosen.Length == 0 || chosen.Any(i => !i.Eligible)) return;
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
        writing = true;
        SetBusy(true);
        try
        {
            var recovery = ConfirmRemoval(chosen, names);
            if (recovery == null) return;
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
            var deferred = new HashSet<string>(StringComparer.Ordinal);
            batchNumber++;
            foreach (var outcome in result.Results)
            {
                var item = chosen.First(i => i.Family == outcome.Family);
                if (outcome.State == "deferred") deferred.Add(item.FullName!);
                string detail = outcome.State switch
                {
                    "submitted" => "Kaldırıcı başlatıldı. Sonuç Windows kayıtlarından denetleniyor.",
                    "deferred" => "Kaldırma başlatılmadı. Devam etmek için seçili bırakıldı.",
                    _ when outcome.Removed => "Kaldırıldığı Windows kayıtlarından doğrulandı.",
                    _ => outcome.Error switch
                    {
                        "already-absent" => "İşlem başladığında uygulama zaten kayıtlı değildi.",
                        "changed-or-protected" => "Paket değişti veya korumalı. Seçimi yeniden kontrol edin.",
                        "still-installed" => "Windows uygulamayı hâlâ yüklü gösteriyor.",
                        _ => $"Kaldırma doğrulanamadı. {outcome.Error}",
                    },
                };
                string? source = item.Kind == "Desktop" ? recovery.GetValueOrDefault(outcome.Family)
                    : item.Product == null ? null : $"ms-windows-store://pdp/?ProductId={item.Product}";
                outcomes[outcome.Family] = new RemovalResult(item.Label, detail, source, outcome.State == "submitted", batchNumber);
            }
            ShowResults();
            results.ScrollToHome();
            await LoadItems(deferred);
        }
        catch (Exception e) { status.Text = e.GetBaseException().Message; }
        finally { writing = false; SetBusy(false); }
    }

    private void ShowResults()
    {
        resultPanel.Visibility = outcomes.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        results.Text = string.Join("\n\n", outcomes.Values.OrderByDescending(r => r.BatchNumber).Select(r => $"{r.Label} · {r.Detail}" +
            (string.IsNullOrEmpty(r.Recovery) ? "" : $"\nYeniden kurulum: {r.Recovery}")));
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
