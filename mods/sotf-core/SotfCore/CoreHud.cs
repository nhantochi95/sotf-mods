using SonsSdk;
using SUI;
using TMPro;
using UnityEngine;
using static SUI.SUI;

namespace SotfCore;

/// <summary>
/// The one [key] prompt and the one short notice shared by every mod, so they look alike and never overlap.
/// Labels are only touched when the text changes.
/// </summary>
public static class CoreHud
{
    private static readonly Color PillBg = new(0.05f, 0.06f, 0.09f, 0.92f);

    private static SPanelOptions? _prompt, _toast;
    private static SLabelOptions? _promptLbl, _toastLbl;
    private static string _promptOwner = "";
    private static string _promptText = "";
    private static float _toastUntil;

    /// <summary>Shows a prompt for this owner; null or "" removes it, but never the prompt of another mod.</summary>
    public static void SetPrompt(string owner, string? text)
    {
        text ??= "";
        if (text.Length == 0)
        {
            if (_promptOwner != owner || _promptText.Length == 0) return;
            _promptText = "";
            _promptOwner = "";
            _prompt?.Active(false);
            return;
        }
        if (_promptOwner == owner && _promptText == text) return;
        EnsureCreated();
        if (_prompt == null) return;
        bool wasHidden = _promptText.Length == 0;
        _promptOwner = owner;
        _promptText = text;
        _promptLbl!.Text(text);
        if (wasHidden) _prompt.Active(true);
    }

    public static void Toast(string text, float seconds = 3.2f)
    {
        EnsureCreated();
        if (_toast == null) return;
        _toastLbl!.Text(text);
        _toast.Active(true);
        _toastUntil = Time.unscaledTime + seconds;
    }

    internal static void Tick()
    {
        if (_toastUntil <= 0f || Time.unscaledTime < _toastUntil) return;
        _toastUntil = 0f;
        _toast?.Active(false);
    }

    internal static void Clear()
    {
        _promptText = "";
        _promptOwner = "";
        _toastUntil = 0f;
        _prompt?.Active(false);
        _toast?.Active(false);
    }

    private static void EnsureCreated()
    {
        if (_prompt != null || CoreNet.IsDedicatedServer || SUIViewport == null) return;
        (_prompt, _promptLbl) = Pill("SotfCore.Prompt", 150, 120, 44);
        (_toast, _toastLbl) = Pill("SotfCore.Toast", 160, 172, 44);
    }

    private static (SPanelOptions, SLabelOptions) Pill(string id, int sorting, float y, float height)
    {
        var panel = (SPanelOptions)RegisterNewPanel(id, enableInput: false)
            .OverrideSorting(sorting)
            .Anchor(AnchorType.BottomCenter)
            .Pivot(0.5f, 0f)
            .Position(0, y)
            .Size(820, height)
            .Background(PillBg, EBackground.Round8)
            .Vertical(0)
            .LayoutChildAlignment(TextAnchor.MiddleCenter)
            .Padding(16, 16, 6, 6)
            .ChildControl(width: true, height: true)
            .ChildExpand(width: true, height: true);
        var label = SLabel.Text("").FontSize(16).FontColor(Color.white).Alignment(TextAlignmentOptions.Center).MWidth(0).PWidth(0);
        panel.Add(label);
        panel.Active(false);
        return (panel, label);
    }
}
