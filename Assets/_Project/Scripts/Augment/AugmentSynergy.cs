using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 증강 조합 시너지 시스템. 특정 계열의 증강들을 함께 보유하면 자동으로 완성된다.
/// 완성 시 상단 토스트 배너가 뜨며, 증강 선택 카드에서도 완성될 시너지를 미리 볼 수 있다.
/// </summary>
public class AugmentSynergy : MonoBehaviour
{
    public enum SynergyId
    {
        IndexedGraph = 0,
        BinarySearch = 1,
        Polyglot = 2,
        ZeroTrust = 3,
        GarbageCollector = 4,
        RecursiveLoop = 5
    }

    const int SynergyCount = 6;

    static AugmentSynergy current;
    public static AugmentSynergy Current => current;

    static readonly bool[] unlocked = new bool[SynergyCount];
    static float lastZeroTrustTime = -10f;
    static int gcKillCounter;

    AugmentManager boundManager;

    public static bool HasIndexedGraph => unlocked[(int)SynergyId.IndexedGraph];
    public static bool HasBinarySearch => unlocked[(int)SynergyId.BinarySearch];
    public static bool HasPolyglot => unlocked[(int)SynergyId.Polyglot];
    public static bool HasZeroTrust => unlocked[(int)SynergyId.ZeroTrust];
    public static bool HasGarbageCollector => unlocked[(int)SynergyId.GarbageCollector];
    public static bool HasRecursiveLoop => unlocked[(int)SynergyId.RecursiveLoop];

    public static float DamageMultiplier => HasPolyglot ? 1.12f : 1f;
    public static float BonusCritChance => HasRecursiveLoop ? 0.12f : 0f;

    public static int ActiveCount
    {
        get
        {
            int c = 0;
            for (int i = 0; i < SynergyCount; i++) if (unlocked[i]) c++;
            return c;
        }
    }

    public static List<string> GetActiveNames()
    {
        var list = new List<string>();
        for (int i = 0; i < SynergyCount; i++)
            if (unlocked[i]) list.Add(NameOf((SynergyId)i));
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
        for (int i = 0; i < SynergyCount; i++) unlocked[i] = false;
        lastZeroTrustTime = -10f;
        gcKillCounter = 0;
    }

    public static void Ensure(Component host)
    {
        if (current != null || host == null) return;

        if (!host.TryGetComponent(out AugmentSynergy syn))
            syn = host.gameObject.AddComponent<AugmentSynergy>();

        current = syn;
    }

    void Awake() => current = this;

    void Start() => TryBindManager();

    void Update()
    {
        if (boundManager == null) TryBindManager();
    }

    void TryBindManager()
    {
        if (boundManager != null || AugmentManager.Current == null) return;

        boundManager = AugmentManager.Current;
        boundManager.Changed += Evaluate;
        Evaluate();
    }

    void OnDestroy()
    {
        if (boundManager != null) boundManager.Changed -= Evaluate;
        if (PlayerStats.Current != null) PlayerStats.Current.Remove(this);
        if (current == this) current = null;
    }

    void Evaluate()
    {
        if (boundManager == null) return;

        bool[] next = ComputeState(boundManager, extraId: null);
        bool anyNew = false;

        for (int i = 0; i < SynergyCount; i++)
        {
            if (next[i] && !unlocked[i])
            {
                unlocked[i] = true;
                anyNew = true;
                Announce((SynergyId)i);
            }
            else
            {
                unlocked[i] = next[i];
            }
        }

        if (anyNew)
        {
            SyncStats();
            RunAchievements.NotifySynergyCount(ActiveCount);
        }
        else SyncStats();
    }

    void SyncStats()
    {
        if (PlayerStats.Current == null) return;

        PlayerStats.Current.Remove(this);
        if (HasPolyglot)
            PlayerStats.Current.Add(new StatModifier(StatKind.Cooldown, this, percent: 0.10f));
        if (HasRecursiveLoop)
            PlayerStats.Current.Add(new StatModifier(StatKind.EffectRange, this, percent: 0.12f));
    }

    static void Announce(SynergyId id)
    {
        string title = $"SYNERGY: {NameOf(id)}";
        string desc = DescOf(id);

        SynthSfx.PlaySynergyUnlock();
        EventBannerHud.Show(title, desc, new Color(1f, 0.85f, 0.3f), 3.6f);

        if (LogManager.Instance != null)
            LogManager.Instance.System($"SYNERGY UNLOCKED -> {NameOf(id)} ({desc})");
    }

