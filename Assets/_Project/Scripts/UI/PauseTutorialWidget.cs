using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ESC 일시정지 패널(<c>PausePanel</c>) 우측 하단에 자동으로 부착되는
/// 인터랙티브 튜토리얼 ON/OFF 토글 · 다시하기 · 캐릭터 능력 요약 위젯.
/// </summary>
public class PauseTutorialWidget : MonoBehaviour
{
    Image bevelFrame;
    Image statusLed;
    TMP_Text cheatSheetText;
    TMP_Text statusNoteText;

    Button toggleBtn;
    TMP_Text toggleLabel;
    Image toggleBevel;

    Button replayBtn;
    TMP_Text replayLabel;

    float punchScale = 1f;

    public static PauseTutorialWidget AttachIfNeeded(Transform pausePanel)
    {
        if (pausePanel == null) return null;

        PauseTutorialWidget existing = pausePanel.GetComponentInChildren<PauseTutorialWidget>(true);
        if (existing != null)
        {
            existing.Refresh();
            return existing;
        }

        UiTheme theme = UiTheme.Current;
        TMP_FontAsset font = theme != null ? theme.mono : null;

        TerminalUi.PanelParts win = TerminalUi.CreateWindow(
            "PauseTutorialWidget",
            pausePanel,
            TerminalUi.TerminalCyan,
            TerminalUi.CardFace,
            withLed: true,
            ledColor: TutorialSettings.Enabled ? TerminalUi.NeonGreen : TerminalUi.RansomCrimson);

        UiFactory.Place(win.Root,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(685f, -310f), new Vector2(670f, 610f));

        Transform body = win.InnerFace.transform;

        TMP_Text title = UiFactory.CreateText("Title", body, font, 36f, TerminalUi.TerminalCyan, TextAlignmentOptions.Left);
        title.fontStyle = FontStyles.Bold;
        title.enableAutoSizing = true;
        title.fontSizeMin = 24f;
        title.fontSizeMax = 36f;
        title.raycastTarget = false;
        UiFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(28f, -22f), new Vector2(560f, 54f));
        title.text = "INTERACTIVE GUIDE";

