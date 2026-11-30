using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 레벨업 시 증강 3택 1 화면. 고르는 동안 게임을 멈춘다.
///
/// <b>여기서 하는 일은 셋뿐이다</b> — 화면을 열고 닫기, 카드를 배치하기, 클릭을 받기.
/// 무엇이 후보인지는 <see cref="AugmentDraft"/>, 카드를 어떻게 그리는지는
/// <see cref="AugmentCardView"/>, 실제 지급은 <see cref="AugmentManager"/> 몫이다.
/// </summary>
public class AugmentSelectUI : MonoBehaviour
{
    [Header("증강 풀")]
    [Tooltip("스테이지에 풀이 없을 때만 쓰는 예비. 보통은 StageData 가 정한다.")]
    [SerializeField] AugmentPool fallbackPool;

    [Header("연결 (비우면 씬에서 찾는다)")]
    [SerializeField] Canvas canvas;
    [SerializeField] AugmentManager augmentManager;
    [SerializeField] TMP_FontAsset font;

    [Header("리롤 버튼")]
    [Tooltip("리롤 버튼에 띄울 아이콘. 비우면 글자만 나온다.")]
    [SerializeField] Sprite rerollIcon;

    [Tooltip("버튼 한 변(px). 정사각형이다.")]
    [SerializeField] float rerollButtonSize = 130f;

    [Tooltip("아이콘 한 변(px). 버튼보다 작아야 테두리가 보인다.")]
    [SerializeField] float rerollIconSize = 74f;

    [Tooltip("리롤할 때 아이콘이 한 바퀴 도는 시간(초). 0이면 안 돈다.")]
    [SerializeField] float rerollSpinTime = 0.35f;

    [Tooltip("남은 리롤 수 글자를 버튼 아래로 얼마나 띄울지(px).")]
    [SerializeField] float rerollCountGap = 40f;

    [Tooltip("리롤 버튼에 커서를 올리거나 키보드로 골랐을 때 커지는 배율.")]
    [Range(1f, 1.5f)] [SerializeField] float rerollHoverScale = 1.2f;

    [Header("연속 레벨업")]
    [Tooltip("GC 로 끌려오는 경험치가 다 도착할 때까지 선택 화면을 미루는 최대 시간(실제 초).\n" +
             "오브가 하나씩 도착할 때마다 화면이 열렸다 닫히는 것을 막는다.")]
    [Min(0f)] [SerializeField] float maxPullWait = 2f;

    [Header("카드")]
    [Tooltip("카드 프리팹. 물리면 그것을 복제해서 쓴다.\n" +
             "비우면 지금까지처럼 코드가 조립한다 — 프리팹이 마음에 안 들면 이 칸만 비우면 된다.")]
    [SerializeField] AugmentCardView cardPrefab;

    [SerializeField] int choiceCount = 3;

    [Tooltip("코드로 조립할 때의 카드 크기. 프리팹을 쓰면 프리팹 크기를 따른다.")]
    [SerializeField] Vector2 cardSize = new(640f, 1100f);

    [SerializeField] float cardGap = 110f;

    [Header("등장 연출")]
    [Tooltip("카드 한 장이 올라오는 데 걸리는 시간(초).")]
    [Min(0f)] [SerializeField] float appearTime = 0.22f;

    [Tooltip("카드 사이의 시작 간격(초). 0이면 세 장이 한꺼번에 뜬다 —\n" +
             "어긋나게 줘야 \"차례로 뽑힌다\"로 읽힌다.")]
    [Min(0f)] [SerializeField] float appearStagger = 0.07f;

    [Tooltip("얼마나 아래에서 올라올지(px).")]
    [Min(0f)] [SerializeField] float appearRise = 90f;

    [Tooltip("커서를 올렸을 때 카드가 커지는 배율. 1이면 안 커진다.")]
    [Range(1f, 1.3f)] [SerializeField] float hoverScale = 1.04f;

    [Tooltip("그 크기로 따라붙는 속도. 크면 딱 붙고 작으면 물렁하게 따라온다.")]
    [Min(1f)] [SerializeField] float hoverSpeed = 14f;

    [Header("선택 반응")]
    [Tooltip("고른 뒤 다음 라운드나 닫기까지 기다리는 시간(초). 0이면 예전처럼 즉시 넘어간다.")]
    [Min(0f)] [SerializeField] float pickTime = 0.28f;

    [Tooltip("고른 카드가 부푸는 크기.")]
    [Range(1f, 1.5f)] [SerializeField] float pickPunch = 1.18f;