    /// <summary>카드를 고르기 전에, 이 카드를 집으면 새로 완성될 시너지가 있는지 미리 확인한다.</summary>
    public static bool PreviewUnlock(AugmentData candidate, AugmentManager owned, out string name, out string desc)
    {
        name = null;
        desc = null;
        if (candidate == null || owned == null) return false;

        string id = RootIdOf(candidate);
        if (string.IsNullOrEmpty(id)) return false;

        bool[] now = ComputeState(owned, null);
        bool[] withCandidate = ComputeState(owned, id);

        for (int i = 0; i < SynergyCount; i++)
        {
            if (withCandidate[i] && !now[i])
            {
                name = NameOf((SynergyId)i);
                desc = DescOf((SynergyId)i);
                return true;
            }
        }

        return false;
    }

    /// <summary>신규 증강이 아직 미완성인 시너지의 첫 조각이 될 수 있으면 그 시너지 이름을 돌려준다.</summary>
    public static bool PreviewHint(AugmentData candidate, AugmentManager owned, out string name)
    {
        name = null;
        if (candidate == null || owned == null) return false;
        if (owned.Find(candidate) != null) return false;

        string id = RootIdOf(candidate);
        if (string.IsNullOrEmpty(id)) return false;

        SynergyId? hint = id switch
        {
            "DFS" or "BFS" or "LINEAR_SEARCH" => !HasIndexedGraph ? SynergyId.IndexedGraph : !HasBinarySearch ? SynergyId.BinarySearch : (SynergyId?)null,
            "GRAPH" or "TREE" => !HasIndexedGraph ? SynergyId.IndexedGraph : !HasRecursiveLoop ? SynergyId.RecursiveLoop : (SynergyId?)null,
            "BUBBLE_SORT" or "QUICK_SORT" => !HasBinarySearch ? SynergyId.BinarySearch : !HasGarbageCollector ? SynergyId.GarbageCollector : (SynergyId?)null,
            "FIREWALL" => !HasZeroTrust ? SynergyId.ZeroTrust : (SynergyId?)null,
            "BRUTE_FORCE" => !HasZeroTrust ? SynergyId.ZeroTrust : (SynergyId?)null,
            "ITERATION" => !HasRecursiveLoop ? SynergyId.RecursiveLoop : !HasZeroTrust ? SynergyId.ZeroTrust : (SynergyId?)null,
            "BASH" or "C_LAN" => !HasPolyglot ? SynergyId.Polyglot : (SynergyId?)null,
            "PYTHON" or "JAVA" => !HasPolyglot ? SynergyId.Polyglot : !HasGarbageCollector ? SynergyId.GarbageCollector : (SynergyId?)null,
            _ => null
        };

        if (!hint.HasValue) return false;

        name = NameOf(hint.Value);
        return true;
    }

    static bool[] ComputeState(AugmentManager owned, string extraId)
    {
        var ids = new HashSet<string>();
        if (owned != null)
        {
            for (int i = 0; i < owned.Runners.Count; i++)
            {
                AugmentRunner r = owned.Runners[i];
                if (r?.Instance?.Data == null) continue;
                string rid = RootIdOf(r.Instance.Data);
                if (!string.IsNullOrEmpty(rid)) ids.Add(rid);
            }
        }

        if (!string.IsNullOrEmpty(extraId)) ids.Add(extraId);

        bool hasSearch = ids.Contains("DFS") || ids.Contains("BFS") || ids.Contains("LINEAR_SEARCH");
        bool hasLink = ids.Contains("GRAPH") || ids.Contains("TREE");
        bool hasSort = ids.Contains("BUBBLE_SORT") || ids.Contains("QUICK_SORT");

        int langs = 0;
        if (ids.Contains("BASH")) langs++;
        if (ids.Contains("C_LAN")) langs++;
        if (ids.Contains("JAVA")) langs++;
        if (ids.Contains("PYTHON")) langs++;

        return new[]
        {
            hasSearch && hasLink,                                                      // IndexedGraph
            hasSort && hasSearch,                                                      // BinarySearch
            langs >= 2,                                                                // Polyglot
            ids.Contains("FIREWALL") && (ids.Contains("BRUTE_FORCE") || ids.Contains("ITERATION")), // ZeroTrust
            (ids.Contains("PYTHON") || ids.Contains("JAVA")) && hasSort,               // GarbageCollector
            ids.Contains("ITERATION") && hasLink                                       // RecursiveLoop
        };
    }

