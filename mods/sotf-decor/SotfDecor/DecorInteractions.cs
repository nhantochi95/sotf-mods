using Il2CppInterop.Runtime.InteropTypes.Arrays;
using RedLoader;
using Sons.Crafting.Structures;
using Sons.Gui;
using Sons.Items.Core;
using SonsSdk;
using SotfCore;
using SUI;
using TheForest.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using static SUI.SUI;

namespace SotfDecor;

/// <summary>
/// Handles all runtime interactive behaviors for SotfDecor v0.2.0:
/// - Twinkling bulbs & per-object light toggle (E on trees/lantern/candles, R on string lights)
/// - 2-point sagging String Lights stretching (E to pick 2nd point up to 25 m, Esc to cancel)
/// - Interactive Gift Box (E holding item to wrap inside; E with empty hand to open & receive)
/// - Vietnamese Greeting Sign SUI editor (E opens UTF-8 editor + quick Noel presets)
/// - Periodic low-cost sync of newly constructed/loaded structures to saved world state
/// </summary>
public static class DecorInteractions
{
    private const string HudOwner = "decor";
    private const float RaycastIntervalSec = 0.12f;
    private const float MaxInteractDistance = 3.6f;
    private const float MaxStringLength = 25.0f;
    private const float MinStringLength = 0.5f;

    private static readonly HashSet<int> VitalOrUnstorableIds = new()
    {
        ItemTools.Identifiers.BlueprintBook,
        ItemTools.Identifiers.GPSTracker,
        ItemTools.Identifiers.PlasmaLighter,
        ItemTools.Identifiers.WalkieTalkie,
        ItemTools.Identifiers.TutorialBook,
    };

    // UI elements
    private static SPanelOptions? _signPanel;
    private static STextboxOptions? _signTextbox;
    private static string _signDraft = DecorStateStore.DefaultSignText;
    private static ScrewStructure? _editingSign;
    private static bool _signEditorOpen;

    // Aiming & interaction state
    private static float _nextRayTime;
    private static bool _needsFullVisualSync;
    private static ScrewStructure? _lookedStructure;
    private static DecorItemDef? _lookedDef;
    private static ScrewStructure? _stretchingString;
    private static Vector3 _stretchCandidateWorld;
    private static bool _stretchCandidateValid;
    private static float _stretchCandidateDist;
    private static string _prompt = "";

    private static readonly HashSet<int> SyncedInstanceIds = new();

    public static bool IsSignEditorOpen => _signEditorOpen;

    public static void MarkNeedsVisualSync()
    {
        _needsFullVisualSync = true;
        SyncedInstanceIds.Clear();
    }

    public static void ResetOnTitle()
    {
        CloseSignEditor();
        _stretchingString = null;
        _lookedStructure = null;
        _lookedDef = null;
        SyncedInstanceIds.Clear();
        _needsFullVisualSync = false;
        CoreHud.SetPrompt(HudOwner, null);
    }

    private static void EnsureSignEditorCreated()
    {
        if (_signPanel != null) return;

        // Sign editor modal (uses SotfCore safe panel to avoid RedLoader 0.8.6 InputActionMapState lock bug)
        var panel = (SPanelOptions)CoreUi.CreateSafePanel("SotfDecor.SignEditor", enableInput: true)
            .OverrideSorting(220)
            .Anchor(AnchorType.MiddleCenter)
            .Pivot(0.5f, 0.5f)
            .Size(600, 310)
            .Background(CoreUi.PanelBg, EBackground.Round10)
            .Vertical(10)
            .Padding(22, 22, 18, 18)
            .ChildControl(width: true, height: false)
            .ChildExpand(width: true, height: false);

        panel.Add(CoreUi.Label("<b>Biển chữ Noel</b>  <size=13><color=#8ea0b8>Gõ lời chúc tiếng Việt có dấu</color></size>", 18, Color.white, 30));

        _signTextbox = STextbox.Text("Lời chúc")
            .HideLabel(true)
            .Placeholder("Nhập lời chúc (tối đa 120 ký tự)...")
            .Value(DecorStateStore.DefaultSignText)
            .Size(height: 44)
            .Notify((Action<string>)(val => _signDraft = val ?? ""));
        panel.Add(_signTextbox);

        panel.Add(CoreUi.Section("MẪU NHANH"));
        panel.Add(PresetRow("Chúc Mừng Giáng Sinh!", "Merry Christmas!"));
        panel.Add(PresetRow("Giáng Sinh An Lành!", "Nhà Có Quà Noel!"));

        panel.Add(CoreUi.Row(42,
            CoreUi.Button("Lưu lời chúc", CoreUi.Green, ConfirmSignEditor, 42),
            CoreUi.Button("Đóng (Esc)", CoreUi.Red, CloseSignEditor, 42)));

        panel.Active(false);
        _signPanel = panel;
    }

