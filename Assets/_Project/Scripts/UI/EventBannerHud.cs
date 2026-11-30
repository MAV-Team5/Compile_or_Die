using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 상단 중앙에 잠깐 떴다 사라지는 비차단 도트 터미널 토스트 배너.
/// 시너지 해금, 필살기 충전 완료, 필드 이벤트 시작·완료를 알린다.
/// </summary>
public class EventBannerHud : MonoBehaviour
{
    static EventBannerHud current;

    CanvasGroup group;
    RectTransform rect;
    Image bevelFrame;
    Image statusLed;
    Image divider;
    TMP_Text titleText;
    TMP_Text subText;

    float remain;
    float totalDuration;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => current = null;

    public static EventBannerHud Create(Transform canvasTransform, UiTheme theme, TMP_FontAsset font)
    {
        if (canvasTransform == null) return null;

        TerminalUi.PanelParts win = TerminalUi.CreateWindow(
            "EventBannerHud",
            canvasTransform,
            TerminalUi.TerminalCyan,
            TerminalUi.CardFace,
            withLed: true,
            ledColor: TerminalUi.NeonGreen);

        UiFactory.Place(win.Root,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -352f), new Vector2(1560f, 230f));

        Transform body = win.InnerFace.transform;

        TMP_Text title = UiFactory.CreateText("Title", body, font, 66f, TerminalUi.TerminalCyan, TextAlignmentOptions.Center);
        title.fontStyle = FontStyles.Bold;
        title.enableAutoSizing = true;
        title.fontSizeMin = 42f;
        title.fontSizeMax = 66f;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.raycastTarget = false;
        UiFactory.Place((RectTransform)title.transform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -22f), new Vector2(1460f, 78f));

        Image div = UiFactory.CreateImage("Divider", body, UiTheme.Fade(TerminalUi.TerminalCyan, 0.45f));
        div.sprite = TerminalUi.GetPixelSprite();
        div.raycastTarget = false;
        UiFactory.Place(div.rectTransform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -108f), new Vector2(1400f, 4f));

        TMP_Text sub = UiFactory.CreateText("Sub", body, font, 46f, theme.text, TextAlignmentOptions.Center);
        sub.enableAutoSizing = true;
        sub.fontSizeMin = 30f;
        sub.fontSizeMax = 46f;
        sub.textWrappingMode = TextWrappingModes.Normal;
        sub.raycastTarget = false;
        UiFactory.Place((RectTransform)sub.transform,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 22f), new Vector2(1460f, 86f));

        EventBannerHud hud = win.Root.gameObject.AddComponent<EventBannerHud>();
        hud.rect = win.Root;
        hud.bevelFrame = win.BevelFrame;
        hud.statusLed = win.StatusLed;
        hud.divider = div;
        hud.titleText = title;
        hud.subText = sub;

        hud.group = win.Root.gameObject.AddComponent<CanvasGroup>();
        hud.group.alpha = 0f;
        hud.group.interactable = false;
        hud.group.blocksRaycasts = false;

        current = hud;
        return hud;
    }

    public static void Show(string title, string subtitle, Color accent, float duration = 3.2f)
    {
        if (current == null) return;

        current.titleText.text = title;
        current.titleText.color = accent;
        current.subText.text = subtitle ?? "";
        current.bevelFrame.color = accent;
        if (current.statusLed != null) current.statusLed.color = accent;
        if (current.divider != null) current.divider.color = UiTheme.Fade(accent, 0.45f);
        current.totalDuration = Mathf.Max(0.6f, duration);
        current.remain = current.totalDuration;
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    void Update()
    {
        if (remain <= 0f)
        {
            if (group.alpha > 0f) group.alpha = 0f;
            return;
        }

        remain -= Time.unscaledDeltaTime;
        float elapsed = totalDuration - Mathf.Max(0f, remain);
        float fadeIn = Mathf.Clamp01(elapsed / 0.20f);
        float fadeOut = Mathf.Clamp01(remain / 0.35f);
        group.alpha = Mathf.Min(fadeIn, fadeOut);

        float y = Mathf.Lerp(-318f, -352f, fadeIn);
        rect.anchoredPosition = new Vector2(0f, y);
    }
}
