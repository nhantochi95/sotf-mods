using RedLoader;
using SonsSdk;
using SUI;
using TMPro;
using UnityEngine;
using static SUI.SUI;

namespace SotfCore;

internal sealed class CorePageEntry
{
    public string Id { get; }
    public string Title { get; }
    public int Order { get; }
    public Action<SContainerOptions> Build { get; }
    public Action? OnOpen { get; }
    public Action? OnTickOpen { get; }

    public bool Built { get; set; }
    public SBgButtonOptions? TabButton { get; set; }
    public SContainerOptions? ContentRoot { get; set; }

    public CorePageEntry(string id, string title, int order, Action<SContainerOptions> build, Action? onOpen, Action? onTickOpen)
    {
        Id = id;
        Title = title;
        Order = order;
        Build = build;
        OnOpen = onOpen;
        OnTickOpen = onTickOpen;
    }
}

/// <summary>
/// Unified F6 mod hub panel with a left sidebar of mod tabs and a single right content area.
/// Registration is order-independent: pages added before or after UI creation are attached automatically.
/// </summary>
public static class CoreMenu
{
    private const string PanelId = "SotfCore.Hub";
    public const string SettingsPageId = "core.settings";

    private static readonly List<CorePageEntry> _pages = new();

    private static SPanelOptions? _panel;
    private static SContainerOptions? _sidebar;
    private static SContainerOptions? _contentHost;
    private static SLabelOptions? _headerTitle;
    private static SLabelOptions? _footerStatus;

    private static string? _activePageId;
    private static bool _isOpen;
    private static float _tickTimer;

    // Built-in Hotkeys & Versions page widgets
    private static SContainerOptions? _settingsBody;
    private static SLabelOptions? _rebindBanner;
    private static readonly List<(CoreHotkeyHandle handle, SBgButtonOptions keyBtn, SLabelOptions noteLbl)> _hotkeyRows = new();
    private static readonly List<(RegisteredModInfo mod, SLabelOptions statusLbl)> _modRows = new();
    private static int _builtHotkeyCount = -1;
    private static int _builtModCount = -1;

    public static bool IsOpen => _isOpen;
    public static string? ActivePageId => _activePageId;
    public static IReadOnlyList<string> RegisteredPageIds => _pages.Select(p => p.Id).ToList();

    internal static void RegisterBuiltinSettingsPage()
    {
        AddPage(
            SettingsPageId,
            "Phím & Bản mod",
            BuildSettingsPage,
            onOpen: RefreshSettingsPage,
            onTickOpen: null,
            order: 900);
        CoreHotkeys.Changed += RefreshSettingsPage;
        CoreNet.StatusChanged += RefreshSettingsPage;
    }

