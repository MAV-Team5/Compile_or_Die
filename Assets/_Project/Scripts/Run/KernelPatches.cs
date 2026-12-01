using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 런 중 55초 / 105초에 해금되는 커널 패치(유물 3택)와 희귀 UNSAFE 카드 보너스 관리.
/// </summary>
public class KernelPatches : MonoBehaviour
{
    public enum PatchId
    {
        ZeroCopy = 0,       // 대시 시 주변 충격파 + 적 밀어내기
        TailCallOpt = 1,    // 필살기 발동 시 이동/쿨타임 가속 연장 (+3s 쿨타임 +20%)
        UnsafeBlock = 2,    // 모든 피해 +18% · 치명타 +6% (최대 체력 -15%)
        CacheHit = 3,       // 경험치 획득 시 이동속도 중첩 (최대 +15%)
        ForkBomb = 4,       // 처치 12회마다 가장 가까운 적에게 도트 번개 (25 데미지)
        StackGuard = 5      // 피격 시 8초 쿨타임으로 피해 40% 경감 + 넉백 반격
    }

    const int PatchCount = 6;

    static KernelPatches current;
    public static KernelPatches Current => current;

    static readonly bool[] owned = new bool[PatchCount];
    static readonly float[] OfferTimes = { 55f, 105f };

    static int offersShown;
    static float tailCallRemain;
    static float cacheHitRemain;
    static int cacheHitStacks;
    static int forkKillCounter;
    static float stackGuardLastTime = -100f;

    static float unsafeDamageBonus;
    static float unsafeCritBonus;

    GameObject modalRoot;
    readonly List<PatchId> currentChoices = new();
    bool modalOpen;

    public static float DamageMultiplier
        => 1f + (Has(PatchId.UnsafeBlock) ? 0.18f : 0f) + unsafeDamageBonus;

    public static float BonusCritChance
        => (Has(PatchId.UnsafeBlock) ? 0.06f : 0f) + unsafeCritBonus;

    public static float MoveSpeedMultiplier
        => 1f + (cacheHitRemain > 0f ? cacheHitStacks * 0.015f : 0f);

    public static bool Has(PatchId id) => owned[(int)id];

    public static int ActiveCount
    {
        get
        {
            int c = 0;
            for (int i = 0; i < PatchCount; i++) if (owned[i]) c++;
            return c;
        }
    }

    public static List<string> GetActiveNames()
    {
        var list = new List<string>();
        for (int i = 0; i < PatchCount; i++)
            if (owned[i]) list.Add(NameOf((PatchId)i));
        return list;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void OnSubsystemReset()
    {
        current = null;
        ResetStatics();
    }

    public static void ResetStatics()
    {
        for (int i = 0; i < PatchCount; i++) owned[i] = false;
        offersShown = 0;
        tailCallRemain = 0f;
        cacheHitRemain = 0f;
        cacheHitStacks = 0;
        forkKillCounter = 0;
        stackGuardLastTime = -100f;
        unsafeDamageBonus = 0f;
        unsafeCritBonus = 0f;
    }

    public static void Ensure(Component host)
    {
        if (current != null || host == null) return;

        if (!host.TryGetComponent(out KernelPatches kp))
            kp = host.gameObject.AddComponent<KernelPatches>();

        current = kp;
    }

    void Awake() => current = this;

    void OnDestroy()
    {
        TimeControl.Release(this);
        if (PlayerStats.Current != null) PlayerStats.Current.Remove(this);
        if (modalRoot != null) Destroy(modalRoot);
        if (current == this) current = null;
    }

    void Update()
    {
        if (modalOpen)
        {
            HandleModalKeys();
            return;
        }

        if (!RunDirector.IsPlaying) return;

        float dt = Time.deltaTime;
        if (tailCallRemain > 0f)
        {
            tailCallRemain = Mathf.Max(0f, tailCallRemain - dt);
            if (tailCallRemain <= 0f) SyncTailCallStat(false);
        }

        if (cacheHitRemain > 0f)
        {
            cacheHitRemain = Mathf.Max(0f, cacheHitRemain - dt);
            if (cacheHitRemain <= 0f) cacheHitStacks = 0;
        }

        if (offersShown >= OfferTimes.Length) return;
        if (RunDirector.Current != null && RunDirector.Current.EndingBoss != null) return;
        if (RunDirector.RunTime < OfferTimes[offersShown]) return;
        if (TimeControl.IsFrozen) return;
        if (UIManager.Current != null && UIManager.Current.AnyOpen) return;

        offersShown++;
        OpenOfferModal();
    }

    // ── 전투 훅 ───────────────────────────────────────────

    public static void AddUnsafeCardBonus(float dmgPct, float critBonus)
    {
        unsafeDamageBonus += dmgPct;
        unsafeCritBonus += critBonus;
    }

    public static void OnPlayerDashed(Vector2 pos)
    {
        if (!Has(PatchId.ZeroCopy) || !RunDirector.IsPlaying) return;

        const float radius = 4.6f;
        int enemyMask = LayerMask.GetMask("Enemy");
        Collider2D[] hits = Physics2D.OverlapCircleAll(pos, radius, enemyMask);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];
            if (col == null) continue;
            if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || e.IsStationary) continue;