    [Header("배경 어둠")]
    [Tooltip("화면이 어두워지는 데 걸리는 시간(초). 0이면 즉시.")]
    [Min(0f)] [SerializeField] float dimFadeTime = 0.18f;

    RectTransform overlay;
    TMP_Text headerText;
    TMP_Text rerollCountText;
    SynergyPreviewPanel synergyPanel;
    AugmentCardView focusedCard;

    readonly List<AugmentCardView> cards = new();

    /// <summary>지금 깔려 있는 증강들. 리롤이 같은 것을 다시 주지 않게 하는 데 쓴다.</summary>
    readonly List<AugmentData> shown = new();

    /// <summary>
    /// 이번 레벨업에서 리롤로 버린 증강들. 다시 뽑히지 않는다.
    ///
    /// 화면에 떠 있는 것만 걸러내면, 1번 칸에서 버린 것이 2번 칸 리롤에서 되돌아온다.
    /// 리롤을 쓰고도 같은 것을 다시 보는 건 자원을 낭비당한 기분이 든다.
    /// </summary>
    readonly List<AugmentData> rejected = new();

    /// <summary>지금 뽑으면 안 되는 것 전부. 매번 새 리스트를 만들지 않으려고 재사용한다.</summary>
    readonly List<AugmentData> excluded = new();

    /// <summary>이번 레벨업에서 이 슬롯을 이미 리롤했는가. 카드가 새로 깔릴 때마다 초기화된다.</summary>
    bool[] rerollUsed;

    /// <summary>
    /// 확정으로 줄 증강들. 하나씩 <b>카드 1장짜리 라운드</b>로 보여준다.
    ///
    /// 캐릭터 고정 증강이 여기 들어온다. 몰래 지급하면 무엇을 들고 시작하는지 모른 채
    /// 게임이 도는데, 카드로 보여주면 반드시 한 번은 읽고 시작하게 된다.
    /// 고를 여지가 없으므로 사실상 확인 버튼이고, 그래서 리롤 칸도 없다.
    /// </summary>
    readonly Queue<AugmentData> forced = new();

    AugmentDraft draft;
    LevelSystem levelSystem;
    UiTheme theme;
    bool open;

    /// <summary>이번 라운드에 실제로 깔린 카드 수. 등장 연출이 이만큼만 돌린다.</summary>
    int activeCount;

    /// <summary>배경 어둠. 알파를 페이드하려고 들고 있는다.</summary>
    Image dimImage;

    /// <summary>어둠이 다 깔렸을 때의 알파. 조립할 때 정해진 값을 기억해 둔다.</summary>
    float dimAlpha;

    /// <summary>선택 반응이 도는 중. 그동안 두 번 눌리는 것을 막는다.</summary>
    bool picking;

    /// <summary>보유 증강 아이콘 줄. 선택 화면 위로 올려 마우스를 받게 한다.</summary>
    AugmentHud hud;

    /// <summary>런 시작 선택(캐릭터 고정 + 추가 선택)이 끝났다. 시작 선택이 없으면 첫 프레임 뒤 바로 알린다.</summary>
    public static event System.Action StartRoundsFinished;

    bool startRoundsFinished;

    /// <summary>끌려오는 경험치를 기다리기 시작한 실제 시각. 기다리는 중이 아니면 음수.</summary>
    float pullWaitSince = -1f;

