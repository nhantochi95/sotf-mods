using SotfCore;
using SUI;
using UnityEngine;

namespace SotfDecor;

/// <summary>Decorations overview tab hosted inside the unified SotfCore F6 panel.</summary>
public static class DecorUi
{
    public const string PageId = "decor";

    private static bool _registered;
    private static bool _built;
    private static SLabelOptions? _summaryLbl;
    private static SLabelOptions? _syncLbl;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        Core.AddPage(
            PageId,
            "Trang trí Noel",
            Build,
            onOpen: Refresh,
            order: 40);
    }

    private static void Build(SContainerOptions root)
    {
        if (_built) return;
        _built = true;

        root.Add(CoreUi.Label(
            $"<b>Đồ trang trí Noel</b>  <size=13><color=#8ea0b8>v{DecorMod.Version}  ·  14 món Blender trong sách Blueprint (B)</color></size>",
            18, Color.white, 26));

        _summaryLbl = CoreUi.Label("", 14, Color.white, 22);
        _syncLbl = CoreUi.Label("", 13, CoreUi.TextMuted, 20);
        root.Add(CoreUi.Card(56, _summaryLbl, _syncLbl));

        root.Add(CoreUi.Section("HƯỚNG DẪN ĐẶT & TƯƠNG TÁC"));
        root.Add(CoreUi.Card(236,
            CoreUi.Label("• Mở sách blueprint (phím B) → lật tới 7 trang <b>ĐỒ NOEL 1–7</b> để đặt 14 món trang trí và bỏ nguyên liệu cùng bạn bè.", 13, Color.white, 42),
            CoreUi.Label("• <b>Đặt đa bề mặt:</b> Đèn lồng, Cụm nến, Hộp quà đặt khít trên bàn gỗ và thảm Noel; Đèn lồng tự gắn giá sắt khi treo tường / thân cây sống và tự gắn móc khi treo trần.", 13, Color.white, 56),
            CoreUi.Label("• <b>Bấm E khi nhìn vào đồ đã xây:</b> bật/tắt đèn (cây thông, đèn lồng, nến), kéo dây đèn 2 đầu (R bật/tắt), gói/mở hộp quà, gõ lời chúc tiếng Việt trên biển gỗ, ngồi xe trượt tuyết.", 13, Color.white, 58),
            CoreUi.Label("• <b>Lưu ý gỡ mod:</b> Nếu gỡ SotfDecor rồi mở & lưu save, đồ trang trí sẽ mất hẳn (công trình gốc của game không bị ảnh hưởng).", 12, CoreUi.TextWarn, 42)));

        Refresh();
    }

    public static void Refresh()
    {
        if (!_built || _summaryLbl == null || _syncLbl == null) return;
        int built = DecorInteractions.CountBuiltDecorInWorld();
        _summaryLbl.Text($"Đang có <b>{built}</b> món trang trí Noel trong thế giới (14 công thức sẵn sàng trong sách B).");
        var reason = DecorNetSync.BlockReason;
        _syncLbl.Text(reason != null ? $"Chơi chung: <color=#facc15>{reason}</color>"
            : BoltNetwork.isRunning ? "Chơi chung: <color=#66ff88>Đang đồng bộ với phòng</color>"
            : "Chơi chung: mọi người trong phòng cần cài cùng bản mod này.");
    }
}
