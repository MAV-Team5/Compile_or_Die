using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 리뉴얼된 증강 추천 · 빌드 가이드 시스템.
/// 4축(공격 · 탐색 · 전파 · 제어)과 즉시 시너지 완성, 컨셉 페어(C+탐색, Bash+kill -9, 탐색+Graph/Tree)를 기준으로
/// 지금 빌드에 가장 재미있고 강한 시너지를 내는 카드 1장을 추천한다.
/// </summary>
public static class AugmentAdvice
{
    public enum Role { Item, Attack, Search, Chain, Control }

    const int AttackCountReady = 2;
    const int AttackLevelReady = 3;

    static bool Has(AugmentData d, AugmentTag tag) => d != null && d.tags != null && d.tags.Contains(tag);

    static AugmentData Root(AugmentData d) => d != null && d.rootAugment != null && d.rootAugment != d ? d.rootAugment : d;

    static string RootId(AugmentData d)
    {
        AugmentData r = Root(d);
        return r != null && !string.IsNullOrEmpty(r.id) ? r.id.ToUpperInvariant() : string.Empty;
    }

    static string IdOf(AugmentData d)
        => d != null && !string.IsNullOrEmpty(d.id) ? d.id.ToUpperInvariant() : string.Empty;

    public static Role RoleOf(AugmentData data)
    {
        AugmentData d = Root(data);
        if (d == null) return Role.Item;

        if (d.instantEffect != InstantItemEffect.None || d.category == AugmentCategory.Item) return Role.Item;

        string id = RootId(d);
        if (id == "FIREWALL" || id == "BUBBLE_SORT" || id == "QUICK_SORT")
            return Role.Control;

        if (d.category == AugmentCategory.Search || (Has(d, AugmentTag.Mark) && !Has(d, AugmentTag.Attack)))
            return Role.Search;

        if (!Has(d, AugmentTag.Attack) && (Has(d, AugmentTag.Synergy) || Has(d, AugmentTag.Transfer) || Has(d, AugmentTag.SearchLinked)))
            return Role.Chain;
        if (d.category == AugmentCategory.DataStruct) return Role.Chain;

        return Role.Attack;
    }

    public static bool NeedsSearch(AugmentData data)
    {
        AugmentData d = Root(data);
        return d != null && (d.trigger is SearchTrigger || d.targeting is SearchPoolTargeting);
    }

    static IEnumerable<AugmentRunner> Owned(AugmentManager owned)
    {
        if (owned == null) yield break;
        foreach (AugmentRunner r in owned.Runners)
        {
            AugmentData d = r != null && r.Instance != null ? r.Instance.Data : null;
            if (d != null && d.rootAugment == null) yield return r;
        }
    }

    static bool OwnsRoot(AugmentManager owned, string rootId)
    {
        foreach (AugmentRunner r in Owned(owned))
            if (RootId(r.Instance.Data) == rootId) return true;
        return false;
    }

    public static int Count(AugmentManager owned, Role role)
    {
        int n = 0;
        foreach (AugmentRunner r in Owned(owned)) if (GuideRoleOf(r.Instance.Data) == role) n++;
        return n;
    }

    public static int TotalOwnedLevels(AugmentManager owned)
    {
        int sum = 0;
        foreach (AugmentRunner r in Owned(owned)) sum += r.Instance.Level;
        return sum;
    }

    public static bool AttackReady(AugmentManager owned)
    {
        int count = 0;
        foreach (AugmentRunner r in Owned(owned))
        {
            if (GuideRoleOf(r.Instance.Data) != Role.Attack) continue;
            count++;
            if (r.Instance.Level >= AttackLevelReady) return true;
        }
        return count >= AttackCountReady;
    }

    public static bool HasSearch(AugmentManager owned) => Count(owned, Role.Search) > 0;

    public static bool Locked(AugmentData data, AugmentManager owned)
        => NeedsSearch(data) && !HasSearch(owned);

    static readonly HashSet<string> CoreAttackIds = new() { "BASH", "BRUTE_FORCE", "C_LAN", "ITERATION", "PYTHON", "JAVA" };

    public static bool IsCoreAttack(AugmentData data)
    {
        string id = RootId(data);
        return !string.IsNullOrEmpty(id) && CoreAttackIds.Contains(id);
    }

    static Role GuideRoleOf(AugmentData data)
    {
        Role r = RoleOf(data);
        if (r == Role.Attack && !IsCoreAttack(data)) return Role.Item;
        return r;
    }

    static float Weight(Role r) => r switch
    {
        Role.Attack => 3f,
        Role.Search => 2f,
        Role.Chain => 1.5f,
        Role.Control => 1.2f,
        _ => 0f
    };

    static int Invested(AugmentManager owned, Role role)
    {
        int sum = 0;
        foreach (AugmentRunner r in Owned(owned))
            if (GuideRoleOf(r.Instance.Data) == role) sum += r.Instance.Level;
        return sum;
    }

