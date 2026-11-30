using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 로비 및 스테이지 선택 화면에 MainB의 보더리스 4K 터미널 타이포그래피 스타일로 자연스럽게 융화되는 UI 오버레이.
/// 1) 메인 로비 우상단: SYSTEM_STATUS 요약 + > ACHIEVEMENTS 버튼
/// 2) 업적 모달 창 (4K 해상도 가독성 기준 확대)
/// 3) 스테이지 패널 좌상단: > COMPILE_FLAGS 난이도 플래그 선택 (stage 1/2 버튼과 동일한 미니멀 텍스트 스타일)
/// </summary>
public class LobbyStatusOverlay : MonoBehaviour
{
    UiTheme theme;
    TMP_FontAsset font;

    MenuManager menu;
    GameObject recordCard;
    TMP_Text summaryText;
    GameObject achModal;
    TMP_Text achBody;

    Button[] flagButtons;
    Image[] flagFaces;
    TMP_Text[] flagLabels;
    TMP_Text flagDescText;

    static readonly RunDifficulty.Mode[] Modes =
    {
        RunDifficulty.Mode.Normal,
        RunDifficulty.Mode.Optimize,
        RunDifficulty.Mode.Overclock,
        RunDifficulty.Mode.GlassCannon
    };

    public static void Attach(MenuManager menu)
    {
        if (menu == null || menu.stagePanel == null) return;

        Canvas canvas = menu.stagePanel.GetComponentInParent<Canvas>();
        if (canvas == null) return;

        var go = new GameObject("LobbyStatusOverlay");
        go.transform.SetParent(canvas.transform, false);

        LobbyStatusOverlay overlay = go.AddComponent<LobbyStatusOverlay>();
        overlay.menu = menu;
        overlay.Build(canvas.transform, menu.stagePanel.transform);
    }

    void Build(Transform canvasTransform, Transform stagePanel)
    {
        theme = UiTheme.Current;
        font = theme != null ? theme.mono : null;

        BuildTopRightCard(canvasTransform);
        BuildAchievementModal(canvasTransform);
        BuildDifficultyBar(stagePanel);

        RefreshSummary();
        RefreshDifficultyBar();
    }

    void BuildTopRightCard(Transform parent)
    {
        // MainB 메인 로비와 어울리는 보더리스 다크 터미널 블록 + 얇은 좌측 강조선
        Image bg = UiFactory.CreateImage("LobbyRecordCard", parent, UiTheme.Fade(theme.surface, 0.35f));
        bg.raycastTarget = false;
        recordCard = bg.gameObject;
        UiFactory.Place(bg.rectTransform,
                        new Vector2(1f, 1f), new Vector2(1f, 1f),
                        new Vector2(-80f, -70f), new Vector2(760f, 360f));

        Image accentBar = UiFactory.CreateImage("AccentBar", bg.transform, theme.line);
        accentBar.raycastTarget = false;
        UiFactory.Place(accentBar.rectTransform,
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                        new Vector2(0f, 0f), new Vector2(4f, 360f));

        TMP_Text header = UiFactory.CreateText("Header", bg.transform, font, 40f, theme.dim, TextAlignmentOptions.Left);
        header.text = "> SYSTEM_STATUS";
        header.raycastTarget = false;
        UiFactory.Place(header.rectTransform,
                        new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(36f, -24f), new Vector2(680f, 50f));

        summaryText = UiFactory.CreateText("Summary", bg.transform, font, 44f, theme.text, TextAlignmentOptions.TopLeft);
        summaryText.lineSpacing = 8f;
        summaryText.raycastTarget = false;
        UiFactory.Place(summaryText.rectTransform,
                        new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(36f, -88f), new Vector2(680f, 190f));

        // 보더리스 텍스트 버튼 (> ACHIEVEMENTS)
        RectTransform btnRt = UiFactory.CreateRect("AchButton", bg.transform);
        UiFactory.Place(btnRt,
                        new Vector2(0f, 0f), new Vector2(0f, 0f),
                        new Vector2(36f, 20f), new Vector2(560f, 64f));

        Image btnBg = btnRt.gameObject.AddComponent<Image>();
        btnBg.color = new Color(0f, 0f, 0f, 0f);
        btnBg.raycastTarget = true;

        Button btn = btnRt.gameObject.AddComponent<Button>();
        btn.targetGraphic = btnBg;
        btn.colors = new ColorBlock
        {
            normalColor = new Color(0f, 0f, 0f, 0f),
            highlightedColor = UiTheme.Fade(theme.surface, 0.55f),
            pressedColor = UiTheme.Fade(theme.surface, 0.8f),
            selectedColor = UiTheme.Fade(theme.surface, 0.55f),
            disabledColor = new Color(0f, 0f, 0f, 0f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f
        };
        btn.onClick.AddListener(OpenAchievements);

        TMP_Text btnLabel = UiFactory.CreateText("Text", btnRt, font, 44f, theme.accent, TextAlignmentOptions.Left);
        btnLabel.fontStyle = FontStyles.Bold;
        btnLabel.text = "> ACHIEVEMENTS";
        btnLabel.raycastTarget = false;
        UiFactory.Stretch(btnLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 0f), Vector2.zero);
    }

