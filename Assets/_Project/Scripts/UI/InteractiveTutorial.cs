using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 일시정지(<see cref="TimeControl.Hold"/>) 기반의 도트 터미널 인터랙티브 튜토리얼.
/// 각 단계마다 게임을 멈추고 명확한 한글 설명과 영어 게임 용어를 보여 준 뒤,
/// 키 입력/클릭 시 리듬게임 스타일 타격 연출과 함께 짧은 실전 체험으로 이어진다.
/// </summary>
public class InteractiveTutorial : MonoBehaviour
{
    const float Bpm = 128f;
    const float StepTransitionDelay = 0.58f;
    const int SparkCount = 16;
    static readonly Color MutedGray = new(0.56f, 0.64f, 0.70f, 1f);

    static InteractiveTutorial current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => current = null;

    enum StepId
    {
        MoveAndAuto = 0,
        CharacterPassive = 1,
        DashAndEvade = 2,
        KillAndStreak = 3,
        AugmentAndSynergy = 4,
        UltimateSpace = 5,
        BossAndEsc = 6,
        Done = 7
    }

    sealed class KeycapView
    {
        public RectTransform Root;
        public Image Face;
        public Image Bevel;
        public TMP_Text Label;
        public bool Lit;
        public float Punch;
    }

    sealed class SparkParticle
    {
        public RectTransform Rect;
        public Image Img;
        public Vector2 Vel;
        public float Age;
        public float Life;
        public float Size;
    }

    Canvas canvas;
    CanvasGroup rootGroup;

    // 일시정지 포커스 배경 딤 (실전 체험 중엔 비활성화)
    Image focusDim;

    // 중앙 도트 모달 카드
    RectTransform cardRect;
    Image cardBevel;
    Image cardFace;
    Image cardLed;

    TMP_Text stepBadgeText;
    TMP_Text titleText;
    TMP_Text bodyText;
    TMP_Text missionText;
    TMP_Text subHintText;

    RectTransform progressFill;
    Image progressFillImg;

    Button skipBtn;
    Button actionBtn;
    TMP_Text actionBtnLabel;
    Image actionBtnBevel;

    RectTransform keycapRow;
    readonly List<KeycapView> keycaps = new();

    RectTransform tagChipRow;
    readonly List<GameObject> tagChips = new();

    // 실전 체험 중 상단 미니 배너
    RectTransform demoBannerRect;
    Image demoBannerBevel;
    TMP_Text demoBannerText;

    // 리듬 판정 스탬프 & 충격파 링 & 스파크
    RectTransform burstLayer;
    TMP_Text stampText;
    RectTransform stampRect;
    float stampTimer;
    float stampDuration;

    Image shockRing;
    RectTransform shockRingRect;
    float ringTimer;
    float ringDuration;

    readonly List<SparkParticle> sparks = new();

    // Step 6 하단 Overdrive 게이지 포인터
    RectTransform ultPointerRect;
    Image ultPointerBevel;
    TMP_Text ultPointerText;

    TMP_FontAsset font;
    UiTheme theme;

    StepId step = StepId.MoveAndAuto;
    bool holdingTime;
    bool transitioning;
    float transitionRemain;
    float liveDemoRemain;
    string liveDemoLabel = string.Empty;
    float cardPunchScale = 1f;
    float flashRemain;
    Color currentAccent = TerminalUi.NeonGreen;

    bool wPressed, aPressed, sPressed, dPressed;

    public static InteractiveTutorial Ensure()
    {
        if (current != null) return current;

        var go = new GameObject("InteractiveTutorial");
        var tut = go.AddComponent<InteractiveTutorial>();
        tut.Build();
        current = tut;
        return tut;
    }

    void Awake()
    {
        TutorialSettings.EnabledChanged += OnEnabledChanged;
        TutorialSettings.RestartRequested += OnRestartRequested;
    }

    void OnDisable()
    {
        SetTimeHeld(false);
    }

    void OnDestroy()
    {
        TutorialSettings.EnabledChanged -= OnEnabledChanged;
        TutorialSettings.RestartRequested -= OnRestartRequested;
        SetTimeHeld(false);
        if (current == this) current = null;
    }

    void SetTimeHeld(bool hold)
    {
        if (hold == holdingTime) return;
        holdingTime = hold;
        if (hold) TimeControl.Hold(this);
        else TimeControl.Release(this);
    }

    void OnEnabledChanged(bool on)
    {
        if (!on)
        {
            SetTimeHeld(false);
            return;
        }
        if (!TutorialSettings.Completed && step == StepId.Done)
            BeginFromStart();
    }

    void OnRestartRequested()
    {
        BeginFromStart();
    }