    public static void AddPage(
        string id,
        string title,
        Action<SContainerOptions> build,
        Action? onOpen = null,
        Action? onTickOpen = null,
        int order = 100)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        if (_pages.Any(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))) return;

        var entry = new CorePageEntry(id, title, order, build, onOpen, onTickOpen);
        _pages.Add(entry);
        _pages.Sort((a, b) => a.Order.CompareTo(b.Order));

        if (_panel != null)
        {
            AttachPage(entry);
            ReorderSidebarTabs();
            if (_activePageId == null || (_activePageId == SettingsPageId && entry.Id != SettingsPageId))
                SelectPage(entry.Id);
        }
    }

    public static void EnsureCreated()
    {
        if (_panel != null || CoreNet.IsDedicatedServer || SUIViewport == null) return;

        var panel = (SPanelOptions)CoreUi.CreateSafePanel(PanelId, enableInput: true)
            .OverrideSorting(210)
            .Anchor(AnchorType.MiddleCenter)
            .Pivot(0.5f, 0.5f)
            .Size(940, 680)
            .Background(CoreUi.PanelBg, EBackground.Round10)
            .Vertical(8)
            .Padding(16, 16, 12, 12)
            .ChildControl(width: true, height: false)
            .ChildExpand(width: true, height: false);

        _headerTitle = CoreUi.Label("", 19, Color.white, 30).FlexWidth(1);
        panel.Add(CoreUi.Row(32,
            _headerTitle,
            CoreUi.Button("X", CoreUi.Red, Close, 30, fixedWidth: 38)));

        var body = SHorizontal.Spacing(10)
            .ChildControl(width: true, height: true)
            .ChildExpand(width: false, height: false)
            .Size(height: 590);

        _sidebar = SVertical.Spacing(6)
            .Padding(8, 8, 8, 8)
            .Background(CoreUi.SidebarBg, EBackground.Round8)
            .ChildControl(width: true, height: false)
            .ChildExpand(width: true, height: false)
            .MWidth(186).PWidth(186).FlexWidth(0)
            .Size(width: 186, height: 590);

        _contentHost = SVertical.Spacing(0)
            .Padding(12, 12, 10, 10)
            .Background(new Color(0.075f, 0.088f, 0.125f, 1f), EBackground.Round8)
            .ChildControl(width: true, height: true)
            .ChildExpand(width: true, height: true)
            .MWidth(710).PWidth(710).FlexWidth(1)
            .Size(height: 590);

        body.Add(_sidebar);
        body.Add(_contentHost);
        panel.Add(body);

        _footerStatus = CoreUi.Label("Mọi mod trong bộ nằm chung tại đây. Chọn mục bên trái để điều khiển.", 12, CoreUi.TextMuted, 18);
        panel.Add(_footerStatus);

        panel.Active(false);
        _panel = panel;

        UpdateHeaderText();
        foreach (var entry in _pages) AttachPage(entry);
        ReorderSidebarTabs();

        var initial = _pages.FirstOrDefault(p => p.Id != SettingsPageId) ?? _pages.FirstOrDefault();
        if (initial != null) SelectPage(initial.Id);

        RLog.Msg($"[SotfCore] Shared hub UI created with {_pages.Count} tab(s).");
    }

    private static void AttachPage(CorePageEntry entry)
    {
        if (entry.Built || _sidebar == null || _contentHost == null) return;
        entry.Built = true;

        var btn = CoreUi.Button(entry.Title, CoreUi.TabIdle, () => SelectPage(entry.Id), 36, fixedWidth: 170, fontSize: 14);
        entry.TabButton = btn;
        _sidebar.Add(btn);

        var content = SVertical.Spacing(6)
            .ChildControl(width: true, height: false)
            .ChildExpand(width: true, height: false)
            .MWidth(0).PWidth(0).FlexWidth(1);
        try
        {
            entry.Build(content);
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfCore] Building tab '{entry.Id}' failed: {ex}");
            content.Add(CoreUi.Label($"Lỗi tải trang {entry.Title}: {ex.Message}", 13, CoreUi.TextWarn, 40));
        }

        content.Active(false);
        entry.ContentRoot = content;
        _contentHost.Add(content);
    }

    private static void ReorderSidebarTabs()
    {
        for (int i = 0; i < _pages.Count; i++)
        {
            var btn = _pages[i].TabButton;
            if (btn?.Root != null) btn.Root.transform.SetSiblingIndex(i);
        }
    }

    public static bool SelectPage(string pageId)
    {
        var target = _pages.FirstOrDefault(p => string.Equals(p.Id, pageId, StringComparison.OrdinalIgnoreCase));
        if (target == null) return false;

        _activePageId = target.Id;
        foreach (var p in _pages)
        {
            bool active = p == target;
            p.ContentRoot?.Active(active);
            if (p.TabButton != null)
                CoreUi.Paint(p.TabButton, active ? CoreUi.TabActive : CoreUi.TabIdle);
        }

        try { target.OnOpen?.Invoke(); }
        catch (Exception ex) { RLog.Error($"[SotfCore] OnOpen for '{target.Id}' failed: {ex}"); }
        return true;
    }

    public static void Open(string? pageId = null)
    {
        EnsureCreated();
        if (_panel == null) return;
        UpdateHeaderText();
        if (!string.IsNullOrEmpty(pageId)) SelectPage(pageId);
        else if (_activePageId != null) SelectPage(_activePageId);

        _isOpen = true;
        _panel.Active(true);
    }

    public static void Close()
    {
        CoreHotkeys.CancelRebind();
        if (_panel == null) return;
        _isOpen = false;
        _panel.Active(false);
    }

    public static void Toggle(string? pageId = null)
    {
        if (_isOpen)
        {
            if (!string.IsNullOrEmpty(pageId) && !string.Equals(_activePageId, pageId, StringComparison.OrdinalIgnoreCase))
            {
                SelectPage(pageId);
                return;
            }
            Close();
        }
        else
        {
            Open(pageId);
        }
    }

    public static void SetStatus(string text) => _footerStatus?.Text(text ?? "");

    internal static void Tick()
    {
        if (!_isOpen || _activePageId == null) return;
        _tickTimer += Time.unscaledDeltaTime;
        if (_tickTimer < 0.25f) return;
        _tickTimer = 0f;

        var active = _pages.FirstOrDefault(p => string.Equals(p.Id, _activePageId, StringComparison.OrdinalIgnoreCase));
        if (active?.OnTickOpen == null) return;
        try { active.OnTickOpen(); }
        catch (Exception ex) { RLog.Error($"[SotfCore] OnTickOpen for '{active.Id}' failed: {ex}"); }
    }

    private static void UpdateHeaderText()
    {
        if (_headerTitle == null) return;
        string keyText = Core.MenuHotkey?.KeyLabel ?? "F6";
        _headerTitle.Text($"<b>SOTF Mod Suite</b>  <size=13><color=#9fb0c8>SotfCore v{Core.Version}  ·  {keyText} mở/đóng  ·  Esc đóng</color></size>");
    }

    // ---------- Built-in Hotkeys & Versions Tab ----------

    private static void BuildSettingsPage(SContainerOptions root)
    {
        _settingsBody = root;
        _rebindBanner = CoreUi.Label("Bấm vào nút phím để đổi phím tắt (lưu tại UserData/SotfCore.cfg). Trùng phím sẽ được cảnh báo.", 13, CoreUi.TextMuted, 22);
        root.Add(_rebindBanner);
        RebuildSettingsListsIfNeeded();
    }

    private static void RebuildSettingsListsIfNeeded()
    {
        if (_settingsBody == null) return;
        if (_builtHotkeyCount == CoreHotkeys.All.Count && _builtModCount == CoreNet.Mods.Count) return;

        // First build populates rows once; if additional mods/hotkeys register later, append only new rows
        if (_builtHotkeyCount < 0)
        {
            _settingsBody.Add(CoreUi.Section("PHÍM TẮT (ĐỔI ĐƯỢC TRONG GAME)"));
            _builtHotkeyCount = 0;
        }

        for (int i = _builtHotkeyCount; i < CoreHotkeys.All.Count; i++)
        {
            var h = CoreHotkeys.All[i];
            var nameLbl = CoreUi.Label(h.Label, 13, Color.white, 30).MWidth(250).PWidth(250).FlexWidth(1);
            var keyBtn = CoreUi.Button(h.KeyLabel, CoreUi.Blue, () => CoreHotkeys.BeginRebind(h), 30, fixedWidth: 100, fontSize: 13);
            var resetBtn = CoreUi.Button("Mặc định", CoreUi.Neutral, () => h.Reset(), 30, fixedWidth: 96, fontSize: 13);
            var noteLbl = CoreUi.Label("", 12, CoreUi.TextMuted, 30).MWidth(190).PWidth(190).FlexWidth(0);
            _settingsBody.Add(CoreUi.Row(30, nameLbl, keyBtn, resetBtn, noteLbl));
            _hotkeyRows.Add((h, keyBtn, noteLbl));
        }
        _builtHotkeyCount = CoreHotkeys.All.Count;

        if (_builtModCount < 0)
        {
            _settingsBody.Add(CoreUi.Section("CÁC MOD ĐÃ NẠP & TRẠNG THÁI CO-OP"));
            _builtModCount = 0;
        }

        for (int i = _builtModCount; i < CoreNet.Mods.Count; i++)
        {
            var m = CoreNet.Mods[i];
            var idLbl = CoreUi.Label($"<b>{m.Id}</b>  <color=#9fb0c8>v{m.Version}</color>", 13, Color.white, 26).MWidth(250).PWidth(250).FlexWidth(0);
            var stLbl = CoreUi.Label(m.SyncStatus, 12, CoreUi.TextMuted, 26).MWidth(0).PWidth(0).FlexWidth(1);
            _settingsBody.Add(CoreUi.Row(26, idLbl, stLbl));
            _modRows.Add((m, stLbl));
        }
        _builtModCount = CoreNet.Mods.Count;
    }

    private static void RefreshSettingsPage()
    {
        UpdateHeaderText();
        if (_settingsBody == null) return;
        RebuildSettingsListsIfNeeded();

        if (_rebindBanner != null)
        {
            if (CoreHotkeys.RebindingHandle is { } reb)
            {
                _rebindBanner.Text($"<color=#facc15>Đang chờ bấm phím mới cho \"{reb.Label}\"... (Esc hủy, Backspace để tắt phím)</color>");
            }
            else
            {
                int conflicts = CoreHotkeys.All.Count(h => h.ConflictWith != null);
                _rebindBanner.Text(conflicts > 0
                    ? $"<color=#facc15>Cảnh báo: có {conflicts} phím đang bị trùng nhau — hãy đổi lại bên dưới.</color>"
                    : "Bấm vào nút phím để đổi phím tắt (tự lưu UserData/SotfCore.cfg).");
            }
        }

        foreach (var (h, keyBtn, noteLbl) in _hotkeyRows)
        {
            bool waiting = CoreHotkeys.RebindingHandle == h;
            keyBtn.Text(waiting ? "Bấm phím..." : h.KeyLabel);
            CoreUi.Paint(keyBtn, waiting ? CoreUi.Orange : h.ConflictWith != null ? CoreUi.Red : CoreUi.Blue);
            if (h.ConflictWith != null)
            {
                noteLbl.Text($"Trùng với: {h.ConflictWith}");
                noteLbl.FontColor(CoreUi.TextWarn);
            }
            else
            {
                noteLbl.Text($"Mặc định: {CoreHotkeys.FormatKey(h.DefaultKey)}");
                noteLbl.FontColor(CoreUi.TextMuted);
            }
        }

        foreach (var (m, stLbl) in _modRows)
        {
            stLbl.Text(m.SyncStatus);
            stLbl.FontColor(m.Blocked ? CoreUi.TextWarn : m.SyncStatus.Contains("OK") ? CoreUi.TextGood : CoreUi.TextMuted);
        }
    }
}
