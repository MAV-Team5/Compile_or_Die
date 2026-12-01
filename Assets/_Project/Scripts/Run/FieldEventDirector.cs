using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 런 중 실시간 현장 미션을 생성하는 디렉터.
/// 보스전 이전 구간 동안 <c>SYNC NODE</c>(터미널 거점 점령)와
/// <c>BOUNTY PROCESS</c>(현상수배 버그 처치)를 번갈아 띄워 능동적인 이동과 리스크-리턴을 만든다.
/// </summary>
public class FieldEventDirector : MonoBehaviour
{
    const float FirstEventAt = 18f;
    const float EventIntervalMin = 24f;
    const float EventIntervalMax = 30f;

    static FieldEventDirector current;
    static Sprite discSprite;
    static Sprite ringSprite;
    static Sprite coreDumpSprite;
    static Sprite coolingPadSprite;
    static Sprite syncBracketSprite;
    static Sprite mushroomSprite;
    static Sprite cursedChestSprite;
    static Sprite bloodShrineSprite;
    static Sprite cachePinataSprite;
    static Sprite beamSprite;
    static Sprite reticleSprite;
    static Sprite solidSprite;
    static Sprite dashedBarrierSprite;
    static GameObject cachedHealthPrefab;
    static GameObject cachedMagnetPrefab;

    public static FieldEventDirector Current => current;
    public static int EventsCompleted { get; private set; }

    float nextEventAt = FirstEventAt;
    float nextTacticalAt = 12f;
    float nextAdaptiveCheckAt = 8f;
    float nextHealthCrateAt = 10f;
    float nextMagnetDropAt = 14f;
    int eventIndex;
    int tacticalIndex;
    int activeTacticalCount;
    int activeHealthCrates;
    int activeMagnetDrops;
    bool hasActiveEvent;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void OnSubsystemReset()
    {
        current = null;
        discSprite = null;
        ringSprite = null;
        coreDumpSprite = null;
        coolingPadSprite = null;
        syncBracketSprite = null;
        mushroomSprite = null;
        cursedChestSprite = null;
        bloodShrineSprite = null;
        cachePinataSprite = null;
        beamSprite = null;
        reticleSprite = null;
        solidSprite = null;
        dashedBarrierSprite = null;
        cachedHealthPrefab = null;
        cachedMagnetPrefab = null;
        ResetStatics();
    }

    public static void ResetStatics()
    {
        EventsCompleted = 0;
    }

    public static void Ensure(Component host)
    {
        if (current != null || host == null) return;

        if (!host.TryGetComponent(out FieldEventDirector dir))
            dir = host.gameObject.AddComponent<FieldEventDirector>();

        current = dir;
    }

    void Awake() => current = this;

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    void Update()
    {
        if (!RunDirector.IsPlaying) return;
        if (RunDirector.Current != null && RunDirector.Current.EndingBoss != null) return;

        if (RunDirector.RunTime >= nextTacticalAt && activeTacticalCount < 3)
        {
            nextTacticalAt = RunDirector.RunTime + Random.Range(13f, 18f);
            SpawnTacticalNode();
        }

        if (RunDirector.RunTime >= nextAdaptiveCheckAt)
        {
            nextAdaptiveCheckAt = RunDirector.RunTime + 2.5f;
            TickAdaptiveSupply();
        }

        if (hasActiveEvent || RunDirector.RunTime < nextEventAt) return;

        LaunchNextEvent();
    }

    void TickAdaptiveSupply()
    {
        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) return;

        // 1) 플레이어 체력이 줄어들면 주변에 체력 상자(HealthCrate) 스폰 빈도 증가
        if (player.TryGetComponent(out PlayerHealth ph) && !ph.IsDead && ph.Max > 0f)
        {
            float hpRatio = ph.Current / ph.Max;
            if (hpRatio <= 0.60f && RunDirector.RunTime >= nextHealthCrateAt && activeHealthCrates < 2)
            {
                nextHealthCrateAt = RunDirector.RunTime + (hpRatio <= 0.32f ? 10f : 16f);
                SpawnAdaptiveHealthCrate(player);
            }
        }

