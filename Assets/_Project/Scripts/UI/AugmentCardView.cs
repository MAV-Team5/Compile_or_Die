using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 증강 카드 한 장. 조립하고, 내용을 채우고, 리롤 버튼 상태를 보인다.
///
/// <b>카드는 아무것도 결정하지 않는다.</b> 무엇을 보여줄지·누를 수 있는지는 전부
/// 밖에서 받는다 — 그래야 카드 아트가 나왔을 때 이 파일만 프리팹 방식으로 갈아끼우면 된다.
///
/// 코드로 조립하지만 MonoBehaviour 라서, 나중에 프리팹을 만들고 슬롯만 물려도 그대로 돈다.
///
/// <b>연출은 전부 실제 시간으로 잰다.</b> 이 화면이 떠 있는 동안 게임은 멈춰 있어서
/// <c>Time.deltaTime</c> 이 0이다 — 그걸 쓰면 애니메이션이 영영 시작되지 않는다.
/// </summary>
public class AugmentCardView : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    /// <summary>카드 한 장을 그리는 데 필요한 치수. 부모가 정한다.</summary>
    public struct Layout
    {
        public Vector2 CardSize;
        public float ButtonSize;
        public float IconSize;

        /// <summary>커서를 올렸을 때 커지는 배율. 0이면 기본값.</summary>
        public float HoverScale;

        /// <summary>그 크기로 따라붙는 속도. 클수록 딱딱하게 붙는다. 0이면 기본값.</summary>
        public float HoverSpeed;
    }

    /// <summary>리롤 버튼이 왜 잠겼는지. 글자를 고르는 데만 쓴다.</summary>
    public enum RerollState
    {
        Ready,

        /// <summary>이번 레벨업에 이 슬롯을 이미 썼다.</summary>
        SlotUsed,

        /// <summary>보유량이 0이다.</summary>
        Empty,

        /// <summary>바꿔 넣을 다른 증강이 없다.</summary>
        NoAlternative
    }

    public enum CardRarity
    {
        Normal,
        Hotfix,
        Unsafe
    }

    public AugmentData Data { get; private set; }
    public CardRarity Rarity { get; private set; }
    public event System.Action<AugmentCardView, bool> FocusChanged;

    // ── 조각들 ────────────────────────────────────────────
    //
    // [SerializeField] 로 열어둔 이유 — 이 카드를 프리팹으로 만들면 코드가 조립하지 않으므로
    // 인스펙터에서 손으로 물려야 한다. 코드로 만드는 경로에서는 Create 가 그대로 채운다.

    [Header("버튼")]
    [SerializeField] Button choose;
    [SerializeField] Button reroll;

    [Header("본문")]
    [SerializeField] Image icon;
    [SerializeField] TMP_Text iconFallback;
    [SerializeField] TMP_Text nameText;
    [SerializeField] TMP_Text categoryText;
    [SerializeField] TMP_Text levelText;
    [SerializeField] TMP_Text descriptionText;

    [Header("태그 칩")]
    [Tooltip("태그 칩이 놓일 줄. 비우면 카테고리 글자 바로 아래에 만든다.\n" +
             "프리팹에서 빈 오브젝트를 만들어 물리면 그 자리·크기를 그대로 쓴다.")]
    [SerializeField] RectTransform tagRow;

    [SerializeField] TagChipStyle tagStyle = TagChipStyle.Filled;
    [Min(8f)] [SerializeField] float tagFontSize = 28f;

    [Tooltip("글자 좌우 여백(px).")]
    [Min(0f)] [SerializeField] float tagPadding = 12f;

    [Tooltip("칩 사이 간격(px).")]
    [Min(0f)] [SerializeField] float tagSpacing = 10f;

    [Tooltip("TagRow 를 코드가 만들 때의 높이(px). 프리팹에 TagRow 를 물렸으면 그 높이를 따른다.")]
    [Min(10f)] [SerializeField] float tagRowHeight = 44f;

    [Header("리롤 버튼 속")]
    [SerializeField] Image rerollIconImage;
    [SerializeField] TMP_Text rerollLabel;

    public Button Choose => choose;
    public Button Reroll => reroll;

    // ── 길잡이(추천·잠금·보유) ─────────────────────────────
    //
    // 코드로 덧붙인다 — 카드 프리팹을 고치지 않아도 어느 카드에나 붙는다.

    static readonly Color Gold = new(1f, 0.82f, 0.25f);

    /// <summary>검색 증강이 없어 지금은 고를 수 없는 카드.</summary>
    public bool Locked { get; private set; }

    bool recommended;
    UnityEngine.UI.Outline goldInner;
    UnityEngine.UI.Outline goldOuter;
    TMP_Text recommendLabel;
    TMP_Text ownedBadge;
    Image lockShade;
    TMP_Text lockText;
    float lockFlash;

    Image terminalBevel;
    Image terminalLed;
    Image rerollBevel;

    RectTransform root;
    CanvasGroup group;

    UiTheme theme;
    Layout layout;
    float spinTime;

    // ── 연출 ──────────────────────────────────────────────

    /// <summary>Layout 에 값이 안 들어왔을 때 쓸 기본. 0이면 카드가 사라져 버린다.</summary>
    const float DefaultHoverScale = 1.04f;
    const float DefaultScaleSpeed = 14f;

    float HoverScale => layout.HoverScale > 0f ? layout.HoverScale : DefaultHoverScale;
    float ScaleSpeed => layout.HoverSpeed > 0f ? layout.HoverSpeed : DefaultScaleSpeed;

    /// <summary><see cref="PlaceAt"/> 이 정한 제자리. 등장 연출이 여기로 올라온다.</summary>
    Vector2 restPosition;

    bool over;
    bool selected;

    /// <summary>
    /// 제어권이 있는 장치의 신호만 본다 — 둘을 더하면 커서가 올라간 카드와
    /// 방향키가 고른 카드가 동시에 커져서, Enter 가 어느 쪽을 누를지 알 수 없다.
    ///
    /// 크기는 <see cref="Update"/> 가 매 프레임 따라가므로 제어권이 바뀌면 저절로 맞춰진다.
    /// </summary>
    bool Focused => UiFocus.MouseDriving ? over : selected;

    Coroutine appearing;

    /// <summary>선택 반응(부풀기·사라지기) 코루틴.</summary>
    Coroutine reacting;

    /// <summary>반응 연출이 크기를 맡고 있는가. 켜져 있으면 호버 크기 추적을 멈춘다.</summary>
    bool reacted;

    /// <summary>이 카드가 실제로 차지하는 크기. 프리팹에서 키웠으면 그 값이 나온다.</summary>
    public Vector2 Size => root != null ? root.rect.size : layout.CardSize;

    // ── 조립 ──────────────────────────────────────────────

    /// <summary>빈 오브젝트를 만들고 카드를 조립해 돌려준다.</summary>
    public static AugmentCardView Create(Transform parent, string name, UiTheme theme,
                                         TMP_FontAsset font, Layout layout,
                                         Sprite rerollIcon, float spinTime)
    {
        // 테두리가 곧 버튼 판정면이다 — 마우스를 올리면 테두리만 강조색이 된다
        Image border = UiFactory.CreateImage(name, parent, theme.line);
        border.raycastTarget = true;

        AugmentCardView view = border.gameObject.AddComponent<AugmentCardView>();

        view.theme = theme;
        view.layout = layout;
        view.spinTime = spinTime;
        view.root = (RectTransform)border.transform;

        // 오른 값에 강조색을 입힌다. 문구 해석기는 테마를 모르므로 여기서 알려준다
        AugmentText.ChangeColor = "#" + ColorUtility.ToHtmlStringRGB(theme.accent);

        UiFactory.Place(view.root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        Vector2.zero, layout.CardSize);

        view.choose = border.gameObject.AddComponent<Button>();
        view.choose.targetGraphic = border;
        view.choose.transition = Selectable.Transition.ColorTint;
        view.choose.colors = new ColorBlock
        {
            normalColor = theme.line,
            highlightedColor = theme.accent,
            pressedColor = theme.surfaceDim,
            selectedColor = theme.accent,
            disabledColor = UiTheme.Fade(theme.dim, 0.5f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f
        };

        view.BuildBody(border.transform, font);
        view.BuildRerollButton(font, rerollIcon);
        view.DecorateTerminalChrome();

        return view;
    }

    /// <summary>
    /// 프리팹으로 만든 카드를 쓸 때. 조립은 이미 끝나 있으니 배경만 알려준다.
    ///
    /// <b>크기·색·여백을 여기서 덮어쓰지 않는다.</b> 씬에서 다듬은 것을 코드가
    /// 되돌리면 프리팹으로 만든 의미가 없다 — 테마 색이 필요한 글자만 갱신 때 칠한다.
    /// </summary>
    public void Adopt(UiTheme theme, Layout layout, float spinTime)
    {
        this.theme = theme;
        this.layout = layout;
        this.spinTime = spinTime;

        root = (RectTransform)transform;

        // 인스펙터에서 물리는 것을 빠뜨렸을 때를 위한 예비. 없으면 조용히 안 눌린다
        if (choose == null) choose = GetComponent<Button>();

        if (reroll == null)
        {
            Transform t = transform.Find("RerollButton");
            if (t != null) reroll = t.GetComponent<Button>();
        }

        if (tagRow == null && categoryText != null) tagRow = BuildTagRowBelow(categoryText.rectTransform);

        ApplyDotFont();
        DecorateTerminalChrome();
        WarnIfIncomplete();
    }

    void ApplyDotFont()
    {
        TMP_FontAsset dotFont = UiTheme.Current != null ? UiTheme.Current.mono : null;
        if (dotFont == null) return;

        foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true))
            if (t != null) t.font = dotFont;

        if (descriptionText != null)
        {
            descriptionText.textWrappingMode = TextWrappingModes.Normal;
            descriptionText.enableAutoSizing = true;
            descriptionText.fontSizeMin = 24f;
            descriptionText.fontSizeMax = 36f;
            descriptionText.lineSpacing = 6f;
        }
        if (nameText != null)
        {
            nameText.enableAutoSizing = true;
            nameText.fontSizeMin = 30f;
            nameText.fontSizeMax = 46f;
        }
    }

    /// <summary>프리팹에서 빠뜨린 칸을 조용히 넘어가지 않게 한다.</summary>
    void WarnIfIncomplete()
    {
        string missing = "";

        if (choose == null) missing += " Choose";
        if (nameText == null) missing += " Name";
        if (descriptionText == null) missing += " Description";
        if (icon == null) missing += " Icon";

        if (missing.Length > 0)
            Debug.LogWarning($"[AugmentCardView] 프리팹에 안 물린 칸:{missing}", this);
    }

    void BuildBody(Transform border, TMP_FontAsset font)
    {
        float width = layout.CardSize.x;

        Image inner = UiFactory.CreateImage("Inner", border, theme.surface);
        UiFactory.Stretch((RectTransform)inner.transform, Vector2.zero, Vector2.one,
                          new Vector2(8f, 8f), new Vector2(-8f, -8f));

        Image iconSlot = UiFactory.CreateImage("IconSlot", inner.transform, theme.surfaceDim);
        UiFactory.Place((RectTransform)iconSlot.transform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -70f), new Vector2(300f, 300f));

        icon = UiFactory.CreateImage("Icon", iconSlot.transform, Color.white);   // 스프라이트 원색 유지
        icon.preserveAspect = true;
        UiFactory.Stretch((RectTransform)icon.transform, Vector2.zero, Vector2.one,
                          new Vector2(12f, 12f), new Vector2(-12f, -12f));

        iconFallback = UiFactory.CreateText("IconFallback", iconSlot.transform, font,
                                            150f, theme.dim, TextAlignmentOptions.Center);
        UiFactory.Stretch((RectTransform)iconFallback.transform, Vector2.zero, Vector2.one);

        nameText = UiFactory.CreateText("Name", inner.transform, font,
                                        64f, theme.text, TextAlignmentOptions.Center);
        nameText.fontStyle = FontStyles.Bold;

        // 긴 증강 이름이 카드 밖으로 나가지 않게
        nameText.enableAutoSizing = true;
        nameText.fontSizeMax = 64f;
        nameText.fontSizeMin = 34f;
        UiFactory.Place((RectTransform)nameText.transform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -420f), new Vector2(width - 60f, 90f));

        categoryText = UiFactory.CreateText("Category", inner.transform, font,
                                            42f, theme.text, TextAlignmentOptions.Center);
        UiFactory.Place((RectTransform)categoryText.transform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -515f), new Vector2(width - 60f, 60f));

        tagRow = BuildTagRowBelow(categoryText.rectTransform);

        levelText = UiFactory.CreateText("LevelInfo", inner.transform, font,
                                         40f, theme.dim, TextAlignmentOptions.Center);
        UiFactory.Place((RectTransform)levelText.transform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -632f), new Vector2(width - 60f, 55f));

        descriptionText = UiFactory.CreateText("Description", inner.transform, font,
                                               44f, theme.text, TextAlignmentOptions.Top);
        UiFactory.Stretch((RectTransform)descriptionText.transform,
                          Vector2.zero, Vector2.one,
                          new Vector2(45f, 40f), new Vector2(-45f, -712f));

        // 설명 길이는 증강마다 제각각이다. 칸을 넘기느니 글자를 줄인다 —
        // 잘라내면 어느 수치가 사라졌는지 플레이어가 알 수 없다
        descriptionText.enableAutoSizing = true;
        descriptionText.fontSizeMax = 44f;
        descriptionText.fontSizeMin = 24f;
    }

    /// <summary>카드 바로 아래 붙는 정사각형 리롤 버튼. 카드와 함께 움직이도록 자식으로 둔다.</summary>
    void BuildRerollButton(TMP_FontAsset font, Sprite rerollIcon)
    {
        Image border = UiFactory.CreateImage("RerollButton", root, theme.line);
        border.raycastTarget = true;

        UiFactory.Place((RectTransform)border.transform,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -30f),
                        new Vector2(layout.ButtonSize, layout.ButtonSize));

        reroll = border.gameObject.AddComponent<Button>();
        reroll.targetGraphic = border;
        reroll.transition = Selectable.Transition.ColorTint;
        reroll.colors = new ColorBlock
        {
            normalColor = theme.line,
            highlightedColor = theme.accent,   // 마우스를 올리면 테두리가 살아난다
            pressedColor = theme.surfaceDim,
            selectedColor = theme.accent,
            disabledColor = UiTheme.Fade(theme.dim, 0.35f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f
        };

        // 안쪽을 덮어 테두리만 띠로 남긴다. 이 이미지는 색이 안 변하므로 대비가 유지된다
        Image inner = UiFactory.CreateImage("Inner", border.transform, theme.surfaceDim);
        inner.raycastTarget = false;
        UiFactory.Stretch((RectTransform)inner.transform, Vector2.zero, Vector2.one,
                          new Vector2(4f, 4f), new Vector2(-4f, -4f));

        if (rerollIcon != null)
        {
            rerollIconImage = UiFactory.CreateImage("Icon", inner.transform, theme.text);
            rerollIconImage.sprite = rerollIcon;
            rerollIconImage.preserveAspect = true;

            // 한가운데 고정. 회전축이 곧 버튼 한가운데가 된다
            UiFactory.Place((RectTransform)rerollIconImage.transform,
                            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                            Vector2.zero, new Vector2(layout.IconSize, layout.IconSize));

            // 아이콘이 있으면 글자는 만들지 않는다. 남은 수는 하단 표시가 이미 보여준다
            return;
        }

        rerollLabel = UiFactory.CreateText("Label", inner.transform, font,
                                           26f, theme.text, TextAlignmentOptions.Center);
        UiFactory.Stretch((RectTransform)rerollLabel.transform, Vector2.zero, Vector2.one,
                          new Vector2(6f, 6f), new Vector2(-6f, -6f));
        rerollLabel.text = "REROLL";
    }

    // ── 보이기 ────────────────────────────────────────────

    public bool IsShown => gameObject.activeSelf;

    public void Show(bool on) => gameObject.SetActive(on);

    /// <summary>
    /// 꺼질 때 연출 상태를 되돌린다.
    ///
    /// 등장 도중에 꺼지면 코루틴이 멈춘 자리에서 끝나므로, 그대로 두면
    /// <b>다음에 켤 때 투명하거나 어긋난 자리에서 시작</b>한다.
    /// </summary>
    void OnDisable()
    {
        UiFocus.ReportHover(gameObject, false);

        appearing = null;
        reacting = null;
        reacted = false;
        bool wasFocused = Focused;
        over = false;
        selected = false;
        if (wasFocused) FocusChanged?.Invoke(this, false);

        transform.localScale = Vector3.one;

        if (group != null) group.alpha = 1f;
    }

    public void PlaceAt(float x)
    {
        restPosition = new Vector2(x, 0f);
        root.anchoredPosition = restPosition;
    }

    // ── 연출 ──────────────────────────────────────────────

    /// <summary>
    /// 아래에서 올라오며 나타난다. 카드마다 <paramref name="delay"/> 를 어긋나게 주면
    /// 세 장이 차례로 뽑히는 것처럼 읽힌다 — 한꺼번에 뜨면 그냥 화면이 바뀐 것으로 보인다.
    /// </summary>
    public void PlayAppear(float delay, float duration, float rise)
    {
        if (appearing != null) StopCoroutine(appearing);
        if (reacting != null) StopCoroutine(reacting);

        // 지난 라운드의 반응이 남아 있으면 투명하거나 작은 채로 다시 뜬다
        reacting = null;
        reacted = false;
        transform.localScale = Vector3.one;

        appearing = StartCoroutine(Appear(delay, duration, rise));
    }

    System.Collections.IEnumerator Appear(float delay, float duration, float rise)
    {
        Group().alpha = 0f;
        root.anchoredPosition = restPosition + new Vector2(0f, -rise);

        for (float t = 0f; t < delay; t += Time.unscaledDeltaTime) yield return null;

        UiSound.Play(UiCue.CardAppear);

        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            // 끝에서 부드럽게 멎는다. 등속이면 툭 멈춘 것처럼 보인다
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / duration), 3f);

            group.alpha = k;
            root.anchoredPosition = restPosition + new Vector2(0f, -rise * (1f - k));

            yield return null;
        }

        group.alpha = 1f;
        root.anchoredPosition = restPosition;

        appearing = null;
    }

    /// <summary>
    /// 고른 카드가 한 번 부풀었다 가라앉는다.
    ///
    /// 소리만 나고 화면이 그대로면 "눌렸나?" 를 의심하게 된다.
    /// 이 게임에서 증강을 고르는 건 가장 중요한 순간이라 몸짓이 있어야 한다.
    /// </summary>
    public void PlayPicked(float duration, float punch = 1.18f)
    {
        if (reacting != null) StopCoroutine(reacting);

        reacting = StartCoroutine(Picked(duration, punch));
    }

    /// <summary>안 고른 카드들이 빠진다. 고른 것만 남아 눈이 그리로 간다.</summary>
    public void PlayDismiss(float duration)
    {
        if (reacting != null) StopCoroutine(reacting);

        reacting = StartCoroutine(Dismiss(duration));
    }

    System.Collections.IEnumerator Picked(float duration, float punch)
    {
        reacted = true;

        Vector3 from = transform.localScale;

        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / duration);

            // 한 번 솟았다 제자리로. 사인 반주기라 시작과 끝이 모두 1이다
            float pop = 1f + (punch - 1f) * Mathf.Sin(k * Mathf.PI);

            transform.localScale = Vector3.Lerp(from, Vector3.one, k) * pop;

            yield return null;
        }

        transform.localScale = Vector3.one;
        reacting = null;
    }

    System.Collections.IEnumerator Dismiss(float duration)
    {
        reacted = true;

        CanvasGroup g = Group();
        float from = g.alpha;
        Vector3 scale = transform.localScale;

        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / duration);

            g.alpha = Mathf.Lerp(from, 0f, k);
            transform.localScale = Vector3.Lerp(scale, Vector3.one * 0.92f, k);

            yield return null;
        }

        g.alpha = 0f;
        reacting = null;
    }

    void Update()
    {
        AnimateAdvice();

        // 선택 연출이 도는 동안은 크기를 넘겨준다. 안 그러면 서로 밀고 당긴다
        if (reacted) return;

        // 커졌다 작아지는 것만 매 프레임 따라간다. 멈춘 화면이라 실제 시간으로
        float target = Focused ? HoverScale : 1f;

        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * target,
                                            1f - Mathf.Exp(-ScaleSpeed * Time.unscaledDeltaTime));
    }

    // 마우스 호버와 키보드 포커스를 같은 사건으로 본다 — NeonTextButton 과 같은 규칙

    public void OnPointerEnter(PointerEventData eventData)
    {
        UiFocus.ReportHover(gameObject, true);

        SetOver(true);

        // 커서를 올린 카드를 곧바로 선택해 둔다. 화면에서 커진 카드와 Enter 가 고르는 카드를 맞춘다
        if (choose != null && choose.IsInteractable() && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        UiFocus.ReportHover(gameObject, false);

        SetOver(false);
    }
    public void OnSelect(BaseEventData eventData) => SetSelected(true);
    public void OnDeselect(BaseEventData eventData) => SetSelected(false);

    void SetOver(bool value)
    {
        if (over == value) return;

        bool was = Focused;
        over = value;

        if (Focused != was)
        {
            if (Focused) UiSound.Play(UiCue.CardHover);
            FocusChanged?.Invoke(this, Focused);
        }
    }

    void SetSelected(bool value)
    {
        if (selected == value) return;

        bool was = Focused;
        selected = value;

        if (Focused != was)
        {
            if (Focused) UiSound.Play(UiCue.CardHover);
            FocusChanged?.Invoke(this, Focused);
        }
    }

    /// <summary>
    /// 테두리를 그 증강의 분류 색으로 물들인다.
    ///
    /// 평소에는 흐리게, 고르려 할 때 제 색으로 튄다 — 세 장이 깔렸을 때
    /// 글자를 읽기 전에 <b>색만 보고도 무슨 종류인지</b> 알 수 있어야 고르는 재미가 산다.
    /// </summary>
    void TintBorder(Color tint)
    {
        if (choose == null) return;

        ColorBlock colors = choose.colors;

        colors.normalColor = Color.Lerp(theme.line, tint, 0.35f);
        colors.highlightedColor = tint;
        colors.selectedColor = tint;
        colors.pressedColor = Color.Lerp(tint, Color.white, 0.4f);
        colors.disabledColor = UiTheme.Fade(theme.dim, 0.5f);
        colors.colorMultiplier = 1f;

        choose.colors = colors;
    }

    /// <summary>알파를 만지려면 CanvasGroup 이 필요하다. 프리팹에 없으면 여기서 붙인다.</summary>
    CanvasGroup Group()
    {
        if (group == null && !TryGetComponent(out group))
            group = gameObject.AddComponent<CanvasGroup>();

        return group;
    }

    /// <summary>카드에 증강 하나를 싣는다.</summary>
    public void Fill(AugmentData data, AugmentManager owned)
    {
        Data = data;
        Rarity = CardRarity.Normal;
        ApplyDotFont();
        ApplyAdvice(data, owned);

        bool hasIcon = data.icon != null;
        icon.enabled = hasIcon;
        iconFallback.gameObject.SetActive(!hasIcon);

        if (hasIcon) icon.sprite = data.icon;
        else iconFallback.text = string.IsNullOrEmpty(data.displayName)
                                    ? "?" : data.displayName[..1];

        nameText.text = string.IsNullOrEmpty(data.displayName) ? data.name : data.displayName;

        // 증강 고유색 — 아이콘과 같은 색으로 테두리·분류 글자를 물들인다
        Color own = AugmentPalette.TryGet(data, out Color c) ? c : theme.ColorOf(data.category);

        // 이름 아래 한 줄 — 공격·탐색·연쇄 중 하나면 그 역할을, 아니면(아이템 등) 원래 분류 글자를 쓴다
        // 공격은 정해진 다섯 계열만. 탐색·연쇄는 분류 그대로, 나머지 증강은 보조
        AugmentAdvice.Role role = AugmentAdvice.RoleOf(data);
        string roleName = null;
        AugmentTag roleTag = AugmentTag.Support;
        if (role == AugmentAdvice.Role.Search)      { roleName = "탐색"; roleTag = AugmentTag.Mark; }
        else if (role == AugmentAdvice.Role.Chain)  { roleName = "전파"; roleTag = AugmentTag.Chain; }
        else if (role == AugmentAdvice.Role.Control){ roleName = "제어"; roleTag = AugmentTag.Knockback; }
        else if (role == AugmentAdvice.Role.Attack)
        {
            if (AugmentAdvice.IsCoreAttack(data)) { roleName = "공격"; roleTag = AugmentTag.Attack; }
            else                                  { roleName = "보조"; roleTag = AugmentTag.Support; }
        }

        categoryText.gameObject.SetActive(true);
        if (roleName != null)
        {
            categoryText.text = $"<b>[ {roleName} ]</b>";
            categoryText.color = AugmentTagStyle.ColorOf(roleTag);
        }
        else
        {
            categoryText.text = $"[ {CategoryLabel(data.category)} ]";
            categoryText.color = own;
        }

        // 레이블 띠 — 역할 줄 바로 밑. 옛 줄은 끈다
        if (tagRow != null) tagRow.gameObject.SetActive(false);
        BuildLabelBadges(data.tags);

        TintBorder(own);

        if (data.instantEffect != InstantItemEffect.None)
        {
            levelText.text = "즉시 사용";
            descriptionText.text = AugmentText.Describe(data, 1);
            return;
        }

        AugmentRunner mine = owned != null ? owned.Find(data) : null;
        int current = mine != null ? mine.Instance.Level : 0;
        int nextLevel = current + 1;

        levelText.color = theme.dim;

        bool last = mine != null && nextLevel >= mine.Instance.MaxLevel;

        // ★ 전역(AugmentText.ChangeColor)을 쓰지 않는다. 그것이 비어 있으면
        //   <color=> 라는 깨진 태그가 되어 글자로 그대로 찍힌다. 여기서는 테마에서 직접 뽑는다
        string maxColor = "#" + ColorUtility.ToHtmlStringRGB(theme.good);
        string accent   = "#" + ColorUtility.ToHtmlStringRGB(theme.accent);

        levelText.text = mine == null
                ? $"<color={accent}>신규 획득</color>"
            : last
                ? $"Lv {current} → <color={maxColor}>Lv {nextLevel} MAX</color>"
            : IsMilestone(nextLevel)
                ? $"Lv {current} → <color={accent}>Lv {nextLevel} MAJOR</color>"
                : $"Lv {current} → Lv {nextLevel}";

        // 만렙으로 가는 카드는 바뀌는 수치도 같은 색으로 물들인다.
        // ★ ChangeColor 는 전역이라 반드시 원래대로 되돌려야 다음 카드가 안 물든다
        //   (평소 값은 AugmentSelectUI.Awake 가 채운다)
        string carryColor = AugmentText.ChangeColor;
        if (last) AugmentText.ChangeColor = maxColor;

        // 이미 가진 증강이면 무엇이 오르는지 나란히 보여준다. 신규면 한쪽 값만
        string bodyText = AugmentText.Compare(data, current, nextLevel);

        if (AugmentSynergy.PreviewUnlock(data, owned, out string synName, out string synDesc))
            bodyText += $"\n\n<color=#FFD54A>★ 시너지 완성: {synName}</color>\n<size=82%><color=#A5F3FC>{synDesc}</color></size>";
        else if (AugmentSynergy.PreviewHint(data, owned, out string hintName))
            bodyText += $"\n\n<size=84%><color=#7DD3FC>◇ 시너지 연계: {hintName}</color></size>";

        descriptionText.text = bodyText;

        AugmentText.ChangeColor = carryColor;
    }

    static readonly HashSet<string> CoreAttackIds = new() { "BASH", "BRUTE_FORCE", "C_LAN", "ITERATION", "PYTHON" };

    /// <summary>"공격"으로 보일 증강인가 — 진화형은 원본을 따른다.</summary>
    static bool IsCoreAttack(AugmentData data)
    {
        AugmentData d = data;
        if (d != null && d.rootAugment != null && d.rootAugment != d) d = d.rootAugment;
        return d != null && !string.IsNullOrEmpty(d.id) && CoreAttackIds.Contains(d.id.ToUpperInvariant());
    }

    // ── 레이블 띠 (역할 줄 밑) ─────────

    RectTransform badgeStrip;
    readonly List<GameObject> badges = new();

    const float BadgeHeight = 54f;
    const float BadgeFont = 30f;
    const float BadgePad = 26f;
    const float BadgeGap = 10f;

    /// <summary>
    /// 레이블을 카드 맨 위 층에 새로 그린다. 레이아웃 그룹을 쓰지 않고 폭·위치를 직접 계산한다.
    /// 자체 Canvas(정렬 덮어쓰기)를 달아 카드 안 다른 어떤 그림보다 위에 그려진다.
    /// </summary>
    void BuildLabelBadges(List<AugmentTag> tags)
    {
        foreach (GameObject b in badges) if (b != null) Destroy(b);
        badges.Clear();

        if (tags == null || tags.Count == 0)
        {
            if (badgeStrip != null) badgeStrip.gameObject.SetActive(false);
            return;
        }

        RectTransform card = (RectTransform)transform;
        TMP_FontAsset font = categoryText != null && categoryText.font != null ? categoryText.font
                           : (UiTheme.Current != null ? UiTheme.Current.mono : null);

        if (badgeStrip == null)
        {
            var go = new GameObject("LabelBadges", typeof(RectTransform));
            go.transform.SetParent(card, false);
            badgeStrip = (RectTransform)go.transform;
            badgeStrip.anchorMin = badgeStrip.anchorMax = new Vector2(0.5f, 0.5f);
            badgeStrip.pivot = new Vector2(0.5f, 0.5f);

            var c = go.AddComponent<Canvas>();
            c.overrideSorting = true;
            c.sortingOrder = 30000;
        }

        badgeStrip.gameObject.SetActive(true);
        badgeStrip.SetAsLastSibling();

        // 역할 줄(categoryText) 바로 아래 — 카드 좌표로
        Vector2 at = new(0f, 0f);
        RectTransform anchorRt = categoryText != null ? categoryText.rectTransform : (icon != null ? icon.rectTransform : null);
        if (anchorRt != null)
        {
            Rect r = anchorRt.rect;
            Vector3 world = anchorRt.TransformPoint(new Vector3(r.center.x, r.yMin, 0f));
            Vector3 local = card.InverseTransformPoint(world);
            at = new Vector2(local.x, local.y - BadgeHeight * 0.5f - 4f);
        }
        badgeStrip.anchoredPosition = at;

        // 정렬·중복 제거
        var list = new List<AugmentTag>();
        foreach (AugmentTag tag in tags)
            if (!list.Contains(tag) && list.Count < AugmentData.MaxTags) list.Add(tag);
        list.Sort((a, b) => AugmentTagStyle.Priority(a).CompareTo(AugmentTagStyle.Priority(b)));

        // 폭 계산
        var widths = new float[list.Count];
        var labels = new TMP_Text[list.Count];
        float total = 0f;
        for (int i = 0; i < list.Count; i++)
        {
            Color tint = AugmentTagStyle.ColorOf(list[i]);

            var chipGo = new GameObject($"Badge {list[i]}", typeof(RectTransform), typeof(Image));
            chipGo.transform.SetParent(badgeStrip, false);
            badges.Add(chipGo);
            var img = chipGo.GetComponent<Image>();
            img.color = tint;
            img.raycastTarget = false;

            // 검은 테두리 + 같은 색 번짐 — 아이콘 위에 얹혀도 또렷하게
            var edge = chipGo.AddComponent<Outline>();
            edge.effectColor = new Color(0f, 0f, 0f, 0.9f);
            edge.effectDistance = new Vector2(3f, -3f);
            var glow = chipGo.AddComponent<Shadow>();
            glow.effectColor = new Color(tint.r, tint.g, tint.b, 0.55f);
            glow.effectDistance = new Vector2(0f, -6f);

            TMP_Text l = UiFactory.CreateText("Label", chipGo.transform, font, BadgeFont,
                                              new Color(0.04f, 0.04f, 0.06f), TextAlignmentOptions.Center);
            l.fontStyle = FontStyles.Bold;
            l.text = AugmentTagStyle.Label(list[i]);
            l.textWrappingMode = TextWrappingModes.NoWrap;
            l.raycastTarget = false;
            // 칸이 모자라면 글자가 알아서 줄어든다 — 잘리지 않게
            l.enableAutoSizing = true;
            l.fontSizeMax = BadgeFont;
            l.fontSizeMin = 16f;
            l.margin = Vector4.zero;
            UiFactory.Stretch(l.rectTransform, Vector2.zero, Vector2.one);
            labels[i] = l;

            float w = l.GetPreferredValues(l.text, 9999f, BadgeHeight).x * 1.12f + BadgePad * 2f;
            if (w < BadgeHeight * 1.4f) w = BadgeHeight * 1.4f;
            widths[i] = w;
            total += w;
        }
        total += BadgeGap * (list.Count - 1);

        // 카드 폭을 넘으면 글자를 줄인다
        float maxW = card.rect.width > 0f ? card.rect.width - 24f : total;
        float shrink = total > maxW ? maxW / total : 1f;

        float x = -total * shrink * 0.5f;
        for (int i = 0; i < list.Count; i++)
        {
            float w = widths[i] * shrink;
            var rt = (RectTransform)badges[i].transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(w, BadgeHeight);
            rt.anchoredPosition = new Vector2(x, 0f);
            if (shrink < 1f) labels[i].fontSizeMax = BadgeFont * Mathf.Max(0.6f, shrink);
            x += w + BadgeGap * shrink;
        }
        badgeStrip.sizeDelta = new Vector2(total * shrink, BadgeHeight);
    }

    System.Collections.IEnumerator DumpBadgesNextFrame(AugmentData data)
    {
        yield return null;
        if (badgeStrip == null) { Debug.Log($"[BadgeDump] {data.name} no strip"); yield break; }
        var sb = new System.Text.StringBuilder();
        sb.Append($"[BadgeDump] {data.name} active={badgeStrip.gameObject.activeInHierarchy} pos={badgeStrip.anchoredPosition} " +
                  $"size={badgeStrip.rect.size} badges={badges.Count} scale={badgeStrip.lossyScale}");
        foreach (GameObject b in badges)
        {
            var rt = (RectTransform)b.transform;
            sb.Append($" | {b.name} w={rt.rect.width:0} act={b.activeInHierarchy}");
        }
        Debug.Log(sb.ToString());
    }

    // ── 길잡이 ──────────────────────────────────────────

    /// <summary>
    /// 보유 개수·추천 테두리·잠금을 이 카드에 맞춘다. <see cref="Fill"/> 이 부른다.
    /// </summary>
    void ApplyAdvice(AugmentData data, AugmentManager owned)
    {
        EnsureAdviceParts();

        bool item = AugmentAdvice.RoleOf(data) == AugmentAdvice.Role.Item;

        // 상단 보유 표시 — 몇 번 먹었는지(= 레벨)
        AugmentRunner mine = owned != null && !item ? owned.Find(data) : null;
        int have = mine != null ? mine.Instance.Level : 0;
        ownedBadge.gameObject.SetActive(!item);
        ownedBadge.text = have > 0 ? $"보유 ×{have}" : "NEW";
        ownedBadge.color = have > 0 ? theme.text : theme.accent;

        Locked = !item && AugmentAdvice.Locked(data, owned);

        // 추천은 선택 화면이 카드 전체를 보고 한 장만 정한다(SetRecommended). 새로 실리면 일단 끈다
        SetRecommended(false, null);

        lockShade.gameObject.SetActive(Locked);
        lockText.gameObject.SetActive(Locked);
        lockText.text = LockedLine;
        lockFlash = 0f;

        // 흑백처럼 — 아이콘을 회색으로 죽인다. 어두운 막이 위를 덮는다
        if (icon != null) icon.color = Locked ? new Color(0.35f, 0.35f, 0.35f, 1f) : Color.white;
        RefreshTerminalChrome();
    }

    const string LockedLine = "[ LOCKED ]\n탐색 증강 필요";

    /// <summary>
    /// 황금 테두리와 추천 이유. 선택 화면이 깔린 카드들을 비교해 가장 나은 한 장에만 켠다.
    /// </summary>
    public void SetRecommended(bool on, string reason)
    {
        EnsureAdviceParts();

        recommended = on && !Locked;
        goldInner.enabled = goldOuter.enabled = recommended;
        recommendLabel.gameObject.SetActive(recommended);
        recommendLabel.text = string.IsNullOrEmpty(reason) ? "★ 추천" : $"★ 추천 · {reason}";
        RefreshTerminalChrome();
    }

    public void SetRarity(CardRarity rarity)
    {
        Rarity = rarity;
        EnsureAdviceParts();

        if (rarity == CardRarity.Normal || Locked)
        {
            RefreshTerminalChrome();
            return;
        }

        if (rarity == CardRarity.Hotfix)
        {
            TintBorder(Gold);
            if (ownedBadge != null)
            {
                ownedBadge.gameObject.SetActive(true);
                ownedBadge.text = "★ HOTFIX (+2 Lv)";
                ownedBadge.color = Gold;
            }
            if (descriptionText != null)
                descriptionText.text += "\n\n<color=#FFD54A>★ HOTFIX: 즉시 +1 보너스 레벨업 (만렙 시 +35 BIT · HP +20%)</color>";
        }
        else if (rarity == CardRarity.Unsafe)
        {
            Color crimson = new(1f, 0.30f, 0.42f);
            TintBorder(crimson);
            if (ownedBadge != null)
            {
                ownedBadge.gameObject.SetActive(true);
                ownedBadge.text = "⚠ UNSAFE { }";
                ownedBadge.color = crimson;
            }
            if (descriptionText != null)
                descriptionText.text += "\n\n<color=#FF5577>⚠ UNSAFE: 모든 피해 +10% · 치명타 +4% / 최대 체력 -10%</color>";
        }

        RefreshTerminalChrome();
    }

    void DecorateTerminalChrome()
    {
        if (root == null) return;

        if (terminalBevel == null)
        {
            terminalBevel = UiFactory.CreateImage("TerminalBevel", root, TerminalUi.TerminalCyan);
            terminalBevel.sprite = TerminalUi.GetBevelFrameSprite();
            terminalBevel.type = Image.Type.Sliced;
            terminalBevel.raycastTarget = false;
            UiFactory.Stretch(terminalBevel.rectTransform, Vector2.zero, Vector2.one);
        }

        if (terminalLed == null)
        {
            terminalLed = UiFactory.CreateImage("TerminalLed", root, TerminalUi.NeonGreen);
            terminalLed.sprite = TerminalUi.GetPixelSprite();
            terminalLed.raycastTarget = false;
            UiFactory.Place(terminalLed.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                            new Vector2(-18f, -18f), new Vector2(14f, 14f));
        }

        if (reroll != null && rerollBevel == null)
        {
            rerollBevel = UiFactory.CreateImage("RerollBevel", reroll.transform, TerminalUi.DeepTeal);
            rerollBevel.sprite = TerminalUi.GetBevelFrameSprite();
            rerollBevel.type = Image.Type.Sliced;
            rerollBevel.raycastTarget = false;
            UiFactory.Stretch(rerollBevel.rectTransform, Vector2.zero, Vector2.one);
        }

        RefreshTerminalChrome();
    }

    void RefreshTerminalChrome()
    {
        Graphic bg = choose != null ? choose.targetGraphic : GetComponent<Image>();
        if (bg != null) bg.color = TerminalUi.CardFace;
        Transform innerTr = transform.Find("Inner");
        if (innerTr != null && innerTr.TryGetComponent(out Image innerImg))
            innerImg.color = TerminalUi.CardFace;

        Color accent = Locked ? TerminalUi.RansomCrimson
                     : Rarity == CardRarity.Hotfix ? TerminalUi.NeonGreen
                     : Rarity == CardRarity.Unsafe ? TerminalUi.BashMagenta
                     : recommended ? TerminalUi.RansomGold
                     : TerminalUi.TerminalCyan;

        if (terminalBevel != null) terminalBevel.color = accent;
        if (terminalLed != null) terminalLed.color = accent;
        if (rerollBevel != null) rerollBevel.color = Locked ? TerminalUi.DeepTeal : accent;
    }

    /// <summary>잠긴 카드를 고르려 했다. 왜 안 되는지 크게 보여준다.</summary>
    public void DenyLocked()
    {
        lockFlash = 1f;
        if (lockText != null) lockText.text = "탐색 증강을\n먹어야 합니다";
    }

    void EnsureAdviceParts()
    {
        if (ownedBadge != null) return;

        TMP_FontAsset font = nameText != null ? nameText.font : (UiTheme.Current != null ? UiTheme.Current.mono : null);
        Graphic frame = choose != null ? choose.targetGraphic : GetComponent<Image>();

        // 황금 테두리 — 카드 테두리 바깥으로 두 겹 번지는 빛
        GameObject host = frame != null ? frame.gameObject : gameObject;
        goldOuter = host.AddComponent<UnityEngine.UI.Outline>();
        goldOuter.effectDistance = new Vector2(16f, -16f);
        goldOuter.useGraphicAlpha = false;
        goldInner = host.AddComponent<UnityEngine.UI.Outline>();
        goldInner.effectDistance = new Vector2(7f, -7f);
        goldInner.useGraphicAlpha = false;

        RectTransform r = (RectTransform)transform;
        float width = r.rect.width > 0f ? r.rect.width : layout.CardSize.x;

        recommendLabel = UiFactory.CreateText("Recommend", transform, font, 40f, Gold, TextAlignmentOptions.Center);
        recommendLabel.fontStyle = FontStyles.Bold;
        // 이유가 길면 줄이지 말고 글자를 줄인다
        recommendLabel.enableAutoSizing = true;
        recommendLabel.fontSizeMax = 40f;
        recommendLabel.fontSizeMin = 24f;
        recommendLabel.text = "★ 추천";
        UiFactory.Place(recommendLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 14f), new Vector2(width, 54f));
        recommendLabel.raycastTarget = false;

        ownedBadge = UiFactory.CreateText("Owned", transform, font, 38f, theme.text, TextAlignmentOptions.Center);
        ownedBadge.fontStyle = FontStyles.Bold;
        UiFactory.Place(ownedBadge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -18f), new Vector2(width - 40f, 48f));
        ownedBadge.raycastTarget = false;

        lockShade = UiFactory.CreateImage("LockShade", transform, new Color(0.05f, 0.05f, 0.06f, 0.72f));
        UiFactory.Stretch(lockShade.rectTransform, Vector2.zero, Vector2.one);
        lockShade.raycastTarget = false;

        lockText = UiFactory.CreateText("LockText", transform, font, 54f, new Color(0.85f, 0.85f, 0.88f), TextAlignmentOptions.Center);
        lockText.fontStyle = FontStyles.Bold;
        UiFactory.Stretch(lockText.rectTransform, Vector2.zero, Vector2.one);
        lockText.raycastTarget = false;

        lockShade.gameObject.SetActive(false);
        lockText.gameObject.SetActive(false);
        recommendLabel.gameObject.SetActive(false);
    }

    /// <summary>추천 테두리는 숨 쉬듯 빛나고, 잠긴 카드는 고르려 할 때 붉게 번쩍인다.</summary>
    void AnimateAdvice()
    {
        if (recommended && goldInner != null)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
            Color inner = Gold; inner.a = 0.75f + 0.25f * k;
            Color outer = Gold; outer.a = 0.18f + 0.3f * k;
            goldInner.effectColor = inner;
            goldOuter.effectColor = outer;
            recommendLabel.alpha = 0.75f + 0.25f * k;
        }

        if (Locked && lockText != null)
        {
            lockFlash = Mathf.Max(0f, lockFlash - Time.unscaledDeltaTime * 1.2f);
            lockText.color = Color.Lerp(new Color(0.85f, 0.85f, 0.88f), new Color(1f, 0.3f, 0.35f), lockFlash);
            lockText.rectTransform.localScale = Vector3.one * (1f + 0.15f * lockFlash);
            if (lockFlash <= 0f && lockText.text != LockedLine)
                lockText.text = LockedLine;
        }
    }

    /// <summary>성장폭이 큰 레벨의 간격. 1 · 4 · 7 · 10 … 이 특별 레벨이 된다.</summary>
    const int MilestoneEvery = 3;

    /// <summary>
    /// 이 레벨이 성장폭이 큰 구간인가.
    ///
    /// 표시를 두는 이유 — 레벨업이 다 똑같아 보이면 "지금 올려야 하나 다음에 올려야 하나" 를
    /// 판단할 근거가 없다. 특별 레벨을 알려주면 <b>기다렸다 몰아 올리는</b> 선택이 생긴다.
    /// Lv1 은 획득 자체가 이벤트라 제외한다.
    /// </summary>
    static bool IsMilestone(int level) => level > 1 && (level - 1) % MilestoneEvery == 0;

    /// <summary>리롤 버튼의 잠금과 글자를 상태에 맞춘다.</summary>
    /// <summary>
    /// 리롤 칸 자체를 보이거나 감춘다.
    ///
    /// 런 시작의 캐릭터 고정 증강처럼 <b>고를 여지가 없는 카드</b>에서는 감춘다 —
    /// 눌리지 않는 버튼을 남겨두면 "왜 안 되지"를 묻게 되고, 그 카드는 사실 확인 버튼이다.
    /// </summary>
    public void ShowReroll(bool on)
    {
        if (reroll != null) reroll.gameObject.SetActive(on);
    }

    public void SetRerollState(RerollState state, int left)
    {
        bool ready = state == RerollState.Ready;

        reroll.interactable = ready;

        Color tint = ready ? theme.text : theme.dim;

        if (rerollIconImage != null) rerollIconImage.color = tint;

        // 글자는 아이콘을 안 물렸을 때만 있다. 버튼이 정사각형이라 문구를 짧게 쓴다
        if (rerollLabel == null) return;

        rerollLabel.text = state switch
        {
            RerollState.SlotUsed => "USED",
            RerollState.Empty => "EMPTY",
            RerollState.NoAlternative => "NO ALT",
            _ => $"REROLL\n x{left}"
        };

        rerollLabel.color = tint;
    }

    /// <summary>
    /// 리롤 아이콘을 한 바퀴 돌린다. 선택 중에는 timeScale 이 0이라
    /// 반드시 실제 시간으로 재야 한다 — deltaTime 을 쓰면 영영 안 돈다.
    /// </summary>
    public void SpinRerollIcon()
    {
        if (rerollIconImage == null || spinTime <= 0f) return;

        StartCoroutine(Spin());
    }

    System.Collections.IEnumerator Spin()
    {
        float t = 0f;

        while (t < spinTime)
        {
            t += Time.unscaledDeltaTime;

            rerollIconImage.transform.localRotation =
                Quaternion.Euler(0f, 0f, -360f * Mathf.Clamp01(t / spinTime));

            yield return null;
        }

        rerollIconImage.transform.localRotation = Quaternion.identity;
    }

    // ── 태그 칩 ───────────────────────────────────────────

    public enum TagChipStyle
    {
        /// <summary>태그 색으로 채운 사각형 + 어두운 글자.</summary>
        Filled,

        /// <summary>어두운 사각형 + 태그 색 글자·테두리.</summary>
        Outline
    }

    readonly List<Image> chips = new();
    readonly List<AugmentTag> sortedTags = new();

    /// <summary>칩을 가운데 정렬로 늘어놓는 줄. 칩 폭은 글자 길이를 따른다.</summary>
    Vector2 tagRowHome;
    bool tagRowHomeSaved;

    /// <summary>
    /// 분류 글자를 감출 때는 레이블 줄을 그 자리로 올린다. 빈 줄이 생기지 않게.
    /// 처음 자리는 기억해 뒀다가 분류 글자를 다시 보일 때 되돌린다.
    /// </summary>
    void PlaceTagRow(bool intoCategorySlot)
    {
        if (tagRow == null || categoryText == null) return;

        if (!tagRowHomeSaved)
        {
            tagRowHome = tagRow.anchoredPosition;
            tagRowHomeSaved = true;
        }

        RectTransform cat = categoryText.rectTransform;
        tagRow.anchoredPosition = intoCategorySlot
            ? new Vector2(tagRowHome.x, cat.anchoredPosition.y - (cat.sizeDelta.y - tagRow.sizeDelta.y) * 0.5f)
            : tagRowHome;
    }

    RectTransform BuildTagRowBelow(RectTransform anchor)
    {
        RectTransform row = UiFactory.CreateRect("TagRow", anchor.parent);

        UiFactory.Place(row, anchor.anchorMin, new Vector2(0.5f, 1f),
                        anchor.anchoredPosition - new Vector2(0f, anchor.sizeDelta.y + 2f),
                        new Vector2(anchor.sizeDelta.x, tagRowHeight));

        return row;
    }

    /// <summary>
    /// 줄에 정렬을 건다. 프리팹에서 직접 만든 TagRow 에도 똑같이 적용되도록 따로 둔다 —
    /// 줄의 자리·크기는 프리팹 것을 그대로 쓰고, 칩 배치 규칙만 맞춘다.
    /// </summary>
    void PrepareTagRow()
    {
        if (!tagRow.TryGetComponent(out HorizontalLayoutGroup layout))
            layout = tagRow.gameObject.AddComponent<HorizontalLayoutGroup>();

        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = tagSpacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;
    }

    /// <summary>중복을 빼고 우선순위대로 칩을 채운다. 남는 칩은 끈다.</summary>
    void ShowTags(List<AugmentTag> tags)
    {
        if (tagRow == null) return;

        if (chips.Count == 0) PrepareTagRow();

        sortedTags.Clear();
        if (tags != null)
            foreach (AugmentTag tag in tags)
                if (!sortedTags.Contains(tag) && sortedTags.Count < AugmentData.MaxTags) sortedTags.Add(tag);

        sortedTags.Sort((a, b) => AugmentTagStyle.Priority(a).CompareTo(AugmentTagStyle.Priority(b)));

        while (chips.Count < sortedTags.Count) chips.Add(BuildChip());

        for (int i = 0; i < chips.Count; i++)
        {
            bool on = i < sortedTags.Count;
            chips[i].gameObject.SetActive(on);
            if (on) PaintChip(chips[i], sortedTags[i]);
        }

        // 카드 안의 다른 글자·판보다 위에 그린다. 레이아웃도 지금 바로 잡는다 —
        // 비활성 상태에서 채워진 카드는 칩 폭이 0인 채로 남을 수 있다
        tagRow.gameObject.SetActive(sortedTags.Count > 0);
        tagRow.SetAsLastSibling();
        foreach (Image chip in chips)
        {
            if (!chip.gameObject.activeSelf) continue;
            TMP_Text l = chip.GetComponentInChildren<TMP_Text>(true);
            if (l == null) continue;
            l.ForceMeshUpdate();
            if (!chip.TryGetComponent(out LayoutElement le)) le = chip.gameObject.AddComponent<LayoutElement>();
            le.minWidth = l.GetPreferredValues(l.text).x + tagPadding * 2f;
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(tagRow);
    }

    void PaintChip(Image chip, AugmentTag tag)
    {
        Color tint = AugmentTagStyle.ColorOf(tag);
        bool filled = tagStyle == TagChipStyle.Filled;

        chip.color = filled ? tint : theme.surfaceDim;

        TMP_Text label = chip.GetComponentInChildren<TMP_Text>();
        label.text = AugmentTagStyle.Label(tag);
        label.color = filled ? FilledTextColor : tint;

        // 테두리는 그림자 효과로 낸다 — 스프라이트 없이 단색 사각형 둘레에 색 띠가 생긴다
        Outline border = chip.GetComponent<Outline>();
        border.enabled = !filled;
        border.effectColor = tint;
    }

    static readonly Color FilledTextColor = new(0.08f, 0.09f, 0.1f);

    /// <summary>글자 크기에 딱 맞는 사각형 하나.</summary>
    Image BuildChip()
    {
        Image chip = UiFactory.CreateImage("Tag", tagRow, Color.white);

        HorizontalLayoutGroup pad = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
        pad.padding = new RectOffset(Mathf.RoundToInt(tagPadding), Mathf.RoundToInt(tagPadding), 0, 0);
        pad.childAlignment = TextAnchor.MiddleCenter;
        pad.childControlWidth = true;
        pad.childControlHeight = true;
        pad.childForceExpandWidth = false;
        pad.childForceExpandHeight = true;

        Outline border = chip.gameObject.AddComponent<Outline>();
        border.effectDistance = new Vector2(2f, -2f);

        TMP_FontAsset font = categoryText != null ? categoryText.font : null;
        TMP_Text label = UiFactory.CreateText("Label", chip.transform, font,
                                              tagFontSize, FilledTextColor, TextAlignmentOptions.Center);
        label.fontStyle = FontStyles.Bold;
        label.textWrappingMode = TextWrappingModes.NoWrap;

        return chip;
    }

    // ── 글 만들기 ─────────────────────────────────────────

    public static string CategoryLabel(AugmentCategory category) => category switch
    {
        AugmentCategory.Search => "탐색",
        AugmentCategory.Sort => "정렬",
        AugmentCategory.DataStruct => "자료구조",
        AugmentCategory.Language => "언어",
        AugmentCategory.Optimize => "최적화",
        AugmentCategory.Code => "코드",
        AugmentCategory.Item => "아이템",
        _ => category.ToString()
    };
}
