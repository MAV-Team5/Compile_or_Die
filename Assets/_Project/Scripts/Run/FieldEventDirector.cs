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

    public static FieldEventDirector Current => current;
    public static int EventsCompleted { get; private set; }

    float nextEventAt = FirstEventAt;
    float nextTacticalAt = 12f;
    int eventIndex;
    int tacticalIndex;
    int activeTacticalCount;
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

        if (hasActiveEvent || RunDirector.RunTime < nextEventAt) return;

        LaunchNextEvent();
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

        float progress;
        float lifeRemain = ExpireSeconds;
        float tickTimer;
        bool done;

        public void Begin(Player targetPlayer, System.Action finishedCb, System.Action completedCb)
        {
            player = targetPlayer;
            onFinished = finishedCb;
            onCompleted = completedCb;

            Color cyan = new(0.28f, 0.92f, 1f, 0.9f);

            outerRing = CreateSpriteChild("OuterRing", GetSyncBracketSprite(), Radius * 2f, Color.white, 4);
            innerFill = CreateSpriteChild("InnerFill", GetDiscSprite(), 0.01f, new Color(0.28f, 0.92f, 1f, 0.25f), 3);

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, Radius + 0.75f, 0f);
            label = labelGo.AddComponent<TextMeshPro>();
            if (UiTheme.Current != null && UiTheme.Current.mono != null) label.font = UiTheme.Current.mono;
            label.fontSize = 4.6f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = cyan;
            label.text = "SYNC NODE  0%";
            label.rectTransform.sizeDelta = new Vector2(10f, 1.5f);
            if (label.TryGetComponent(out MeshRenderer mr))
            {
                mr.sortingLayerName = "Effect";
                mr.sortingOrder = 70;
            }

            marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = cyan;
            marker.showWithin = 60f;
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
            {
                if (player.TryGetComponent(out PlayerHealth ph))
                    ph.Heal(ph.Max * 0.15f);
                player.GetExp(12);
            }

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
            marker.showWithin = 60f;
            marker.showDistance = true;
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

            ringGo = null;
            labelGo = null;
            marker = null;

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

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(transform, false);
            lblGo.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            var tmp = lblGo.AddComponent<TextMeshPro>();
            if (UiTheme.Current != null && UiTheme.Current.mono != null) tmp.font = UiTheme.Current.mono;
            tmp.fontSize = 3.8f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = orange;
            tmp.text = "CORE DUMP\n[HIT / DASH]";
            tmp.rectTransform.sizeDelta = new Vector2(8f, 2f);
            if (tmp.TryGetComponent(out MeshRenderer mr))
            {
                mr.sortingLayerName = "Effect";
                mr.sortingOrder = 68;
            }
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

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(transform, false);
            lblGo.transform.localPosition = new Vector3(0f, TriggerRadius + 0.55f, 0f);
            var tmp = lblGo.AddComponent<TextMeshPro>();
            if (UiTheme.Current != null && UiTheme.Current.mono != null) tmp.font = UiTheme.Current.mono;
            tmp.fontSize = 3.8f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = cyan;
            tmp.text = "COOLING PAD";
            tmp.rectTransform.sizeDelta = new Vector2(8f, 1.5f);
            if (tmp.TryGetComponent(out MeshRenderer mr))
            {
                mr.sortingLayerName = "Effect";
                mr.sortingOrder = 68;
            }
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

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(transform, false);
            lblGo.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            var tmp = lblGo.AddComponent<TextMeshPro>();
            if (UiTheme.Current != null && UiTheme.Current.mono != null) tmp.font = UiTheme.Current.mono;
            tmp.fontSize = 3.8f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = gold;
            tmp.text = "sudo --boost\n[SUPER MUSHROOM]";
            tmp.rectTransform.sizeDelta = new Vector2(9f, 2f);
            if (tmp.TryGetComponent(out MeshRenderer mr))
            {
                mr.sortingLayerName = "Effect";
                mr.sortingOrder = 68;
            }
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

            Color crimson = new(1f, 0.30f, 0.36f, 0.95f);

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
            boxGo.transform.localScale = new Vector3(2.3f, 2.3f, 1f);
            var boxSr = boxGo.AddComponent<SpriteRenderer>();
            boxSr.sprite = GetCursedChestSprite();
            boxSr.sortingLayerName = "Item";
            boxSr.sortingOrder = 5;

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(transform, false);
            lblGo.transform.localPosition = new Vector3(0f, TriggerRadius + 0.7f, 0f);
            label = lblGo.AddComponent<TextMeshPro>();
            if (UiTheme.Current != null && UiTheme.Current.mono != null) label.font = UiTheme.Current.mono;
            label.fontSize = 4.2f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = crimson;
            label.text = "CURSED CHEST\n[STEP TO OPEN]";
            label.rectTransform.sizeDelta = new Vector2(10f, 1.8f);
            if (label.TryGetComponent(out MeshRenderer mr))
            {
                mr.sortingLayerName = "Effect";
                mr.sortingOrder = 70;
            }

            marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = crimson;
            marker.showWithin = 60f;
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
                if (Spawner.Current != null) Spawner.Current.SpawnSwarm(transform.position, 8.5f, 8);
            }

            if (label != null)
                label.text = $"CURSED AMBUSH!\nSURVIVE {Mathf.Max(0f, surviveRemain):0.0}s";

            if (surviveRemain <= 0f)
                UnlockJackpot();
        }

        void TriggerAmbush()
        {
            cursedActive = true;
            Color red = new(1f, 0.22f, 0.22f, 1f);
            if (Spawner.Current != null) Spawner.Current.SpawnSwarm(transform.position, 7.5f, 12);

            CombatVfx.SpawnRing(transform.position, 0.4f, 8.0f, 0.35f, red, 60);
            CombatVfx.ShowCallout((Vector2)transform.position + Vector2.up * 1.2f, "CURSED AMBUSH!!", red, 6.2f, 1.0f);
            CameraJuice.Shake(0.32f, 0.20f);
            SynthSfx.PlayEventComplete();
            EventBannerHud.Show("CURSE TRIGGERED!", "10초간 매복 웨이브를 버텨 상자를 해금하라!", red, 2.8f);
        }

        void UnlockJackpot()
        {
            done = true;
            onCompleted?.Invoke();

            Vector2 center = transform.position;
            Color gold = new(1f, 0.86f, 0.26f, 1f);

            int enemyMask = LayerMask.GetMask("Enemy");
            Collider2D[] hits = Physics2D.OverlapCircleAll(center, 7.5f, enemyMask);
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
            {
                if (player.TryGetComponent(out PlayerHealth ph)) ph.Heal(ph.Max * 0.30f);
                player.GetExp(35);
            }

            RunDirector.Current?.AddBits(120);
            RunDirector.Current?.AddRerolls(2);
            KernelOverdrive.AddCharge(0.35f);

            TimeControl.PulseHitStop(0.055f);
            CameraJuice.Shake(0.42f, 0.25f);
            CombatVfx.SpawnRing(center, 0.5f, 8.2f, 0.40f, gold, 60);
            CombatVfx.SpawnPixelBurst(center, gold, 18, 8.5f, 0.35f, 0.28f, 62);
            CombatVfx.ShowCallout(center + Vector2.up * 1.3f, "CURSED JACKPOT! +120 BIT", gold, 6.4f, 1.25f);
            ScreenFeedbackOverlay.FlashAccent(gold, 0.38f, 0.28f);
            SynthSfx.PlaySynergyUnlock();
            EventBannerHud.Show("CURSED CHEST UNLOCKED!", "+120 BIT · +2 REROLL · HP +30% · OVERDRIVE +35%", gold, 3.4f);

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
            coreGo.transform.localScale = new Vector3(2.3f, 2.3f, 1f);
            var sr = coreGo.AddComponent<SpriteRenderer>();
            sr.sprite = GetBloodShrineSprite();
            sr.sortingLayerName = "Item";
            sr.sortingOrder = 5;

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(transform, false);
            lblGo.transform.localPosition = new Vector3(0f, Radius + 0.65f, 0f);
            label = lblGo.AddComponent<TextMeshPro>();
            if (UiTheme.Current != null && UiTheme.Current.mono != null) label.font = UiTheme.Current.mono;
            label.fontSize = 3.6f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = mag;
            label.text = "unsafe_cast<POWER>\n[HP -20% → 화력 +12%]";
            label.rectTransform.sizeDelta = new Vector2(10f, 1.8f);
            if (label.TryGetComponent(out MeshRenderer mr))
            {
                mr.sortingLayerName = "Effect";
                mr.sortingOrder = 68;
            }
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
            col.radius = 1.25f;

            maxHp = 115f * Mathf.Max(1f, AdaptiveHealthScaler.CurrentMultiplier);
            hp = maxHp;

            Color gold = new(1f, 0.86f, 0.30f, 1f);

            var bodyGo = new GameObject("Drone");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
            bodySr = bodyGo.AddComponent<SpriteRenderer>();
            bodySr.sprite = GetCachePinataSprite();
            bodySr.sortingLayerName = "Item";
            bodySr.sortingOrder = 6;

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(transform, false);
            lblGo.transform.localPosition = new Vector3(0f, 1.7f, 0f);
            label = lblGo.AddComponent<TextMeshPro>();
            if (UiTheme.Current != null && UiTheme.Current.mono != null) label.font = UiTheme.Current.mono;
            label.fontSize = 3.8f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = gold;
            label.text = $"CACHE {LifeSeconds:0}s";
            label.rectTransform.sizeDelta = new Vector2(9f, 1.6f);
            if (label.TryGetComponent(out MeshRenderer mr))
            {
                mr.sortingLayerName = "Effect";
                mr.sortingOrder = 72;
            }

            marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = gold;
            marker.showWithin = 60f;
            marker.showDistance = true;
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
}