            Vector2 away = (Vector2)e.transform.position - pos;
            if (away.sqrMagnitude < 0.0001f) away = Random.insideUnitCircle.normalized;
            e.Displace(away.normalized * 2.8f, 0.24f);

            if (e.AcceptsDamage)
                DamagePipeline.Process(new DamageContext(null, e, 16f, e.transform));
        }

        Color cyan = new(0.28f, 0.92f, 1f, 0.95f);
        CombatVfx.SpawnRing(pos, 0.4f, radius, 0.24f, cyan, 57);
        CombatVfx.SpawnPixelBurst(pos, cyan, 8, 5.5f, 0.22f, 0.18f, 58);
    }

    public static void OnOverdriveActivated()
    {
        if (!Has(PatchId.TailCallOpt) || current == null) return;
        tailCallRemain = 7.0f;
        current.SyncTailCallStat(true);
    }

    public static void OnExpCollected()
    {
        if (!Has(PatchId.CacheHit) || !RunDirector.IsPlaying) return;
        cacheHitStacks = Mathf.Min(10, cacheHitStacks + 1);
        cacheHitRemain = 4.0f;
    }

    public static void OnEnemyKilled(Vector2 pos)
    {
        if (!Has(PatchId.ForkBomb) || !RunDirector.IsPlaying) return;

        forkKillCounter++;
        if (forkKillCounter < 12) return;
        forkKillCounter = 0;

        int enemyMask = LayerMask.GetMask("Enemy");
        Collider2D[] hits = Physics2D.OverlapCircleAll(pos, 8.5f, enemyMask);
        Enemy nearest = null;
        float best = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];
            if (col == null) continue;
            if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || e.IsStationary || !e.AcceptsDamage) continue;

            float d = ((Vector2)e.transform.position - pos).sqrMagnitude;
            if (d < best)
            {
                best = d;
                nearest = e;
            }
        }

        if (nearest == null) return;

        Color amber = new(1f, 0.78f, 0.24f, 1f);
        CombatVfx.SpawnPixelLightning(pos, nearest.transform.position, amber, 0.18f, 0.15f, 60);
        CombatVfx.SpawnPixelBurst(nearest.transform.position, amber, 6, 5f, 0.2f, 0.18f, 60);
        DamagePipeline.Process(new DamageContext(null, nearest, 26f, nearest.transform));
    }

    public static float ApplyIncomingDamage(Vector2 playerPos, float rawAmount)
    {
        if (!Has(PatchId.StackGuard) || !RunDirector.IsPlaying || rawAmount <= 0f) return 1f;
        if (Time.unscaledTime - stackGuardLastTime < 8.0f) return 1f;

        stackGuardLastTime = Time.unscaledTime;

        const float radius = 4.8f;
        int enemyMask = LayerMask.GetMask("Enemy");
        Collider2D[] hits = Physics2D.OverlapCircleAll(playerPos, radius, enemyMask);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];
            if (col == null) continue;
            if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || e.IsStationary) continue;

            Vector2 away = (Vector2)e.transform.position - playerPos;
            if (away.sqrMagnitude < 0.0001f) away = Random.insideUnitCircle.normalized;
            e.Displace(away.normalized * 3.5f, 0.28f);
        }

        Color green = new(0.45f, 1f, 0.65f, 0.95f);
        CombatVfx.SpawnRing(playerPos, 0.4f, radius, 0.28f, green, 58);
        CombatVfx.ShowCallout(playerPos + Vector2.up * 1.1f, "STACK GUARD!", green, 5.2f, 0.8f);
        return 0.60f;
    }

    void SyncTailCallStat(bool on)
    {
        if (PlayerStats.Current == null) return;
        PlayerStats.Current.Remove(this);
        if (on)
            PlayerStats.Current.Add(new StatModifier(StatKind.Cooldown, this, percent: 0.20f));
    }

    // ── 모달 UI ───────────────────────────────────────────

    void OpenOfferModal()
    {
        var pool = new List<PatchId>();
        for (int i = 0; i < PatchCount; i++)
            if (!owned[i]) pool.Add((PatchId)i);

        if (pool.Count == 0) return;

        currentChoices.Clear();
        int count = Mathf.Min(3, pool.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = Random.Range(0, pool.Count);
            currentChoices.Add(pool[idx]);
            pool.RemoveAt(idx);
        }

        BuildOfferModal();
        if (modalRoot == null) return;
        modalOpen = true;
        TimeControl.Hold(this);
        SynthSfx.PlayOverclockUp(2);
    }

    void Pick(int index)
    {
        if (!modalOpen || index < 0 || index >= currentChoices.Count) return;

        PatchId id = currentChoices[index];
        owned[(int)id] = true;

        if (id == PatchId.UnsafeBlock && GameManager.instance != null && GameManager.instance.player != null)
        {
            if (GameManager.instance.player.TryGetComponent(out PlayerHealth ph))
                ph.ScaleMaxHealthClamped(0.85f, 35f);
        }

        modalOpen = false;
        if (modalRoot != null)
        {
            Destroy(modalRoot);
            modalRoot = null;
        }
        TimeControl.Release(this);

        Color gold = new(1f, 0.84f, 0.28f);
        SynthSfx.PlaySynergyUnlock();
        EventBannerHud.Show($"KERNEL PATCH: {NameOf(id)}", DescOf(id), gold, 3.0f);
        if (LogManager.Instance != null)
            LogManager.Instance.System($"KERNEL PATCH INSTALLED -> {NameOf(id)}");
    }

    void HandleModalKeys()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Pick(0);
        else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Pick(1);
        else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Pick(2);
    }

    void BuildOfferModal()
    {
        var canvasGo = new GameObject("KernelPatchModalCanvas");
        Canvas modalCanvas = canvasGo.AddComponent<Canvas>();
        modalCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        modalCanvas.sortingOrder = 520;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();
        modalRoot = canvasGo;

        UiTheme theme = UiTheme.Current;
        TMP_FontAsset font = theme.mono;

        Image dim = UiFactory.CreateImage("KernelPatchModal", canvasGo.transform, UiTheme.Fade(TerminalUi.BgDeep, 0.86f));
        dim.raycastTarget = true;
        UiFactory.Stretch(dim.rectTransform, Vector2.zero, Vector2.one);

        TMP_Text header = UiFactory.CreateText("Header", dim.transform, font, 54f, TerminalUi.RansomGold, TextAlignmentOptions.Center);
        header.fontStyle = FontStyles.Bold;
        header.text = "> KERNEL PATCH // SELECT 1 RELIC [1-3]";
        UiFactory.Place(header.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(0f, 340f), new Vector2(1800f, 80f));

        const float cardW = 620f;
        const float cardH = 440f;
        const float gap = 60f;
        float startX = -((currentChoices.Count * cardW + (currentChoices.Count - 1) * gap) * 0.5f) + cardW * 0.5f;

        for (int i = 0; i < currentChoices.Count; i++)
        {
            PatchId id = currentChoices[i];
            int idx = i;

            TerminalUi.PanelParts win = TerminalUi.CreateWindow(
                $"Patch_{id}",
                dim.transform,
                TerminalUi.RansomGold,
                TerminalUi.CardFace,
                withLed: true,
                ledColor: TerminalUi.NeonGreen);

            win.OuterBack.raycastTarget = true;
            UiFactory.Place(win.Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                            new Vector2(startX + i * (cardW + gap), -20f), new Vector2(cardW, cardH));

            Button btn = win.OuterBack.gameObject.AddComponent<Button>();
            btn.targetGraphic = win.InnerFace;
            btn.colors = theme.ButtonColors(TerminalUi.CardFace);
            btn.onClick.AddListener(() => Pick(idx));

            Transform body = win.InnerFace.transform;

            Image topBar = UiFactory.CreateImage("TopStrip", body, TerminalUi.InsetFace);
            topBar.raycastTarget = false;
            UiFactory.Place(topBar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                            new Vector2(0f, -8f), new Vector2(cardW - 24f, 52f));

            TMP_Text keyTag = UiFactory.CreateText("Key", topBar.transform, font, 28f, TerminalUi.TerminalCyan, TextAlignmentOptions.Center);
            keyTag.text = $"[ {i + 1} ]  KERNEL_PATCH";
            keyTag.raycastTarget = false;
            UiFactory.Stretch(keyTag.rectTransform, Vector2.zero, Vector2.one);

            TMP_Text title = UiFactory.CreateText("Name", body, font, 44f, TerminalUi.RansomGold, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.text = NameOf(id);
            title.raycastTarget = false;
            UiFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                            new Vector2(0f, -96f), new Vector2(cardW - 40f, 64f));

            TMP_Text desc = UiFactory.CreateText("Desc", body, font, 31f, theme.text, TextAlignmentOptions.Center);
            desc.text = DescOf(id);
            desc.raycastTarget = false;
            UiFactory.Stretch(desc.rectTransform, Vector2.zero, Vector2.one,
                              new Vector2(36f, 40f), new Vector2(-36f, -180f));
        }
    }

    public static string NameOf(PatchId id) => id switch
    {
        PatchId.ZeroCopy => "ZERO-COPY",
        PatchId.TailCallOpt => "TAIL CALL OPT",
        PatchId.UnsafeBlock => "UNSAFE BLOCK",
        PatchId.CacheHit => "CACHE HIT",
        PatchId.ForkBomb => "FORK BOMB",
        PatchId.StackGuard => "STACK GUARD",
        _ => "PATCH"
    };

    public static string DescOf(PatchId id) => id switch
    {
        PatchId.ZeroCopy => "대시할 때마다 주변에\n충격파(16 피해) + 넉백 발동",
        PatchId.TailCallOpt => "필살기 사용 시 7초간\n모든 증강 공격 속도 +20%",
        PatchId.UnsafeBlock => "모든 피해 +18% · 치명타 +6%\n(대가: 최대 체력 -15%)",
        PatchId.CacheHit => "경험치 획득 시 4초간 이동속도 +1.5%\n(최대 10중첩 = +15%)",
        PatchId.ForkBomb => "적 12마리 처치마다 가장 가까운 적에게\n도트 번개 낙뢰 (26 피해)",
        PatchId.StackGuard => "피격 시(8초 쿨) 받는 피해 40% 경감\n+ 주변 적 강력 넉백 반격",
        _ => ""
    };
}
