using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인게임 HUD 조립과 갱신.
/// 상단 타이머 · 하단 경험치바 · 로그 상태줄 · 증강 아이콘 재배치 · 게임오버 표시.
/// 요소들은 코드로 만들어 캔버스에 붙이므로 해상도는 CanvasScaler가 흡수한다.
/// </summary>
public class GameHud : MonoBehaviour
{
    [Header("연결 (비우면 씬에서 찾는다)")]
    [SerializeField] Canvas canvas;
    [SerializeField] TMP_FontAsset font;

    [Header("경험치바")]
    [SerializeField] float expBarHeight = 70f;
    [SerializeField] Color expFillColor = new(0.31f, 0.77f, 0.76f);
    [SerializeField] Color expBackColor = new(0.88f, 0.88f, 0.88f);

    [Header("증강 아이콘 배치")]
    [SerializeField] bool placeAugmentHud = true;
    [SerializeField] Vector2 augmentHudOffset = new(-40f, 40f);
    [SerializeField] float augmentCellSize = 128f;

    [Header("증강 툴팁")]
    [Tooltip("아이콘에 마우스를 올렸을 때 뜨는 설명창의 가로 폭(px). 세로는 내용에 맞춰 늘어난다.")]
    [SerializeField] float tooltipWidth = 560f;

    [Header("컴파일 진행률")]
    [Tooltip("타이머 아래 진행률 바를 띄울지.")]
    [SerializeField] bool showBuildProgress = true;

    [Header("로그 배치")]
    [Tooltip("로그 텍스트를 경험치바 위로 띄우는 여백. 경험치바 높이에 더해진다.")]
    [SerializeField] float logRaiseMargin = 40f;

    TMP_Text timerText;
    TMP_Text expText;
    RectTransform expFill;
    Image expFillImage;
    RectTransform gameOverPanel;

    float expTargetRatio;
    float expShownRatio;
    float expFlashRemain;

    PlayerHealth playerHealth;
    LevelSystem levelSystem;
    Player playerRef;

    UiTheme theme;

    void Start()
    {
        theme = UiTheme.Current;

        // 도트 테마 글꼴(Galmuri11 SDF)을 최우선 적용한다
        if (theme != null && theme.mono != null) font = theme.mono;

        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[GameHud] 캔버스가 없다", this);
            enabled = false;
            return;
        }

        BuildTimer();
        if (showBuildProgress) BuildProgressBar.Create(canvas.transform, theme, font, 118f, 480f);
        BuildExpBar();
        BuildGameOver();
        PlaceAugmentHud();
        RaiseLogAboveExpBar();

        CameraJuice.Ensure();
        ScreenFeedbackOverlay.Create(canvas.transform, theme);
        ComboHud.Create(canvas.transform, theme, font);
        OverdriveHud.Create(canvas.transform, theme, font, expBarHeight);
        EventBannerHud.Create(canvas.transform, theme, font);
        InteractiveTutorial.Ensure();

        // 증강 아이콘에 마우스를 올렸을 때 뜰 설명창. 화면에 하나면 된다
        AugmentTooltip.Create(canvas, theme, font, tooltipWidth);