    public struct SynergyPreviewEntry
    {
        public SynergyId Id;
        public string Name;
        public string Description;
        public bool AlreadyUnlocked;
        public bool WillUnlockNow;
        public int OwnedPieces;
        public int RequiredPieces;
        public string[] PartnerIds;
    }

    public static string RootIdOfPublic(AugmentData data) => RootIdOf(data);

    public static int GetLevelOfId(string rootId, AugmentManager owned, out int maxLevel)
    {
        maxLevel = 0;
        if (string.IsNullOrEmpty(rootId) || owned == null) return 0;

        string target = rootId.ToUpperInvariant();
        for (int i = 0; i < owned.Runners.Count; i++)
        {
            AugmentRunner r = owned.Runners[i];
            if (r?.Instance?.Data == null) continue;
            if (RootIdOf(r.Instance.Data) != target) continue;
            maxLevel = r.Instance.MaxLevel;
            return r.Instance.Level;
        }
        return 0;
    }

    public static bool IsIdOwned(string rootId, AugmentManager owned)
    {
        return GetLevelOfId(rootId, owned, out _) > 0;
    }

    /// <summary>후보 증강에 커서를 올렸을 때 우측 시너지 패널에 띄울 모든 관련 시너지와 파트너 ID 목록.</summary>
    public static List<SynergyPreviewEntry> GetPreviewsFor(AugmentData candidate, AugmentManager owned)
    {
        var result = new List<SynergyPreviewEntry>(2);
        string id = RootIdOf(candidate);
        if (string.IsNullOrEmpty(id)) return result;

        bool[] now = ComputeState(owned, null);
        bool[] withCandidate = ComputeState(owned, id);

        bool isSearch = id == "DFS" || id == "BFS" || id == "LINEAR_SEARCH";
        bool isLink = id == "GRAPH" || id == "TREE";
        bool isSort = id == "BUBBLE_SORT" || id == "QUICK_SORT";
        bool isLang = id == "BASH" || id == "C_LAN" || id == "JAVA" || id == "PYTHON";

        bool anySearchOwned = IsIdOwned("DFS", owned) || IsIdOwned("BFS", owned) || IsIdOwned("LINEAR_SEARCH", owned);
        bool anyLinkOwned = IsIdOwned("GRAPH", owned) || IsIdOwned("TREE", owned);
        bool anySortOwned = IsIdOwned("BUBBLE_SORT", owned) || IsIdOwned("QUICK_SORT", owned);
        int langOwnedCount = (IsIdOwned("BASH", owned) ? 1 : 0)
                           + (IsIdOwned("C_LAN", owned) ? 1 : 0)
                           + (IsIdOwned("JAVA", owned) ? 1 : 0)
                           + (IsIdOwned("PYTHON", owned) ? 1 : 0);

        int CountPairOwned(bool selfGroupOwned, params string[] partners)
        {
            int c = selfGroupOwned ? 1 : 0;
            for (int i = 0; i < partners.Length; i++)
            {
                if (IsIdOwned(partners[i], owned)) { c++; break; }
            }
            return c;
        }

        void AddIfMatch(SynergyId syn, int ownedCount, params string[] partners)
        {
            int idx = (int)syn;
            result.Add(new SynergyPreviewEntry
            {
                Id = syn,
                Name = NameOf(syn),
                Description = DescOf(syn),
                AlreadyUnlocked = now[idx],
                WillUnlockNow = withCandidate[idx] && !now[idx],
                OwnedPieces = Mathf.Clamp(ownedCount, 0, 2),
                RequiredPieces = 2,
                PartnerIds = partners
            });
        }

        if (isSearch)
            AddIfMatch(SynergyId.IndexedGraph, CountPairOwned(anySearchOwned, "GRAPH", "TREE"), "GRAPH", "TREE");
        else if (isLink)
            AddIfMatch(SynergyId.IndexedGraph, CountPairOwned(anyLinkOwned, "DFS", "BFS", "LINEAR_SEARCH"), "DFS", "BFS", "LINEAR_SEARCH");

        if (isSort)
            AddIfMatch(SynergyId.BinarySearch, CountPairOwned(anySortOwned, "DFS", "BFS", "LINEAR_SEARCH"), "DFS", "BFS", "LINEAR_SEARCH");
        else if (isSearch)
            AddIfMatch(SynergyId.BinarySearch, CountPairOwned(anySearchOwned, "QUICK_SORT", "BUBBLE_SORT"), "QUICK_SORT", "BUBBLE_SORT");

        if (isLang)
        {
            var others = new List<string>(3);
            if (id != "BASH") others.Add("BASH");
            if (id != "C_LAN") others.Add("C_LAN");
            if (id != "PYTHON") others.Add("PYTHON");
            if (id != "JAVA") others.Add("JAVA");
            AddIfMatch(SynergyId.Polyglot, Mathf.Min(2, langOwnedCount), others.ToArray());
        }

        if (id == "FIREWALL")
            AddIfMatch(SynergyId.ZeroTrust, CountPairOwned(IsIdOwned("FIREWALL", owned), "BRUTE_FORCE", "ITERATION"), "BRUTE_FORCE", "ITERATION");
        else if (id == "BRUTE_FORCE" || id == "ITERATION")
            AddIfMatch(SynergyId.ZeroTrust, CountPairOwned(IsIdOwned("BRUTE_FORCE", owned) || IsIdOwned("ITERATION", owned), "FIREWALL"), "FIREWALL");

        if (id == "PYTHON" || id == "JAVA")
            AddIfMatch(SynergyId.GarbageCollector, CountPairOwned(IsIdOwned("PYTHON", owned) || IsIdOwned("JAVA", owned), "QUICK_SORT", "BUBBLE_SORT"), "QUICK_SORT", "BUBBLE_SORT");
        else if (isSort)
            AddIfMatch(SynergyId.GarbageCollector, CountPairOwned(anySortOwned, "PYTHON", "JAVA"), "PYTHON", "JAVA");

        if (id == "ITERATION")
            AddIfMatch(SynergyId.RecursiveLoop, CountPairOwned(IsIdOwned("ITERATION", owned), "GRAPH", "TREE"), "GRAPH", "TREE");
        else if (isLink)
            AddIfMatch(SynergyId.RecursiveLoop, CountPairOwned(anyLinkOwned, "ITERATION"), "ITERATION");

        // 즉시 완성되는 시너지를 최상단에 배치한다
        result.Sort((a, b) => b.WillUnlockNow.CompareTo(a.WillUnlockNow));
        return result;
    }

