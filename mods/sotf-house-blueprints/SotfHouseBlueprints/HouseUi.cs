using SotfCore;
using SUI;
using TheForest.Utils;
using UnityEngine;

namespace SotfHouseBlueprints;

/// <summary>House Blueprints tab hosted inside the unified SotfCore F6 panel.</summary>
public static class HouseUi
{
    public const string PageId = "house";

    private static bool _registered;
    private static bool _built;
    private static SLabelOptions _stateLbl;
    private static SLabelOptions _hotkeyLbl;
    private static SBgButtonOptions _toggleBtn;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        Core.AddPage(
            PageId,
            "Nhà gỗ",
            Build,
            onOpen: Refresh,
            onTickOpen: Refresh,
            order: 30);
    }

    private static void Build(SContainerOptions root)
    {
        if (_built) return;
        _built = true;

        root.Add(CoreUi.Label(
            $"<b>Trợ lý thiết kế nhà gỗ</b>  <size=13><color=#8ea0b8>v{SotfHouseBlueprintsMod.Version}  ·  khối gốc của game</color></size>",
            18, Color.white, 26));

        _stateLbl = CoreUi.Label("Trạng thái: Đang tắt", 14, Color.white, 22);
        _hotkeyLbl = CoreUi.Label("", 13, CoreUi.TextMuted, 20);
        root.Add(CoreUi.Card(56, _stateLbl, _hotkeyLbl));

        _toggleBtn = CoreUi.Button("Bật công cụ kéo sàn / tầng (đóng bảng)", CoreUi.Green, OnToggleClicked, 42, fontSize: 15);
        root.Add(CoreUi.Row(42, _toggleBtn));

        root.Add(CoreUi.Section("CÁCH DÙNG NHANH"));
        root.Add(CoreUi.Card(188,
            CoreUi.Label("1. <b>Kéo sàn:</b> nhìn xuống đất, chuột trái chọn góc thứ nhất, nhìn sang góc đối diện (tối đa 8×8 ô) rồi chuột trái để đặt.", 13, Color.white, 42),
            CoreUi.Label("2. <b>Lên tầng:</b> bấm chuột giữa để đổi chế độ, nhìn vào hoặc đứng lên sàn đã xây xong (từ 3×2 ô), chuột trái để đặt.", 13, Color.white, 42),
            CoreUi.Label("3. Phím Q / R xoay góc trước khi chọn góc đầu. Chuột phải hủy góc đang kéo hoặc thoát công cụ.", 13, CoreUi.TextMuted, 34),
            CoreUi.Label("4. Dùng khối gỗ gốc của game nên khi xây xong, gỡ mod nhà vẫn giữ nguyên vẹn trong save.", 13, CoreUi.TextGood, 34)));

        Refresh();
    }

    private static void OnToggleClicked()
    {
        if (!LocalPlayer.IsInWorld)
        {
            Core.SetStatus("Vào trong thế giới game rồi mới bật được công cụ thiết kế nhà.");
            return;
        }

        if (Designer.Active)
        {
            Designer.Stop();
            Refresh();
        }
        else if (Core.BlockReason("SotfHouseBlueprints") is { } reason)
        {
            Core.SetStatus(reason);
        }
        else
        {
            Core.CloseMenu();
            Designer.Start();
        }
    }

    public static void Refresh()
    {
        if (!_built) return;
        string key = SotfHouseBlueprintsMod.DesignerHotkey?.KeyLabel ?? "F11";
        _hotkeyLbl.Text($"Phím tắt nhanh: {key} (đổi được ở mục Phím & Bản mod)");

        if (Designer.Active)
        {
            _stateLbl.Text("Trạng thái: <color=#75dc94>Đang bật công cụ kéo bản vẽ</color>");
            _toggleBtn.Text("Tắt công cụ thiết kế nhà");
            CoreUi.Paint(_toggleBtn, CoreUi.Red);
        }
        else
        {
            _stateLbl.Text("Trạng thái: Đang tắt");
            _toggleBtn.Text($"Bật công cụ kéo sàn / tầng ({key})");
            CoreUi.Paint(_toggleBtn, CoreUi.Green);
        }
    }
}