    private static SContainerOptions PresetRow(params string[] texts)
        => CoreUi.Row(36, texts.Select(t => (SUiElement)CoreUi.Button(t, CoreUi.Neutral, () => ApplySignPreset(t), 36)).ToArray());

    public static void OnUpdate()
    {
        if (!LocalPlayer.IsInWorld)
        {
            CoreHud.SetPrompt(HudOwner, null);
            return;
        }

        float now = Time.unscaledTime;

        // Shared twinkling animation (updates 4 shared materials at 2 Hz)
        DecorMaterials.TickTwinkle(now);

        DecorNetSync.Instance.TickGift(now);

        if (_needsFullVisualSync)
        {
            _needsFullVisualSync = false;
            SyncWorldStructures(forceAll: true);
        }

        var kb = Keyboard.current;
        if (_signEditorOpen)
        {
            CoreHud.SetPrompt(HudOwner, null);
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                CloseSignEditor();
            return;
        }

        if (IsGameplayInputBlocked())
        {
            CoreHud.SetPrompt(HudOwner, null);
            return;
        }

        // String-light 2nd-endpoint aiming mode
        if (_stretchingString != null)
        {
            if (_stretchingString.gameObject == null)
            {
                _stretchingString = null;
                CoreHud.SetPrompt(HudOwner, null);
                return;
            }

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                _stretchingString = null;
                CoreHud.Toast("Đã hủy kéo dây đèn.");
                CoreHud.SetPrompt(HudOwner, null);
                return;
            }

            if (kb != null && kb.backspaceKey.wasPressedThisFrame)
            {
                var pos = _stretchingString.transform.position;
                DecorNetSync.Instance.RequestSetStringEnd(DecorCatalog.StringLightsId, pos, false, Vector3.zero);
                _stretchingString = null;
                CoreHud.Toast("Đã thu dây đèn về dạng mặc định.");
                CoreHud.SetPrompt(HudOwner, null);
                return;
            }

            if (now >= _nextRayTime)
            {
                _nextRayTime = now + 0.06f;
                UpdateStretchAim();
                CoreHud.SetPrompt(HudOwner, _stretchCandidateValid
                    ? $"<b>[E]</b> Chốt dây đèn ({_stretchCandidateDist:0.1} m)   |   <b>[Backspace]</b> Thu về   |   <b>[Esc]</b> Hủy"
                    : "Ngắm tường, cột hoặc cây (0,5–25 m) để treo đầu thứ 2   |   <b>[Backspace]</b> Thu về   |   <b>[Esc]</b> Hủy");
            }

            if (kb != null && kb.eKey.wasPressedThisFrame && _stretchCandidateValid)
            {
                var anchorPos = _stretchingString.transform.position;
                DecorNetSync.Instance.RequestSetStringEnd(DecorCatalog.StringLightsId, anchorPos, true, _stretchCandidateWorld);
                CoreHud.Toast($"Đã giăng dây đèn Noel ({_stretchCandidateDist:0.1} m)!");
                _stretchingString = null;
                CoreHud.SetPrompt(HudOwner, null);
            }
            return;
        }