    static string RootIdOf(AugmentData data)
    {
        if (data == null) return null;
        AugmentData root = data.rootAugment != null && data.rootAugment != data ? data.rootAugment : data;
        return string.IsNullOrEmpty(root.id) ? null : root.id.ToUpperInvariant();
    }

    public static string NameOf(SynergyId id) => id switch
    {
        SynergyId.IndexedGraph => "INDEXED GRAPH",
        SynergyId.BinarySearch => "BINARY SEARCH",
        SynergyId.Polyglot => "POLYGLOT RUNTIME",
        SynergyId.ZeroTrust => "ZERO-TRUST KERNEL",
        SynergyId.GarbageCollector => "GARBAGE COLLECTOR+",
        SynergyId.RecursiveLoop => "RECURSIVE LOOP",
        _ => "SYNERGY"
    };

    public static string DescOf(SynergyId id) => id switch
    {
        SynergyId.IndexedGraph => "표식 대상 치명타 +15% · 처치 시 연쇄 방전",
        SynergyId.BinarySearch => "둔화/넉백 대상 피해 +25%",
        SynergyId.Polyglot => "공격 속도 +10% · 모든 피해 +12%",
        SynergyId.ZeroTrust => "피격·회피 시 방화벽 반격 폭발",
        SynergyId.GarbageCollector => "25킬마다 경험치 흡입 + HP 3 회복",
        SynergyId.RecursiveLoop => "치명타 +12% · 공격 범위 +12%",
        _ => ""
    };

    /// <summary>툴팁용: 특정 증강이 관여하는 활성/예비 시너지 요약 줄을 반환한다.</summary>
    public static string DescribeSynergiesFor(AugmentData data)
    {
        string id = RootIdOf(data);
        if (string.IsNullOrEmpty(id)) return "";

        var lines = new List<string>(2);
        void Check(SynergyId syn, bool match)
        {
            if (!match) return;
            bool on = unlocked[(int)syn];
            lines.Add(on
                ? $"<color=#FFD54A>[SYNERGY ON] {NameOf(syn)}</color> — {DescOf(syn)}"
                : $"<color=#788A9E>[SYNERGY] {NameOf(syn)} ({DescOf(syn)})</color>");
        }

        bool isSearch = id == "DFS" || id == "BFS" || id == "LINEAR_SEARCH";
        bool isLink = id == "GRAPH" || id == "TREE";
        bool isSort = id == "BUBBLE_SORT" || id == "QUICK_SORT";
        bool isLang = id == "BASH" || id == "C_LAN" || id == "JAVA" || id == "PYTHON";

        Check(SynergyId.IndexedGraph, isSearch || isLink);
        Check(SynergyId.BinarySearch, isSort || isSearch);
        Check(SynergyId.Polyglot, isLang);
        Check(SynergyId.ZeroTrust, id == "FIREWALL" || id == "BRUTE_FORCE" || id == "ITERATION");
        Check(SynergyId.GarbageCollector, id == "PYTHON" || id == "JAVA" || isSort);
        Check(SynergyId.RecursiveLoop, id == "ITERATION" || isLink);

        return lines.Count > 0 ? string.Join("\n", lines) : "";
    }