    void Build()
    {
        theme = UiTheme.Current;
        font = theme != null ? theme.mono : null;

        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 650;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();

        rootGroup = gameObject.AddComponent<CanvasGroup>();
        rootGroup.alpha = 0f;

        // 포커스 딤: 일시정지 안내 중 배경 입력을 막고 모달에 시선을 집중시킨다
        var dimGo = new GameObject("FocusDim", typeof(RectTransform), typeof(Image));
        dimGo.transform.SetParent(transform, false);
        var dimRect = (RectTransform)dimGo.transform;
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;
        focusDim = dimGo.GetComponent<Image>();
        focusDim.color = new Color(0.01f, 0.03f, 0.05f, 0.62f);
        focusDim.raycastTarget = true;

        // 중앙 도트 터미널 모달 (넉넉한 780x440 사이즈로 한글이 절대 넘치지 않게)
        TerminalUi.PanelParts win = TerminalUi.CreateWindow(
            "TutorialCard",
            transform,
            TerminalUi.NeonGreen,
            TerminalUi.CardFace,
            withLed: true,
            ledColor: TerminalUi.NeonGreen);

        cardRect = win.Root;
        cardBevel = win.BevelFrame;
        cardFace = win.InnerFace;
        cardLed = win.StatusLed;
        UiFactory.Place(cardRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(0f, 18f), new Vector2(1120f, 620f));

        Transform body = win.InnerFace.transform;

        // 헤더: 단계 배지 + 건너뛰기
        stepBadgeText = UiFactory.CreateText("StepBadge", body, font, 28f, TerminalUi.TerminalCyan, TextAlignmentOptions.Left);
        stepBadgeText.fontStyle = FontStyles.Bold;
        stepBadgeText.enableAutoSizing = true;
        stepBadgeText.fontSizeMin = 20f;
        stepBadgeText.fontSizeMax = 28f;
        stepBadgeText.raycastTarget = false;
        UiFactory.Place(stepBadgeText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(44f, -20f), new Vector2(820f, 42f));

        skipBtn = TerminalUi.CreateButton(
            "SkipBtn", body, font, "건너뛰기", 26f,
            MutedGray, TerminalUi.InsetFace,
            OnClickSkip, out TMP_Text skipLbl, out _);
        skipLbl.enableAutoSizing = true;
        skipLbl.fontSizeMin = 18f;
        skipLbl.fontSizeMax = 26f;
        UiFactory.Place((RectTransform)skipBtn.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                        new Vector2(-24f, -18f), new Vector2(170f, 48f));

        // 제목
        titleText = UiFactory.CreateText("Title", body, font, 48f, TerminalUi.NeonGreen, TextAlignmentOptions.Left);
        titleText.fontStyle = FontStyles.Bold;
        titleText.enableAutoSizing = true;
        titleText.fontSizeMin = 32f;
        titleText.fontSizeMax = 48f;
        titleText.raycastTarget = false;
        UiFactory.Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -74f), new Vector2(1020f, 62f));

        // 본문 설명 (한글 줄바꿈 + AutoSize 안전장치)
        bodyText = UiFactory.CreateText("Body", body, font, 34f, new Color(0.92f, 0.96f, 0.98f), TextAlignmentOptions.TopLeft);
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        bodyText.enableAutoSizing = true;
        bodyText.fontSizeMin = 24f;
        bodyText.fontSizeMax = 34f;
        bodyText.lineSpacing = 10f;
        bodyText.raycastTarget = false;
        UiFactory.Place(bodyText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -148f), new Vector2(1020f, 182f));

        // 미션 / 입력 안내 줄
        missionText = UiFactory.CreateText("Mission", body, font, 30f, TerminalUi.RansomGold, TextAlignmentOptions.Center);
        missionText.fontStyle = FontStyles.Bold;
        missionText.enableAutoSizing = true;
        missionText.fontSizeMin = 22f;
        missionText.fontSizeMax = 30f;
        missionText.raycastTarget = false;
        UiFactory.Place(missionText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 244f), new Vector2(1020f, 44f));

        // 키캡 행
        var keyRowGo = new GameObject("KeycapRow", typeof(RectTransform));
        keyRowGo.transform.SetParent(body, false);
        keycapRow = (RectTransform)keyRowGo.transform;
        UiFactory.Place(keycapRow, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 106f), new Vector2(980f, 76f));

        // 태그 칩 행 (Step 5 — actionBtn 위쪽에 겹치지 않게 배치)
        var chipRowGo = new GameObject("TagChipRow", typeof(RectTransform));
        chipRowGo.transform.SetParent(body, false);
        tagChipRow = (RectTransform)chipRowGo.transform;
        UiFactory.Place(tagChipRow, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 168f), new Vector2(980f, 62f));

        // 확인/다음 액션 버튼
        actionBtn = TerminalUi.CreateButton(
            "ActionBtn", body, font, "확인! (클릭 / E)", 32f,
            TerminalUi.NeonGreen, TerminalUi.InsetFace,
            OnClickAction, out actionBtnLabel, out actionBtnBevel);
        actionBtnLabel.enableAutoSizing = true;
        actionBtnLabel.fontSizeMin = 24f;
        actionBtnLabel.fontSizeMax = 32f;
        UiFactory.Place((RectTransform)actionBtn.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 78f), new Vector2(500f, 70f));

        // 하단 안내 & 진행도 바
        subHintText = UiFactory.CreateText("SubHint", body, font, 25f, MutedGray, TextAlignmentOptions.Center);
        subHintText.enableAutoSizing = true;
        subHintText.fontSizeMin = 18f;
        subHintText.fontSizeMax = 25f;
        subHintText.raycastTarget = false;
        UiFactory.Place(subHintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 28f), new Vector2(1020f, 36f));

        var trackGo = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
        trackGo.transform.SetParent(body, false);
        var trackRect = (RectTransform)trackGo.transform;
        trackRect.anchorMin = new Vector2(0f, 0f);
        trackRect.anchorMax = new Vector2(1f, 0f);
        trackRect.pivot = new Vector2(0.5f, 0f);
        trackRect.offsetMin = new Vector2(12f, 8f);
        trackRect.offsetMax = new Vector2(-12f, 18f);
        var trackImg = trackGo.GetComponent<Image>();
        trackImg.color = new Color(0.05f, 0.09f, 0.12f, 0.95f);
        trackImg.raycastTarget = false;

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(trackRect, false);
        progressFill = (RectTransform)fillGo.transform;
        progressFill.anchorMin = Vector2.zero;
        progressFill.anchorMax = new Vector2(0f, 1f);
        progressFill.offsetMin = Vector2.zero;
        progressFill.offsetMax = Vector2.zero;
        progressFillImg = fillGo.GetComponent<Image>();
        progressFillImg.color = TerminalUi.NeonGreen;
        progressFillImg.raycastTarget = false;

        // 실전 체험 중 상단 미니 배너
        TerminalUi.PanelParts demoWin = TerminalUi.CreateWindow(
            "LiveDemoBanner", transform, TerminalUi.NeonGreen, TerminalUi.CardFace, withLed: true, ledColor: TerminalUi.NeonGreen);
        demoBannerRect = demoWin.Root;
        demoBannerBevel = demoWin.BevelFrame;
        UiFactory.Place(demoBannerRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -24f), new Vector2(700f, 74f));
        demoBannerText = UiFactory.CreateText("DemoText", demoWin.InnerFace.transform, font, 28f, TerminalUi.NeonGreen, TextAlignmentOptions.Center);
        demoBannerText.fontStyle = FontStyles.Bold;
        demoBannerText.enableAutoSizing = true;
        demoBannerText.fontSizeMin = 20f;
        demoBannerText.fontSizeMax = 28f;
        demoBannerText.raycastTarget = false;
        UiFactory.Stretch(demoBannerText.rectTransform, Vector2.zero, Vector2.one);
        demoBannerRect.gameObject.SetActive(false);

        BuildBurstLayer();
        BuildUltPointer();

        TutorialSettings.ResetRunCompletion();

        if (!TutorialSettings.Enabled)
        {
            step = StepId.Done;
            rootGroup.alpha = 0f;
            canvas.enabled = false;
            return;
        }

        canvas.enabled = true;
        BeginFromStart();
    }

    void BuildBurstLayer()
    {
        var layerGo = new GameObject("RhythmBurstLayer", typeof(RectTransform));
        layerGo.transform.SetParent(transform, false);
        burstLayer = (RectTransform)layerGo.transform;
        burstLayer.anchorMin = Vector2.zero;
        burstLayer.anchorMax = Vector2.one;
        burstLayer.offsetMin = Vector2.zero;
        burstLayer.offsetMax = Vector2.zero;

        var ringGo = new GameObject("ShockRing", typeof(RectTransform), typeof(Image));
        ringGo.transform.SetParent(burstLayer, false);
        shockRingRect = (RectTransform)ringGo.transform;
        shockRing = ringGo.GetComponent<Image>();
        shockRing.sprite = TerminalUi.GetBevelFrameSprite();
        shockRing.type = Image.Type.Sliced;
        shockRing.pixelsPerUnitMultiplier = 2f;
        shockRing.color = new Color(1f, 1f, 1f, 0f);
        shockRing.raycastTarget = false;
        shockRingRect.sizeDelta = new Vector2(1120f, 620f);
        shockRingRect.anchoredPosition = new Vector2(0f, 18f);

        var stampGo = new GameObject("StampText", typeof(RectTransform));
        stampGo.transform.SetParent(burstLayer, false);
        stampRect = (RectTransform)stampGo.transform;
        stampRect.anchoredPosition = new Vector2(0f, 24f);
        stampRect.sizeDelta = new Vector2(680f, 96f);
        stampText = stampGo.AddComponent<TextMeshProUGUI>();
        if (font != null) stampText.font = font;
        stampText.fontSize = 52f;
        stampText.fontStyle = FontStyles.Bold;
        stampText.alignment = TextAlignmentOptions.Center;
        stampText.raycastTarget = false;
        stampText.color = new Color(1f, 1f, 1f, 0f);

        for (int i = 0; i < SparkCount; i++)
        {
            var sg = new GameObject($"Spark_{i}", typeof(RectTransform), typeof(Image));
            sg.transform.SetParent(burstLayer, false);
            var sr = (RectTransform)sg.transform;
            var si = sg.GetComponent<Image>();
            si.color = Color.clear;
            si.raycastTarget = false;
            sr.sizeDelta = new Vector2(12f, 12f);
            sparks.Add(new SparkParticle { Rect = sr, Img = si });
        }
    }

    void BuildUltPointer()
    {
        TerminalUi.PanelParts ptr = TerminalUi.CreateWindow(
            "UltPointer",
            transform,
            TerminalUi.RansomGold,
            TerminalUi.CardFace,
            withLed: false);

        ultPointerRect = ptr.Root;
        ultPointerBevel = ptr.BevelFrame;
        UiFactory.Place(ultPointerRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 96f), new Vector2(580f, 62f));

        ultPointerText = UiFactory.CreateText("Text", ptr.InnerFace.transform, font, 25f, TerminalUi.RansomGold, TextAlignmentOptions.Center);
        ultPointerText.fontStyle = FontStyles.Bold;
        ultPointerText.enableAutoSizing = true;
        ultPointerText.fontSizeMin = 18f;
        ultPointerText.fontSizeMax = 25f;
        ultPointerText.raycastTarget = false;
        UiFactory.Stretch(ultPointerText.rectTransform, Vector2.zero, Vector2.one);
        ultPointerRect.gameObject.SetActive(false);
    }

    public void BeginFromStart()
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (canvas != null) canvas.enabled = true;
        transitioning = false;
        liveDemoRemain = 0f;
        EnterStep(StepId.MoveAndAuto);
    }

    void EnterStep(StepId next)
    {
        step = next;
        transitioning = false;
        liveDemoRemain = 0f;
        ClearKeycaps();
        ClearTagChips();
        if (demoBannerRect != null) demoBannerRect.gameObject.SetActive(false);
        if (ultPointerRect != null) ultPointerRect.gameObject.SetActive(false);

        if (step == StepId.Done)
        {
            SetTimeHeld(false);
            if (focusDim != null) focusDim.gameObject.SetActive(false);
            if (cardRect != null) cardRect.gameObject.SetActive(false);
            return;
        }

        if (focusDim != null) focusDim.gameObject.SetActive(true);
        if (cardRect != null) cardRect.gameObject.SetActive(true);

        wPressed = aPressed = sPressed = dPressed = false;

        cardPunchScale = 1.08f;
        flashRemain = 0.2f;

        int stepNum = (int)step + 1;
        float progress = stepNum / 7f;
        if (progressFill != null)
            progressFill.anchorMax = new Vector2(progress, 1f);

        switch (step)
        {
            case StepId.MoveAndAuto:
                SetAccent(TerminalUi.NeonGreen);
                stepBadgeText.text = "STEP 01 / 07  ·  이동 & 자동 공격";
                titleText.text = "WASD 이동 · 자동 공격";
                bodyText.text =
                    "<b>WASD</b> 로 이동하고, 가장 가까운 적을 <b>자동 공격</b>합니다.\n" +
                    "네 방향 키를 눌러 움직임을 확인하세요.";
                missionText.text = "[W] [A] [S] [D] 를 모두 누르세요";
                subHintText.text = "";
                actionBtn.gameObject.SetActive(false);
                AddKeycaps(new[] { "W", "A", "S", "D" }, 90f);
                break;

            case StepId.CharacterPassive:
                SetAccent(TerminalUi.TerminalCyan);
                stepBadgeText.text = "STEP 02 / 07  ·  고유 패시브";
                BuildCharacterPassiveCopy(out string pTitle, out string pBody);
                titleText.text = pTitle;
                bodyText.text = pBody;
                missionText.text = "";
                subHintText.text = "";
                actionBtn.gameObject.SetActive(true);
                actionBtnLabel.text = "다음 (E)";
                break;

            case StepId.DashAndEvade:
                SetAccent(TerminalUi.TerminalCyan);
                stepBadgeText.text = "STEP 03 / 07  ·  Shift 대쉬 & Just Evade";
                titleText.text = "Shift 대쉬 · Just Evade";
                bodyText.text =
                    "<b>Shift</b> 대쉬 중에는 무적 상태가 됩니다.\n" +
                    "피격 직전 회피 시 <b>Just Evade</b> — <b>치명타 100% + 쿨타임 반환!</b>";
                missionText.text = "[Shift] 키를 눌러 대쉬하세요";
                subHintText.text = "";
                actionBtn.gameObject.SetActive(false);
                AddKeycaps(new[] { "Shift" }, 200f);
                break;

            case StepId.KillAndStreak:
                SetAccent(TerminalUi.RansomGold);
                stepBadgeText.text = "STEP 04 / 07  ·  Overclock 콤보";
                titleText.text = "Overclock 연속 타격";
                bodyText.text =
                    "공격과 처치를 이어가면 <b>Overclock</b> 콤보가 유지됩니다.\n" +
                    "콤보 티어가 오를수록 <b>치명타·공격속도·공격력</b>이 증폭됩니다.";
                missionText.text = "";
                subHintText.text = "";
                actionBtn.gameObject.SetActive(true);
                actionBtnLabel.text = "다음 (E)";
                break;

            case StepId.AugmentAndSynergy:
                SetAccent(TerminalUi.BashMagenta);
                stepBadgeText.text = "STEP 05 / 07  ·  Augment & Synergy";
                titleText.text = "Augment 조합 & Synergy";
                bodyText.text =
                    "레벨업마다 <b>Augment</b> 를 선택해 빌드를 강화하세요.\n" +
                    "서로 다른 태그(<b>Attack / Search / Chain</b>)를 모으면 <b>Synergy</b> 가 발동합니다.";
                missionText.text = "";
                subHintText.text = "";
                actionBtn.gameObject.SetActive(true);
                actionBtnLabel.text = "다음 (E)";
                AddTagChips();
                break;

            case StepId.UltimateSpace:
                SetAccent(TerminalUi.RansomGold);
                stepBadgeText.text = "STEP 06 / 07  ·  Overdrive 필살기";
                BuildCharacterUltimateCopy(out string uTitle, out string uBody);
                titleText.text = uTitle;
                bodyText.text = uBody;
                missionText.text = "[Space] 키로 Overdrive 를 발동하세요";
                subHintText.text = "";
                actionBtn.gameObject.SetActive(false);
                AddKeycaps(new[] { "Space" }, 240f);
                KernelOverdrive.AddCharge(1f);
                if (ultPointerRect != null)
                {
                    ultPointerRect.gameObject.SetActive(true);
                    ultPointerText.text = $"▼  Overdrive 100% — [Space] ({KernelOverdrive.UltName})";
                }
                break;

            case StepId.BossAndEsc:
                SetAccent(TerminalUi.RansomCrimson);
                stepBadgeText.text = "STEP 07 / 07  ·  Ransomware 보스";
                titleText.text = "Ransomware 보스";
                bodyText.text =
                    "<b>03:00</b> 보스 <b>Ransomware</b> 등장 — 체력 50% 이하 시 <b>2페이즈</b> 각성!\n" +
                    "너무 멀어지면 쇠사슬로 끌려오며, <b>ESC</b> 에서 튜토리얼을 끌 수 있습니다.";
                missionText.text = "";
                subHintText.text = "";
                actionBtn.gameObject.SetActive(true);
                actionBtnLabel.text = "전투 시작 (E)";
                break;
        }
    }

    static void BuildCharacterPassiveCopy(out string title, out string body)
    {
        int id = KernelOverdrive.ActiveCharacterId;
        switch (id)
        {
            case 2:
                title = "Zsh 패시브 — 고속 기동 셸";
                body =
                    "<b>대쉬 3회 보유(+1칸)</b> · 기동성 특화 셸.\n" +
                    "<b>Shift Just Evade</b> 발동 시 <b>치명타 100%</b> 적용.";
                break;
            case 3:
                title = "CMD 패시브 — 안정형 방어 셸";
                body =
                    "<b>공격 범위 +15%</b> · <b>받는 피해 -15%</b>.\n" +
                    "적진 한가운데서 버티며 주변을 넓게 제압합니다.";
                break;
            default:
                title = "BASH 패시브 — 고속 콤보 셸";
                body =
                    "<b>치명타 +5%</b> · <b>Overdrive 충전 +15%</b>.\n" +
                    "빠르게 필살기 게이지를 모아 폭딜을 넣습니다.";
                break;
        }
    }

    static void BuildCharacterUltimateCopy(out string title, out string body)
    {
        int id = KernelOverdrive.ActiveCharacterId;
        switch (id)
        {
            case 2:
                title = "Overdrive — zsh --warp";
                body =
                    "<b>Overdrive 100%</b> 시 <b>Space</b> 로 발동!\n" +
                    "<b>적 슬로우 + 대쉬 쿨타임 0 + 대쉬마다 번개 연쇄</b>.";
                break;
            case 3:
                title = "Overdrive — format C: /f";
                body =
                    "<b>Overdrive 100%</b> 시 <b>Space</b> 로 발동!\n" +
                    "<b>2.6초 무적 방화벽 돔</b> 생성 후 종료 시 <b>반사 대폭발</b>.";
                break;
            default:
                title = "Overdrive — sudo kill -9";
                body =
                    "<b>Overdrive 100%</b> 시 <b>Space</b> 로 발동!\n" +
                    "<b>광역 충격파 + 4초 ROOT ACCESS (공속·치명 폭주)</b>.";
                break;
        }
    }

    void SetAccent(Color accent)
    {
        currentAccent = accent;
        if (cardBevel != null) cardBevel.color = accent;
        if (cardLed != null) cardLed.color = accent;
        if (titleText != null) titleText.color = accent;
        if (progressFillImg != null) progressFillImg.color = accent;
        if (actionBtnBevel != null) actionBtnBevel.color = accent;
        if (actionBtnLabel != null) actionBtnLabel.color = accent;
    }

    void AddKeycaps(string[] keys, float keyWidth)
    {
        float gap = 18f;
        float totalW = keys.Length * keyWidth + (keys.Length - 1) * gap;
        float startX = -totalW * 0.5f + keyWidth * 0.5f;

        for (int i = 0; i < keys.Length; i++)
        {
            TerminalUi.PanelParts cap = TerminalUi.CreateWindow(
                $"Key_{keys[i]}",
                keycapRow,
                MutedGray,
                TerminalUi.InsetFace,
                withLed: false);

            UiFactory.Place(cap.Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                            new Vector2(startX + i * (keyWidth + gap), 0f), new Vector2(keyWidth, 72f));

            TMP_Text lbl = UiFactory.CreateText("Label", cap.InnerFace.transform, font, 34f, Color.white, TextAlignmentOptions.Center);
            lbl.fontStyle = FontStyles.Bold;
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = 22f;
            lbl.fontSizeMax = 34f;
            lbl.text = keys[i];
            lbl.raycastTarget = false;
            UiFactory.Stretch(lbl.rectTransform, Vector2.zero, Vector2.one);

            keycaps.Add(new KeycapView
            {
                Root = cap.Root,
                Face = cap.InnerFace,
                Bevel = cap.BevelFrame,
                Label = lbl,
            });
        }
    }

    void LightKeycap(int idx)
    {
        if (idx < 0 || idx >= keycaps.Count) return;
        KeycapView kv = keycaps[idx];
        if (kv.Lit) return;
        kv.Lit = true;
        kv.Punch = 1.24f;
        if (kv.Bevel != null) kv.Bevel.color = currentAccent;
        if (kv.Face != null) kv.Face.color = Color.Lerp(TerminalUi.InsetFace, currentAccent, 0.3f);
        if (kv.Label != null) kv.Label.color = currentAccent;
        UiSound.Play(UiCue.Hover);
    }

    void ClearKeycaps()
    {
        for (int i = 0; i < keycaps.Count; i++)
            if (keycaps[i].Root != null) Destroy(keycaps[i].Root.gameObject);
        keycaps.Clear();
    }

    void AddTagChips()
    {
        (string label, Color col)[] chips =
        {
            ("공격 (Attack)", TerminalUi.RansomCrimson),
            ("탐색 (Search)", TerminalUi.TerminalCyan),
            ("연쇄 (Chain)", TerminalUi.BashMagenta),
        };

        float w = 290f;
        float gap = 22f;
        float startX = -((chips.Length * w + (chips.Length - 1) * gap) * 0.5f) + w * 0.5f;

        for (int i = 0; i < chips.Length; i++)
        {
            TerminalUi.PanelParts chip = TerminalUi.CreateWindow(
                $"Tag_{i}", tagChipRow, chips[i].col, TerminalUi.InsetFace, withLed: false);
            UiFactory.Place(chip.Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                            new Vector2(startX + i * (w + gap), 0f), new Vector2(w, 58f));

            TMP_Text lbl = UiFactory.CreateText("Txt", chip.InnerFace.transform, font, 26f, chips[i].col, TextAlignmentOptions.Center);
            lbl.fontStyle = FontStyles.Bold;
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = 18f;
            lbl.fontSizeMax = 26f;
            lbl.text = chips[i].label;
            lbl.raycastTarget = false;
            UiFactory.Stretch(lbl.rectTransform, Vector2.zero, Vector2.one);
            tagChips.Add(chip.Root.gameObject);
        }
    }

    void ClearTagChips()
    {
        for (int i = 0; i < tagChips.Count; i++)
            if (tagChips[i] != null) Destroy(tagChips[i]);
        tagChips.Clear();
    }

    void Update()
    {
        bool shouldHide = !RunDirector.IsPlaying
                       || !TutorialSettings.Enabled
                       || step == StepId.Done
                       || (UIManager.Current != null && UIManager.Current.AnyOpen);

        if (shouldHide)
        {
            SetTimeHeld(false);
            if (canvas != null) canvas.enabled = false;
            if (rootGroup != null)
            {
                rootGroup.alpha = 0f;
                rootGroup.interactable = false;
                rootGroup.blocksRaycasts = false;
            }
            return;
        }

        if (canvas != null) canvas.enabled = true;
        if (rootGroup != null)
        {
            rootGroup.alpha = 1f;
            rootGroup.interactable = true;
            rootGroup.blocksRaycasts = liveDemoRemain <= 0f;
        }

        float dt = Time.unscaledDeltaTime;
        TickRhythmVisuals(dt);

        // 실전 체험 구간: 게임을 잠시 풀어 두고 배너만 표시
        if (liveDemoRemain > 0f)
        {
            SetTimeHeld(false);
            liveDemoRemain -= dt;
            if (focusDim != null) focusDim.gameObject.SetActive(false);
            if (cardRect != null) cardRect.gameObject.SetActive(false);
            if (demoBannerRect != null)
            {
                demoBannerRect.gameObject.SetActive(true);
                demoBannerBevel.color = currentAccent;
                demoBannerText.color = currentAccent;
                demoBannerText.text = $"{liveDemoLabel}  ({Mathf.Max(0f, liveDemoRemain):0.0}s)";
            }

            if (liveDemoRemain <= 0f)
            {
                if (demoBannerRect != null) demoBannerRect.gameObject.SetActive(false);
                EnterStep(step + 1);
            }
            return;
        }

        // 안내 모달 구간: 반드시 시간을 멈춰 플레이어가 집중해서 읽고 누를 수 있게 한다
        SetTimeHeld(true);

        if (transitioning)
        {
            transitionRemain -= dt;
            if (transitionRemain <= 0f)
            {
                transitioning = false;
                if (step == StepId.MoveAndAuto)
                {
                    StartLiveDemo("WASD 로 직접 움직여 보세요!", 2.0f);
                }
                else if (step == StepId.DashAndEvade)
                {
                    StartLiveDemo("Shift 로 대쉬를 직접 써 보세요!", 1.8f);
                }
                else if (step == StepId.UltimateSpace)
                {
                    KernelOverdrive.AddCharge(1f);
                    KernelOverdrive.TryActivateFromTutorial();
                    StartLiveDemo($"{KernelOverdrive.UltName} 발동 중!", 2.4f);
                }
                else if (step + 1 >= StepId.Done)
                {
                    TutorialSettings.MarkCompleted();
                    EnterStep(StepId.Done);
                }
                else
                {
                    EnterStep(step + 1);
                }
            }
            return;
        }

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        switch (step)
        {
            case StepId.MoveAndAuto:
                if (kb.wKey.wasPressedThisFrame) { wPressed = true; LightKeycap(0); }
                if (kb.aKey.wasPressedThisFrame) { aPressed = true; LightKeycap(1); }
                if (kb.sKey.wasPressedThisFrame) { sPressed = true; LightKeycap(2); }
                if (kb.dKey.wasPressedThisFrame) { dPressed = true; LightKeycap(3); }
                if (wPressed && aPressed && sPressed && dPressed)
                    CompleteStep("이동 확인!", TerminalUi.NeonGreen);
                break;

            case StepId.CharacterPassive:
            case StepId.KillAndStreak:
            case StepId.AugmentAndSynergy:
            case StepId.BossAndEsc:
                if (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                    OnClickAction();
                break;

            case StepId.DashAndEvade:
                if (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame)
                {
                    LightKeycap(0);
                    CompleteStep("대쉬 성공!", TerminalUi.TerminalCyan);
                }
                break;

            case StepId.UltimateSpace:
                if (kb.spaceKey.wasPressedThisFrame)
                {
                    LightKeycap(0);
                    CompleteStep("필살기 발동!", TerminalUi.RansomGold);
                }
                break;
        }
    }

    void StartLiveDemo(string label, float duration)
    {
        liveDemoLabel = label;
        liveDemoRemain = duration;
        SetTimeHeld(false);
        if (focusDim != null) focusDim.gameObject.SetActive(false);
        if (cardRect != null) cardRect.gameObject.SetActive(false);
        if (ultPointerRect != null) ultPointerRect.gameObject.SetActive(false);
    }

    void CompleteStep(string judgment, Color burstColor)
    {
        if (transitioning) return;
        transitioning = true;
        transitionRemain = StepTransitionDelay;
        cardPunchScale = 1.12f;
        flashRemain = 0.28f;

        TriggerRhythmBurst(judgment, burstColor);
        UiSound.Play(step == StepId.BossAndEsc ? UiCue.LevelUp : UiCue.CardPick);
    }

    void TriggerRhythmBurst(string judgment, Color col)
    {
        if (stampText != null)
        {
            stampText.text = judgment;
            stampText.color = col;
            stampDuration = 0.62f;
            stampTimer = stampDuration;
            stampRect.localScale = Vector3.one * 1.45f;
        }

        if (shockRing != null)
        {
            shockRing.color = col;
            ringDuration = 0.45f;
            ringTimer = ringDuration;
            shockRingRect.sizeDelta = new Vector2(1120f, 620f);
        }

        for (int i = 0; i < sparks.Count; i++)
        {
            SparkParticle sp = sparks[i];
            float ang = (360f / sparks.Count) * i * Mathf.Deg2Rad + Random.Range(-0.12f, 0.12f);
            float spd = Random.Range(260f, 520f);
            sp.Vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd;
            sp.Life = Random.Range(0.32f, 0.56f);
            sp.Age = 0f;
            sp.Size = Random.Range(10f, 16f);
            sp.Rect.anchoredPosition = new Vector2(Random.Range(-180f, 180f), 24f + Random.Range(-80f, 80f));
            sp.Rect.sizeDelta = new Vector2(sp.Size, sp.Size);
            sp.Img.color = Color.Lerp(col, Color.white, 0.25f);
        }
    }

    void TickRhythmVisuals(float dt)
    {
        float beatPhase = Time.unscaledTime * (Bpm / 60f) * Mathf.PI * 2f;
        float beatPulse = 1f + 0.014f * Mathf.Max(0f, Mathf.Sin(beatPhase));

        cardPunchScale = Mathf.Lerp(cardPunchScale, 1f, 1f - Mathf.Exp(-15f * dt));
        if (cardRect != null && cardRect.gameObject.activeSelf)
            cardRect.localScale = Vector3.one * (cardPunchScale * beatPulse);

        if (flashRemain > 0f && cardFace != null)
        {
            flashRemain = Mathf.Max(0f, flashRemain - dt);
            cardFace.color = Color.Lerp(TerminalUi.CardFace, currentAccent, flashRemain * 1.25f);
        }

        for (int i = 0; i < keycaps.Count; i++)
        {
            KeycapView kv = keycaps[i];
            if (kv.Punch > 1.001f)
            {
                kv.Punch = Mathf.Lerp(kv.Punch, 1f, 1f - Mathf.Exp(-14f * dt));
                if (kv.Root != null) kv.Root.localScale = Vector3.one * kv.Punch;
            }
        }

        if (ultPointerRect != null && ultPointerRect.gameObject.activeSelf)
        {
            float bob = Mathf.Sin(Time.unscaledTime * 8f) * 6f;
            ultPointerRect.anchoredPosition = new Vector2(0f, 96f + bob);
            ultPointerBevel.color = Color.Lerp(TerminalUi.RansomGold, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f));
        }

        if (stampTimer > 0f && stampText != null)
        {
            stampTimer -= dt;
            float t = 1f - Mathf.Clamp01(stampTimer / stampDuration);
            float scale = Mathf.Lerp(1.42f, 1f, Mathf.Min(1f, t * 3f));
            stampRect.localScale = Vector3.one * scale;
            stampRect.anchoredPosition = new Vector2(0f, 24f + t * 52f);
            Color c = stampText.color;
            c.a = t < 0.65f ? 1f : 1f - (t - 0.65f) / 0.35f;
            stampText.color = c;
        }

        if (ringTimer > 0f && shockRing != null)
        {
            ringTimer -= dt;
            float t = 1f - Mathf.Clamp01(ringTimer / ringDuration);
            shockRingRect.sizeDelta = Vector2.Lerp(new Vector2(1120f, 620f), new Vector2(1440f, 820f), t);
            Color c = shockRing.color;
            c.a = (1f - t) * 0.85f;
            shockRing.color = c;
        }

        for (int i = 0; i < sparks.Count; i++)
        {
            SparkParticle sp = sparks[i];
            if (sp.Age >= sp.Life) continue;
            sp.Age += dt;
            float t = Mathf.Clamp01(sp.Age / sp.Life);
            sp.Rect.anchoredPosition += sp.Vel * dt;
            sp.Vel *= Mathf.Exp(-3.5f * dt);
            float sz = sp.Size * (1f - t * 0.7f);
            sp.Rect.sizeDelta = new Vector2(sz, sz);
            Color c = sp.Img.color;
            c.a = 1f - t;
            sp.Img.color = c;
        }
    }

    void OnClickAction()
    {
        if (transitioning) return;
        string stamp = step switch
        {
            StepId.CharacterPassive => "패시브 완료!",
            StepId.KillAndStreak => "스트릭 확인!",
            StepId.AugmentAndSynergy => "증강 규칙 완료!",
            StepId.BossAndEsc => "훈련 완료!",
            _ => "확인!",
        };
        CompleteStep(stamp, currentAccent);
    }

    void OnClickSkip()
    {
        UiSound.Play(UiCue.Back);
        TutorialSettings.MarkCompleted();
        EnterStep(StepId.Done);
    }
}
