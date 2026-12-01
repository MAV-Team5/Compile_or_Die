using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 보스 처치 직후 띄우는 선택 창: 정상 정산([EXIT 0]) vs 무한 루프([while(true)]).
/// </summary>
public class EndlessChoiceUI : MonoBehaviour
{
    System.Action onExit;
    System.Action onEndless;
    bool decided;

    public static EndlessChoiceUI Show(float elapsed, int kills, System.Action onExit, System.Action onEndless)
    {
        var canvasGo = new GameObject("EndlessChoiceCanvas");
        Canvas modalCanvas = canvasGo.AddComponent<Canvas>();
        modalCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        modalCanvas.sortingOrder = 540;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        UiTheme theme = UiTheme.Current;
        TMP_FontAsset font = theme.mono;

        Image dim = UiFactory.CreateImage("EndlessChoiceModal", canvasGo.transform, UiTheme.Fade(TerminalUi.BgDeep, 0.90f));
        dim.raycastTarget = true;
        UiFactory.Stretch(dim.rectTransform, Vector2.zero, Vector2.one);

        EndlessChoiceUI ui = canvasGo.AddComponent<EndlessChoiceUI>();
        ui.onExit = onExit;
        ui.onEndless = onEndless;
        TimeControl.Hold(ui);

        TerminalUi.PanelParts win = TerminalUi.CreateWindow(
            "Panel",
            dim.transform,
            TerminalUi.RansomGold,
            TerminalUi.CardFace,
            withLed: true,
            ledColor: TerminalUi.NeonGreen);
        UiFactory.Place(win.Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        Vector2.zero, new Vector2(1380f, 700f));

        Transform body = win.InnerFace.transform;

        TMP_Text title = UiFactory.CreateText("Title", body, font, 52f, TerminalUi.NeonGreen, TextAlignmentOptions.Center);
        title.fontStyle = FontStyles.Bold;
        title.text = "> COMPILE SUCCEEDED — PROCESS PURGED!";
        UiFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -48f), new Vector2(1280f, 68f));

        TMP_Text sub = UiFactory.CreateText("Sub", body, font, 31f, theme.text, TextAlignmentOptions.Center);
        sub.text = $"생존 {RunResult.Format(elapsed)}  ·  처치 {kills:N0}\n완성된 빌드로 무한 루프에 도전하거나 지금 정산할 수 있습니다.";
        UiFactory.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -142f), new Vector2(1240f, 110f));

        BuildButton(body, theme, font,
                    new Vector2(-315f, -120f), TerminalUi.NeonGreen,
                    "[1]  EXIT 0 : 정상 정산",
                    "지금까지의 기록과 클리어 보상을 받고\n결과 화면으로 이동합니다.",
                    ui.ChooseExit);

        BuildButton(body, theme, font,
                    new Vector2(315f, -120f), TerminalUi.BashMagenta,
                    "[2]  while(true) : 무한 루프",
                    "체력 +30% · +1 REROLL 지급 후\n점점 강해지는 웨이브에 계속 도전합니다.\n(클리어 보상은 그대로 보장됩니다)",
                    ui.ChooseEndless);

        return ui;
    }

    static void BuildButton(Transform parent, UiTheme theme, TMP_FontAsset font, Vector2 pos, Color accent,
                            string heading, string body, UnityEngine.Events.UnityAction onClick)
    {
        TerminalUi.PanelParts win = TerminalUi.CreateWindow(
            "ChoiceBtn",
            parent,
            accent,
            TerminalUi.InsetFace,
            withLed: true,
            ledColor: accent);

        win.OuterBack.raycastTarget = true;
        UiFactory.Place(win.Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        pos, new Vector2(580f, 290f));

        Button btn = win.OuterBack.gameObject.AddComponent<Button>();
        btn.targetGraphic = win.InnerFace;
        btn.colors = theme.ButtonColors(TerminalUi.InsetFace);
        btn.onClick.AddListener(onClick);

        Transform inner = win.InnerFace.transform;

        TMP_Text h = UiFactory.CreateText("Head", inner, font, 35f, accent, TextAlignmentOptions.Center);
        h.fontStyle = FontStyles.Bold;
        h.text = heading;
        h.raycastTarget = false;
        UiFactory.Place(h.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -32f), new Vector2(540f, 52f));

        TMP_Text b = UiFactory.CreateText("Body", inner, font, 26f, theme.text, TextAlignmentOptions.Center);
        b.text = body;
        b.raycastTarget = false;
        UiFactory.Stretch(b.rectTransform, Vector2.zero, Vector2.one,
                          new Vector2(28f, 26f), new Vector2(-28f, -100f));
    }

    void Update()
    {
        if (decided) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
            ChooseExit();
        else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)
            ChooseEndless();
    }

    void ChooseExit()
    {
        if (decided) return;
        decided = true;
        TimeControl.Release(this);
        UiSound.Play(UiCue.Click);
        Destroy(gameObject);
        onExit?.Invoke();
    }

    void ChooseEndless()
    {
        if (decided) return;
        decided = true;
        TimeControl.Release(this);
        UiSound.Play(UiCue.Click);
        Destroy(gameObject);
        onEndless?.Invoke();
    }

    void OnDestroy()
    {
        TimeControl.Release(this);
    }
}