        // Throttled look-at raycast for built SotfDecor structures
        if (now >= _nextRayTime)
        {
            _nextRayTime = now + RaycastIntervalSec;
            UpdateLookedTarget();
            _prompt = _lookedStructure != null && _lookedDef != null ? BuildPromptText(_lookedStructure, _lookedDef) : "";
        }

        if (_lookedStructure == null || _lookedDef == null)
        {
            CoreHud.SetPrompt(HudOwner, null);
            return;
        }

        CoreHud.SetPrompt(HudOwner, _prompt);

        if (kb == null) return;

        bool use = kb.eKey.wasPressedThisFrame;
        bool light = !use && _lookedDef.Interaction == DecorInteractionKind.StringLight && kb.rKey.wasPressedThisFrame;
        if (!use && !light) return;
        _nextRayTime = 0f; // refresh the prompt right after the action
        if (!Core.AllowOrTell("SotfDecor")) return;
        if (use) HandlePrimaryInteract(_lookedStructure, _lookedDef);
        else ToggleLight(_lookedStructure, _lookedDef);
    }

    private static bool IsGameplayInputBlocked()
    {
        try
        {
            if (PauseMenu.IsActive) return true;
            if (LocalPlayer.IsInInventory || LocalPlayer.IsInMidAction) return true;
            if (Cursor.visible && Cursor.lockState == CursorLockMode.None) return true;
        }
        catch { }
        return false;
    }

    private static void UpdateLookedTarget()
    {
        _lookedStructure = null;
        _lookedDef = null;
        if (SyncedInstanceIds.Count == 0) return; // nothing of this mod in the world

        var cam = LocalPlayer.MainCam;
        if (cam == null) return;

        // Zero-allocation single raycast instead of RaycastAll
        var ray = new Ray(cam.transform.position, cam.transform.forward);
        if (!Physics.Raycast(ray, out var hit, MaxInteractDistance, ~0, QueryTriggerInteraction.Ignore))
            return;

        var col = hit.collider;
        if (col == null) return;
        var ss = col.GetComponentInParent<ScrewStructure>();
        if (ss == null || ss._recipe == null) return;
        if (ss.GetComponentInParent<StructureCraftingNode>() != null) return;
        if (!DecorCatalog.TryGet(ss._recipe._id, out var def)) return;
        if (def.Interaction is DecorInteractionKind.None or DecorInteractionKind.SledSeat) return;

        _lookedStructure = ss;
        _lookedDef = def;
    }

    private static void UpdateStretchAim()
    {
        _stretchCandidateValid = false;
        _stretchCandidateDist = 0f;
        var cam = LocalPlayer.MainCam;
        if (cam == null || _stretchingString == null) return;

        var anchorWorld = _stretchingString.transform.TransformPoint(DecorStringLightRenderer.HookLocalPos);
        var ray = new Ray(cam.transform.position, cam.transform.forward);
        if (DecorPlacementPatch.TryFindBestSurfaceHit(ray, _stretchingString.transform, MaxStringLength + 2f, out var hit, minDist: 0.35f))
        {
            float dist = Vector3.Distance(anchorWorld, hit.point);
            if (dist >= MinStringLength && dist <= MaxStringLength)
            {
                _stretchCandidateWorld = hit.point + hit.normal * 0.04f;
                _stretchCandidateDist = dist;
                _stretchCandidateValid = true;
            }
        }
    }

    private static string BuildPromptText(ScrewStructure ss, DecorItemDef def)
    {
        var pos = ss.transform.position;
        return def.Interaction switch
        {
            DecorInteractionKind.ToggleLight =>
                DecorStateStore.Instance.GetLightOn(def.RecipeId, pos)
                    ? $"<b>[E]</b> Tắt đèn {def.DisplayName}"
                    : $"<b>[E]</b> Bật đèn {def.DisplayName}",

            DecorInteractionKind.StringLight =>
                DecorStateStore.Instance.GetLightOn(def.RecipeId, pos)
                    ? "<b>[E]</b> Kéo dây đèn tới điểm thứ 2   |   <b>[R]</b> Tắt đèn"
                    : "<b>[E]</b> Kéo dây đèn tới điểm thứ 2   |   <b>[R]</b> Bật đèn",

            DecorInteractionKind.GiftBox => BuildGiftPrompt(pos),

            DecorInteractionKind.GreetingSign =>
                $"<b>[E]</b> Sửa lời chúc {def.DisplayName}",

            _ => ""
        };
    }

    private static string BuildGiftPrompt(Vector3 pos)
    {
        int stored = DecorStateStore.Instance.GetGiftItemId(DecorCatalog.GiftBoxId, pos);
        if (stored > 0)
            return "<b>[E]</b> Mở Hộp quà (bên trong có 1 món quà!)";

        if (TryGetHeldStorableItem(out int heldId, out string heldName))
            return $"<b>[E]</b> Bỏ \"{heldName}\" vào Hộp quà";

        return "Hộp quà trống — cầm 1 món trên tay rồi bấm <b>[E]</b> để gói quà";
    }

    private static void HandlePrimaryInteract(ScrewStructure ss, DecorItemDef def)
    {
        var pos = ss.transform.position;
        switch (def.Interaction)
        {
            case DecorInteractionKind.ToggleLight:
                ToggleLight(ss, def);
                break;

            case DecorInteractionKind.StringLight:
                _stretchingString = ss;
                _stretchCandidateValid = false;
                break;

            case DecorInteractionKind.GiftBox:
                HandleGiftBoxInteract(ss);
                break;

            case DecorInteractionKind.GreetingSign:
                OpenSignEditor(ss);
                break;
        }
    }

    private static void ToggleLight(ScrewStructure ss, DecorItemDef def)
    {
        var pos = ss.transform.position;
        bool nextOn = !DecorStateStore.Instance.GetLightOn(def.RecipeId, pos);
        DecorNetSync.Instance.RequestToggleLight(def.RecipeId, pos, nextOn);
    }

    private static void HandleGiftBoxInteract(ScrewStructure ss)
    {
        if (DecorNetSync.Instance.IsGiftPending) return;
        var pos = ss.transform.position;
        int stored = DecorStateStore.Instance.GetGiftItemId(DecorCatalog.GiftBoxId, pos);

        if (stored > 0)
        {
            int granted = DecorNetSync.Instance.RequestGiftTakeLocalOrNet(DecorCatalog.GiftBoxId, pos);
            if (granted > 0)
                GiveGrantedGiftItem(granted);
            return;
        }

        if (!TryGetHeldStorableItem(out int heldId, out string heldName))
        {
            CoreHud.Toast("Cầm một món đồ hợp lệ trên tay phải rồi bấm [E] để bỏ vào hộp quà.");
            return;
        }

        var inv = LocalPlayer.Inventory;
        if (inv == null) return;
        bool removed = inv.RemoveItem(heldId, 1, false, true, false, null, true);
        if (!removed)
        {
            CoreHud.Toast("Không thể bỏ món đồ này vào hộp quà.");
            return;
        }

        if (!DecorNetSync.Instance.RequestGiftPut(DecorCatalog.GiftBoxId, pos, heldId))
        {
            // Rollback if box already became occupied
            inv.AddItem(heldId, 1, true, false, null);
            CoreHud.Toast("Hộp quà đã có đồ bên trong!");
            return;
        }

        if (!DecorNetSync.Instance.IsGiftPending) TellGiftWrapped(heldId); // a client waits for the host's answer
    }

    internal static void TellGiftWrapped(int itemId) => CoreHud.Toast($"Đã gói \"{GetItemFriendlyName(itemId)}\" vào Hộp quà!");

    internal static void ReturnGiftItem(int itemId, string why)
    {
        GiveOrDrop(itemId);
        CoreHud.Toast($"{why}. Đã trả lại {GetItemFriendlyName(itemId)}.");
    }

    internal static void GiveGrantedGiftItem(int itemId)
    {
        string name = GetItemFriendlyName(itemId);
        CoreHud.Toast(GiveOrDrop(itemId)
            ? $"Bạn mở quà nhận được: {name}!"
            : $"Túi đầy, món quà \"{name}\" rơi ngay trước mặt bạn.");
    }

    /// <summary>True when it went into the inventory, false when it was dropped in front of the player.</summary>
    private static bool GiveOrDrop(int itemId)
    {
        var inv = LocalPlayer.Inventory;
        if (inv != null && inv.HasRoomFor(itemId, 1) && inv.AddItem(itemId, 1, false, false, null)) return true;

        // Inventory full -> drop pickup right in front of the player so nothing is ever lost
        try
        {
            var runner = (MonoBehaviour?)StructureCraftingSystem._instance ?? ScrewStructureManager._instance;
            if (runner != null)
            {
                var list = new Il2CppSystem.Collections.Generic.List<int>();
                list.Add(itemId);
                Vector3 dropPos = LocalPlayer.Transform != null
                    ? LocalPlayer.Transform.position + LocalPlayer.Transform.forward * 0.8f + Vector3.up * 0.7f
                    : Vector3.zero;
                runner.StartCoroutine(ScrewStructureDestruction.SpawnItemsWorker(
                    list.Cast<Il2CppSystem.Collections.Generic.IEnumerable<int>>(),
                    dropPos,
                    Quaternion.identity));
            }
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfDecor] Failed dropping gift item {itemId}: {ex}");
        }
        return false;
    }

    private static bool TryGetHeldStorableItem(out int itemId, out string itemName)
    {
        itemId = 0;
        itemName = "";
        try
        {
            var inv = LocalPlayer.Inventory;
            var held = inv?.RightHandItem;
            if (held == null) return false;
            int id = held._itemID;
            if (id <= 0 || VitalOrUnstorableIds.Contains(id)) return false;

            if (inv!.VitalItemsThatCantBeLost != null)
            {
                for (int i = 0; i < inv.VitalItemsThatCantBeLost.Count; i++)
                    if (inv.VitalItemsThatCantBeLost[i] == id) return false;
            }

            if (!ItemDatabaseManager.TryFindItemById(id, out var data) || data == null)
                return false;
            if (data._pickupPrefab == null && ItemTools.GetPickupPrefab(id) == null)
                return false;

            itemId = id;
            itemName = GetItemFriendlyName(id);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string GetItemFriendlyName(int itemId)
    {
        try
        {
            if (ItemDatabaseManager.TryFindItemById(itemId, out var data) && data != null && !string.IsNullOrWhiteSpace(data._name))
                return data._name;
        }
        catch { }
        return $"Vật phẩm #{itemId}";
    }

    private static void OpenSignEditor(ScrewStructure ss)
    {
        EnsureSignEditorCreated();
        if (_signPanel == null || _signTextbox == null) return;
        _editingSign = ss;
        _signDraft = DecorStateStore.Instance.GetSignText(DecorCatalog.GreetingSignId, ss.transform.position);
        _signTextbox.Value(_signDraft);
        if (!_signEditorOpen) Core.SetModalOpen(true);
        _signEditorOpen = true;
        _signPanel.Active(true);
    }

    private static void ApplySignPreset(string preset)
    {
        _signDraft = preset;
        _signTextbox?.Value(preset);
    }

    private static void ConfirmSignEditor()
    {
        if (_editingSign != null && _editingSign.gameObject != null)
        {
            string clean = DecorStateStore.SanitizeSignText(_signDraft);
            DecorNetSync.Instance.RequestSetSignText(DecorCatalog.GreetingSignId, _editingSign.transform.position, clean);
            CoreHud.Toast($"Đã cập nhật biển chữ: \"{clean}\"");
        }
        CloseSignEditor();
    }

    private static void CloseSignEditor()
    {
        if (_signEditorOpen) Core.SetModalOpen(false);
        _signEditorOpen = false;
        _editingSign = null;
        _signPanel?.Active(false);
    }

    public static int CountBuiltDecorInWorld()
    {
        try
        {
            var mgr = ScrewStructureManager._instance;
            if (mgr == null || mgr._structures == null) return 0;
            int count = 0;
            var list = mgr._structures;
            for (int i = 0; i < list.Count; i++)
            {
                var ss = list[i]?.TryCast<ScrewStructure>();
                if (ss != null && ss._recipe != null && DecorCatalog.TryGet(ss._recipe._id, out _))
                    count++;
            }
            return count;
        }
        catch { return 0; }
    }

    // ---- Visual State Application (also callable by test harness via reflection) ----

    public static void OnStructureRegistered(ScrewStructure ss)
    {
        if (ss == null || ss._recipe == null) return;
        if (!DecorCatalog.TryGet(ss._recipe._id, out var def)) return;
        SyncedInstanceIds.Add(ss.gameObject.GetInstanceID());
        ApplyStateToStructure(ss, def);
    }

    public static void SyncWorldStructures(bool forceAll)
    {
        try
        {
            var list = ScrewStructureManager._instance?._structures;
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var ss = list[i]?.TryCast<ScrewStructure>();
                if (ss == null || ss._recipe == null) continue;
                if (!DecorCatalog.TryGet(ss._recipe._id, out var def)) continue;
                int iid = ss.gameObject.GetInstanceID();
                if (!SyncedInstanceIds.Add(iid) && !forceAll) continue;
                ApplyStateToStructure(ss, def);
            }
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfDecor] SyncWorldStructures warning: {ex.Message}");
        }
    }

    /// <summary>The host only accepts requests about decor that really stands there.</summary>
    internal static bool IsBuiltAt(int recipeId, Vector3 worldPos)
    {
        var list = ScrewStructureManager._instance?._structures;
        if (list == null) return false;
        for (int i = 0; i < list.Count; i++)
        {
            var ss = list[i]?.TryCast<ScrewStructure>();
            if (ss != null && ss._recipe != null && ss._recipe._id == recipeId
                && (ss.transform.position - worldPos).sqrMagnitude <= 0.35f * 0.35f) return true;
        }
        return false;
    }

    public static void ApplyStateToNearby(int recipeId, Vector3 worldPos)
    {
        if (!DecorCatalog.TryGet(recipeId, out var def)) return;
        try
        {
            var list = ScrewStructureManager._instance?._structures;
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var ss = list[i]?.TryCast<ScrewStructure>();
                if (ss == null || ss._recipe == null || ss._recipe._id != recipeId) continue;
                if ((ss.transform.position - worldPos).sqrMagnitude <= 0.35f * 0.35f)
                {
                    SyncedInstanceIds.Add(ss.gameObject.GetInstanceID());
                    ApplyStateToStructure(ss, def);
                }
            }
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfDecor] ApplyStateToNearby warning: {ex.Message}");
        }
    }

    public static void ApplyStateToStructure(ScrewStructure ss, DecorItemDef def)
    {
        if (ss == null) return;
        var pos = ss.transform.position;

        if (def.Interaction == DecorInteractionKind.ToggleLight || def.Interaction == DecorInteractionKind.StringLight)
        {
            bool on = DecorStateStore.Instance.GetLightOn(def.RecipeId, pos);
            ApplyLightVisuals(ss.transform, on);

            if (def.Interaction == DecorInteractionKind.StringLight)
            {
                bool hasEnd = DecorStateStore.Instance.TryGetStringEnd(def.RecipeId, pos, out var endWorld);
                DecorStringLightRenderer.Apply(ss.transform, hasEnd, endWorld, on);
            }
            else if (def.RecipeId == DecorCatalog.LanternId)
            {
                EnsureLanternMountBracket(ss.transform);
            }
        }
        else if (def.Interaction == DecorInteractionKind.GiftBox)
        {
            int stored = DecorStateStore.Instance.GetGiftItemId(def.RecipeId, pos);
            UpdateGiftIndicator(ss.transform, stored > 0);
        }
        else if (def.Interaction == DecorInteractionKind.GreetingSign)
        {
            string text = DecorStateStore.Instance.GetSignText(def.RecipeId, pos);
            DecorSignDisplay.AttachOrUpdate(ss.transform, text);
        }
    }

    private static void ApplyLightVisuals(Transform root, bool on)
    {
        var lightTr = root.Find("SotfDecor_DecorLight");
        if (lightTr != null)
            lightTr.gameObject.SetActive(on);

        // Swap glowing submesh materials between lit glow and unlit-off glass without allocating new materials
        var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        if (renderers == null) return;
        for (int r = 0; r < renderers.Count; r++)
        {
            var mr = renderers[r];
            if (mr == null) continue;
            var mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0) continue;
            bool changed = false;
            var updated = new Material[mats.Length];
            for (int m = 0; m < mats.Length; m++)
            {
                var cur = mats[m];
                if (DecorMaterials.IsLightMaterial(cur, out string key))
                {
                    var target = DecorMaterials.GetLightVariant(key, on);
                    if (target != cur) changed = true;
                    updated[m] = target;
                }
                else
                {
                    updated[m] = cur;
                }
            }
            if (changed)
                mr.sharedMaterials = new Il2CppReferenceArray<Material>(updated);
        }
    }

    private static void UpdateGiftIndicator(Transform giftRoot, bool hasGift)
    {
        const string badgeName = "SotfDecor_GiftSparkle";
        var existing = giftRoot.Find(badgeName);
        if (!hasGift)
        {
            if (existing != null) existing.gameObject.SetActive(false);
            return;
        }
        if (existing != null)
        {
            existing.gameObject.SetActive(true);
            return;
        }
        // Subtle glowing golden star gem perched on the bow to show a gift is wrapped inside
        var go = new GameObject(badgeName);
        go.transform.SetParent(giftRoot, false);
        go.transform.localPosition = new Vector3(0f, 0.56f, 0f);
        var b = new MultiMeshBuilder();
        b.Star(DecorMaterials.Get("glow_star"), Vector3.zero, 0.042f, 0.018f, 0.010f);
        var (mesh, mats) = b.ToMesh("GiftBadge");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new Il2CppReferenceArray<Material>(mats);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>
    /// Attaches a handcrafted wrought-iron wall-mount scroll bracket when a built Lantern hangs against
    /// a tree trunk/wall/fireplace, or a ceiling rosette hook when suspended beneath a ceiling/overhang.
    /// Hidden automatically when the Lantern stands flat on a table, rug, floor, or ground.
    /// </summary>
    private static void EnsureLanternMountBracket(Transform lanternRoot)
    {
        const string wallBracketName = "SotfDecor_WallBracket";
        const string ceilHookName = "SotfDecor_CeilingHook";

        var oldWall = lanternRoot.Find(wallBracketName);
        var oldCeil = lanternRoot.Find(ceilHookName);

        // 1) Check if resting flat on a floor, table, rug, or terrain
        var downRay = new Ray(lanternRoot.TransformPoint(new Vector3(0f, 0.08f, 0f)), Vector3.down);
        if (DecorPlacementPatch.TryFindBestSurfaceHit(downRay, lanternRoot, 0.14f, out var downHit, minDist: 0.01f)
            && downHit.normal.y >= 0.55f)
        {
            if (oldWall != null) oldWall.gameObject.SetActive(false);
            if (oldCeil != null) oldCeil.gameObject.SetActive(false);
            return;
        }

        // 2) Check if hanging against a vertical surface (tree trunk, cabin log wall, fireplace, post)
        var backOrigin = lanternRoot.TransformPoint(new Vector3(0f, 0.44f, 0f));
        var backRay = new Ray(backOrigin, -lanternRoot.forward);
        if (DecorPlacementPatch.TryFindBestSurfaceHit(backRay, lanternRoot, 0.34f, out var backHit, minDist: 0.05f)
            && Mathf.Abs(backHit.normal.y) < 0.62f)
        {
            if (oldCeil != null) oldCeil.gameObject.SetActive(false);
            if (oldWall != null)
            {
                oldWall.gameObject.SetActive(true);
                return;
            }

            float wallZ = -Mathf.Clamp(backHit.distance, 0.11f, 0.24f);
            float embedZ = wallZ - 0.032f; // anchor securely into bark/logs so curved trunks never show a gap
            var iron = DecorMaterials.Get("iron_forged");
            var brass = DecorMaterials.Get("brass_antique");
            var b = new MultiMeshBuilder();

            // Forged-iron wall backplate + 2 brass mounting rivets
            b.Box(iron, new Vector3(0f, 0.455f, wallZ - 0.008f), new Vector3(0.044f, 0.22f, 0.022f));
            b.Sphere(brass, new Vector3(0f, 0.535f, wallZ + 0.004f), 0.0075f, 8, 6);
            b.Sphere(brass, new Vector3(0f, 0.375f, wallZ + 0.004f), 0.0075f, 8, 6);

            // Top horizontal forged-iron arm extending from wall out over lantern top bail ring
            b.Tube(iron, new Vector3(0f, 0.548f, embedZ), new Vector3(0f, 0.548f, 0.022f), 0.0072f, 8);
            b.Sphere(brass, new Vector3(0f, 0.548f, 0.025f), 0.0105f, 9, 7);

            // Diagonal curved-style support strut underneath the arm
            b.Tube(iron, new Vector3(0f, 0.382f, embedZ), new Vector3(0f, 0.544f, wallZ * 0.24f), 0.0055f, 8);

            // Downward iron hook stem & cradle catching the top bail handle peak (y = 0.520)
            b.Tube(iron, new Vector3(0f, 0.548f, 0f), new Vector3(0f, 0.512f, 0f), 0.0055f, 8);
            b.Sphere(brass, new Vector3(0f, 0.514f, 0f), 0.009f, 8, 6);

            var (mesh, mats) = b.ToMesh("LanternWallBracket");
            var go = new GameObject(wallBracketName);
            go.transform.SetParent(lanternRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new Il2CppReferenceArray<Material>(mats);
            return;
        }

        // 3) Check if suspended beneath a ceiling / beam / overhang
        var upOrigin = lanternRoot.TransformPoint(new Vector3(0f, 0.48f, 0f));
        var upRay = new Ray(upOrigin, Vector3.up);
        if (DecorPlacementPatch.TryFindBestSurfaceHit(upRay, lanternRoot, 0.28f, out var upHit, minDist: 0.01f)
            && upHit.normal.y <= -0.50f)
        {
            if (oldWall != null) oldWall.gameObject.SetActive(false);
            if (oldCeil != null)
            {
                oldCeil.gameObject.SetActive(true);
                return;
            }

            float ceilY = 0.48f + Mathf.Clamp(upHit.distance, 0.025f, 0.24f);
            var iron = DecorMaterials.Get("iron_forged");
            var brass = DecorMaterials.Get("brass_antique");
            var b = new MultiMeshBuilder();

            // Ceiling rosette plate + brass stem hooking into top bail handle
            b.Tube(iron, new Vector3(0f, ceilY - 0.006f, 0f), new Vector3(0f, ceilY + 0.012f, 0f), 0.032f, 0.032f, 12);
            b.Tube(iron, new Vector3(0f, 0.514f, 0f), new Vector3(0f, ceilY + 0.006f, 0f), 0.0055f, 8);
            b.Sphere(brass, new Vector3(0f, 0.516f, 0f), 0.009f, 8, 6);

            var (mesh, mats) = b.ToMesh("LanternCeilingHook");
            var go = new GameObject(ceilHookName);
            go.transform.SetParent(lanternRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new Il2CppReferenceArray<Material>(mats);
            return;
        }

        if (oldWall != null) oldWall.gameObject.SetActive(false);
        if (oldCeil != null) oldCeil.gameObject.SetActive(false);
    }
}
