using SonsSdk;
using SUI;
using TMPro;
using UnityEngine;
using static SUI.SUI;

namespace SotfCore;

/// <summary>
/// Shared SUI building blocks and the RedLoader 0.8.6 input-lock workaround for modal panels.
/// Panels use opaque linear-space backgrounds (alpha = 1) so bright outdoor scenes never bleed through.
/// </summary>
public static class CoreUi
{
    public static readonly Color PanelBg = new(0.055f, 0.065f, 0.095f, 1f);
    public static readonly Color SidebarBg = new(0.042f, 0.050f, 0.074f, 1f);
    public static readonly Color CardBg = new(0.105f, 0.125f, 0.175f, 1f);
    public static readonly Color Neutral = new(0.17f, 0.20f, 0.27f, 1f);
    public static readonly Color TabIdle = new(0.12f, 0.145f, 0.20f, 1f);
    public static readonly Color TabActive = new(0.14f, 0.41f, 0.65f, 1f);
    public static readonly Color Green = new(0.11f, 0.48f, 0.29f, 1f);
    public static readonly Color Blue = new(0.14f, 0.41f, 0.65f, 1f);
    public static readonly Color Orange = new(0.62f, 0.40f, 0.10f, 1f);
    public static readonly Color Red = new(0.58f, 0.16f, 0.16f, 1f);
    public static readonly Color TextMuted = new(0.66f, 0.72f, 0.80f, 1f);
    public static readonly Color TextWarn = new(0.98f, 0.78f, 0.32f, 1f);
    public static readonly Color TextGood = new(0.46f, 0.86f, 0.58f, 1f);

    /// <summary>
    /// Creates an SUI panel safely on RedLoader 0.8.6 without triggering the InputActionMapState(Locked) bug.
    /// RegisterNewPanel under an active SUIViewport runs InputActionMapState.OnEnable() before _applyState
    /// is changed from Locked to Menu, leaving keys permanently locked after close. Registering under an
    /// inactive temporary parent avoids premature OnEnable().
    /// </summary>
    public static SPanelOptions CreateSafePanel(string id, bool enableInput)
    {
        if (!enableInput || SUIViewport == null)
            return RegisterNewPanel(id, enableInput: enableInput);

        var holder = new GameObject($"_SotfCore_SafeHolder_{id}");
        holder.SetActive(false);
        try
        {
            var panel = RegisterNewPanel(id, holder.transform, enableInput: true);
            panel.Root.SetActive(false);
            panel.Root.transform.SetParent(SUIViewport.transform, false);
            return panel;
        }
        finally
        {
            UnityEngine.Object.Destroy(holder);
        }
    }

    public static SContainerOptions Row(float height, params SUiElement[] children)
    {
        var row = SHorizontal.Spacing(8)
            .ChildControl(width: true, height: true)
            .ChildExpand(width: false, height: false)
            .Size(height: height);
        foreach (var child in children) row.Add(child);
        return row;
    }

    public static SContainerOptions Card(float height, params SUiElement[] children)
    {
        var card = SVertical.Spacing(4)
            .Padding(12, 12, 8, 8)
            .Background(CardBg, EBackground.Round8)
            .ChildControl(width: true, height: false)
            .ChildExpand(width: true, height: false)
            .Size(height: height);
        foreach (var child in children) card.Add(child);
        return card;
    }

    public static SLabelOptions Label(string text, int size, Color color, float height)
    {
        var label = SLabel.Text(text).FontSize(size).FontColor(color).Wrap(true).MWidth(0).PWidth(0).Size(height: height);
        if (label.TextObject != null)
        {
            label.TextObject.alignment = TextAlignmentOptions.MidlineLeft;
            label.TextObject.enableWordWrapping = true;
        }
        return label;
    }

    public static SLabelOptions Section(string text) => Label($"<b>{text}</b>", 12, TextMuted, 16);

    public static SSliderOptions Slider(string label, float min, float max, float step, string format, Action<float> onChange, Func<bool>? isUpdating = null)
        => SSlider.Text(label)
            .Options(SSliderOptions.VisibilityMask.Label | SSliderOptions.VisibilityMask.Readout)
            .FontSize(14)
            .Range(min, max)
            .Step(step)
            .Format(format)
            .InputFlexWidth(2f)
            .Size(height: 32)
            .Notify((Action<float>)(v => { if (isUpdating == null || !isUpdating()) onChange(v); }));

    public static SBgButtonOptions Button(string text, Color color, Action onClick, float height, float flex = 1f, float? fixedWidth = null, int fontSize = 14)
    {
        var btn = SBgButton.Background(EBackground.Round8)
            .FontColor(Color.white)
            .FontSize(fontSize)
            .Text(text)
            .Notify(onClick);
        Paint(btn, color);
        return fixedWidth is { } w
            ? btn.MWidth(w).PWidth(w).FlexWidth(0).Size(width: w, height: height)
            : btn.MWidth(0).PWidth(0).FlexWidth(flex).Size(height: height);
    }

    public static void Paint(SBgButtonOptions btn, Color c)
        => btn.Color(c, new Color(Mathf.Min(1f, c.r * 1.28f), Mathf.Min(1f, c.g * 1.28f), Mathf.Min(1f, c.b * 1.28f), 1f));
}