    void BuildAchievementModal(Transform parent)
    {
        Image dim = UiFactory.CreateImage("AchievementsModal", parent, UiTheme.Fade(theme.background, 0.92f));
        dim.raycastTarget = true;
        UiFactory.Stretch(dim.rectTransform, Vector2.zero, Vector2.one);

        // CharacterSelectPanel / HardwareUpgradePanel 과 동일한 플랫 1px 테두리 패널
        Image border = UiFactory.CreateImage("PanelBorder", dim.transform, theme.line);
        UiFactory.Place(border.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        Vector2.zero, new Vector2(2100f, 1280f));

        Image body = UiFactory.CreateImage("Panel", border.transform, theme.surface);
        UiFactory.Stretch(body.rectTransform, Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -4f));

        TMP_Text title = UiFactory.CreateText("Title", body.transform, font, 72f, theme.accent, TextAlignmentOptions.Left);
        title.text = "> ACHIEVEMENTS";
        title.fontStyle = FontStyles.Bold;
        UiFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(64f, -48f), new Vector2(1400f, 90f));

        achBody = UiFactory.CreateText("Body", body.transform, font, 44f, theme.text, TextAlignmentOptions.TopLeft);
        achBody.lineSpacing = 14f;
        achBody.enableAutoSizing = true;
        achBody.fontSizeMin = 30f;
        achBody.fontSizeMax = 44f;
        UiFactory.Stretch(achBody.rectTransform, Vector2.zero, Vector2.one,
                          new Vector2(64f, 180f), new Vector2(-64f, -165f));

        RectTransform closeRt = UiFactory.CreateRect("CloseButton", body.transform);
        UiFactory.Place(closeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 46f), new Vector2(440f, 96f));

        Image closeBg = closeRt.gameObject.AddComponent<Image>();
        closeBg.color = theme.surfaceDim;
        closeBg.raycastTarget = true;

        Button closeBtn = closeRt.gameObject.AddComponent<Button>();
        closeBtn.targetGraphic = closeBg;
        closeBtn.colors = theme.ButtonColors(theme.surfaceDim);
        closeBtn.onClick.AddListener(() => { UiSound.Play(UiCue.Back); achModal.SetActive(false); });

        TMP_Text closeLbl = UiFactory.CreateText("Text", closeRt, font, 52f, theme.accent, TextAlignmentOptions.Center);
        closeLbl.text = "[ CLOSE ]";
        UiFactory.Stretch(closeLbl.rectTransform, Vector2.zero, Vector2.one);

        achModal = dim.gameObject;
        achModal.SetActive(false);
    }

    void BuildDifficultyBar(Transform stagePanel)
    {
        if (stagePanel == null) return;

        // StagePanel 좌상단 빈 영역에 MainB의 투명 텍스트 터미널 스타일로 배치 (네모 박스 제거)
        RectTransform container = UiFactory.CreateRect("CompileFlagsSection", stagePanel);
        UiFactory.Place(container,
                        new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(140f, -180f), new Vector2(1520f, 820f));

        TMP_Text header = UiFactory.CreateText("Header", container, font, 72f, theme.text, TextAlignmentOptions.Left);
        header.fontStyle = FontStyles.Bold;
        header.text = "> COMPILE_FLAGS";
        UiFactory.Place(header.rectTransform,
                        new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(0f, 0f), new Vector2(1400f, 90f));

        Image divider = UiFactory.CreateImage("Divider", container, UiTheme.Fade(theme.line, 0.55f));
        divider.raycastTarget = false;
        UiFactory.Place(divider.rectTransform,
                        new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(0f, -104f), new Vector2(1180f, 3f));

        flagButtons = new Button[Modes.Length];
        flagFaces = new Image[Modes.Length];
        flagLabels = new TMP_Text[Modes.Length];

        const float rowHeight = 96f;
        const float rowGap = 12f;
        const float listTop = -132f;

        for (int i = 0; i < Modes.Length; i++)
        {
            RunDifficulty.Mode mode = Modes[i];

            RectTransform rowRt = UiFactory.CreateRect($"Flag_{mode}", container);
            UiFactory.Place(rowRt,
                            new Vector2(0f, 1f), new Vector2(0f, 1f),
                            new Vector2(0f, listTop - i * (rowHeight + rowGap)),
                            new Vector2(1260f, rowHeight));

            Image face = rowRt.gameObject.AddComponent<Image>();
            face.color = new Color(0f, 0f, 0f, 0f);
            face.raycastTarget = true;

            Button btn = rowRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = face;
            btn.colors = new ColorBlock
            {
                normalColor = new Color(0f, 0f, 0f, 0f),
                highlightedColor = UiTheme.Fade(theme.surface, 0.40f),
                pressedColor = UiTheme.Fade(theme.surface, 0.65f),
                selectedColor = UiTheme.Fade(theme.surface, 0.40f),
                disabledColor = new Color(0f, 0f, 0f, 0f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };
            btn.onClick.AddListener(() =>
            {
                UiSound.Play(UiCue.Click);
                RunDifficulty.Current = mode;
                RefreshDifficultyBar();
            });

            TMP_Text lbl = UiFactory.CreateText("Text", rowRt, font, 62f, theme.dim, TextAlignmentOptions.Left);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            lbl.raycastTarget = false;
            UiFactory.Stretch(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 0f), Vector2.zero);

            flagButtons[i] = btn;
            flagFaces[i] = face;
            flagLabels[i] = lbl;
        }

        float descTop = listTop - Modes.Length * (rowHeight + rowGap) - 24f;
        flagDescText = UiFactory.CreateText("Desc", container, font, 44f, theme.text, TextAlignmentOptions.TopLeft);
        flagDescText.textWrappingMode = TextWrappingModes.Normal;
        flagDescText.lineSpacing = 8f;
        UiFactory.Place(flagDescText.rectTransform,
                        new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(16f, descTop), new Vector2(1460f, 170f));
    }

    static string LabelFor(RunDifficulty.Mode mode) => mode switch
    {
        RunDifficulty.Mode.Optimize => "-O2  OPTIMIZE",
        RunDifficulty.Mode.Overclock => "-O3  OVERCLOCK",
        RunDifficulty.Mode.GlassCannon => "-Wall GLASS",
        _ => "-O0  NORMAL"
    };

    void RefreshSummary()
    {
        if (summaryText == null) return;

        summaryText.text =
            $"BIT      {PlayerProgress.Bits:N0}\n" +
            $"CLEARS   {PlayerProgress.TotalClears:N0}\n" +
            $"STREAK   x{PlayerProgress.BestStreak:N0}";
    }

    void RefreshDifficultyBar()
    {
        if (flagButtons == null) return;

        RunDifficulty.Mode cur = RunDifficulty.Current;
        for (int i = 0; i < Modes.Length; i++)
        {
            bool active = Modes[i] == cur;
            flagFaces[i].color = active ? UiTheme.Fade(theme.surface, 0.35f) : new Color(0f, 0f, 0f, 0f);
            flagLabels[i].text = (active ? "> " : "  ") + LabelFor(Modes[i]);
            flagLabels[i].color = active ? theme.accent : theme.dim;
            flagLabels[i].fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
        }

        if (flagDescText != null)
            flagDescText.text = RunDifficulty.Summary;
    }

    void OpenAchievements()
    {
        UiSound.Play(UiCue.Open);
        RefreshSummary();

        var sb = new StringBuilder();
        string goodHex = "#" + ColorUtility.ToHtmlStringRGB(theme.good);
        string dimHex = "#" + ColorUtility.ToHtmlStringRGB(theme.dim);
        string goldHex = "#FFE14D";

        for (int i = 0; i < RunAchievements.All.Length; i++)
        {
            RunAchievements.Info info = RunAchievements.All[i];
            bool done = PlayerProgress.HasAchievement(info.Id);
            string mark = done ? $"<color={goodHex}>[✓]</color>" : $"<color={dimHex}>[ ]</color>";
            string title = done ? $"<color={goldHex}>{info.Title}</color>" : $"<color={dimHex}>{info.Title}</color>";
            string reward = done ? $"<color={goodHex}>CLAIMED</color>" : $"+{info.RewardBits} BIT";
            sb.AppendLine($"{mark}  {title}  —  {info.Desc}  ({reward})");
        }

        achBody.text = sb.ToString().TrimEnd();
        achModal.transform.SetAsLastSibling();
        achModal.SetActive(true);
    }

    void Update()
    {
        if (recordCard != null && menu != null)
        {
            bool subOpen = (menu.stagePanel != null && menu.stagePanel.gameObject.activeInHierarchy)
                        || (menu.characterPanel != null && menu.characterPanel.gameObject.activeInHierarchy)
                        || (menu.upgardePanel != null && menu.upgardePanel.gameObject.activeInHierarchy)
                        || (menu.settingPanel != null && menu.settingPanel.gameObject.activeInHierarchy)
                        || (achModal != null && achModal.activeSelf);
            if (recordCard.activeSelf == subOpen)
                recordCard.SetActive(!subOpen);
        }

        if (achModal != null && achModal.activeSelf)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                UiSound.Play(UiCue.Back);
                achModal.SetActive(false);
            }
        }
    }
}