        TMP_Text cheat = UiFactory.CreateText("CheatSheet", body, font, 25f, new Color(0.86f, 0.92f, 0.96f), TextAlignmentOptions.TopLeft);
        cheat.textWrappingMode = TextWrappingModes.Normal;
        cheat.enableAutoSizing = true;
        cheat.fontSizeMin = 18f;
        cheat.fontSizeMax = 25f;
        cheat.raycastTarget = false;
        UiFactory.Place(cheat.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -92f), new Vector2(600f, 210f));

        Button tBtn = TerminalUi.CreateButton(
            "ToggleTutorialBtn", body, font, "튜토리얼: ON", 32f,
            TerminalUi.NeonGreen, TerminalUi.InsetFace,
            null, out TMP_Text tLbl, out Image tBev);
        tLbl.enableAutoSizing = true;
        tLbl.fontSizeMin = 20f;
        tLbl.fontSizeMax = 32f;
        UiFactory.Place((RectTransform)tBtn.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 178f), new Vector2(590f, 96f));

        Button rBtn = TerminalUi.CreateButton(
            "ReplayTutorialBtn", body, font, "튜토리얼 처음부터 다시", 28f,
            TerminalUi.TerminalCyan, TerminalUi.InsetFace,
            null, out TMP_Text rLbl, out _);
        rLbl.enableAutoSizing = true;
        rLbl.fontSizeMin = 18f;
        rLbl.fontSizeMax = 28f;
        UiFactory.Place((RectTransform)rBtn.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 64f), new Vector2(590f, 84f));

        TMP_Text note = UiFactory.CreateText("Note", body, font, 22f, TerminalUi.RansomGold, TextAlignmentOptions.Center);
        note.enableAutoSizing = true;
        note.fontSizeMin = 15f;
        note.fontSizeMax = 22f;
        note.raycastTarget = false;
        UiFactory.Place(note.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 16f), new Vector2(600f, 38f));

        var widget = win.Root.gameObject.AddComponent<PauseTutorialWidget>();
        widget.bevelFrame = win.BevelFrame;
        widget.statusLed = win.StatusLed;
        widget.cheatSheetText = cheat;
        widget.statusNoteText = note;
        widget.toggleBtn = tBtn;
        widget.toggleLabel = tLbl;
        widget.toggleBevel = tBev;
        widget.replayBtn = rBtn;
        widget.replayLabel = rLbl;

        tBtn.onClick.AddListener(widget.OnClickToggle);
        rBtn.onClick.AddListener(widget.OnClickReplay);

        widget.Refresh();
        return widget;
    }

    void OnEnable()
    {
        TutorialSettings.EnabledChanged += OnSettingsChanged;
        Refresh();
    }

    void OnDisable()
    {
        TutorialSettings.EnabledChanged -= OnSettingsChanged;
    }

    void OnSettingsChanged(bool _) => Refresh();

    void Update()
    {
        if (punchScale > 1.001f)
        {
            punchScale = Mathf.Lerp(punchScale, 1f, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            if (toggleBtn != null) toggleBtn.transform.localScale = Vector3.one * punchScale;
        }
    }

    public void Refresh()
    {
        bool on = TutorialSettings.Enabled;
        Color stateCol = on ? TerminalUi.NeonGreen : TerminalUi.RansomCrimson;

        if (bevelFrame != null) bevelFrame.color = on ? TerminalUi.TerminalCyan : TerminalUi.DeepTeal;
        if (statusLed != null) statusLed.color = stateCol;
        if (toggleBevel != null) toggleBevel.color = stateCol;
        if (toggleLabel != null)
        {
            toggleLabel.text = on ? "튜토리얼: ON  (클릭해 끄기)" : "튜토리얼: OFF  (클릭해 켜기)";
            toggleLabel.color = stateCol;
        }

        if (cheatSheetText != null)
            cheatSheetText.text = BuildCharacterCheatSheet();

        if (statusNoteText != null)
            statusNoteText.text = on ? "ON" : "OFF";
    }

    void OnClickToggle()
    {
        UiSound.Play(UiCue.Click);
        punchScale = 1.12f;
        TutorialSettings.SetEnabled(!TutorialSettings.Enabled);
        Refresh();
    }

    void OnClickReplay()
    {
        UiSound.Play(UiCue.CardPick);
        punchScale = 1.12f;
        TutorialSettings.Restart();
        Refresh();
        if (statusNoteText != null)
            statusNoteText.text = "재시작 예약됨 — ESC 를 닫으면 시작!";
    }

    static string BuildCharacterCheatSheet()
    {
        return KernelOverdrive.ActiveCharacterId switch
        {
            2 => "<color=#22F0FF>[ Zsh ]</color>  대시 3회 보유 (기동 특화)\n"
               + "· 패시브: 대시 +1칸 · Shift 저스트 회피 시 치명 100%\n"
               + "· 필살기 [SPACE]: <color=#FFE14D>zsh --warp</color>\n"
               + "  적 슬로우 + 대시 쿨 0 + 대시마다 번개 연쇄",
            3 => "<color=#FF8F1F>[ CMD ]</color>  공격 범위 +15% · 받는 피해 -15%\n"
               + "· 패시브: 안정형 방어 · Shift 저스트 회피 가능\n"
               + "· 필살기 [SPACE]: <color=#FFE14D>format C: /f</color>\n"
               + "  2.6초 무적 방화벽 돔 -> 종료 시 반사 대폭발",
            _ => "<color=#FF3DDC>[ BASH ]</color>  치명타 +5% · 필살기 충전 +15%\n"
               + "· 패시브: 고속 콤보 · Shift 저스트 회피 시 치명 100%\n"
               + "· 필살기 [SPACE]: <color=#FFE14D>sudo kill -9</color>\n"
               + "  광역 충격파 + 4초 ROOT ACCESS (공속·치명 폭주)"
        };
    }
}
