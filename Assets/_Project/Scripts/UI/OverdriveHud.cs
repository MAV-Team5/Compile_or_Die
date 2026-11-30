using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 하단 경험치바 바로 위 중앙에 표시되는 캐릭터별 고유 필살기 게이지 HUD.
/// <see cref="TerminalUi"/> 도트 터미널 창 스타일로 조립된다.
/// </summary>
public class OverdriveHud : MonoBehaviour
{
    Image bevelFrame;
    Image statusLed;
    RectTransform fillRect;
    Image fillImg;
    TMP_Text label;

    UiTheme theme;

    public static OverdriveHud Create(Transform canvasTransform, UiTheme theme, TMP_FontAsset font, float expBarHeight)
    {
        if (canvasTransform == null) return null;

        TerminalUi.PanelParts win = TerminalUi.CreateWindow(
            "OverdriveHud",
            canvasTransform,
            TerminalUi.MidGreen,
            TerminalUi.CardFace,
            withLed: true,
            ledColor: theme != null ? theme.dim : TerminalUi.DeepTeal);

        UiFactory.Place(win.Root,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, expBarHeight + 18f), new Vector2(468f, 46f));

        Transform body = win.InnerFace.transform;

        Image fill = UiFactory.CreateImage("Fill", body, UiTheme.Fade(TerminalUi.TerminalCyan, 0.78f));
        fill.sprite = TerminalUi.GetGaugeFillSprite();
        fill.type = Image.Type.Sliced;
        fill.raycastTarget = false;
        UiFactory.Stretch(fill.rectTransform, Vector2.zero, new Vector2(0f, 1f));

        TerminalUi.AddGaugeTicks((RectTransform)body, 8, new Color(0.02f, 0.04f, 0.06f, 0.65f));

        TMP_Text text = UiFactory.CreateText("Label", body, font, 26f, theme.text, TextAlignmentOptions.Center);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.fontMaterial.EnableKeyword("OUTLINE_ON");
        text.outlineWidth = 0.2f;
        text.outlineColor = new Color32(6, 10, 16, 255);
        UiFactory.Stretch((RectTransform)text.transform, Vector2.zero, Vector2.one);

        OverdriveHud hud = win.Root.gameObject.AddComponent<OverdriveHud>();
        hud.theme = theme;
        hud.bevelFrame = win.BevelFrame;
        hud.statusLed = win.StatusLed;
        hud.fillRect = fill.rectTransform;
        hud.fillImg = fill;
        hud.label = text;
        return hud;
    }

    void Update()
    {
        Color readyCol = KernelOverdrive.UltColor;

        if (KernelOverdrive.IsActive)
        {
            float dur = Mathf.Max(0.1f, KernelOverdrive.CurrentActiveDuration);
            float ratio = Mathf.Clamp01(KernelOverdrive.ActiveRemain / dur);
            fillRect.anchorMax = new Vector2(ratio, 1f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
            Color col = Color.Lerp(readyCol, TerminalUi.RansomGold, pulse);
            fillImg.color = col;
            bevelFrame.color = col;
            if (statusLed != null) statusLed.color = col;
            label.text = $"{KernelOverdrive.ActiveStateLabel}  {KernelOverdrive.ActiveRemain:0.0}s";
            label.color = Color.white;
            return;
        }

        if (KernelOverdrive.IsReady)
        {
            fillRect.anchorMax = Vector2.one;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
            Color col = Color.Lerp(readyCol, TerminalUi.RansomGold, pulse * 0.55f);
            fillImg.color = col;
            bevelFrame.color = Color.Lerp(readyCol, TerminalUi.IceHighlight, pulse * 0.45f);
            if (statusLed != null) statusLed.color = pulse > 0.5f ? TerminalUi.NeonGreen : readyCol;
            label.text = $"[SPACE] {KernelOverdrive.UltName} READY!";
            label.color = Color.white;
            return;
        }

        float charge = Mathf.Clamp01(KernelOverdrive.Charge);
        fillRect.anchorMax = new Vector2(charge, 1f);
        fillImg.color = UiTheme.Fade(readyCol, 0.58f);
        bevelFrame.color = TerminalUi.DeepTeal;
        if (statusLed != null) statusLed.color = theme != null ? theme.dim : TerminalUi.DeepTeal;
        label.text = $"{KernelOverdrive.UltName}   {Mathf.FloorToInt(charge * 100f)}%";
        label.color = theme != null ? theme.text : Color.white;
    }
}