        if (GameManager.instance != null)
        {
            levelSystem = GameManager.instance.levelSystem;
            if (levelSystem != null)
            {
                levelSystem.ExpChanged += OnExpChanged;
                levelSystem.LeveledUp += OnLeveledUp;
                OnExpChanged(levelSystem.Level, levelSystem.CurrentExp, levelSystem.RequiredExp);
                expShownRatio = expTargetRatio;
                expFill.anchorMax = new Vector2(expShownRatio, 1f);
            }

            playerRef = GameManager.instance.player;
            if (playerRef != null && playerRef.TryGetComponent(out playerHealth))
                playerHealth.Died += OnPlayerDied;
        }
    }

    void OnDestroy()
    {
        if (levelSystem != null)
        {
            levelSystem.ExpChanged -= OnExpChanged;
            levelSystem.LeveledUp -= OnLeveledUp;
        }
        if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
    }

    void Update()
    {
        RefreshTimer();
        RefreshStatusLine();
        TickExpBar();
    }

    // ── 조립 ──────────────────────────────────────────────

    void BuildTimer()
    {
        timerText = UiFactory.CreateText("TimerText", canvas.transform, font,
                                         74f, TerminalUi.IceHighlight, TextAlignmentOptions.Left);
        timerText.fontStyle = FontStyles.Bold;
        timerText.enableAutoSizing = true;
        timerText.fontSizeMin = 48f;
        timerText.fontSizeMax = 74f;
        timerText.raycastTarget = false;
        UiFactory.Place((RectTransform)timerText.transform,
                        new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(48f, -22f), new Vector2(360f, 88f));

        if (timerText.fontMaterial != null)
        {
            timerText.fontMaterial.EnableKeyword("OUTLINE_ON");
            timerText.outlineWidth = 0.28f;
            timerText.outlineColor = new Color32(6, 10, 16, 255);
        }
    }

    void BuildExpBar()
    {
        expBackColor = TerminalUi.BgDeep;
        expFillColor = TerminalUi.TerminalCyan;

        Image back = UiFactory.CreateImage("ExpBar", canvas.transform, expBackColor);
        var backRect = (RectTransform)back.transform;
        UiFactory.Stretch(backRect, Vector2.zero, new Vector2(1f, 0f));
        backRect.pivot = new Vector2(0.5f, 0f);
        backRect.sizeDelta = new Vector2(0f, expBarHeight);
        backRect.anchoredPosition = Vector2.zero;

        Image topLine = UiFactory.CreateImage("TopAccent", back.transform, TerminalUi.MidGreen);
        topLine.sprite = TerminalUi.GetPixelSprite();
        topLine.raycastTarget = false;
        UiFactory.Place(topLine.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        Vector2.zero, new Vector2(0f, 3f));
        topLine.rectTransform.anchorMin = new Vector2(0f, 1f);
        topLine.rectTransform.anchorMax = new Vector2(1f, 1f);

        Image fill = UiFactory.CreateImage("Fill", back.transform, expFillColor);
        fill.sprite = TerminalUi.GetGaugeFillSprite();
        fill.type = Image.Type.Sliced;
        fill.raycastTarget = false;
        expFillImage = fill;
        expFill = (RectTransform)fill.transform;
        UiFactory.Stretch(expFill, Vector2.zero, new Vector2(0f, 1f));

        TerminalUi.AddGaugeTicks(backRect, 10, new Color(0.02f, 0.04f, 0.06f, 0.72f));

        expText = UiFactory.CreateText("Label", back.transform, font,
                                       46f, theme.text, TextAlignmentOptions.Center);
        expText.raycastTarget = false;
        UiFactory.Stretch((RectTransform)expText.transform, Vector2.zero, Vector2.one);

        // 게이지가 배경이든 채움이든 항상 읽히게 테두리를 준다
        expText.fontMaterial.EnableKeyword("OUTLINE_ON");
        expText.outlineWidth = 0.24f;
        expText.outlineColor = new Color32(6, 10, 16, 255);
    }

    void BuildGameOver()
    {
        Image dim = UiFactory.CreateImage("GameOverPanel", canvas.transform, UiTheme.Fade(TerminalUi.BgDeep, 0.82f));
        dim.raycastTarget = true;

        gameOverPanel = (RectTransform)dim.transform;
        UiFactory.Stretch(gameOverPanel, Vector2.zero, Vector2.one);

        TerminalUi.PanelParts win = TerminalUi.CreateWindow(
            "GameOverCard",
            gameOverPanel,
            TerminalUi.RansomCrimson,
            TerminalUi.CardFace,
            withLed: true,
            ledColor: TerminalUi.RansomCrimson);
        UiFactory.Place(win.Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        Vector2.zero, new Vector2(1560f, 440f));

        Transform body = win.InnerFace.transform;

        TMP_Text panic = UiFactory.CreateText("Panic", body, font,
                                              40f, TerminalUi.RansomGold, TextAlignmentOptions.Center);
        UiFactory.Place((RectTransform)panic.transform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -34f), new Vector2(1400f, 52f));
        panic.text = "> FATAL_KERNEL_PANIC";

        TMP_Text title = UiFactory.CreateText("Title", body, font,
                                              184f, TerminalUi.RansomCrimson, TextAlignmentOptions.Center);
        title.fontStyle = FontStyles.Bold;
        UiFactory.Place((RectTransform)title.transform,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(0f, 10f), new Vector2(1460f, 220f));
        title.text = "GAME OVER";

        TMP_Text sub = UiFactory.CreateText("Sub", body, font,
                                            52f, theme.dim, TextAlignmentOptions.Center);
        UiFactory.Place((RectTransform)sub.transform,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 34f), new Vector2(1400f, 70f));
        sub.text = " > process terminated : PLAYER_01";

        gameOverPanel.gameObject.SetActive(false);
    }

    /// <summary>기존 AugmentHUD를 경험치바 위 오른쪽 구석으로 옮긴다.</summary>
    void PlaceAugmentHud()
    {
        if (!placeAugmentHud) return;

        AugmentHud hud = FindAnyObjectByType<AugmentHud>();
        if (hud == null) return;

        var rect = (RectTransform)hud.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(augmentHudOffset.x, expBarHeight + augmentHudOffset.y);

        if (hud.TryGetComponent(out GridLayoutGroup grid))
            grid.cellSize = new Vector2(augmentCellSize, augmentCellSize);
    }

    /// <summary>기존 위치를 유지한 채 경험치바 높이만큼만 위로 밀어 겹침을 막는다.</summary>
    void RaiseLogAboveExpBar()
    {
        if (LogManager.Instance == null) return;

        RectTransform rect = LogManager.Instance.TextRect;
        if (rect == null) return;

        Vector2 pos = rect.anchoredPosition;
        pos.y += expBarHeight + logRaiseMargin;
        rect.anchoredPosition = pos;
    }

    // ── 갱신 ──────────────────────────────────────────────

    void RefreshTimer()
    {
        if (timerText == null) return;

        // 남은 시간이 아니라 버틴 시간이다. 런은 시간으로 끝나지 않는다
        timerText.text = RunResult.Format(RunDirector.RunTime);
    }

    void RefreshStatusLine()
    {
        if (LogManager.Instance == null || playerHealth == null || levelSystem == null) return;

        LogManager.Instance.SetStatusLine(
            $"hp {Mathf.CeilToInt(playerHealth.Current)}/{playerHealth.Max:0} " +
            $"lv {levelSystem.Level} kills {RunDirector.KillCount}");
    }

    void TickExpBar()
    {
        if (expFill == null) return;

        expShownRatio = Mathf.Lerp(expShownRatio, expTargetRatio, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        expFill.anchorMax = new Vector2(expShownRatio, 1f);

        if (expFlashRemain > 0f)
        {
            expFlashRemain = Mathf.Max(0f, expFlashRemain - Time.unscaledDeltaTime);
            if (expFillImage != null)
                expFillImage.color = Color.Lerp(expFillColor, Color.white, (expFlashRemain / 0.14f) * 0.65f);
        }
        else if (expFillImage != null && expFillImage.color != expFillColor)
        {
            expFillImage.color = expFillColor;
        }
    }

    void OnExpChanged(int level, int current, int required)
    {
        expTargetRatio = required > 0 ? Mathf.Clamp01((float)current / required) : 0f;
        expFlashRemain = 0.14f;
        expText.text = $"Lv {level}  {current}/{required}";
    }

    void OnLeveledUp(int newLevel)
    {
        expShownRatio = 0f;
        if (playerRef == null) return;

        Vector2 center = playerRef.transform.position;
        int enemyMask = LayerMask.GetMask("Enemy");
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, 5.5f, enemyMask);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];
            if (col == null) continue;
            if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || e.IsStationary) continue;

            Vector2 away = (Vector2)e.transform.position - center;
            if (away.sqrMagnitude < 0.0001f) away = Random.insideUnitCircle.normalized;
            e.Displace(away.normalized * 2.2f, 0.25f);
        }

        Color ringCol = theme != null ? theme.accent : new Color(0.302f, 0.816f, 0.882f);
        CombatVfx.SpawnRing(center, 0.4f, 5.5f, 0.35f, ringCol, 58);
        CombatVfx.ShowCallout(center + Vector2.up * 1.2f, $"LEVEL {newLevel}!", ringCol, 6.0f, 0.9f);
        CameraJuice.ZoomPunch(-0.25f, 0.2f);
        SynthSfx.PlayLevelShock();
    }

    void OnPlayerDied()
    {
        gameOverPanel.SetAsLastSibling();
        gameOverPanel.gameObject.SetActive(true);
    }
}