    public static Role Guide(AugmentManager owned)
    {
        if (!AttackReady(owned)) return Role.Attack;
        if (!HasSearch(owned)) return Role.Search;
        if (Count(owned, Role.Chain) == 0) return Role.Chain;
        if (TotalOwnedLevels(owned) >= 5 && Count(owned, Role.Control) == 0) return Role.Control;

        Role best = Role.Attack;
        float bestRatio = float.MaxValue;
        foreach (Role r in new[] { Role.Attack, Role.Search, Role.Chain, Role.Control })
        {
            float ratio = Invested(owned, r) / Weight(r);
            if (ratio < bestRatio - 0.001f) { bestRatio = ratio; best = r; }
        }
        return best;
    }

    public static float Score(AugmentData data, AugmentManager owned, out string reason)
    {
        reason = string.Empty;
        if (data == null || Locked(data, owned)) return 0f;

        Role role = GuideRoleOf(data);
        if (role == Role.Item) return 0f;

        // 1순위: 지금 집으면 즉시 시너지 완성
        if (AugmentSynergy.PreviewUnlock(data, owned, out string synName, out _))
        {
            reason = $"SYNERGY 완성 · {synName}";
            return 180f + (LevelOf(data, owned) == 0 ? 5f : 0f);
        }

        string cid = IdOf(data);
        string rid = RootId(data);
        int lv = LevelOf(data, owned);

        // 2순위: 핵심 컨셉 페어 콤보
        if (cid == "BASH:KILL" && OwnsRoot(owned, "BASH"))
        {
            reason = "파이프 종단 kill -9 폭발";
            return 155f;
        }
        if (role == Role.Search && OwnsRoot(owned, "C_LAN") && !HasSearch(owned))
        {
            reason = "C SEGFAULT 폭딜 연동";
            return 148f;
        }
        if (role == Role.Chain && HasSearch(owned) && Count(owned, Role.Chain) == 0)
        {
            reason = rid == "GRAPH" ? "탐색 대상 전체 간선 전파" : "트리 잎사귀 연쇄 폭발";
            return 145f;
        }
        if ((rid == "BASH" || rid == "C_LAN") && Count(owned, Role.Chain) > 0 && lv == 0)
        {
            reason = "간선 네트워크 연쇄 폭딜";
            return 135f;
        }
        if (role == Role.Control && TotalOwnedLevels(owned) >= 4 && Count(owned, Role.Control) == 0)
        {
            reason = "군중제어 · 생존 확보";
            return 125f;
        }

        if (role != Role.Attack && !AttackReady(owned)) return 0f;
        if (role == Role.Chain && !HasSearch(owned)) return 0f;

        Role guide = Guide(owned);
        float score = role == guide ? 100f : 10f;
        score += role switch { Role.Attack => 4f, Role.Search => 3f, Role.Chain => 2f, _ => 1.5f };
        score -= Invested(owned, role) / Weight(role);
        score += lv > 0 ? 0.6f : 0f;

        reason = role switch
        {
            Role.Attack => rid == "BASH" ? "파이프 연쇄 화력" : rid == "C_LAN" ? "관통 포인터 화력" : "공격 · 화력 강화",
            Role.Search => BonusAt(data, lv + 1) is float b && b > 0f ? $"탐색 · 받는 피해 +{b * 100f:0}% + 전파" : "탐색 · 표식 전파",
            Role.Chain => NeedsSearch(data) ? "전파 · 간선 공명 전이" : "전파 · 트리 자식 전이",
            _ => "제어 · 넉백/군중제어"
        };

        return Mathf.Max(0.01f, score);
    }

    public static bool Recommend(AugmentData data, AugmentManager owned, out string reason)
        => Score(data, owned, out reason) >= 100f;

    static int LevelOf(AugmentData data, AugmentManager owned)
    {
        AugmentRunner r = owned != null ? owned.Find(data) : null;
        return r != null && r.Instance != null ? r.Instance.Level : 0;
    }

    static float BonusAt(AugmentData data, int level)
    {
        if (data.levelStats == null || data.levelStats.Length == 0) return 0f;
        int i = System.Math.Clamp(level - 1, 0, data.levelStats.Length - 1);
        return data.levelStats[i].effectDamage;
    }

    public static string Label(Role role) => role switch
    {
        Role.Attack => "공격",
        Role.Search => "탐색",
        Role.Chain => "전파",
        Role.Control => "제어",
        _ => "아이템"
    };

    public static string Summary(AugmentManager owned)
    {
        string head =
            $"공격 {Count(owned, Role.Attack)} · 탐색 {Count(owned, Role.Search)} · 전파 {Count(owned, Role.Chain)} · 제어 {Count(owned, Role.Control)}";

        return Guide(owned) switch
        {
            Role.Attack => $"{head}   |   <color=#FFE14D>▶ 공격 화력</color>",
            Role.Search => $"{head}   |   <color=#4DD0E1>▶ 탐색 표식</color>",
            Role.Chain => $"{head}   |   <color=#D64DFF>▶ 간선 전파</color>",
            Role.Control => $"{head}   |   <color=#FF8F1F>▶ 군중 제어</color>",
            _ => head
        };
    }
}
