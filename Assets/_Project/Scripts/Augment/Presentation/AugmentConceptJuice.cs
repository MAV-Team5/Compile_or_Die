using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 증강별 고유 컨셉(Bash 파이프라인, C 포인터 역참조/SEGFAULT, 탐색 전파, 그래프/트리 연결,
/// 퀵/버블 정렬, 방화벽)의 시인성 높은 도트 비주얼 · 타격감 · 연동 메커니즘을 집약한다.
/// </summary>
public static class AugmentConceptJuice
{
    static readonly Color BashMagenta = new(1f, 0.24f, 0.86f, 1f);
    static readonly Color BashGreen = new(0.24f, 1f, 0.42f, 1f);
    static readonly Color CCyan = new(0.28f, 0.96f, 1f, 1f);
    static readonly Color CWhite = new(0.92f, 0.98f, 1f, 1f);
    static readonly Color DfsEmerald = new(0.20f, 1f, 0.62f, 1f);
    static readonly Color BfsCyan = new(0.24f, 0.86f, 1f, 1f);
    static readonly Color LinearGold = new(1f, 0.86f, 0.28f, 1f);
    static readonly Color GraphViolet = new(0.84f, 0.30f, 1f, 1f);
    static readonly Color TreeGreen = new(0.24f, 1f, 0.48f, 1f);
    static readonly Color FirewallAmber = new(1f, 0.56f, 0.14f, 1f);

    static readonly Collider2D[] overlapBuffer = new Collider2D[32];
    static float lastMarkBurstAt = -10f;
    static float lastLinkBurstAt = -10f;
    static float lastCalloutAt = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        lastMarkBurstAt = -10f;
        lastLinkBurstAt = -10f;
        lastCalloutAt = -10f;
    }

    static bool CanCallout(float minInterval = 0.28f)
    {
        if (Time.unscaledTime - lastCalloutAt < minInterval) return false;
        lastCalloutAt = Time.unscaledTime;
        return true;
    }

    // ── 1. BASH (Unix Pipeline + 종단 kill -9 폭발) ────────

    public static void OnBashChainHit(AugmentContext ctx, HitInfo hit, Vector2 fromPos)
    {
        if (hit.Target == null) return;
        Vector2 toPos = hit.Point;

        if ((toPos - fromPos).sqrMagnitude > 0.04f)
            CombatVfx.SpawnPixelLightning(fromPos, toPos, Color.Lerp(BashMagenta, BashGreen, 0.35f), 0.16f, 0.14f, 58);

        CombatVfx.SpawnRing(toPos, 0.28f, 1.8f + ctx.Depth * 0.22f, 0.20f, BashMagenta, 57);
        CombatVfx.SpawnPixelBurst(toPos, BashGreen, 4 + Mathf.Min(4, ctx.Depth), 4.8f, 0.22f, 0.16f, 58);

        if (ctx.Depth > 0 && CanCallout(0.22f))
            CombatVfx.ShowCallout(toPos + Vector2.up * 0.85f, $"| pipe x{ctx.Depth + 1}", BashGreen, 4.4f + ctx.Depth * 0.25f, 0.45f);
    }

    public static void OnBashChainFinal(AugmentContext ctx, HitInfo hit)
    {
        if (hit.Target == null) return;
        Vector2 pos = hit.Target.position;

        float radius = 3.4f;
        float splashDmg = Mathf.Max(6f, ctx.Stat.damage * 0.45f + ctx.BonusDamage * 0.35f);

        CombatVfx.SpawnRing(pos, 0.45f, radius, 0.28f, BashMagenta, 60);
        CombatVfx.SpawnPixelBurst(pos, BashMagenta, 10, 6.8f, 0.28f, 0.22f, 61);
        CameraJuice.Shake(0.10f, 0.09f);

        if (CanCallout(0.30f))
            CombatVfx.ShowCallout(pos + Vector2.up * 1.1f, "kill -9!", BashMagenta, 5.2f, 0.65f);

        int mask = LayerMask.GetMask("Enemy");
        int count = Physics2D.OverlapCircleNonAlloc(pos, radius, overlapBuffer, mask);
        for (int i = 0; i < count; i++)
        {
            Collider2D col = overlapBuffer[i];
            if (col == null) continue;
            Enemy e = col.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || !e.AcceptsDamage) continue;
            if (e.IsElite || e.IsBoss) TimeControl.PulseHitStop(0.018f);

            DamagePipeline.Process(new DamageContext(null, e, splashDmg, e.transform)
            {
                SourceAugment = ctx.Instance,
                LinkVisited = new HashSet<Transform> { e.transform }
            });
        }
    }

    // ── 2. C (Pointer Dereference + 표식 대상 SEGFAULT + Memory Snap) ──

    public static void OnCPointerHit(AugmentContext ctx, HitInfo hit, Vector2 fromPos)
    {
        if (hit.Target == null) return;
        Vector2 toPos = hit.Point;

        if ((toPos - fromPos).sqrMagnitude > 0.04f)
            CombatVfx.SpawnPixelLightning(fromPos, toPos, CCyan, 0.14f, 0.12f, 59);

        CombatVfx.SpawnRing(toPos, 0.22f, 1.55f, 0.18f, CWhite, 58);

        // 표식이 걸린 적을 포인터가 찌르면 SEGFAULT 추가 폭딜
        if (hit.Target.TryGetComponent(out MarkerHolder marks) && marks.Count > 0)
        {
            Enemy e = hit.Target.GetComponentInParent<Enemy>();
            if (e != null && e.IsAlive && e.AcceptsDamage)
            {
                float segfaultDmg = Mathf.Max(8f, ctx.Stat.damage * 0.45f + ctx.BonusDamage * 0.3f);
                CombatVfx.SpawnPixelBurst(toPos, CCyan, 8, 6.2f, 0.24f, 0.20f, 60);
                SynthSfx.PlayCrit();
                if (CanCallout(0.28f))
                    CombatVfx.ShowCallout(toPos + Vector2.up * 1.0f, "SEGFAULT!", CCyan, 5.0f, 0.6f);

                DamagePipeline.Process(new DamageContext(null, e, segfaultDmg, e.transform)
                {
                    SourceAugment = ctx.Instance,
                    IsCritical = true,
                    LinkVisited = new HashSet<Transform> { e.transform }
                });
            }
        }

        // 3단계 포인터 점프마다 주변 적을 끌어당기며 Memory Snap 펄스
        if (ctx.Depth > 0 && ctx.Depth % 3 == 0)
        {
            float snapRadius = 2.8f;
            CombatVfx.SpawnRing(toPos, 0.35f, snapRadius, 0.24f, CWhite, 59);
            int mask = LayerMask.GetMask("Enemy");
            int count = Physics2D.OverlapCircleNonAlloc(toPos, snapRadius, overlapBuffer, mask);
            for (int i = 0; i < count; i++)
            {
                Collider2D col = overlapBuffer[i];
                if (col == null) continue;
                Enemy e = col.GetComponentInParent<Enemy>();
                if (e == null || !e.IsAlive || e.IsBoss || e.IsStationary) continue;
                Vector2 pull = (toPos - (Vector2)e.transform.position);
                if (pull.sqrMagnitude > 0.09f)
                    e.Displace(pull.normalized * 0.7f, 0.16f);
            }
        }
    }

    // ── 3. 탐색 증강 (DFS · BFS · LinearSearch 시인성 + 탐침 피해 + 처치 시 Scan Echo 전파) ──

    public static void OnSearchMarked(AugmentContext ctx, Transform target, Vector2 origin)
    {
        if (target == null) return;
        string id = ctx.Instance?.Data?.id ?? string.Empty;
        Vector2 pos = target.position;

        Color col = id switch
        {
            "DFS" => DfsEmerald,
            "BFS" => BfsCyan,
            _ => LinearGold
        };

        // BFS 는 투명 파동 + 레이더 연출이라 대상마다 선을 긋지 않는다 (투사체처럼 보임)
        if ((pos - origin).sqrMagnitude > 0.04f && id == "DFS")
            CombatVfx.SpawnPixelLightning(origin, pos, col, 0.14f, 0.13f, 56);

        CombatVfx.SpawnRing(pos, 0.24f, id == "BFS" ? 2.1f : 1.45f, 0.22f, col, 56);

        if (id == "DFS" && ctx.Depth > 0 && CanCallout(0.28f))
            CombatVfx.ShowCallout(pos + Vector2.up * 0.8f, $"DFS d{ctx.Depth + 1}", DfsEmerald, 4.1f, 0.42f);
        else if (id == "LINEAR_SEARCH" && CanCallout(0.35f))
            CombatVfx.ShowCallout(pos + Vector2.up * 0.85f, "SCAN LOCK!", LinearGold, 4.3f, 0.45f);

        // 탐색 표식 시 즉각 탐침 타격감 + 콤보 유지
        Enemy e = target.GetComponentInParent<Enemy>();
        if (e != null && e.IsAlive && e.AcceptsDamage)
        {
            float probeDmg = 3f + (ctx.Instance != null ? ctx.Instance.Level * 2f : 0f);
            DamagePipeline.Process(new DamageContext(null, e, probeDmg, e.transform)
            {
                SourceAugment = ctx.Instance,
                LinkVisited = new HashSet<Transform> { e.transform }
            });
        }
    }

    public static void OnMarkConsumed(Vector2 pos)
    {
        if (Time.unscaledTime - lastMarkBurstAt < 0.08f) return;
        lastMarkBurstAt = Time.unscaledTime;
        CombatVfx.SpawnPixelBurst(pos, LinearGold, 3, 3.6f, 0.16f, 0.14f, 56);
    }

    public static void OnMarkedEnemyDied(Vector2 pos, SearchMark mark)
    {
        if (mark == null || mark.Owner == null) return;

        // Scan Echo: 표식이 걸린 적이 죽으면 가장 가까운 미표식 적에게 표식을 전파한다
        float radius = 4.8f;
        int mask = LayerMask.GetMask("Enemy");
        int count = Physics2D.OverlapCircleNonAlloc(pos, radius, overlapBuffer, mask);

        Enemy nearest = null;
        float bestDist = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Collider2D col = overlapBuffer[i];
            if (col == null) continue;
            Enemy e = col.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || e.IsStationary) continue;
            if (e.TryGetComponent(out MarkerHolder mh) && mh.HasOwner(mark.Owner)) continue;

            float d = ((Vector2)e.transform.position - pos).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                nearest = e;
            }
        }

        if (nearest == null) return;

        MarkerHolder nextHolder = MarkerHolder.GetOrAdd(nearest.transform);
        if (nextHolder == null) return;

        nextHolder.Apply(new SearchMark
        {
            Owner = mark.Owner,
            Bonus = mark.Bonus,
            IsPercent = mark.IsPercent,
            ExpireAt = Time.time + 4.0f,
            VisualPrefab = mark.VisualPrefab,
            BurstFx = mark.BurstFx,
            BurstInterval = mark.BurstInterval
        });

        CombatVfx.SpawnPixelLightning(pos, nearest.transform.position, BfsCyan, 0.16f, 0.15f, 57);
        CombatVfx.SpawnRing(nearest.transform.position, 0.25f, 1.5f, 0.22f, BfsCyan, 57);
    }

    // ── 4. 연결 · 전파 (Graph 공명 + Tree 잎사귀 연쇄 폭발) ────────

    public static void OnLinkConnected(Vector2 a, Vector2 b, string augmentId)
    {
        Color col = augmentId == "TREE" ? TreeGreen : GraphViolet;
        CombatVfx.SpawnPixelLightning(a, b, col, 0.16f, 0.15f, 57);
        CombatVfx.SpawnRing(b, 0.22f, 1.35f, 0.20f, col, 57);
    }

    public static void OnLinkPropagated(Vector2 a, Vector2 b, string augmentId, int linkCount, bool toChild)
    {
        if (Time.unscaledTime - lastLinkBurstAt < 0.05f) return;
        lastLinkBurstAt = Time.unscaledTime;

        Color col = augmentId == "TREE" ? (toChild ? TreeGreen : LinearGold) : GraphViolet;
        CombatVfx.SpawnPixelLightning(a, b, col, 0.18f, 0.14f, 59);
        CombatVfx.SpawnRing(b, 0.24f, 1.55f + Mathf.Min(0.8f, linkCount * 0.15f), 0.22f, col, 59);
    }

    public static void OnTreeLeafDied(Vector2 pos, float targetMaxHealth)
    {
        float radius = 2.8f;
        float dmg = Mathf.Clamp(targetMaxHealth * 0.28f, 8f, 55f);
        CombatVfx.SpawnRing(pos, 0.35f, radius, 0.26f, TreeGreen, 58);
        CombatVfx.SpawnPixelBurst(pos, TreeGreen, 8, 5.2f, 0.24f, 0.20f, 59);

        int mask = LayerMask.GetMask("Enemy");
        int count = Physics2D.OverlapCircleNonAlloc(pos, radius, overlapBuffer, mask);
        for (int i = 0; i < count; i++)
        {
            Collider2D col = overlapBuffer[i];
            if (col == null) continue;
            Enemy e = col.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || !e.AcceptsDamage) continue;
            DamagePipeline.Process(new DamageContext(null, e, dmg, e.transform)
            {
                LinkVisited = new HashSet<Transform> { e.transform }
            });
        }
    }

    // ── 5. 정렬 · 제어 (Quick sort · Bubble Sort · Firewall 시인성) ────────

    public static void OnQuickSortSplit(Vector2 pivotPos, Vector2 leftDir, float range)
    {
        CombatVfx.SpawnRing(pivotPos, 0.35f, Mathf.Min(4.5f, range), 0.26f, LinearGold, 58);
        CombatVfx.SpawnPixelLightning(pivotPos - leftDir * 2.2f, pivotPos + leftDir * 2.2f, LinearGold, 0.20f, 0.18f, 59);
        if (CanCallout(0.32f))
            CombatVfx.ShowCallout(pivotPos + Vector2.up * 1.0f, "PIVOT!", LinearGold, 5.0f, 0.55f);
    }

    public static void OnBubbleSwapLand(Vector2 pos, float range)
    {
        float r = Mathf.Clamp(range, 1.8f, 4.2f);
        CombatVfx.SpawnRing(pos, 0.35f, r, 0.25f, BfsCyan, 58);
        CombatVfx.SpawnPixelBurst(pos, LinearGold, 7, 5.2f, 0.24f, 0.20f, 59);
        CameraJuice.Shake(0.08f, 0.08f);
    }

    public static void OnFirewallPulse(Vector2 pos, float radius)
    {
        CombatVfx.SpawnRing(pos, 0.4f, radius, 0.26f, FirewallAmber, 56);
        CombatVfx.SpawnPixelBurst(pos, FirewallAmber, 6, 4.5f, 0.20f, 0.18f, 57);
    }
}