        // 2) 필드에 미회수 경험치가 많이 쌓이면 경험치 자석(GC) 아이템 스폰
        if (RunDirector.RunTime >= nextMagnetDropAt && activeMagnetDrops < 1)
        {
            ExpMove[] orbs = Object.FindObjectsByType<ExpMove>();
            int uncollected = 0;
            for (int i = 0; i < orbs.Length; i++)
                if (orbs[i] != null && orbs[i].gameObject.activeInHierarchy && !orbs[i].forcedMagnet)
                    uncollected++;

            if (uncollected >= 28)
            {
                nextMagnetDropAt = RunDirector.RunTime + (uncollected >= 55 ? 13f : 21f);
                SpawnAdaptiveMagnetDrop(player);
            }
        }
    }

    void SpawnAdaptiveHealthCrate(Player player)
    {
        Vector2 dir = Random.insideUnitCircle.normalized;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        Vector2 pos = (Vector2)player.transform.position + dir * Random.Range(7.5f, 11.5f);

        activeHealthCrates++;
        var go = new GameObject("AdaptiveSupply_HealthCrate");
        go.transform.position = pos;
        go.AddComponent<HealthCrateNode>().Begin(player, () => activeHealthCrates = Mathf.Max(0, activeHealthCrates - 1));
    }

    void SpawnAdaptiveMagnetDrop(Player player)
    {
        Vector2 dir = Random.insideUnitCircle.normalized;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        Vector2 pos = (Vector2)player.transform.position + dir * Random.Range(7.0f, 11.0f);

        activeMagnetDrops++;
        GameObject gcPrefab = FindStageDropPrefab("GC", ref cachedMagnetPrefab);
        Color violet = new(0.65f, 0.55f, 1f, 0.98f);

        if (gcPrefab != null)
        {
            GameObject spawned = PooledSpawner.Spawn(gcPrefab, pos, PoolType.Item);
            if (spawned != null)
            {
                var tracker = spawned.GetComponent<AdaptiveMagnetWatcher>() ?? spawned.AddComponent<AdaptiveMagnetWatcher>();
                tracker.Init(violet, () => activeMagnetDrops = Mathf.Max(0, activeMagnetDrops - 1));
                CombatVfx.SpawnRing(pos, 0.4f, 4.5f, 0.35f, violet, 58);
                CombatVfx.ShowCallout(pos + Vector2.up * 0.9f, "EXP MAGNET (GC)!", violet, 5.2f, 0.95f);
                return;
            }
        }

        var go = new GameObject("AdaptiveSupply_Magnet");
        go.transform.position = pos;
        go.AddComponent<FieldMagnetPickup>().Begin(player, violet, () => activeMagnetDrops = Mathf.Max(0, activeMagnetDrops - 1));
    }

    void SpawnTacticalNode()
    {
        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) return;

        Vector2 dir = Random.insideUnitCircle.normalized;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        Vector2 pos = (Vector2)player.transform.position + dir * Random.Range(7.5f, 12.5f);

        int slot = tacticalIndex % 4;
        tacticalIndex++;
        activeTacticalCount++;

        void OnDone() => activeTacticalCount = Mathf.Max(0, activeTacticalCount - 1);

        if (slot == 0)
        {
            var go = new GameObject("FieldNode_SuperMushroom");
            go.transform.position = pos;
            go.AddComponent<SuperMushroomNode>().Begin(player, OnDone);
        }
        else if (slot == 1)
        {
            var go = new GameObject("FieldNode_CoreDump");
            go.transform.position = pos;
            go.AddComponent<CoreDumpNode>().Begin(player, OnDone);
        }
        else if (slot == 2)
        {
            var go = new GameObject("FieldNode_BloodShrine");
            go.transform.position = pos;
            go.AddComponent<BloodShrineNode>().Begin(player, OnDone);
        }
        else
        {
            var go = new GameObject("FieldNode_CoolingPad");
            go.transform.position = pos;
            go.AddComponent<CoolingPadNode>().Begin(player, OnDone);
        }
    }

    void LaunchNextEvent()
    {
        int slot = eventIndex % 4;
        eventIndex++;

        if (slot == 0)
        {
            StartCursedChest();
            hasActiveEvent = true;
            return;
        }

        if (slot == 1)
        {
            StartCachePinata();
            hasActiveEvent = true;
            return;
        }

        if (slot == 2 && TryStartBounty())
        {
            hasActiveEvent = true;
            return;
        }

        StartSyncNode();
        hasActiveEvent = true;
    }

    void OnEventFinished()
    {
        hasActiveEvent = false;
        nextEventAt = RunDirector.RunTime + Random.Range(EventIntervalMin, EventIntervalMax);
    }

    // ── 1) SYNC NODE ──────────────────────────────────────

    void StartSyncNode()
    {
        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) return;

        Vector2 dir = Random.insideUnitCircle.normalized;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        Vector2 pos = (Vector2)player.transform.position + dir * Random.Range(10f, 14f);

        var go = new GameObject("FieldEvent_SyncNode");
        go.transform.position = pos;

        SyncNodeRunner runner = go.AddComponent<SyncNodeRunner>();
        runner.Begin(player, OnEventFinished, () => EventsCompleted++);

        Color cyan = new(0.28f, 0.92f, 1f);
        EventBannerHud.Show("FIELD EVENT: SYNC NODE", "터미널 거점 안에서 4.0초간 동기화하라 (+1 REROLL · +40 BIT)", cyan, 3.2f);

        if (LogManager.Instance != null)
            LogManager.Instance.System("EVENT SPAWNED: SYNC NODE (follow offscreen arrow)");
    }

    sealed class SyncNodeRunner : MonoBehaviour
    {
        const float Radius = 3.4f;
        const float ChargeSeconds = 4.0f;
        const float ExpireSeconds = 26f;

        Player player;
        System.Action onFinished;
        System.Action onCompleted;

        SpriteRenderer outerRing;
        SpriteRenderer innerFill;
        TextMeshPro label;
        OffscreenTarget marker;
        FocusSanctuaryField sanctuary;

        float progress;
        float lifeRemain = ExpireSeconds;
        float tickTimer;
        bool done;

        public void Begin(Player targetPlayer, System.Action finishedCb, System.Action completedCb)
        {
            player = targetPlayer;
            onFinished = finishedCb;
            onCompleted = completedCb;

            Color cyan = new(0.28f, 0.92f, 1f, 0.95f);

            outerRing = CreateSpriteChild("OuterRing", GetSyncBracketSprite(), Radius * 2f, Color.white, 4);
            innerFill = CreateSpriteChild("InnerFill", GetDiscSprite(), 0.01f, new Color(0.28f, 0.92f, 1f, 0.25f), 3);

            sanctuary = gameObject.AddComponent<FocusSanctuaryField>();
            sanctuary.Init(Radius + 0.8f, cyan, 0.24f, activeImmediately: false);

            AttachEventBeacon(gameObject, cyan, 1.8f, 20f, 5.8f);
            label = CreateHighContrastLabel(transform, new Vector3(0f, Radius + 1.15f, 0f), cyan, "SYNC NODE  0%", 4.8f, 9.2f, 1.8f);

            marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = cyan;
            marker.showWithin = 80f;
            marker.showDistance = true;
        }

        SpriteRenderer CreateSpriteChild(string childName, Sprite sprite, float diameter, Color color, int order)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            child.transform.localScale = new Vector3(diameter, diameter, 1f);
            var sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = "Item";
            sr.sortingOrder = order;
            sr.color = color;
            return sr;
        }

        void Update()
        {
            if (done) return;

            if (!RunDirector.IsPlaying || (RunDirector.Current != null && RunDirector.Current.EndingBoss != null))
            {
                Finish(false);
                return;
            }

            lifeRemain -= Time.deltaTime;
            if (lifeRemain <= 0f)
            {
                Finish(false);
                return;
            }

            bool inside = player != null &&
                          ((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude <= Radius * Radius;

            if (sanctuary != null) sanctuary.SetEngagement(inside);

            if (inside)
            {
                progress = Mathf.Clamp01(progress + Time.deltaTime / ChargeSeconds);
                tickTimer -= Time.deltaTime;
                if (tickTimer <= 0f)
                {
                    tickTimer = 0.35f;
                    SynthSfx.PlaySyncTick(progress);
                }
            }
            else
            {
                progress = Mathf.Max(0f, progress - Time.deltaTime * 0.15f);
                tickTimer = 0f;
            }

            float d = Mathf.Max(0.05f, Radius * 2f * progress);
            if (innerFill != null) innerFill.transform.localScale = new Vector3(d, d, 1f);

            if (outerRing != null)
            {
                float pulse = 0.78f + 0.22f * Mathf.Sin(Time.time * (inside ? 9f : 3.5f));
                Color c = inside ? new Color(0.45f, 1f, 0.72f, pulse) : new Color(0.28f, 0.92f, 1f, pulse * 0.8f);
                outerRing.color = c;
            }

            if (label != null)
            {
                label.text = inside
                    ? $"SYNCING  {Mathf.FloorToInt(progress * 100f)}%"
                    : $"SYNC NODE  {Mathf.FloorToInt(progress * 100f)}% ({lifeRemain:0}s)";
            }

            if (progress >= 1f) Complete();
        }

        void Complete()
        {
            done = true;
            onCompleted?.Invoke();

            Vector2 center = transform.position;
            Color good = new(0.45f, 1f, 0.72f, 1f);

            // EMP 넉백 + 투사체 소거
            int enemyMask = LayerMask.GetMask("Enemy");
            Collider2D[] hits = Physics2D.OverlapCircleAll(center, 7.5f, enemyMask);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i];
                if (col == null) continue;
                if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
                if (e == null || !e.IsAlive || e.IsStationary) continue;

                Vector2 away = (Vector2)e.transform.position - center;
                if (away.sqrMagnitude < 0.0001f) away = Random.insideUnitCircle.normalized;
                e.Displace(away.normalized * 3.8f, 0.30f);
            }

            SemicolonProjectile[] semi = Object.FindObjectsByType<SemicolonProjectile>();
            for (int i = 0; i < semi.Length; i++)
                if (semi[i] != null && semi[i].gameObject.activeInHierarchy &&
                    ((Vector2)semi[i].transform.position - center).sqrMagnitude <= 8f * 8f)
                    PooledSpawner.Despawn(semi[i].gameObject);

            if (player != null)
                player.GetExp(12);

            SpawnHealthDrop(center);

            RunDirector.Current?.AddRerolls(1);
            RunDirector.Current?.AddBits(40);
            KernelOverdrive.AddCharge(0.25f);

            TimeControl.PulseHitStop(0.045f);
            CameraJuice.Shake(0.32f, 0.22f);
            CameraJuice.ZoomPunch(-0.30f, 0.22f);
            CombatVfx.SpawnRing(center, 0.5f, 7.5f, 0.38f, good, 60);
            CombatVfx.ShowCallout(center + Vector2.up * 1.2f, "SYNC COMPLETE! +1 REROLL", good, 5.8f, 1.15f);
            ScreenFeedbackOverlay.FlashAccent(good, 0.35f, 0.25f);
            SynthSfx.PlayEventComplete();

            EventBannerHud.Show("SYNC COMPLETE!", "체력 +15% · +1 REROLL · +40 BIT · OVERDRIVE +25%", good, 3.0f);
            if (LogManager.Instance != null)
                LogManager.Instance.System("SYNC NODE COMPLETE -> +1 REROLL, +40 BIT, +15% HP");

            Finish(true);
        }

        void Finish(bool _)
        {
            done = true;
            onFinished?.Invoke();
            Destroy(gameObject);
        }
    }

    // ── 2) BOUNTY PROCESS ─────────────────────────────────

    bool TryStartBounty()
    {
        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) return false;

        Vector2 center = player.transform.position;
        Enemy[] all = Object.FindObjectsByType<Enemy>();
        Enemy picked = null;
        float bestDist = float.MaxValue;

        for (int i = 0; i < all.Length; i++)
        {
            Enemy e = all[i];
            if (e == null || !e.IsAlive || e.IsStationary || e.IsBoss) continue;
            if (e.TryGetComponent<BountyTag>(out _)) continue;

            float d = Vector2.Distance(center, e.transform.position);
            if (d < 5f || d > 18f) continue;

            if (d < bestDist)
            {
                bestDist = d;
                picked = e;
            }
        }

        if (picked == null) return false;

        BountyTag tag = picked.gameObject.AddComponent<BountyTag>();
        tag.Begin(OnEventFinished, () => EventsCompleted++);

        Color gold = new(1f, 0.84f, 0.28f);
        EventBannerHud.Show("BOUNTY: PID #404", "표적 버그를 22초 안에 처치하라 (+60 BIT · +8 STREAK)", gold, 3.2f);
        if (LogManager.Instance != null)
            LogManager.Instance.System($"BOUNTY TARGET: {picked.name} (22s)");

        return true;
    }

    sealed class BountyTag : MonoBehaviour
    {
        const float TimeLimit = 22f;

        Enemy enemy;
        System.Action onFinished;
        System.Action onCompleted;

        GameObject ringGo;
        GameObject labelGo;
        OffscreenTarget marker;
        TargetFocusTracker focusTracker;
        EventBeaconVisual beacon;
        TextMeshPro label;

        float remain = TimeLimit;
        bool active;
        bool wasAlive;
        Vector3 preScale;

        public void Begin(System.Action finishedCb, System.Action completedCb)
        {
            enemy = GetComponent<Enemy>();
            onFinished = finishedCb;
            onCompleted = completedCb;
            active = true;
            wasAlive = enemy != null && enemy.IsAlive;

            preScale = transform.localScale;
            if (enemy != null)
            {
                enemy.ScaleHealth(2.4f);
                transform.localScale = preScale * 1.25f;
            }

            Color gold = new(1f, 0.84f, 0.28f, 0.95f);

            ringGo = new GameObject("BountyRing");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
            var sr = ringGo.AddComponent<SpriteRenderer>();
            sr.sprite = GetRingSprite();
            sr.sortingLayerName = "Effect";
            sr.sortingOrder = 35;
            sr.color = gold;

            labelGo = new GameObject("BountyLabel");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            label = labelGo.AddComponent<TextMeshPro>();
            if (UiTheme.Current != null && UiTheme.Current.mono != null) label.font = UiTheme.Current.mono;
            label.fontSize = 4.2f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = gold;
            label.text = $"BOUNTY {TimeLimit:0}s";
            label.rectTransform.sizeDelta = new Vector2(8f, 1.4f);
            if (label.TryGetComponent(out MeshRenderer mr))
            {
                mr.sortingLayerName = "Effect";
                mr.sortingOrder = 72;
            }

            marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = gold;
            marker.showWithin = 80f;
            marker.showDistance = true;

            Player targetP = GameManager.instance != null ? GameManager.instance.player : null;
            focusTracker = gameObject.AddComponent<TargetFocusTracker>();
            focusTracker.Init(targetP, gold, "BOUNTY", () => enemy != null ? enemy.HealthRatio : 0f);

            beacon = gameObject.AddComponent<EventBeaconVisual>();
            beacon.Init(gold, 1.5f, 16f, 0f);
        }

        void Update()
        {
            if (!active) return;

            if (enemy == null || !enemy.IsAlive)
            {
                if (wasAlive) CompleteKill();
                else Cleanup(restoreScale: true);
                return;
            }

            remain -= Time.deltaTime;
            if (label != null) label.text = $"BOUNTY {Mathf.Max(0f, remain):0}s";

            if (remain <= 0f)
                Cleanup(restoreScale: true);
        }

        void CompleteKill()
        {
            active = false;
            onCompleted?.Invoke();

            Vector2 pos = transform.position;
            Color gold = new(1f, 0.84f, 0.28f, 1f);

            RunDirector.Current?.AddBits(60);
            KernelOverdrive.AddCharge(0.20f);
            CombatMomentum.AddBonusStreak(8);

            TimeControl.PulseHitStop(0.05f);
            CameraJuice.Shake(0.38f, 0.22f);
            CameraJuice.ZoomPunch(-0.30f, 0.20f);
            CombatVfx.SpawnRing(pos, 0.4f, 5.2f, 0.35f, gold, 60);
            CombatVfx.ShowCallout(pos + Vector2.up * 0.9f, "BOUNTY CLAIMED! +60 BIT", gold, 5.8f, 1.15f);
            ScreenFeedbackOverlay.FlashAccent(gold, 0.35f, 0.25f);
            SynthSfx.PlayEventComplete();

            EventBannerHud.Show("BOUNTY CLAIMED!", "+60 BIT · OVERDRIVE +20% · +8 STREAK", gold, 3.0f);
            if (LogManager.Instance != null)
                LogManager.Instance.System("BOUNTY CLAIMED -> +60 BIT, +20% OVERDRIVE, +8 STREAK");

            Cleanup(restoreScale: false);
        }

        void Cleanup(bool restoreScale)
        {
            if (!active && ringGo == null && labelGo == null && marker == null) return;
            active = false;

            if (restoreScale) transform.localScale = preScale;

            if (ringGo != null) Destroy(ringGo);
            if (labelGo != null) Destroy(labelGo);
            if (marker != null) Destroy(marker);
            if (focusTracker != null) Destroy(focusTracker);
            if (beacon != null) Destroy(beacon);

            ringGo = null;
            labelGo = null;
            marker = null;
            focusTracker = null;
            beacon = null;

            onFinished?.Invoke();
            onFinished = null;
            Destroy(this);
        }

        void OnDisable()
        {
            if (active) Cleanup(restoreScale: false);
        }
    }

    static Sprite GetRingSprite()
    {
        if (ringSprite != null) return ringSprite;

        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = (r >= 0.80f && r <= 0.98f) ? 1f : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return ringSprite;
    }

    static Sprite GetSyncBracketSprite()
    {
        if (syncBracketSprite != null) return syncBracketSprite;

        const int s = 32;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        float half = (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);

                Color c = new(0f, 0f, 0f, 0f);
                bool inCorner = (x <= 5 || x >= s - 6) && (y <= 5 || y >= s - 6);
                bool bracketEdge = inCorner && (x == 0 || x == s - 1 || y == 0 || y == s - 1 || x == 1 || x == s - 2 || y == 1 || y == s - 2);
                if (bracketEdge)
                    c = (x == 1 || y == s - 2) ? TerminalUi.IceHighlight : TerminalUi.TerminalCyan;
                else if (r >= 0.84f && r <= 0.95f)
                    c = TerminalUi.TerminalCyan;
                else if (r >= 0.78f && r < 0.84f)
                    c = TerminalUi.DeepTeal;

                tex.SetPixel(x, y, c);
            }
        }

        tex.Apply();
        syncBracketSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        return syncBracketSprite;
    }

    static Sprite GetCoreDumpSprite()
    {
        if (coreDumpSprite != null) return coreDumpSprite;

        // 24×24 Bash/CMD 스타일 도트 창 폭탄 노드 (! 경고 글리프 + 빨간 LED)
        const int s = 24;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color clear = new(0f, 0f, 0f, 0f);
        Color dark = TerminalUi.BgDeep;
        Color face = TerminalUi.CardFace;
        Color hi = new(1f, 0.68f, 0.28f, 1f);
        Color shade = new(0.68f, 0.22f, 0.14f, 1f);
        Color warnGlyph = TerminalUi.RansomGold;
        Color led = TerminalUi.RansomCrimson;

        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                bool corner = (x == 0 || x == s - 1) && (y == 0 || y == s - 1);
                if (corner) { tex.SetPixel(x, y, clear); continue; }

                if (x == 0 || x == s - 1 || y == 0 || y == s - 1) { tex.SetPixel(x, y, dark); continue; }
                if (x == 1 || y == s - 2) { tex.SetPixel(x, y, hi); continue; }
                if (x == s - 2 || y == 1) { tex.SetPixel(x, y, shade); continue; }
                if (y == s - 5 && x >= 2 && x <= s - 3) { tex.SetPixel(x, y, shade); continue; }
                if (x >= s - 5 && x <= s - 4 && y >= s - 4 && y <= s - 3) { tex.SetPixel(x, y, led); continue; }

                bool exclaimBar = (x == 11 || x == 12) && (y >= 8 && y <= 14);
                bool exclaimDot = (x == 11 || x == 12) && (y >= 5 && y <= 6);
                tex.SetPixel(x, y, (exclaimBar || exclaimDot) ? warnGlyph : face);
            }
        }

        tex.Apply();
        coreDumpSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        return coreDumpSprite;
    }

    static Sprite GetCoolingPadSprite()
    {
        if (coolingPadSprite != null) return coolingPadSprite;

        // 24×24 CPU.png 스타일 도트 칩 + 네온 그린 코어
        const int s = 24;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color clear = new(0f, 0f, 0f, 0f);
        Color dark = TerminalUi.BgDeep;
        Color face = TerminalUi.CardFace;
        Color cyan = TerminalUi.TerminalCyan;
        Color ice = TerminalUi.IceHighlight;
        Color teal = TerminalUi.DeepTeal;
        Color coreGreen = TerminalUi.NeonGreen;

        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                bool inBody = x >= 3 && x <= s - 4 && y >= 3 && y <= s - 4;
                if (!inBody)
                {
                    bool pinX = (x == 7 || x == 12 || x == 16) && (y == 1 || y == 2 || y == s - 3 || y == s - 2);
                    bool pinY = (y == 7 || y == 12 || y == 16) && (x == 1 || x == 2 || x == s - 3 || x == s - 2);
                    tex.SetPixel(x, y, (pinX || pinY) ? cyan : clear);
                    continue;
                }

                if (x == 3 || x == s - 4 || y == 3 || y == s - 4) { tex.SetPixel(x, y, dark); continue; }
                if (x == 4 || y == s - 5) { tex.SetPixel(x, y, ice); continue; }
                if (x == s - 5 || y == 4) { tex.SetPixel(x, y, teal); continue; }
                if (x >= 9 && x <= 14 && y >= 9 && y <= 14) { tex.SetPixel(x, y, coreGreen); continue; }
                if ((x == 8 || x == 15) && y >= 8 && y <= 15 || (y == 8 || y == 15) && x >= 8 && x <= 15)
                { tex.SetPixel(x, y, cyan); continue; }

                tex.SetPixel(x, y, face);
            }
        }

        tex.Apply();
        coolingPadSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        return coolingPadSprite;
    }

    static Sprite GetDiscSprite()
    {
        if (discSprite != null) return discSprite;

        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = r <= 0.95f ? ((x + y) % 2 == 0 ? 0.95f : 0.7f) : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        discSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return discSprite;
    }

    // ── 3) CORE DUMP 폭탄 노드 ───────────────────────────

    sealed class CoreDumpNode : MonoBehaviour, IDamageReceiver
    {
        const float BlastRadius = 7.0f;
        const float LifeSeconds = 24f;

        Player player;
        System.Action onDone;
        SpriteRenderer ringSr;
        SpriteRenderer coreSr;
        float hp = 20f;
        float lifeRemain = LifeSeconds;
        bool detonated;

        public bool AcceptsDamage => !detonated;

        public void Begin(Player targetPlayer, System.Action doneCb)
        {
            player = targetPlayer;
            onDone = doneCb;

            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0) gameObject.layer = enemyLayer;

            var col = gameObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 1.15f;

            Color orange = new(1f, 0.45f, 0.18f, 0.95f);

            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localScale = new Vector3(3.2f, 3.2f, 1f);
            ringSr = ringGo.AddComponent<SpriteRenderer>();
            ringSr.sprite = GetRingSprite();
            ringSr.sortingLayerName = "Item";
            ringSr.sortingOrder = 4;
            ringSr.color = orange;

            var coreGo = new GameObject("Core");
            coreGo.transform.SetParent(transform, false);
            coreGo.transform.localScale = new Vector3(1.85f, 1.85f, 1f);
            coreSr = coreGo.AddComponent<SpriteRenderer>();
            coreSr.sprite = GetCoreDumpSprite();
            coreSr.sortingLayerName = "Item";
            coreSr.sortingOrder = 5;
            coreSr.color = Color.white;

            AttachEventBeacon(gameObject, orange, 1.3f, 14f, 4.2f);
            CreateHighContrastLabel(transform, new Vector3(0f, 2.05f, 0f), orange, "CORE DUMP\n[HIT / DASH]", 4.2f, 8.2f, 2.1f);
        }

        public void TakeDamage(float amount)
        {
            if (detonated || amount <= 0f) return;
            hp -= amount;
            if (hp <= 0f) Detonate();
        }

        void Update()
        {
            if (detonated) return;

            if (!RunDirector.IsPlaying || (RunDirector.Current != null && RunDirector.Current.EndingBoss != null))
            {
                Cleanup();
                return;
            }

            lifeRemain -= Time.deltaTime;
            if (lifeRemain <= 0f)
            {
                Cleanup();
                return;
            }

            float pulse = 0.78f + 0.22f * Mathf.Sin(Time.time * 7f);
            if (ringSr != null) ringSr.color = new Color(1f, 0.45f, 0.18f, pulse);
            if (coreSr != null) coreSr.transform.localScale = Vector3.one * (1.35f + 0.25f * pulse);

            if (player != null && player.IsDashing &&
                ((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude <= 2.3f * 2.3f)
            {
                Detonate();
            }
        }

        void Detonate()
        {
            if (detonated) return;
            detonated = true;

            Vector2 center = transform.position;
            Color orange = new(1f, 0.48f, 0.18f, 1f);

            int enemyMask = LayerMask.GetMask("Enemy");
            Collider2D[] hits = Physics2D.OverlapCircleAll(center, BlastRadius, enemyMask);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D c = hits[i];
                if (c == null) continue;
                if (!c.TryGetComponent(out Enemy e)) e = c.GetComponentInParent<Enemy>();
                if (e == null || !e.IsAlive || e.IsStationary) continue;

                Vector2 away = (Vector2)e.transform.position - center;
                if (away.sqrMagnitude < 0.0001f) away = Random.insideUnitCircle.normalized;
                e.Displace(away.normalized * 4.2f, 0.32f);

                if (e.AcceptsDamage)
                {
                    float dmg = e.IsElite ? Mathf.Max(35f, e.MaxHealth * 0.20f) : Mathf.Max(35f, e.MaxHealth * 0.45f);
                    e.TakeDamage(dmg);
                }
            }

            SemicolonProjectile[] bullets = Object.FindObjectsByType<SemicolonProjectile>();
            for (int i = 0; i < bullets.Length; i++)
                if (bullets[i] != null && bullets[i].gameObject.activeInHierarchy &&
                    ((Vector2)bullets[i].transform.position - center).sqrMagnitude <= BlastRadius * BlastRadius)
                    PooledSpawner.Despawn(bullets[i].gameObject);

            CombatMomentum.AddBonusStreak(5);
            TimeControl.PulseHitStop(0.045f);
            CameraJuice.Shake(0.45f, 0.26f);
            CameraJuice.ZoomPunch(-0.30f, 0.20f);
            CombatVfx.SpawnRing(center, 0.5f, BlastRadius, 0.34f, orange, 60);
            CombatVfx.SpawnPixelBurst(center, orange, 16, 8.2f, 0.32f, 0.26f, 61);
            CombatVfx.ShowCallout(center + Vector2.up * 1.1f, "CORE DUMP!", orange, 6.2f, 0.95f);
            SynthSfx.PlayOverclockSurge();

            Cleanup();
        }

        void Cleanup()
        {
            detonated = true;
            onDone?.Invoke();
            onDone = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            onDone?.Invoke();
            onDone = null;
        }
    }

    // ── 4) COOLING PAD 버프 노드 ───────────────────────────

    sealed class CoolingPadNode : MonoBehaviour
    {
        const float TriggerRadius = 2.4f;
        const float LifeSeconds = 18f;

        Player player;
        System.Action onDone;
        SpriteRenderer ringSr;
        float lifeRemain = LifeSeconds;
        bool consumed;

        public void Begin(Player targetPlayer, System.Action doneCb)
        {
            player = targetPlayer;
            onDone = doneCb;

            Color cyan = new(0.28f, 0.95f, 0.85f, 0.9f);

            var ringGo = new GameObject("PadRing");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localScale = new Vector3(TriggerRadius * 2f, TriggerRadius * 2f, 1f);
            ringSr = ringGo.AddComponent<SpriteRenderer>();
            ringSr.sprite = GetRingSprite();
            ringSr.sortingLayerName = "Item";
            ringSr.sortingOrder = 3;
            ringSr.color = cyan;

            var coreGo = new GameObject("PadCore");
            coreGo.transform.SetParent(transform, false);
            coreGo.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
            var coreSr = coreGo.AddComponent<SpriteRenderer>();
            coreSr.sprite = GetCoolingPadSprite();
            coreSr.sortingLayerName = "Item";
            coreSr.sortingOrder = 4;
            coreSr.color = Color.white;

            AttachEventBeacon(gameObject, cyan, 1.2f, 13f, 4.0f);
            CreateHighContrastLabel(transform, new Vector3(0f, TriggerRadius + 0.75f, 0f), cyan, "COOLING PAD", 4.2f, 7.6f, 1.5f);
        }

        void Update()
        {
            if (consumed) return;

            if (!RunDirector.IsPlaying || (RunDirector.Current != null && RunDirector.Current.EndingBoss != null))
            {
                Cleanup();
                return;
            }

            lifeRemain -= Time.deltaTime;
            if (lifeRemain <= 0f)
            {
                Cleanup();
                return;
            }

            if (ringSr != null)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 5f);
                ringSr.color = new Color(0.28f, 0.95f, 0.85f, pulse);
            }

            if (player != null &&
                ((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude <= TriggerRadius * TriggerRadius)
            {
                Activate();
            }
        }

        void Activate()
        {
            if (consumed) return;
            consumed = true;

            if (player != null)
            {
                if (player.TryGetComponent(out PlayerHealth ph))
                    ph.Heal(8f);
                player.ApplySpeedBoost(1.18f, 4.0f);
            }

            KernelOverdrive.AddCharge(0.12f);
            BlueScreenGauge.Instance?.CoolDown(0.35f);

            Color cyan = new(0.28f, 0.95f, 0.85f, 1f);
            CombatVfx.SpawnRing(transform.position, 0.4f, 4.2f, 0.28f, cyan, 58);
            CombatVfx.SpawnPixelBurst(transform.position, cyan, 10, 5.5f, 0.26f, 0.20f, 59);
            CombatVfx.ShowCallout((Vector2)transform.position + Vector2.up * 1.0f, "COOLING BOOST!", cyan, 5.4f, 0.9f);
            SynthSfx.PlayEventComplete();

            Cleanup();
        }

        void Cleanup()
        {
            consumed = true;
            onDone?.Invoke();
            onDone = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            onDone?.Invoke();
            onDone = null;
        }
    }

        // ── 4.5) 공통 시인성 비콘 / 체력 드랍 / 집중 영역 / 표적 포커스 ──

        static Sprite GetSolidSprite()
        {
            if (solidSprite != null) return solidSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    tex.SetPixel(x, y, Color.white);
            tex.Apply();
            solidSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            return solidSprite;
        }

        static Sprite GetBeamSprite()
        {
            if (beamSprite != null) return beamSprite;
            const int w = 16, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            float halfW = (w - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float vy = y / (float)(h - 1);
                float vFade = Mathf.Pow(1f - vy, 1.35f) * Mathf.Clamp01(vy * 8f);
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - halfW) / halfW;
                    float hFade = Mathf.Pow(1f - dx, 1.6f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, vFade * hFade));
                }
            }
            tex.Apply();
            beamSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 16);
            return beamSprite;
        }

        static Sprite GetReticleSprite()
        {
            if (reticleSprite != null) return reticleSprite;
            const int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color clear = new(0f, 0f, 0f, 0f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                    tex.SetPixel(x, y, clear);

            void Plot(int x, int y)
            {
                if (x >= 0 && x < s && y >= 0 && y < s) tex.SetPixel(x, y, Color.white);
            }

            // 4각 코너 브라켓 [ ]
            for (int i = 0; i < 8; i++)
            {
                for (int t = 0; t < 2; t++)
                {
                    Plot(2 + i, 2 + t); Plot(2 + t, 2 + i);
                    Plot(s - 3 - i, 2 + t); Plot(s - 3 - t, 2 + i);
                    Plot(2 + i, s - 3 - t); Plot(2 + t, s - 3 - i);
                    Plot(s - 3 - i, s - 3 - t); Plot(s - 3 - t, s - 3 - i);
                }
            }

            // 4방향 조준 눈금
            for (int i = 0; i < 4; i++)
            {
                Plot(s / 2, i); Plot(s / 2 - 1, i);
                Plot(s / 2, s - 1 - i); Plot(s / 2 - 1, s - 1 - i);
                Plot(i, s / 2); Plot(i, s / 2 - 1);
                Plot(s - 1 - i, s / 2); Plot(s - 1 - i, s / 2 - 1);
            }

            tex.Apply();
            reticleSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
            return reticleSprite;
        }

        static Sprite GetDashedBarrierSprite()
        {
            if (dashedBarrierSprite != null) return dashedBarrierSprite;
            const int s = 48;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            float c = (s - 1) * 0.5f;
            Color clear = new(0f, 0f, 0f, 0f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - c, dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = (Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 360f) % 360f;
                    bool dash = (ang % 30f) < 19f;
                    bool outer = r >= 20.5f && r <= 23.0f && dash;
                    bool inner = r >= 18.0f && r < 19.2f;
                    tex.SetPixel(x, y, outer ? Color.white : (inner ? new Color(1f, 1f, 1f, 0.45f) : clear));
                }
            }
            tex.Apply();
            dashedBarrierSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
            return dashedBarrierSprite;
        }

        static TextMeshPro CreateHighContrastLabel(
            Transform parent,
            Vector3 localPos,
            Color accent,
            string initialText,
            float fontSize = 4.6f,
            float plateWidth = 8.8f,
            float plateHeight = 1.95f)
        {
            var holder = new GameObject("LabelPlate");
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;

            var bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(holder.transform, false);
            bgGo.transform.localScale = new Vector3(plateWidth, plateHeight, 1f);
            var bgSr = bgGo.AddComponent<SpriteRenderer>();
            bgSr.sprite = GetSolidSprite();
            bgSr.sortingLayerName = "Effect";
            bgSr.sortingOrder = 78;
            bgSr.color = new Color(0.02f, 0.04f, 0.08f, 0.88f);

            var topBar = new GameObject("TopAccent");
            topBar.transform.SetParent(holder.transform, false);
            topBar.transform.localPosition = new Vector3(0f, plateHeight * 0.5f, 0f);
            topBar.transform.localScale = new Vector3(plateWidth, 0.12f, 1f);
            var topSr = topBar.AddComponent<SpriteRenderer>();
            topSr.sprite = GetSolidSprite();
            topSr.sortingLayerName = "Effect";
            topSr.sortingOrder = 79;
            topSr.color = accent;

            var lblGo = new GameObject("Text");
            lblGo.transform.SetParent(holder.transform, false);
            lblGo.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            var tmp = lblGo.AddComponent<TextMeshPro>();
            if (UiTheme.Current != null && UiTheme.Current.mono != null) tmp.font = UiTheme.Current.mono;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.text = initialText;
            tmp.rectTransform.sizeDelta = new Vector2(plateWidth + 1.2f, plateHeight + 0.4f);
            if (tmp.TryGetComponent(out MeshRenderer mr))
            {
                mr.sortingLayerName = "Effect";
                mr.sortingOrder = 82;
            }
            return tmp;
        }

        static void AttachEventBeacon(GameObject host, Color color, float beamWidth = 1.6f, float beamHeight = 18f, float pingRadius = 5.5f)
        {
            var beacon = host.AddComponent<EventBeaconVisual>();
            beacon.Init(color, beamWidth, beamHeight, pingRadius);
        }

        sealed class EventBeaconVisual : MonoBehaviour
        {
            SpriteRenderer beamSr;
            Color beaconColor;
            float baseWidth;
            float baseHeight;
            float pingRadius;
            float pingTimer;

            public void Init(Color color, float width, float height, float pingR)
            {
                beaconColor = color;
                baseWidth = width;
                baseHeight = height;
                pingRadius = pingR;

                var beamGo = new GameObject("SkyBeacon");
                beamGo.transform.SetParent(transform, false);
                beamGo.transform.localPosition = Vector3.zero;
                beamGo.transform.localScale = new Vector3(width, height, 1f);
                beamSr = beamGo.AddComponent<SpriteRenderer>();
                beamSr.sprite = GetBeamSprite();
                beamSr.sortingLayerName = "Effect";
                beamSr.sortingOrder = 52;
                beamSr.color = new Color(color.r, color.g, color.b, 0.36f);
            }

            void Update()
            {
                if (beamSr != null)
                {
                    float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 5.2f);
                    beamSr.color = new Color(beaconColor.r, beaconColor.g, beaconColor.b, 0.38f * pulse);
                    beamSr.transform.localScale = new Vector3(baseWidth * (0.92f + 0.14f * pulse), baseHeight, 1f);
                }

                if (pingRadius > 0f)
                {
                    pingTimer -= Time.deltaTime;
                    if (pingTimer <= 0f)
                    {
                        pingTimer = 1.35f;
                        CombatVfx.SpawnRing(transform.position, 0.5f, pingRadius, 0.55f,
                                            new Color(beaconColor.r, beaconColor.g, beaconColor.b, 0.65f), 50);
                    }
                }
            }
        }

        static GameObject FindStageDropPrefab(string keyword, ref GameObject cache)
        {
            if (cache != null) return cache;
            if (StageContext.Active != null && StageContext.Active.waves != null)
            {
                for (int i = 0; i < StageContext.Active.waves.Count && cache == null; i++)
                {
                    StageWave w = StageContext.Active.waves[i];
                    if (w?.enemy?.dropTable == null) continue;
                    for (int j = 0; j < w.enemy.dropTable.Length; j++)
                    {
                        GameObject pf = w.enemy.dropTable[j].prefab;
                        if (pf != null && pf.name.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            cache = pf;
                            break;
                        }
                    }
                }
            }
            return cache;
        }

        static void SpawnHealthDrop(Vector2 center)
        {
            GameObject healthPrefab = FindStageDropPrefab("BEEF", ref cachedHealthPrefab);

            Vector2 offset = Random.insideUnitCircle.normalized * 1.15f;
            if (offset.sqrMagnitude < 0.01f) offset = Vector2.right * 1.15f;
            Vector2 dropPos = center + offset;

            if (healthPrefab != null)
            {
                PooledSpawner.Spawn(healthPrefab, dropPos, PoolType.Item);
            }
            else
            {
                var go = new GameObject("FieldHealthPickup");
                go.transform.position = dropPos;
                go.AddComponent<FieldHealthPickup>();
            }

            Color healGreen = new(0.35f, 1f, 0.58f, 0.95f);
            CombatVfx.SpawnRing(dropPos, 0.3f, 2.8f, 0.30f, healGreen, 60);
            CombatVfx.ShowCallout(dropPos + Vector2.up * 0.9f, "+HP ITEM!", healGreen, 5.2f, 0.95f);
        }

        sealed class FieldHealthPickup : MonoBehaviour
        {
            float bobPhase;
            float speed;
            bool taken;

            void Awake()
            {
                var sr = gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = GetSolidSprite();
                sr.sortingLayerName = "Item";
                sr.sortingOrder = 12;
                sr.color = new Color(0.35f, 1f, 0.58f, 1f);
                transform.localScale = new Vector3(1.1f, 1.1f, 1f);
            }

            void Update()
            {
                if (taken) return;
                bobPhase += Time.deltaTime * 5f;
                Player p = GameManager.instance != null ? GameManager.instance.player : null;
                if (p == null) return;

                Vector2 toP = (Vector2)p.transform.position - (Vector2)transform.position;
                float d = toP.magnitude;
                if (d <= 0.75f)
                {
                    taken = true;
                    if (p.TryGetComponent(out PlayerHealth ph))
                    {
                        float amt = Mathf.Max(20f, ph.Max * 0.25f);
                        ph.Heal(amt);
                        CombatVfx.ShowCallout((Vector2)p.transform.position + Vector2.up * 1.0f, $"+{amt:0} HP!", new Color(0.45f, 1f, 0.62f), 5.2f, 0.85f);
                    }
                    Destroy(gameObject);
                    return;
                }
                if (d <= 2.4f)
                {
                    speed += 8f * Time.deltaTime;
                    transform.position += (Vector3)(toP / d * speed * Time.deltaTime);
                }
            }
        }

        sealed class FocusSanctuaryField : MonoBehaviour
        {
            float radius;
            Color zoneColor;
            float atmosphereAlpha;
            bool alwaysActive;
            bool isActiveNow;
            HashSet<Enemy> allowedInside;

            SpriteRenderer floorSr;
            SpriteRenderer barrierSr;
            float sparkTimer;
            readonly List<Collider2D> hitBuffer = new(64);
            ContactFilter2D enemyFilter;

            public void Init(float fieldRadius, Color color, float atmosAlpha, bool activeImmediately, HashSet<Enemy> allowedSet = null)
            {
                radius = fieldRadius;
                zoneColor = color;
                atmosphereAlpha = atmosAlpha;
                alwaysActive = activeImmediately;
                allowedInside = allowedSet;

                enemyFilter = new ContactFilter2D
                {
                    useLayerMask = true,
                    layerMask = LayerMask.GetMask("Enemy"),
                    useTriggers = true
                };

                var floorGo = new GameObject("SanctuaryFloor");
                floorGo.transform.SetParent(transform, false);
                floorGo.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
                floorSr = floorGo.AddComponent<SpriteRenderer>();
                floorSr.sprite = GetDiscSprite();
                floorSr.sortingLayerName = "Item";
                floorSr.sortingOrder = 1;
                floorSr.color = new Color(color.r, color.g, color.b, 0.08f);

                var wallGo = new GameObject("SanctuaryBarrier");
                wallGo.transform.SetParent(transform, false);
                wallGo.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
                barrierSr = wallGo.AddComponent<SpriteRenderer>();
                barrierSr.sprite = GetDashedBarrierSprite();
                barrierSr.sortingLayerName = "Effect";
                barrierSr.sortingOrder = 46;
                barrierSr.color = new Color(color.r, color.g, color.b, 0.45f);
            }

            public void SetEngagement(bool active) => isActiveNow = active;

            void Update()
            {
                bool active = alwaysActive || isActiveNow;

                if (barrierSr != null)
                {
                    barrierSr.transform.Rotate(0f, 0f, (active ? 42f : 14f) * Time.deltaTime);
                    float pulse = 0.78f + 0.22f * Mathf.Sin(Time.time * (active ? 8f : 3f));
                    barrierSr.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b, (active ? 0.92f : 0.38f) * pulse);
                }

                if (floorSr != null)
                    floorSr.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b, active ? 0.16f : 0.06f);

                if (!active) return;

                ScreenFeedbackOverlay.SetZoneAtmosphere(zoneColor, atmosphereAlpha);
                RepelExternalEnemies();

                Player p = GameManager.instance != null ? GameManager.instance.player : null;
                if (p != null && ((Vector2)p.transform.position - (Vector2)transform.position).sqrMagnitude <= radius * radius)
                    p.RefundDashCharge(0.22f * Time.deltaTime);
            }

            void RepelExternalEnemies()
            {
                Vector2 center = transform.position;
                int count = Physics2D.OverlapCircle(center, radius + 0.4f, enemyFilter, hitBuffer);
                float pushRadius = radius + 0.75f;
                sparkTimer -= Time.deltaTime;

                for (int i = 0; i < count; i++)
                {
                    Collider2D col = hitBuffer[i];
                    if (col == null) continue;
                    if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
                    if (e == null || !e.IsAlive || e.IsStationary || e.IsBoss) continue;
                    if (allowedInside != null && allowedInside.Contains(e)) continue;

                    Vector2 diff = (Vector2)e.transform.position - center;
                    float d = diff.magnitude;
                    Vector2 dir = d > 0.001f ? diff / d : Random.insideUnitCircle.normalized;
                    e.transform.position = center + dir * pushRadius;
                    e.Displace(dir * 2.4f, 0.18f);

                    if (sparkTimer <= 0f)
                    {
                        sparkTimer = 0.12f;
                        CombatVfx.SpawnPixelBurst(center + dir * radius, zoneColor, 3, 4.5f, 0.16f, 0.14f, 54);
                    }
                }
            }
        }

        sealed class TargetFocusTracker : MonoBehaviour
        {
            Player player;
            Color focusColor;
            System.Func<float> getHealthRatio;
            string badgeText;

            SpriteRenderer reticleSr;
            SpriteRenderer hpFillSr;
            Transform hpBarRoot;
            TextMeshPro pointerLbl;
            LineRenderer guideLine;
            float pingTimer;

            public void Init(Player targetPlayer, Color color, string pointerTitle, System.Func<float> healthRatioGetter)
            {
                player = targetPlayer;
                focusColor = color;
                badgeText = pointerTitle;
                getHealthRatio = healthRatioGetter;

                // 회전 4각 조준선
                var retGo = new GameObject("FocusReticle");
                retGo.transform.SetParent(transform, false);
                retGo.transform.localScale = new Vector3(3.6f, 3.6f, 1f);
                reticleSr = retGo.AddComponent<SpriteRenderer>();
                reticleSr.sprite = GetReticleSprite();
                reticleSr.sortingLayerName = "Effect";
                reticleSr.sortingOrder = 78;
                reticleSr.color = color;

                // 상단 ▼ 포인터
                var ptrGo = new GameObject("FocusPointer");
                ptrGo.transform.SetParent(transform, false);
                ptrGo.transform.localPosition = new Vector3(0f, 2.45f, 0f);
                pointerLbl = ptrGo.AddComponent<TextMeshPro>();
                if (UiTheme.Current != null && UiTheme.Current.mono != null) pointerLbl.font = UiTheme.Current.mono;
                pointerLbl.fontSize = 4.6f;
                pointerLbl.fontStyle = FontStyles.Bold;
                pointerLbl.alignment = TextAlignmentOptions.Center;
                pointerLbl.color = color;
                pointerLbl.text = $"▼ {badgeText}";
                pointerLbl.rectTransform.sizeDelta = new Vector2(8f, 1.4f);
                if (pointerLbl.TryGetComponent(out MeshRenderer mr))
                {
                    mr.sortingLayerName = "Effect";
                    mr.sortingOrder = 84;
                }

                // 실시간 픽셀 체력바
                hpBarRoot = new GameObject("FocusHpBar").transform;
                hpBarRoot.SetParent(transform, false);
                hpBarRoot.localPosition = new Vector3(0f, 1.9f, 0f);

                var bgGo = new GameObject("Bg");
                bgGo.transform.SetParent(hpBarRoot, false);
                bgGo.transform.localScale = new Vector3(3.2f, 0.36f, 1f);
                var bgSr = bgGo.AddComponent<SpriteRenderer>();
                bgSr.sprite = GetSolidSprite();
                bgSr.sortingLayerName = "Effect";
                bgSr.sortingOrder = 80;
                bgSr.color = new Color(0.03f, 0.05f, 0.09f, 0.92f);

                var fillGo = new GameObject("Fill");
                fillGo.transform.SetParent(hpBarRoot, false);
                fillGo.transform.localScale = new Vector3(3.0f, 0.22f, 1f);
                hpFillSr = fillGo.AddComponent<SpriteRenderer>();
                hpFillSr.sprite = GetSolidSprite();
                hpFillSr.sortingLayerName = "Effect";
                hpFillSr.sortingOrder = 81;
                hpFillSr.color = color;

                // 플레이어 → 표적 직관적 연결선
                var lineGo = new GameObject("FocusGuideLine");
                lineGo.transform.SetParent(transform, false);
                guideLine = lineGo.AddComponent<LineRenderer>();
                guideLine.useWorldSpace = true;
                guideLine.positionCount = 2;
                guideLine.startWidth = 0.14f;
                guideLine.endWidth = 0.08f;
                guideLine.sortingLayerName = "Effect";
                guideLine.sortingOrder = 74;
                Shader sh = Shader.Find("Sprites/Default");
                if (sh != null) guideLine.material = new Material(sh);
                guideLine.startColor = new Color(color.r, color.g, color.b, 0.22f);
                guideLine.endColor = new Color(color.r, color.g, color.b, 0.85f);
            }

            void Update()
            {
                if (reticleSr != null)
                {
                    reticleSr.transform.Rotate(0f, 0f, -85f * Time.deltaTime);
                    float s = 3.4f + 0.45f * Mathf.Sin(Time.time * 7f);
                    reticleSr.transform.localScale = new Vector3(s, s, 1f);
                }

                if (pointerLbl != null)
                {
                    float bounce = Mathf.Abs(Mathf.Sin(Time.time * 6.5f)) * 0.35f;
                    pointerLbl.transform.localPosition = new Vector3(0f, 2.45f + bounce, 0f);
                }

                if (hpFillSr != null && getHealthRatio != null)
                {
                    float ratio = Mathf.Clamp01(getHealthRatio());
                    float w = 3.0f * ratio;
                    hpFillSr.transform.localScale = new Vector3(Mathf.Max(0.02f, w), 0.22f, 1f);
                    hpFillSr.transform.localPosition = new Vector3((w - 3.0f) * 0.5f, 0f, 0f);
                }

                if (guideLine != null)
                {
                    if (player == null && GameManager.instance != null) player = GameManager.instance.player;
                    if (player != null)
                    {
                        Vector3 from = player.transform.position;
                        Vector3 to = transform.position;
                        Vector3 dir = to - from;
                        float dist = dir.magnitude;
                        if (dist > 3.5f)
                        {
                            guideLine.enabled = true;
                            Vector3 n = dir / dist;
                            guideLine.SetPosition(0, from + n * 1.6f);
                            guideLine.SetPosition(1, to - n * 1.9f);
                        }
                        else guideLine.enabled = false;
                    }
                    else guideLine.enabled = false;
                }

                pingTimer -= Time.deltaTime;
                if (pingTimer <= 0f)
                {
                    pingTimer = 1.05f;
                    CombatVfx.SpawnRing(transform.position, 0.4f, 4.4f, 0.42f,
                                        new Color(focusColor.r, focusColor.g, focusColor.b, 0.72f), 54);
                }
            }
        }

        // ── 5) 픽셀 스프라이트 (버섯 / 저주 상자 / 피의 제단 / 캐시 피냐타) ──

    static Sprite GetMushroomSprite()
    {
        if (mushroomSprite != null) return mushroomSprite;

        const int s = 24;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color clear = new(0f, 0f, 0f, 0f);
        Color dark = TerminalUi.BgDeep;
        Color cap = new(1f, 0.28f, 0.34f, 1f);
        Color capHi = new(1f, 0.78f, 0.24f, 1f);
        Color spot = new(0.32f, 0.96f, 1f, 1f);
        Color stem = new(0.95f, 0.97f, 1f, 1f);
        Color stemShade = new(0.68f, 0.78f, 0.88f, 1f);

        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                bool inCap = y >= 11 && y <= 21 && Mathf.Abs(x - 11.5f) <= (y <= 15 ? 9.2f : y <= 18 ? 8.0f : 5.5f);
                bool inStem = y >= 3 && y <= 10 && x >= 7 && x <= 16;

                if (!inCap && !inStem)
                {
                    tex.SetPixel(x, y, clear);
                    continue;
                }

                if (inCap)
                {
                    bool edge = y == 11 || y == 21 || Mathf.Abs(x - 11.5f) >= (y <= 15 ? 8.2f : y <= 18 ? 7.0f : 4.5f);
                    if (edge) { tex.SetPixel(x, y, dark); continue; }
                    bool isSpot = ((x - 7) * (x - 7) + (y - 16) * (y - 16) <= 4) ||
                                  ((x - 16) * (x - 16) + (y - 16) * (y - 16) <= 4) ||
                                  ((x - 12) * (x - 12) + (y - 19) * (y - 19) <= 2);
                    tex.SetPixel(x, y, isSpot ? spot : (y >= 18 ? capHi : cap));
                }
                else
                {
                    bool edge = y == 3 || x == 7 || x == 16;
                    if (edge) { tex.SetPixel(x, y, dark); continue; }
                    bool eye = (y >= 6 && y <= 8) && (x == 10 || x == 13);
                    tex.SetPixel(x, y, eye ? dark : (x >= 14 || y == 4 ? stemShade : stem));
                }
            }
        }

        tex.Apply();
        mushroomSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        return mushroomSprite;
    }

    static Sprite GetCursedChestSprite()
    {
        if (cursedChestSprite != null) return cursedChestSprite;

        const int s = 24;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color clear = new(0f, 0f, 0f, 0f);
        Color dark = TerminalUi.BgDeep;
        Color crimson = new(0.68f, 0.12f, 0.20f, 1f);
        Color lid = new(0.88f, 0.22f, 0.28f, 1f);
        Color gold = TerminalUi.RansomGold;
        Color glow = new(1f, 0.92f, 0.58f, 1f);

        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                bool inBox = x >= 2 && x <= 21 && y >= 4 && y <= 19;
                if (!inBox) { tex.SetPixel(x, y, clear); continue; }

                bool border = x == 2 || x == 21 || y == 4 || y == 19;
                if (border) { tex.SetPixel(x, y, dark); continue; }

                bool band = x == 5 || x == 18 || y == 12;
                bool lockCore = x >= 10 && x <= 13 && y >= 9 && y <= 14;
                if (lockCore)
                {
                    tex.SetPixel(x, y, (x >= 11 && x <= 12 && y >= 10 && y <= 12) ? glow : gold);
                    continue;
                }

                if (band) { tex.SetPixel(x, y, gold); continue; }
                tex.SetPixel(x, y, y > 12 ? lid : crimson);
            }
        }

        tex.Apply();
        cursedChestSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        return cursedChestSprite;
    }

    static Sprite GetBloodShrineSprite()
    {
        if (bloodShrineSprite != null) return bloodShrineSprite;

        const int s = 24;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color clear = new(0f, 0f, 0f, 0f);
        Color dark = TerminalUi.BgDeep;
        Color stone = new(0.24f, 0.14f, 0.26f, 1f);
        Color mag = new(0.95f, 0.22f, 0.58f, 1f);
        Color hi = new(1f, 0.72f, 0.90f, 1f);

        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                bool basePedestal = y >= 2 && y <= 6 && x >= 4 && x <= 19;
                bool pillar = y >= 7 && y <= 21 && Mathf.Abs(x - 11.5f) <= (y <= 17 ? 4.2f : 2.2f);
                if (!basePedestal && !pillar) { tex.SetPixel(x, y, clear); continue; }

                bool edge = (basePedestal && (y == 2 || x == 4 || x == 19)) ||
                            (pillar && (y == 21 || Mathf.Abs(x - 11.5f) >= (y <= 17 ? 3.2f : 1.2f)));
                if (edge) { tex.SetPixel(x, y, dark); continue; }

                bool rune = x >= 10 && x <= 13 && y >= 10 && y <= 16;
                if (rune)
                {
                    tex.SetPixel(x, y, (x >= 11 && x <= 12 && y >= 12 && y <= 14) ? hi : mag);
                    continue;
                }

                tex.SetPixel(x, y, stone);
            }
        }

        tex.Apply();
        bloodShrineSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        return bloodShrineSprite;
    }

    static Sprite GetCachePinataSprite()
    {
        if (cachePinataSprite != null) return cachePinataSprite;

        const int s = 24;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color clear = new(0f, 0f, 0f, 0f);
        Color dark = TerminalUi.BgDeep;
        Color gold = TerminalUi.RansomGold;
        Color cyan = TerminalUi.TerminalCyan;
        Color core = Color.white;

        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                int d = Mathf.Abs(x - 12) + Mathf.Abs(y - 11);
                bool antenna = (x == 12 && y >= 19 && y <= 22);
                if (d > 8 && !antenna) { tex.SetPixel(x, y, clear); continue; }
                if (antenna) { tex.SetPixel(x, y, y == 22 ? cyan : gold); continue; }
                if (d == 8) { tex.SetPixel(x, y, dark); continue; }
                if (d <= 2) { tex.SetPixel(x, y, core); continue; }
                if (d <= 5) { tex.SetPixel(x, y, cyan); continue; }
                tex.SetPixel(x, y, gold);
            }
        }

        tex.Apply();
        cachePinataSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        return cachePinataSprite;
    }

    // ── 6) MARIO-STYLE SUPER OVERCLOCK MUSHROOM ───────────

    sealed class SuperMushroomNode : MonoBehaviour
    {
        const float PickupRadius = 2.1f;
        const float LifeSeconds = 20f;

        Player player;
        System.Action onDone;
        SpriteRenderer bodySr;
        SpriteRenderer ringSr;
        Vector2 driftDir;
        float lifeRemain = LifeSeconds;
        bool consumed;

        public void Begin(Player targetPlayer, System.Action doneCb)
        {
            player = targetPlayer;
            onDone = doneCb;
            driftDir = Random.insideUnitCircle.normalized;
            if (driftDir.sqrMagnitude < 0.001f) driftDir = Vector2.right;

            Color gold = new(1f, 0.82f, 0.25f, 0.95f);

            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localScale = new Vector3(3.2f, 3.2f, 1f);
            ringSr = ringGo.AddComponent<SpriteRenderer>();
            ringSr.sprite = GetRingSprite();
            ringSr.sortingLayerName = "Item";
            ringSr.sortingOrder = 3;
            ringSr.color = gold;

            var coreGo = new GameObject("Mushroom");
            coreGo.transform.SetParent(transform, false);
            coreGo.transform.localScale = new Vector3(2.2f, 2.2f, 1f);
            bodySr = coreGo.AddComponent<SpriteRenderer>();
            bodySr.sprite = GetMushroomSprite();
            bodySr.sortingLayerName = "Item";
            bodySr.sortingOrder = 5;

            AttachEventBeacon(gameObject, gold, 1.5f, 16f, 4.8f);
            CreateHighContrastLabel(transform, new Vector3(0f, 2.15f, 0f), gold, "sudo --boost\n[SUPER MUSHROOM]", 4.2f, 9.2f, 2.1f);

            var marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = gold;
            marker.showWithin = 45f;
            marker.showDistance = true;
        }

        void Update()
        {
            if (consumed) return;
            if (!RunDirector.IsPlaying || (RunDirector.Current != null && RunDirector.Current.EndingBoss != null))
            {
                Cleanup();
                return;
            }

            lifeRemain -= Time.deltaTime;
            if (lifeRemain <= 0f) { Cleanup(); return; }

            // 마리오 버섯처럼 통통 튀며 이동
            transform.position += (Vector3)(driftDir * (2.2f * Time.deltaTime));
            if (bodySr != null)
            {
                float hop = Mathf.Abs(Mathf.Sin(Time.time * 6.5f)) * 0.35f;
                bodySr.transform.localPosition = new Vector3(0f, hop, 0f);
            }

            if (ringSr != null)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 7f);
                ringSr.color = new Color(1f, 0.82f, 0.25f, pulse);
            }

            if (player != null &&
                ((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude <= PickupRadius * PickupRadius)
            {
                Consume();
            }
        }

        void Consume()
        {
            if (consumed) return;
            consumed = true;

            if (player != null)
            {
                if (!player.TryGetComponent(out SuperOverclockBuff buff))
                    buff = player.gameObject.AddComponent<SuperOverclockBuff>();
                buff.Activate(player, 9.0f);
            }

            Color gold = new(1f, 0.84f, 0.26f, 1f);
            CombatVfx.SpawnRing(transform.position, 0.4f, 4.8f, 0.30f, gold, 58);
            CombatVfx.SpawnPixelBurst(transform.position, gold, 14, 7.0f, 0.30f, 0.22f, 60);
            CombatVfx.ShowCallout((Vector2)transform.position + Vector2.up * 1.1f, "SUPER OVERCLOCK!!", gold, 6.4f, 1.1f);
            ScreenFeedbackOverlay.FlashAccent(gold, 0.30f, 0.22f);
            SynthSfx.PlayOverclockSurge();
            EventBannerHud.Show("sudo --boost!", "9초간 거대화 · 이속/공속 상승 · 몸통 박치기 분쇄!", gold, 2.8f);

            Cleanup();
        }

        void Cleanup()
        {
            consumed = true;
            onDone?.Invoke();
            onDone = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            onDone?.Invoke();
            onDone = null;
        }
    }

    sealed class SuperOverclockBuff : MonoBehaviour
    {
        Player player;
        PlayerHealth health;
        Vector3 baseScale;
        bool scaleCaptured;
        float remain;
        float invulnRemain;
        bool pushedInvuln;
        float smashCooldown;
        GameObject auraRing;

        public void Activate(Player targetPlayer, float duration)
        {
            player = targetPlayer;
            health = player != null ? player.GetComponent<PlayerHealth>() : null;

            if (!scaleCaptured)
            {
                baseScale = transform.localScale;
                scaleCaptured = true;
            }

            remain = Mathf.Max(remain, duration);
            if (!pushedInvuln && health != null)
            {
                health.PushInvulnerable();
                pushedInvuln = true;
            }
            invulnRemain = Mathf.Max(invulnRemain, 1.5f);

            if (player != null)
                player.ApplySpeedBoost(1.24f, duration);

            if (PlayerStats.Current != null)
            {
                PlayerStats.Current.Remove(this);
                PlayerStats.Current.Add(new StatModifier(StatKind.Cooldown, this, percent: 0.22f));
            }

            if (auraRing == null)
            {
                auraRing = new GameObject("SuperAuraRing");
                auraRing.transform.SetParent(transform, false);
                auraRing.transform.localScale = new Vector3(3.4f, 3.4f, 1f);
                var sr = auraRing.AddComponent<SpriteRenderer>();
                sr.sprite = GetRingSprite();
                sr.sortingLayerName = "Effect";
                sr.sortingOrder = 15;
                sr.color = new Color(1f, 0.84f, 0.26f, 0.55f);
            }
        }

        void Update()
        {
            remain -= Time.deltaTime;
            if (invulnRemain > 0f)
            {
                invulnRemain -= Time.deltaTime;
                if (invulnRemain <= 0f && pushedInvuln)
                {
                    if (health != null) health.PopInvulnerable();
                    pushedInvuln = false;
                }
            }

            if (remain <= 0f)
            {
                EndBuff();
                return;
            }

            transform.localScale = Vector3.Lerp(transform.localScale, baseScale * 1.35f, 1f - Mathf.Exp(-10f * Time.deltaTime));
            if (auraRing != null) auraRing.transform.Rotate(0f, 0f, 110f * Time.deltaTime);

            smashCooldown -= Time.deltaTime;
            if (smashCooldown <= 0f)
            {
                smashCooldown = 0.14f;
                SmashNearbyMinions();
            }
        }

        void SmashNearbyMinions()
        {
            Vector2 center = transform.position;
            int enemyMask = LayerMask.GetMask("Enemy");
            Collider2D[] hits = Physics2D.OverlapCircleAll(center, 1.85f, enemyMask);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i];
                if (col == null) continue;
                if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
                if (e == null || !e.IsAlive || e.IsStationary || e.IsBoss || !e.AcceptsDamage) continue;

                Vector2 away = (Vector2)e.transform.position - center;
                if (away.sqrMagnitude < 0.001f) away = Random.insideUnitCircle.normalized;
                e.Displace(away.normalized * 3.8f, 0.26f);
                e.TakeDamage(Mathf.Max(30f, e.MaxHealth * 0.55f));
                CombatMomentum.AddBonusStreak(1);
                CombatVfx.SpawnPixelBurst(e.transform.position, new Color(1f, 0.84f, 0.28f), 4, 5.2f, 0.18f, 0.16f, 58);
            }
        }

        void EndBuff()
        {
            if (pushedInvuln && health != null)
            {
                health.PopInvulnerable();
                pushedInvuln = false;
            }
            if (scaleCaptured) transform.localScale = baseScale;
            if (PlayerStats.Current != null) PlayerStats.Current.Remove(this);
            if (auraRing != null) Destroy(auraRing);
            Destroy(this);
        }

        void OnDestroy()
        {
            if (pushedInvuln && health != null)
            {
                health.PopInvulnerable();
                pushedInvuln = false;
            }
            if (scaleCaptured) transform.localScale = baseScale;
            if (PlayerStats.Current != null) PlayerStats.Current.Remove(this);
            if (auraRing != null) Destroy(auraRing);
        }
    }

    // ── 7) DIABLO-STYLE CURSED CHEST ──────────────────────

    void StartCursedChest()
    {
        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) { OnEventFinished(); return; }

        Vector2 dir = Random.insideUnitCircle.normalized;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        Vector2 pos = (Vector2)player.transform.position + dir * Random.Range(10f, 13.5f);

        var go = new GameObject("FieldEvent_CursedChest");
        go.transform.position = pos;
        go.AddComponent<CursedChestNode>().Begin(player, OnEventFinished, () => EventsCompleted++);

        Color crimson = new(1f, 0.30f, 0.36f);
        EventBannerHud.Show("CURSED CHEST: 0xDEAD_LOCK.zip", "저주 상자를 열어 10초간 매복을 버텨라! (대박 보상)", crimson, 3.2f);
    }

    sealed class CursedChestNode : MonoBehaviour
    {
        const float TriggerRadius = 2.6f;
        const float IdleExpireSeconds = 28f;
        const float SurviveSeconds = 10.0f;

        Player player;
        System.Action onFinished;
        System.Action onCompleted;
        SpriteRenderer ringSr;
        TextMeshPro label;
        OffscreenTarget marker;
        FocusSanctuaryField sanctuary;
        readonly HashSet<Enemy> ambushEnemies = new();
        readonly List<Enemy> spawnBuffer = new();

        bool cursedActive;
        bool waveTwoSpawned;
        bool done;
        float idleRemain = IdleExpireSeconds;
        float surviveRemain = SurviveSeconds;

        public void Begin(Player targetPlayer, System.Action finishedCb, System.Action completedCb)
        {
            player = targetPlayer;
            onFinished = finishedCb;
            onCompleted = completedCb;

            Color crimson = new(1f, 0.24f, 0.32f, 0.98f);

            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localScale = new Vector3(TriggerRadius * 2f, TriggerRadius * 2f, 1f);
            ringSr = ringGo.AddComponent<SpriteRenderer>();
            ringSr.sprite = GetRingSprite();
            ringSr.sortingLayerName = "Item";
            ringSr.sortingOrder = 3;
            ringSr.color = crimson;

            var boxGo = new GameObject("Chest");
            boxGo.transform.SetParent(transform, false);
            boxGo.transform.localScale = new Vector3(2.8f, 2.8f, 1f);
            var boxSr = boxGo.AddComponent<SpriteRenderer>();
            boxSr.sprite = GetCursedChestSprite();
            boxSr.sortingLayerName = "Item";
            boxSr.sortingOrder = 5;

            sanctuary = gameObject.AddComponent<FocusSanctuaryField>();
            sanctuary.Init(11.5f, crimson, 0.30f, activeImmediately: false, allowedSet: ambushEnemies);

            AttachEventBeacon(gameObject, crimson, 2.0f, 22f, 6.5f);
            label = CreateHighContrastLabel(transform, new Vector3(0f, TriggerRadius + 1.0f, 0f), crimson, "CURSED CHEST\n[STEP TO OPEN]", 4.6f, 9.6f, 2.2f);

            marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = crimson;
            marker.showWithin = 80f;
            marker.showDistance = true;
        }

        void Update()
        {
            if (done) return;

            if (!RunDirector.IsPlaying || (RunDirector.Current != null && RunDirector.Current.EndingBoss != null))
            {
                Finish();
                return;
            }

            if (!cursedActive)
            {
                idleRemain -= Time.deltaTime;
                if (idleRemain <= 0f) { Finish(); return; }

                if (ringSr != null)
                {
                    float pulse = 0.70f + 0.30f * Mathf.Sin(Time.time * 5.5f);
                    ringSr.color = new Color(1f, 0.30f, 0.36f, pulse);
                }

                if (player != null &&
                    ((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude <= TriggerRadius * TriggerRadius)
                {
                    TriggerAmbush();
                }
                return;
            }

            surviveRemain -= Time.deltaTime;
            if (!waveTwoSpawned && surviveRemain <= SurviveSeconds * 0.5f)
            {
                waveTwoSpawned = true;
                SpawnAmbushWave(6, 9.0f);
            }

            if (label != null)
                label.text = $"CURSED AMBUSH!\nSURVIVE {Mathf.Max(0f, surviveRemain):0.0}s";

            if (surviveRemain <= 0f)
                UnlockJackpot();
        }

        void SpawnAmbushWave(int count, float swarmRadius)
        {
            if (Spawner.Current == null) return;

            spawnBuffer.Clear();
            Spawner.Current.SpawnSwarm(transform.position, swarmRadius, count, spawnBuffer);
            Vector2 pPos = player != null ? (Vector2)player.transform.position : (Vector2)transform.position;
            for (int i = 0; i < spawnBuffer.Count; i++)
            {
                Enemy e = spawnBuffer[i];
                if (e == null) continue;
                ambushEnemies.Add(e);

                // 플레이어 바로 위에 겹쳐 스폰되지 않도록 최소 4.8u 이상 이격시킨다
                Vector2 diff = (Vector2)e.transform.position - pPos;
                if (diff.sqrMagnitude < 4.8f * 4.8f)
                {
                    Vector2 away = diff.sqrMagnitude > 0.001f ? diff.normalized : Random.insideUnitCircle.normalized;
                    if (away.sqrMagnitude < 0.001f) away = Vector2.right;
                    e.transform.position = (Vector2)transform.position + away * Random.Range(5.8f, 9.2f);
                }
            }
            Physics2D.SyncTransforms();
        }

        void TriggerAmbush()
        {
            cursedActive = true;
            if (sanctuary != null) sanctuary.SetEngagement(true);

            Color red = new(1f, 0.22f, 0.22f, 1f);
            SpawnAmbushWave(9, 8.5f);

            CombatVfx.SpawnRing(transform.position, 0.4f, 11.5f, 0.35f, red, 60);
            CombatVfx.ShowCallout((Vector2)transform.position + Vector2.up * 1.2f, "CURSED AMBUSH!!", red, 6.2f, 1.0f);
            CameraJuice.Shake(0.32f, 0.20f);
            SynthSfx.PlayEventComplete();
            EventBannerHud.Show("CURSE TRIGGERED!", "결계 안에서 10초간 매복 웨이브를 버텨라!", red, 2.8f);
        }

        void UnlockJackpot()
        {
            done = true;
            onCompleted?.Invoke();

            Vector2 center = transform.position;
            Color gold = new(1f, 0.86f, 0.26f, 1f);

            int enemyMask = LayerMask.GetMask("Enemy");
            Collider2D[] hits = Physics2D.OverlapCircleAll(center, 8.5f, enemyMask);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i];
                if (col == null) continue;
                if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
                if (e == null || !e.IsAlive || e.IsStationary) continue;
                Vector2 away = (Vector2)e.transform.position - center;
                if (away.sqrMagnitude < 0.001f) away = Random.insideUnitCircle.normalized;
                e.Displace(away.normalized * 4.5f, 0.32f);
            }

            if (player != null)
                player.GetExp(35);

            SpawnHealthDrop(center);

            RunDirector.Current?.AddBits(120);
            RunDirector.Current?.AddRerolls(2);
            KernelOverdrive.AddCharge(0.35f);

            TimeControl.PulseHitStop(0.055f);
            CameraJuice.Shake(0.42f, 0.25f);
            CombatVfx.SpawnRing(center, 0.5f, 8.8f, 0.40f, gold, 60);
            CombatVfx.SpawnPixelBurst(center, gold, 18, 8.5f, 0.35f, 0.28f, 62);
            CombatVfx.ShowCallout(center + Vector2.up * 1.3f, "CURSED JACKPOT! +120 BIT", gold, 6.4f, 1.25f);
            ScreenFeedbackOverlay.FlashAccent(gold, 0.38f, 0.28f);
            SynthSfx.PlaySynergyUnlock();
            EventBannerHud.Show("CURSED CHEST UNLOCKED!", "+120 BIT · +2 REROLL · 체력 아이템 드랍 · OVERDRIVE +35%", gold, 3.4f);

            Finish();
        }

        void Finish()
        {
            done = true;
            onFinished?.Invoke();
            onFinished = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (!done)
            {
                done = true;
                onFinished?.Invoke();
                onFinished = null;
            }
        }
    }

    // ── 8) DIABLO-STYLE BLOOD SHRINE ──────────────────────

    sealed class BloodShrineNode : MonoBehaviour
    {
        const float Radius = 2.4f;
        const float ChargeSeconds = 1.4f;
        const float LifeSeconds = 22f;

        Player player;
        System.Action onDone;
        SpriteRenderer ringSr;
        TextMeshPro label;
        FocusSanctuaryField sanctuary;
        float progress;
        float lifeRemain = LifeSeconds;
        bool consumed;

        public void Begin(Player targetPlayer, System.Action doneCb)
        {
            player = targetPlayer;
            onDone = doneCb;

            Color mag = new(0.96f, 0.28f, 0.62f, 0.95f);

            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localScale = new Vector3(Radius * 2f, Radius * 2f, 1f);
            ringSr = ringGo.AddComponent<SpriteRenderer>();
            ringSr.sprite = GetRingSprite();
            ringSr.sortingLayerName = "Item";
            ringSr.sortingOrder = 3;
            ringSr.color = mag;

            var coreGo = new GameObject("Shrine");
            coreGo.transform.SetParent(transform, false);
            coreGo.transform.localScale = new Vector3(2.6f, 2.6f, 1f);
            var sr = coreGo.AddComponent<SpriteRenderer>();
            sr.sprite = GetBloodShrineSprite();
            sr.sortingLayerName = "Item";
            sr.sortingOrder = 5;

            sanctuary = gameObject.AddComponent<FocusSanctuaryField>();
            sanctuary.Init(Radius + 1.4f, mag, 0.28f, activeImmediately: false);

            AttachEventBeacon(gameObject, mag, 1.6f, 18f, 5.2f);
            label = CreateHighContrastLabel(transform, new Vector3(0f, Radius + 1.0f, 0f), mag,
                                            "unsafe_cast<POWER>\n[HP -20% → 화력 +12%]", 4.2f, 9.8f, 2.2f);

            var marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = mag;
            marker.showWithin = 45f;
            marker.showDistance = true;
        }

        void Update()
        {
            if (consumed) return;
            if (!RunDirector.IsPlaying || (RunDirector.Current != null && RunDirector.Current.EndingBoss != null))
            {
                Cleanup();
                return;
            }

            lifeRemain -= Time.deltaTime;
            if (lifeRemain <= 0f) { Cleanup(); return; }

            bool inside = player != null &&
                          ((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude <= Radius * Radius;
            if (sanctuary != null) sanctuary.SetEngagement(inside);

            if (sanctuary != null) sanctuary.SetEngagement(inside);
            progress = inside
                ? Mathf.Clamp01(progress + Time.deltaTime / ChargeSeconds)
                : Mathf.Max(0f, progress - Time.deltaTime * 0.5f);

            if (label != null)
            {
                label.text = inside
                    ? $"SACRIFICING {Mathf.FloorToInt(progress * 100f)}%\n[HP -20% → +12% DMG]"
                    : "unsafe_cast<POWER>\n[HP -20% → 화력 +12%]";
            }

            if (ringSr != null)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * (inside ? 10f : 4.5f));
                ringSr.color = new Color(0.96f, 0.28f, 0.62f, pulse);
            }

            if (progress >= 1f) Activate();
        }

        void Activate()
        {
            if (consumed) return;
            consumed = true;

            if (player != null && player.TryGetComponent(out PlayerHealth ph))
                ph.SacrificeHealth(0.20f, 15f);

            KernelPatches.AddUnsafeCardBonus(0.12f, 0.04f);
            KernelOverdrive.AddCharge(0.18f);

            Color mag = new(0.98f, 0.30f, 0.65f, 1f);
            CombatVfx.SpawnRing(transform.position, 0.4f, 5.2f, 0.30f, mag, 58);
            CombatVfx.SpawnPixelBurst(transform.position, mag, 14, 7.2f, 0.28f, 0.24f, 60);
            CombatVfx.ShowCallout((Vector2)transform.position + Vector2.up * 1.1f, "POWER OVERCLOCK! +12% DMG", mag, 5.8f, 1.05f);
            SynthSfx.PlayOverclockSurge();
            EventBannerHud.Show("unsafe_cast<POWER>", "체력 20% 희생 → 영구 피해 +12% · 치명타 +4%", mag, 2.8f);

            Cleanup();
        }

        void Cleanup()
        {
            consumed = true;
            onDone?.Invoke();
            onDone = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            onDone?.Invoke();
            onDone = null;
        }
    }

    // ── 9) DIABLO-STYLE TREASURE CACHE PINATA ─────────────

    void StartCachePinata()
    {
        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) { OnEventFinished(); return; }

        Vector2 dir = Random.insideUnitCircle.normalized;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        Vector2 pos = (Vector2)player.transform.position + dir * Random.Range(9f, 12.5f);

        var go = new GameObject("FieldEvent_CachePinata");
        go.transform.position = pos;
        go.AddComponent<CachePinataNode>().Begin(player, OnEventFinished, () => EventsCompleted++);

        Color gold = new(1f, 0.86f, 0.30f);
        EventBannerHud.Show("TREASURE CACHE: memory_dump.tar", "도망치는 황금 캐시 드론을 16초 안에 파괴하라!", gold, 3.2f);
    }

    sealed class CachePinataNode : MonoBehaviour, IDamageReceiver
    {
        const float LifeSeconds = 16f;

        Player player;
        System.Action onFinished;
        System.Action onCompleted;
        SpriteRenderer bodySr;
        TextMeshPro label;
        OffscreenTarget marker;

        float maxHp;
        float hp;
        float lifeRemain = LifeSeconds;
        float bitDropTimer = 1.6f;
        float trailTimer = 0.4f;
        float jitterAngle;
        bool done;

        public bool AcceptsDamage => !done;

        public void Begin(Player targetPlayer, System.Action finishedCb, System.Action completedCb)
        {
            player = targetPlayer;
            onFinished = finishedCb;
            onCompleted = completedCb;

            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0) gameObject.layer = enemyLayer;

            var col = gameObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 1.45f;

            maxHp = 115f * Mathf.Max(1f, AdaptiveHealthScaler.CurrentMultiplier);
            hp = maxHp;

            Color gold = new(1f, 0.86f, 0.30f, 1f);

            var bodyGo = new GameObject("Drone");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localScale = new Vector3(3.4f, 3.4f, 1f);
            bodySr = bodyGo.AddComponent<SpriteRenderer>();
            bodySr.sprite = GetCachePinataSprite();
            bodySr.sortingLayerName = "Item";
            bodySr.sortingOrder = 8;

            label = CreateHighContrastLabel(transform, new Vector3(0f, -2.15f, 0f), gold, $"CACHE {LifeSeconds:0}s", 4.4f, 8.2f, 1.65f);

            marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = gold;
            marker.showWithin = 80f;
            marker.showDistance = true;

            var tracker = gameObject.AddComponent<TargetFocusTracker>();
            tracker.Init(player, gold, "CACHE DRONE", () => maxHp > 0f ? hp / maxHp : 0f);
            AttachEventBeacon(gameObject, gold, 1.6f, 18f, 0f);
        }

        public void TakeDamage(float amount)
        {
            if (done || amount <= 0f) return;
            hp -= amount;
            if (bodySr != null) bodySr.color = Color.white;
            if (hp <= 0f) BreakJackpot();
        }

        void Update()
        {
            if (done) return;

            if (!RunDirector.IsPlaying || (RunDirector.Current != null && RunDirector.Current.EndingBoss != null))
            {
                Finish();
                return;
            }

            lifeRemain -= Time.deltaTime;
            if (lifeRemain <= 0f) { Finish(); return; }

            if (player != null)
            {
                Vector2 away = (Vector2)transform.position - (Vector2)player.transform.position;
                float dist = away.magnitude;
                Vector2 baseDir = dist > 0.01f ? away / dist : Vector2.right;
                jitterAngle += Time.deltaTime * 2.4f;
                Vector2 tangent = new(-baseDir.y, baseDir.x);
                Vector2 moveDir = (baseDir * (dist < 11f ? 1f : 0.1f) + tangent * Mathf.Sin(jitterAngle)).normalized;
                transform.position += (Vector3)(moveDir * (4.6f * Time.deltaTime));
            }

            if (bodySr != null)
                bodySr.transform.Rotate(0f, 0f, 95f * Time.deltaTime);

            bitDropTimer -= Time.deltaTime;
            if (bitDropTimer <= 0f)
            {
                bitDropTimer = 1.8f;
                RunDirector.Current?.AddBits(5);
                CombatVfx.ShowCallout((Vector2)transform.position + Vector2.up * 0.7f, "+5 BIT", new Color(1f, 0.88f, 0.35f), 4.2f, 0.45f);
            }

            trailTimer -= Time.deltaTime;
            if (trailTimer <= 0f)
            {
                trailTimer = 0.42f;
                CombatVfx.SpawnPixelBurst(transform.position, new Color(1f, 0.86f, 0.30f), 4, 3.8f, 0.20f, 0.18f, 60);
            }

            if (label != null)
            {
                int pct = Mathf.Clamp(Mathf.CeilToInt((hp / Mathf.Max(1f, maxHp)) * 100f), 0, 100);
                label.text = $"CACHE {pct}% ({Mathf.Max(0f, lifeRemain):0}s)";
            }
        }

        void BreakJackpot()
        {
            done = true;
            onCompleted?.Invoke();

            Vector2 pos = transform.position;
            Color gold = new(1f, 0.88f, 0.30f, 1f);

            RunDirector.Current?.AddBits(100);
            RunDirector.Current?.AddRerolls(1);
            KernelOverdrive.AddCharge(0.25f);
            CombatMomentum.AddBonusStreak(10);
            if (player != null) player.GetExp(30);

            SpawnHealthDrop(pos);

            ExpMove[] orbs = Object.FindObjectsByType<ExpMove>();
            for (int i = 0; i < orbs.Length; i++)
                if (orbs[i] != null && orbs[i].gameObject.activeInHierarchy)
                    orbs[i].ForcePull();

            TimeControl.PulseHitStop(0.05f);
            CameraJuice.Shake(0.36f, 0.22f);
            CombatVfx.SpawnRing(pos, 0.4f, 6.2f, 0.35f, gold, 60);
            CombatVfx.SpawnPixelBurst(pos, gold, 18, 8.0f, 0.32f, 0.25f, 62);
            CombatVfx.ShowCallout(pos + Vector2.up * 1.1f, "CACHE DUMP! +100 BIT", gold, 6.2f, 1.2f);
            ScreenFeedbackOverlay.FlashAccent(gold, 0.32f, 0.22f);
            SynthSfx.PlaySynergyUnlock();
            EventBannerHud.Show("CACHE JACKPOT!", "+100 BIT · +1 REROLL · +30 EXP · 전체 경험치 흡입!", gold, 3.2f);

            Finish();
        }

        void Finish()
        {
            done = true;
            onFinished?.Invoke();
            onFinished = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (!done)
            {
                done = true;
                onFinished?.Invoke();
                onFinished = null;
            }
        }
    }

    // ── 10) 적응형 보급 (저체력 체력 상자 · 미회수 경험치 자석) ──

    sealed class HealthCrateNode : MonoBehaviour, IDamageReceiver
    {
        const float LifeSeconds = 26f;

        Player player;
        System.Action onDone;
        SpriteRenderer ringSr;
        float lifeRemain = LifeSeconds;
        bool broken;

        public bool AcceptsDamage => !broken;

        public void Begin(Player targetPlayer, System.Action doneCb)
        {
            player = targetPlayer;
            onDone = doneCb;

            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0) gameObject.layer = enemyLayer;

            var col = gameObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 1.25f;

            Color emerald = new(0.32f, 1f, 0.56f, 0.95f);

            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localScale = new Vector3(2.8f, 2.8f, 1f);
            ringSr = ringGo.AddComponent<SpriteRenderer>();
            ringSr.sprite = GetRingSprite();
            ringSr.sortingLayerName = "Item";
            ringSr.sortingOrder = 4;
            ringSr.color = emerald;

            var boxGo = new GameObject("Box");
            boxGo.transform.SetParent(transform, false);
            boxGo.transform.localScale = new Vector3(2.1f, 2.1f, 1f);
            var boxSr = boxGo.AddComponent<SpriteRenderer>();
            boxSr.sprite = GetCursedChestSprite();
            boxSr.sortingLayerName = "Item";
            boxSr.sortingOrder = 6;
            boxSr.color = new Color(0.50f, 1f, 0.65f, 1f);

            AttachEventBeacon(gameObject, emerald, 1.4f, 15f, 4.5f);
            CreateHighContrastLabel(transform, new Vector3(0f, 1.9f, 0f), emerald, "HP BOX\n[HIT / DASH]", 4.2f, 7.6f, 2.0f);

            var marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = emerald;
            marker.showWithin = 55f;
            marker.showDistance = true;
        }

        public void TakeDamage(float amount)
        {
            if (broken || amount <= 0f) return;
            BreakCrate();
        }

        void Update()
        {
            if (broken) return;
            if (!RunDirector.IsPlaying || (RunDirector.Current != null && RunDirector.Current.EndingBoss != null))
            {
                Cleanup();
                return;
            }

            lifeRemain -= Time.deltaTime;
            if (lifeRemain <= 0f) { Cleanup(); return; }

            if (ringSr != null)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 6.5f);
                ringSr.color = new Color(0.32f, 1f, 0.56f, pulse);
            }

            if (player != null && player.IsDashing &&
                ((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude <= 2.3f * 2.3f)
            {
                BreakCrate();
            }
        }

        void BreakCrate()
        {
            if (broken) return;
            broken = true;

            SpawnHealthDrop(transform.position);
            SynthSfx.PlayEventComplete();
            Cleanup();
        }

        void Cleanup()
        {
            broken = true;
            onDone?.Invoke();
            onDone = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            onDone?.Invoke();
            onDone = null;
        }
    }

    sealed class AdaptiveMagnetWatcher : MonoBehaviour
    {
        System.Action onDone;
        OffscreenTarget marker;
        EventBeaconVisual beacon;
        bool notified;

        public void Init(Color color, System.Action doneCb)
        {
            onDone = doneCb;
            notified = false;

            if (!TryGetComponent(out marker)) marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = color;
            marker.showWithin = 55f;
            marker.showDistance = true;

            if (!TryGetComponent(out beacon))
            {
                beacon = gameObject.AddComponent<EventBeaconVisual>();
                beacon.Init(color, 1.4f, 15f, 4.5f);
            }
        }

        void OnDisable()
        {
            if (!notified)
            {
                notified = true;
                onDone?.Invoke();
                onDone = null;
            }
            if (marker != null) Destroy(marker);
            if (beacon != null) Destroy(beacon);
        }
    }

    sealed class FieldMagnetPickup : MonoBehaviour
    {
        const float LifeSeconds = 26f;

        Player player;
        System.Action onDone;
        float lifeRemain = LifeSeconds;
        bool taken;

        public void Begin(Player targetPlayer, Color color, System.Action doneCb)
        {
            player = targetPlayer;
            onDone = doneCb;

            var sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = GetSolidSprite();
            sr.sortingLayerName = "Item";
            sr.sortingOrder = 10;
            sr.color = color;
            transform.localScale = new Vector3(1.25f, 1.25f, 1f);

            AttachEventBeacon(gameObject, color, 1.4f, 15f, 4.5f);
            CreateHighContrastLabel(transform, new Vector3(0f, 1.7f, 0f), color, "EXP MAGNET\n[GC]", 4.2f, 7.6f, 2.0f);

            var marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = color;
            marker.showWithin = 55f;
            marker.showDistance = true;
        }

        void Update()
        {
            if (taken) return;
            if (!RunDirector.IsPlaying || (RunDirector.Current != null && RunDirector.Current.EndingBoss != null))
            {
                Cleanup();
                return;
            }

            lifeRemain -= Time.deltaTime;
            if (lifeRemain <= 0f) { Cleanup(); return; }

            if (player != null &&
                ((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude <= 1.8f * 1.8f)
            {
                taken = true;
                ExpMove[] orbs = Object.FindObjectsByType<ExpMove>();
                for (int i = 0; i < orbs.Length; i++)
                    if (orbs[i] != null && orbs[i].gameObject.activeInHierarchy)
                        orbs[i].ForcePull();

                Color violet = new(0.65f, 0.55f, 1f, 0.95f);
                CombatVfx.SpawnRing(player.transform.position, 0.4f, 6.0f, 0.35f, violet, 58);
                CombatVfx.ShowCallout((Vector2)player.transform.position + Vector2.up * 1.0f, "GC: ALL EXP!", violet, 5.4f, 0.9f);
                SynthSfx.PlayEventComplete();
                Cleanup();
            }
        }

        void Cleanup()
        {
            taken = true;
            onDone?.Invoke();
            onDone = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            onDone?.Invoke();
            onDone = null;
        }
    }
}