    static readonly Key[] DigitKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
    static readonly Key[] NumpadKeys = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5 };

    /// <summary>남은 리롤. RunDirector 가 소유하고 여기서는 읽기만 한다.</summary>
    int RerollsLeft => RunDirector.Current != null ? RunDirector.Current.Rerolls : 0;

    /// <summary>떠 있는 것 + 이번 레벨업에 버린 것.</summary>
    List<AugmentData> Excluded()
    {
        excluded.Clear();
        excluded.AddRange(shown);

        for (int i = 0; i < rejected.Count; i++)
            if (!excluded.Contains(rejected[i])) excluded.Add(rejected[i]);

        return excluded;
    }

    void Awake()
    {
        // BuildOverlay 가 색·글꼴을 쓰므로 반드시 그 전에 잡는다
        theme = UiTheme.Current;

        // 오른 값에 입힐 강조색. 문구 해석기는 테마를 모르므로 여기서 알려준다.
        //
        // ★ AugmentCardView.Create 안에 두면 안 된다 — 카드 프리팹을 물려두면
        //   그 경로를 아예 안 타서 색이 null 로 남고, 화면에 <color=> 가 글자로 찍힌다
        AugmentText.ChangeColor = "#" + ColorUtility.ToHtmlStringRGB(theme.accent);

        // 도트 테마 글꼴(Galmuri11 SDF)을 최우선 적용해 프리팹/씬에 남은 옛 폰트를 덮어쓴다
        if (theme != null && theme.mono != null) font = theme.mono;

        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (augmentManager == null) augmentManager = FindAnyObjectByType<AugmentManager>();

        hud = FindAnyObjectByType<AugmentHud>();

        rerollUsed = new bool[choiceCount];
        BuildOverlay();
    }

    void Start()
    {
        // StageSetup 이 Awake 에서 확정한다. 그래서 풀을 집는 것은 Start 여야 한다
        StageData stage = StageContext.Active;

        AugmentPool pool = stage != null && stage.augmentPool != null
            ? stage.augmentPool
            : fallbackPool;

        if (pool == null)
            Debug.LogError("[AugmentSelectUI] 증강 풀이 없어 선택지가 안 뜬다. " +
                           "StageData 의 Augment Pool 을 채울 것.", this);

        draft = new AugmentDraft(pool, augmentManager,
                                 stage != null ? stage.earlyPool : null,
                                 stage != null ? stage.earlyPoolUntilLevel : 0,
                                 ChoiceLevel);

        if (synergyPanel != null)
            synergyPanel.SetCatalog(pool, stage != null ? stage.earlyPool : null, augmentManager);

        levelSystem = GameManager.instance.levelSystem;
        levelSystem.LeveledUp += OnLeveledUp;
        ExpMove.PullFinished += OnPullFinished;

        StartCoroutine(OpenStartRounds());
    }

    // ── 런 시작 선택 ──────────────────────────────────────

    /// <summary>
    /// 런이 시작될 때 도는 증강 선택. 두 종류가 이어서 뜬다.
    ///
    /// <list type="number">
    /// <item>캐릭터 고정 증강 — 카드 1장. 확인 버튼 성격이라 리롤이 없다</item>
    /// <item>추가 선택 — 레벨업과 완전히 같은 3택. 메인보드 업그레이드분 + 캐릭터분</item>
    /// </list>
    ///
    /// <b>한 프레임 미루는 이유</b> — AugmentManager 도 Start 에서 시험용 증강을 지급하는데,
    /// Start 끼리는 순서가 없다. 여기서 바로 카드를 깔면 곧 받을 증강이 후보로 뜰 수 있다.
    /// <c>yield return null</c> 은 timeScale 이 0이어도 도므로 한 프레임이면 충분하다.
    /// </summary>
    System.Collections.IEnumerator OpenStartRounds()
    {
        yield return null;

        // 첫 증강을 고르기 전에 레이블(카드 색 칩) 안내. 진행을 눌러야 선택이 시작된다.
        // 멈추는 것은 UIManager 몫이라 선택 화면과 같은 칸으로 잠깐 열었다 닫는다
        if (UIManager.Current != null) UIManager.Current.Open(UIManager.Screen.AugmentSelect);
        yield return LabelTutorial.Run();
        if (UIManager.Current != null) UIManager.Current.Close(UIManager.Screen.AugmentSelect);

        CharacterData character = CharacterContext.Active;

        // 선택지가 없는 캐릭터 시작 증강은 1장짜리 강제 모달 대신 즉시 자동 장착한다
        if (character != null && character.startingAugments != null)
        {
            var equipped = new List<string>();
            for (int i = 0; i < character.startingAugments.Count; i++)
            {
                AugmentData startAug = character.startingAugments[i];
                if (startAug == null) continue;
                GrantAugment(startAug);
                equipped.Add(startAug.displayName);
            }

            if (equipped.Count > 0)
            {
                EventBannerHud.Show(
                    $"{character.displayName} LOADOUT READY",
                    $"기본 증강 장착: {string.Join(", ", equipped)}  ({RunDifficulty.FlagLabel})",
                    theme != null ? theme.accent : new Color(0.302f, 0.816f, 0.882f),
                    2.6f);
            }
        }

        int rounds = HardwareBonus.ExtraStartRounds
                   + (character != null ? character.extraStartRounds : 0)
                   + RunDifficulty.ExtraStartRounds;

        if (rounds <= 0)
        {
            FinishStartRounds();
            yield break;
        }

        levelSystem.AddPendingSelection(rounds);

        if (!open) TryOpen();
    }

    void OnDestroy()
    {
        if (levelSystem != null) levelSystem.LeveledUp -= OnLeveledUp;
        ExpMove.PullFinished -= OnPullFinished;
    }

    /// <summary>
    /// 지금 깔리는 선택지가 몇 레벨 몫인가. 한 번에 여러 레벨이 오르면 Level 은 이미 앞서 있어서
    /// 대기 수만큼 되짚는다. 런 시작 선택은 레벨업이 아니라 1 이하로 나와 초반 구간에 든다.
    /// </summary>
    int ChoiceLevel() => levelSystem != null ? levelSystem.Level - levelSystem.PendingLevelUps + 1 : 1;

    void OnLeveledUp(int _)
    {
        if (open) return;

        // GC 로 끌려오는 경험치가 남았으면 다 받고 한 번에 고르게 한다
        if (ExpMove.PulledInFlight > 0)
        {
            if (pullWaitSince < 0f) pullWaitSince = Time.unscaledTime;
            return;
        }

        TryOpen();
    }

    void OnPullFinished()
    {
        if (!open && pullWaitSince >= 0f) TryOpen();
    }

    /// <summary>오브가 어딘가 걸려 영영 안 도착해도 선택 화면은 열리게 한다.</summary>
    void TickPullWait()
    {
        if (pullWaitSince < 0f) return;
        if (Time.unscaledTime - pullWaitSince < maxPullWait) return;

        TryOpen();
    }

    // ── 열고 닫기 ─────────────────────────────────────────

    void TryOpen()
    {
        pullWaitSince = -1f;

        if (levelSystem.PendingLevelUps <= 0) return;
        if (!RunDirector.IsPlaying) return;

        if (!Roll())
        {
            // 뽑을 증강이 없으면 선택 없이 흘려보낸다
            while (levelSystem.ConsumePendingLevelUp()) { }
            FinishStartRounds();
            return;
        }

        open = true;
        overlay.SetAsLastSibling();
        overlay.gameObject.SetActive(true);

        UiSound.Play(UiCue.LevelUp);

        // 반드시 SetActive 뒤에 — 꺼진 오브젝트에서는 코루틴이 시작되지 않는다
        SetDim(0f);
        StartCoroutine(FadeDim(0f, dimAlpha, dimFadeTime));

        PlayIntro();

        // 어둠 위로 아이콘 줄을 올린다. 무엇을 갖고 있는지 보면서 골라야 하고,
        // 밑에 깔려 있으면 오버레이가 마우스를 가로채 툴팁이 안 뜬다
        if (hud != null) hud.BringToFront();

        // 멈추는 것은 UIManager 가 정한다. 여기서 timeScale 을 만지면 일시정지와 서로를 밟는다
        if (UIManager.Current != null) UIManager.Current.Open(UIManager.Screen.AugmentSelect);
    }

    /// <summary>
    /// 카드를 차례로 띄운다.
    ///
    /// 여기서 포커스를 잡지는 않는다 — 마우스로 고르는 사람에게 카드 하나가 미리
    /// 밝아져 있으면 그게 이미 골라진 것인지 헷갈린다. 방향키를 누르면 그때 나타난다
    /// (<see cref="UiFocus"/>).
    /// </summary>
    void PlayIntro()
    {
        for (int i = 0; i < activeCount && i < cards.Count; i++)
            cards[i].PlayAppear(appearStagger * i, appearTime, appearRise);
    }

    // ── 배경 어둠 ─────────────────────────────────────────

    /// <summary>
    /// 화면이 어두워지는 것도 시간을 들인다. 즉시 깔리면 화면이 툭 끊긴 것처럼 보이고,
    /// 카드가 올라오는 연출과 따로 노는 느낌이 든다.
    /// </summary>
    System.Collections.IEnumerator FadeDim(float from, float to, float duration)
    {
        if (dimImage == null) yield break;

        if (duration <= 0f)
        {
            SetDim(to);
            yield break;
        }

        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            SetDim(Mathf.Lerp(from, to, Mathf.Clamp01(t / duration)));
            yield return null;
        }

        SetDim(to);
    }

    void SetDim(float alpha)
    {
        if (dimImage == null) return;

        Color c = dimImage.color;
        dimImage.color = new Color(c.r, c.g, c.b, alpha);
    }

    void Update()
    {
        if (!open)
        {
            TickPullWait();
            return;
        }

        // 카드가 깔려 있을 때만. 안 그러면 화면 밖에서 방향키를 눌러도 카드가 선택된다
        UiFocus.Tick(overlay);

        HandleHotkeys();
    }

    // ── 키보드 ────────────────────────────────────────────

    /// <summary>숫자키 = 그 칸 선택, Space = 포커스된 것 누르기, R = 포커스된 칸 리롤.</summary>
    void HandleHotkeys()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || picking) return;

        for (int i = 0; i < activeCount && i < cards.Count && i < DigitKeys.Length; i++)
        {
            if (!kb[DigitKeys[i]].wasPressedThisFrame && !kb[NumpadKeys[i]].wasPressedThisFrame) continue;

            OnCardClicked(cards[i]);
            return;
        }

        if (kb.spaceKey.wasPressedThisFrame) SubmitSelected();
        else if (kb.rKey.wasPressedThisFrame) OnRerollClicked(FocusedSlot());
    }

    /// <summary>
    /// 골라져 있는 것을 Enter 와 똑같이 누른다. 카드든 리롤 버튼이든 같다.
    /// Space 가 이미 Submit 에 묶여 있어 두 번 눌려도 Pick · 리롤이 각자 중복을 막는다.
    /// </summary>
    void SubmitSelected()
    {
        EventSystem system = EventSystem.current;
        if (system == null) return;

        GameObject selected = system.currentSelectedGameObject;

        // 아무것도 안 골라져 있으면 바로 고르지 않고 첫 카드에 커서만 올린다.
        // 안내에 "선택 Space" 라고 써 두었는데 눌러도 아무 일이 없으면 고장으로 보인다
        if (selected == null)
        {
            if (activeCount > 0 && cards[0].IsShown)
            {
                system.SetSelectedGameObject(cards[0].gameObject);
                UiFocus.TakeKeyboard();
            }
            return;
        }

        ExecuteEvents.Execute(selected, new BaseEventData(system), ExecuteEvents.submitHandler);
    }

    /// <summary>지금 골라져 있는 카드(또는 그 리롤 버튼)의 칸 번호. 없으면 -1.</summary>
    int FocusedSlot()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected == null) return -1;

        for (int i = 0; i < cards.Count; i++)
            if (cards[i].IsShown && selected.transform.IsChildOf(cards[i].transform)) return i;

        return -1;
    }

    void Close()
    {
        open = false;
        focusedCard = null;
        if (synergyPanel != null) synergyPanel.Hide();
        overlay.gameObject.SetActive(false);

        // 사라진 카드가 선택된 채로 남으면 그때부터 방향키가 통째로 먹통이 된다
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        if (UIManager.Current != null) UIManager.Current.Close(UIManager.Screen.AugmentSelect);

        FinishStartRounds();
    }

    /// <summary>첫 선택 화면이 닫히는 때가 곧 시작 선택이 끝난 때다. 한 번만 알린다.</summary>
    void FinishStartRounds()
    {
        if (startRoundsFinished) return;

        startRoundsFinished = true;
        StartRoundsFinished?.Invoke();
    }

    void OnCardClicked(AugmentCardView card)
    {
        if (card.Data == null) return;

        // 연출이 도는 동안 다른 카드가 눌리면 증강을 두 개 받는다
        if (picking) return;

        // 검색 증강 없이는 쓸모없는 카드 — 고르지 못하게 막고 이유를 보여준다
        if (card.Locked)
        {
            card.DenyLocked();
            UiSound.Play(UiCue.Denied);
            return;
        }

        StartCoroutine(Pick(card));
    }

    /// <summary>
    /// 고른 카드가 부풀고 나머지는 빠진다. 그 뒤에 실제 지급과 다음 라운드로 넘어간다.
    ///
    /// <b>지급을 연출 뒤로 미루지 않는다.</b> 화면이 도는 동안에도 증강은 이미 내 것이어야
    /// 중간에 무슨 일이 생겨도 어긋나지 않는다. 미루는 것은 "다음 화면" 뿐이다.
    /// </summary>
    System.Collections.IEnumerator Pick(AugmentCardView card)
    {
        picking = true;
        focusedCard = null;
        if (synergyPanel != null) synergyPanel.Hide();

        UiSound.Play(UiCue.CardPick);

        // 이번 라운드가 확정 라운드였다면 이 클릭으로 소진된다.
        // Roll 이 Peek 으로 깔았고 그 사이에 큐를 건드리는 곳이 없으므로 맨 앞이 곧 이 카드다
        if (forced.Count > 0) forced.Dequeue();

        AugmentRunner runner = augmentManager != null ? augmentManager.Grant(card.Data) : null;

        if (runner != null && card.Rarity == AugmentCardView.CardRarity.Hotfix)
        {
            if (runner.Instance.Level < runner.Instance.MaxLevel)
            {
                augmentManager.LevelUp(card.Data);
            }
            else
            {
                RunDirector.Current?.AddBits(35);
                if (GameManager.instance != null && GameManager.instance.player != null &&
                    GameManager.instance.player.TryGetComponent(out PlayerHealth ph))
                    ph.Heal(ph.Max * 0.20f);
            }
        }
        else if (card.Rarity == AugmentCardView.CardRarity.Unsafe)
        {
            KernelPatches.AddUnsafeCardBonus(0.10f, 0.04f);
            if (GameManager.instance != null && GameManager.instance.player != null &&
                GameManager.instance.player.TryGetComponent(out PlayerHealth ph))
                ph.ScaleMaxHealthClamped(0.90f, 35f);
        }

        if (LogManager.Instance != null && runner != null)
            LogManager.Instance.Skill(
                $"AUGMENT LOADED: {card.Data.displayName} Lv.{runner.Instance.Level}");

        levelSystem.ConsumePendingLevelUp();

        // 고른 것은 부풀고 나머지는 빠진다 — 눈이 고른 쪽으로 간다
        for (int i = 0; i < cards.Count; i++)
        {
            if (!cards[i].IsShown) continue;

            if (cards[i] == card) cards[i].PlayPicked(pickTime, pickPunch);
            else cards[i].PlayDismiss(pickTime);
        }

        bool more = levelSystem.PendingLevelUps > 0;

        // 닫을 거라면 어둠도 같이 걷는다. 카드만 사라지고 화면이 어두운 채로 남으면 어색하다
        if (!more) StartCoroutine(FadeDim(dimAlpha, 0f, pickTime));

        for (float t = 0f; t < pickTime; t += Time.unscaledDeltaTime) yield return null;

        picking = false;

        // 기다리는 동안 레벨이 또 올랐을 수 있다. 여기서 다시 본다 —
        // 위에서 잰 값만 믿으면 그 레벨업이 영영 소비되지 않고 남는다
        if (levelSystem.PendingLevelUps > 0 && Roll())
        {
            SetDim(dimAlpha);
            PlayIntro();
            yield break;
        }

        Close();
    }

    void GrantAugment(AugmentData data)
    {
        AugmentRunner runner = augmentManager.Grant(data);

        if (LogManager.Instance != null && runner != null)
            LogManager.Instance.Skill(
                $"AUGMENT LOADED: {data.displayName} Lv.{runner.Instance.Level}");
    }

    // ── 선택지 깔기 ───────────────────────────────────────

    /// <summary>선택지를 새로 뽑아 카드에 싣는다. 뽑을 것이 없으면 false.</summary>
    bool Roll()
    {
        // 확정 증강이 대기 중이면 뽑지 않는다. 그것 한 장만 깔고 리롤도 막는다
        AugmentData fixedPick = forced.Count > 0 ? forced.Peek() : null;

        int count;

        if (fixedPick != null)
        {
            shown.Clear();
            shown.Add(fixedPick);
            count = 1;
        }
        else
        {
            count = draft.Pick(choiceCount, shown);
            if (count == 0) return false;
        }

        activeCount = count;

        for (int i = 0; i < cards.Count; i++)
        {
            bool active = i < count;
            cards[i].Show(active);

            if (active) cards[i].Fill(shown[i], augmentManager);

            cards[i].ShowReroll(fixedPick == null);
        }

        // 일반 3택 라운드에서는 최대 1장까지 희귀(HOTFIX / UNSAFE) 변주를 띄운다
        if (fixedPick == null && count >= 2)
        {
            var eligible = new List<int>(count);
            for (int i = 0; i < count; i++)
            {
                if (shown[i] != null && shown[i].instantEffect == InstantItemEffect.None && !cards[i].Locked)
                    eligible.Add(i);
            }

            if (eligible.Count > 0)
            {
                float r = Random.value;
                if (r < 0.11f)
                    cards[eligible[Random.Range(0, eligible.Count)]].SetRarity(AugmentCardView.CardRarity.Hotfix);
                else if (r < 0.18f)
                    cards[eligible[Random.Range(0, eligible.Count)]].SetRarity(AugmentCardView.CardRarity.Unsafe);
            }
        }

        // 카드 수에 맞춰 가운데 정렬. 프리팹에서 폭을 바꿨으면 간격도 따라간다
        float width = cards.Count > 0 ? cards[0].Size.x : cardSize.x;

        for (int i = 0; i < count; i++)
            cards[i].PlaceAt((i - (count - 1) * 0.5f) * (width + cardGap));

        string title = fixedPick != null ? "STARTING AUGMENT" : "AUGMENT SELECT";

        headerText.text = levelSystem.PendingLevelUps > 1
            ? $"{title}  (+{levelSystem.PendingLevelUps - 1} 대기)"
            : title;

        // 공격을 갖춘 뒤에만 탐색·연쇄 카드에 황금 테두리. 상단엔 갖춘 개수와 지금 유도 방향
        if (fixedPick == null)
        {
            Recommend();
            headerText.text += $"\n<size=50%>{AugmentAdvice.Summary(augmentManager)}</size>";
        }
        else
        {
            for (int i = 0; i < cards.Count; i++) cards[i].SetRecommended(false, null);
        }

        // 슬롯 잠금도 버린 목록도 이번 레벨업 한정이다. 새 카드가 깔렸으니 전부 푼다
        System.Array.Clear(rerollUsed, 0, rerollUsed.Length);
        rejected.Clear();

        // 리롤이 없는 라운드에서는 남은 개수 표시도 감춘다. 쓸 수 없는 자원을 띄워두면
        // 지금 리롤할 수 있는 줄 알고 버튼을 찾게 된다
        rerollCountText.gameObject.SetActive(fixedPick == null);

        if (fixedPick == null) RefreshRerollButtons();

        focusedCard = null;
        if (synergyPanel != null) synergyPanel.Hide();

        return true;
    }

    /// <summary>깔린 카드마다 추천 여부를 매긴다. 공격만 깔렸으면 아무것도 빛나지 않는다.</summary>
    void Recommend()
    {
        // 중요도 점수가 가장 높은 카드 한 장에만 추천을 붙인다
        int best = -1;
        float bestScore = 0f;
        string bestWhy = null;
        for (int i = 0; i < activeCount && i < shown.Count && i < cards.Count; i++)
        {
            float s = AugmentAdvice.Score(shown[i], augmentManager, out string why);
            if (s > bestScore) { bestScore = s; best = i; bestWhy = why; }
        }

        for (int i = 0; i < cards.Count; i++)
            cards[i].SetRecommended(i == best, i == best ? bestWhy : null);
    }

    // ── 리롤 ──────────────────────────────────────────────

    void OnRerollClicked(int index)
    {
        if (index < 0 || index >= cards.Count) return;

        // 확정 라운드(캐릭터 고정 증강)는 바꿀 수 없다. 버튼은 숨겨도 R 키는 들어온다
        if (forced.Count > 0) return;
        if (rerollUsed[index]) return;

        AugmentCardView card = cards[index];
        if (!card.IsShown) return;

        // 다른 칸에 새 증강이 없으면 이 칸이 그 몫을 지켜야 한다 — 리롤로 "새 카드 하나" 규칙이 깨지지 않게
        bool othersHaveNew = false;
        for (int i = 0; i < activeCount && i < shown.Count; i++)
            if (i != index && draft.IsNew(shown[i])) othersHaveNew = true;

        AugmentData picked = draft.PickOne(Excluded(), preferNew: !othersHaveNew);
        if (picked == null) return;   // 버튼이 이미 잠겨 있어야 정상이라 안전장치용

        // 보유량을 먼저 깎는다. 실패하면 아무것도 안 바꾼 채로 끝나야 한다
        if (RunDirector.Current == null || !RunDirector.Current.TrySpendReroll())
        {
            UiSound.Play(UiCue.Denied);
            return;
        }

        UiSound.Play(UiCue.Reroll);

        // 버린 것을 기억해 둔다. 다른 칸을 리롤해도 되돌아오지 않게
        rejected.Add(shown[index]);

        shown[index] = picked;
        card.Fill(picked, augmentManager);

        // 한 장이 바뀌면 추천도 다시 고른다
        Recommend();
        card.SpinRerollIcon();

        rerollUsed[index] = true;

        if (LogManager.Instance != null)
            LogManager.Instance.Skill(
                $"REROLL SLOT {index + 1} -> {picked.displayName}  (남은 {RerollsLeft})");

        RefreshRerollButtons();

        if (focusedCard == card && synergyPanel != null)
            synergyPanel.ShowFor(picked, augmentManager);
    }

    /// <summary>버튼 잠금과 하단 표시를 지금 상태에 맞춘다.</summary>
    void RefreshRerollButtons()
    {
        int left = RerollsLeft;
        bool hasAlternative = draft.HasAlternative(Excluded());

        // 화면 하단에 남은 개수를 항상 띄운다. 이게 있어야 리롤이 자원으로 읽힌다
        rerollCountText.text = left > 0 ? $"REROLL  x{left}" : "REROLL  EMPTY";
        rerollCountText.color = left > 0 ? theme.accent : theme.dim;

        for (int i = 0; i < cards.Count; i++)
        {
            if (!cards[i].IsShown) continue;

            AugmentCardView.RerollState state =
                  rerollUsed[i]   ? AugmentCardView.RerollState.SlotUsed
                : left <= 0       ? AugmentCardView.RerollState.Empty
                : !hasAlternative ? AugmentCardView.RerollState.NoAlternative
                :                   AugmentCardView.RerollState.Ready;

            cards[i].SetRerollState(state, left);
        }
    }

    // ── 조립 ──────────────────────────────────────────────

    void BuildOverlay()
    {
        Image dim = UiFactory.CreateImage("AugmentSelect", canvas.transform,
                                          UiTheme.Fade(theme.background, 0.88f));
        dim.raycastTarget = true;   // 뒤쪽 UI 클릭 차단

        dimImage = dim;
        dimAlpha = dim.color.a;

        overlay = (RectTransform)dim.transform;
        UiFactory.Stretch(overlay, Vector2.zero, Vector2.one);

        var layout = new AugmentCardView.Layout
        {
            CardSize = cardSize,
            ButtonSize = rerollButtonSize,
            IconSize = rerollIconSize,
            HoverScale = hoverScale,
            HoverSpeed = hoverSpeed
        };

        // 카드를 먼저 만든다. 머리글·남은 수의 자리가 카드 크기를 따라가기 때문
        for (int i = 0; i < choiceCount; i++)
        {
            AugmentCardView card = MakeCard(i, layout);

            // 람다가 반복 변수를 잡지 않게 값을 복사해 둔다
            int index = i;

            if (card.Choose != null) card.Choose.onClick.AddListener(() => OnCardClicked(card));
            card.FocusChanged += OnCardFocusChanged;
            if (card.Reroll != null)
            {
                card.Reroll.onClick.AddListener(() => OnRerollClicked(index));

                // 카드만 커지고 리롤은 그대로면 지금 무엇을 누를지 안 보인다
                if (!card.Reroll.TryGetComponent(out SelectableHoverScale hover))
                    hover = card.Reroll.gameObject.AddComponent<SelectableHoverScale>();
                hover.scale = rerollHoverScale;
            }

            cards.Add(card);
        }

        BuildLabels();
        synergyPanel = SynergyPreviewPanel.Create(overlay, theme, font);

        overlay.gameObject.SetActive(false);
    }

    void OnCardFocusChanged(AugmentCardView card, bool focused)
    {
        if (picking || !open) return;

        if (focused)
        {
            focusedCard = card;
            if (synergyPanel != null)
                synergyPanel.ShowFor(card != null ? card.Data : null, augmentManager);
        }
        else if (focusedCard == card)
        {
            focusedCard = null;
            if (synergyPanel != null) synergyPanel.Hide();
        }
    }

    /// <summary>프리팹이 있으면 복제하고, 없으면 코드로 조립한다.</summary>
    AugmentCardView MakeCard(int index, AugmentCardView.Layout layout)
    {
        if (cardPrefab == null)
            return AugmentCardView.Create(overlay, $"Card{index}", theme, font, layout,
                                          rerollIcon, rerollSpinTime);

        AugmentCardView card = Instantiate(cardPrefab, overlay);
        card.name = $"Card{index}";

        // 조립은 이미 프리팹에 되어 있다. 배경만 알려준다
        card.Adopt(theme, layout, rerollSpinTime);

        return card;
    }

    /// <summary>머리글과 남은 리롤 수. 카드 실제 크기를 알아야 자리가 정해진다.</summary>
    void BuildLabels()
    {
        // 프리팹에서 카드를 키웠으면 그 크기를 따른다. 인스펙터 값을 고집하면 글자가 카드를 파고든다
        Vector2 size = cards.Count > 0 ? cards[0].Size : cardSize;
        float half = size.y * 0.5f;

        headerText = UiFactory.CreateText("Header", overlay, font,
                                          90f, theme.text, TextAlignmentOptions.Center);
        UiFactory.Place((RectTransform)headerText.transform,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(0f, half + 130f), new Vector2(2400f, 120f));

        // 리롤 버튼 바로 아래. 화면 바닥에 붙이면 카드가 화면보다 커서 버튼과 멀리 떨어진다.
        // 카드 반 높이 + 버튼까지의 틈(30) + 버튼 높이 + 여백
        float countY = -(half + 30f + rerollButtonSize + rerollCountGap);

        rerollCountText = UiFactory.CreateText("RerollCount", overlay, font,
                                               44f, theme.accent, TextAlignmentOptions.Center);
        UiFactory.Place((RectTransform)rerollCountText.transform,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f),
                        new Vector2(0f, countY), new Vector2(2400f, 70f));
    }
}