    // ── 전투 발동 훅 ──────────────────────────────────────

    /// <summary>ZERO-TRUST KERNEL: 피격(2.8초 쿨) 또는 저스트 회피 시 주변 5.2유닛 적 밀어내기 + 반격 피해.</summary>
    public static void TriggerZeroTrustNova(Vector2 center, bool ignoreCooldown)
    {
        if (!HasZeroTrust || !RunDirector.IsPlaying) return;
        if (!ignoreCooldown && Time.unscaledTime - lastZeroTrustTime < 2.8f) return;

        lastZeroTrustTime = Time.unscaledTime;

        const float radius = 5.2f;
        int enemyMask = LayerMask.GetMask("Enemy");
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius, enemyMask);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];
            if (col == null) continue;
            if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || e.IsStationary) continue;

            Vector2 away = (Vector2)e.transform.position - center;
            if (away.sqrMagnitude < 0.0001f) away = Random.insideUnitCircle.normalized;
            e.Displace(away.normalized * 2.6f, 0.25f);

            if (e.AcceptsDamage)
                DamagePipeline.Process(new DamageContext(null, e, 12f, e.transform));
        }

        CombatVfx.SpawnRing(center, 0.4f, radius, 0.28f, new Color(1f, 0.56f, 0.20f, 0.9f), 56);
    }

    /// <summary>INDEXED GRAPH: 표식이 붙은 적을 처치하면 주변 최대 2마리에게 연쇄 방전.</summary>
    public static void TriggerIndexedGraphDeathArc(Vector2 pos, float deadMaxHp, Transform exclude)
    {
        if (!HasIndexedGraph || !RunDirector.IsPlaying) return;

        const float radius = 4.5f;
        int enemyMask = LayerMask.GetMask("Enemy");
        Collider2D[] hits = Physics2D.OverlapCircleAll(pos, radius, enemyMask);
        float arcDamage = Mathf.Clamp(deadMaxHp * 0.25f, 6f, 45f);

        int bounced = 0;
        for (int i = 0; i < hits.Length && bounced < 2; i++)
        {
            Collider2D col = hits[i];
            if (col == null) continue;
            if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
            if (e == null || e.transform == exclude || !e.IsAlive || e.IsStationary || !e.AcceptsDamage) continue;

            DamagePipeline.Process(new DamageContext(null, e, arcDamage, e.transform));
            CombatVfx.SpawnPixelLightning(pos, e.transform.position, new Color(0.35f, 0.95f, 1f, 0.95f), 0.18f, 0.14f, 59);
            bounced++;
        }

        if (bounced > 0)
            CombatVfx.SpawnRing(pos, 0.25f, 2.2f, 0.22f, new Color(0.35f, 0.92f, 1f, 0.85f), 54);
    }

    /// <summary>GARBAGE COLLECTOR+: 25킬마다 주변 경험치 흡입 + HP +3 회복.</summary>
    public static void OnEnemyKilled(Vector2 pos)
    {
        if (!HasGarbageCollector || !RunDirector.IsPlaying) return;

        gcKillCounter++;
        if (gcKillCounter < 25) return;
        gcKillCounter = 0;

        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) return;

        Vector2 center = player.transform.position;
        ExpMove[] orbs = Object.FindObjectsByType<ExpMove>();
        for (int i = 0; i < orbs.Length; i++)
        {
            ExpMove orb = orbs[i];
            if (orb == null || !orb.gameObject.activeInHierarchy) continue;
            if (((Vector2)orb.transform.position - center).sqrMagnitude <= 12f * 12f)
                orb.ForcePull();
        }

        if (player.TryGetComponent(out PlayerHealth health))
            health.Heal(3f);

        Color green = new(0.498f, 0.847f, 0.498f, 0.95f);
        CombatVfx.SpawnRing(center, 0.4f, 4.8f, 0.32f, green, 54);
        CombatVfx.ShowCallout(center + Vector2.up * 1.1f, "GC+ PULSE! +3 HP", green, 5.2f, 0.85f);
    }
}
