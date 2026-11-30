using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 적중 대상에 탐색 표식을 남긴다. 직접 피해는 주지 않는 딜 증폭 전용.
/// 이후 어떤 공격이든 이 적에 닿으면 표식의 추가 피해가 함께 들어간다.
/// </summary>
[System.Serializable]
[ModuleInfo("탐색 표식을 남긴다", "직접 피해는 없다. 이후 모든 공격에 추가 피해가 붙는다")]
public class SearchEffect : EffectModule
{
    [Sheet("효과피해")]
    [Tooltip("추가 피해량. 비워두면 시트의 효과 피해(effectDamage)를 쓴다.\n" +
             "배수만 주면 그 값에 비례한다.")]
    public Scalable bonus = Scalable.Ratio(1f);

    [Tooltip("켜면 비율. 0.3 이면 원래 피해의 30% 를 더한다. 끄면 고정값.")]
    public bool isPercent = false;

    [Sheet("지속시간")]
    [Tooltip("표식 지속 시간(초). 비워두면 시트의 지속시간(duration)을 쓴다.\n" +
             "결과가 0이면 갱신될 때까지 무기한 유지된다.")]
    public Scalable duration = Scalable.Ratio(1f);

    [Tooltip("켜면 다시 발동할 때 이 증강의 지난 표식을 전부 해제한다. 끄면 표식이 계속 쌓인다.\n" +
             "판정은 증강 단위다 — 한 증강 안에 Search 가 여럿이어도 발동당 한 번만 해제한다.")]
    public bool releaseOnRefire = true;

    [Tooltip("적 위에 붙일 표식 오브젝트. 여러 표식은 자동으로 위로 쌓인다.\n" +
             "어느 자리에 붙을지는 이 프리팹의 MarkSlot 이, 그 자리의 위치·크기는 적 프리팹의 MarkMount 가 정한다.\n" +
             "비워도 추가 피해는 그대로 들어간다 — 눈에 안 보일 뿐이다.")]
    public GameObject markVfx;

    [Tooltip("표식이 남아 있는 동안 그 자리를 밝힐 광원 프리팹(SearchLight). 비우면 광원 없이 동작한다.\n" +
             "BFS 는 Circle, DFS·Linear Search 는 Line 프리팹을 꽂는다. 씬에 SearchLightController 가 있어야 한다.")]
    public SearchLight searchLight;

    [Fx("표식 발동 연출", "표식 위치")]
    public FxGroup burstFx = new();

    [Detail]
    [Tooltip("표식 발동 연출의 최소 간격(초). 빠른 공격에 도배되는 것을 막는다.\n" +
             "표식 자체는 사라지지 않는다 — 연출만 걸러진다.")]
    public float burstInterval = 0.1f;

    static readonly List<Transform> releaseBuffer = new();

    public override void Apply(AugmentContext ctx, HitInfo hit)
    {
        MarkerHolder holder = MarkerHolder.GetOrAdd(hit.Target);
        if (holder == null) return;

        // 투사체는 날아가는 동안 다음 발동이 시작될 수 있다.
        // 지난 발동이 늦게 도착한 것이라면 표식은 붙이되 해제는 건너뛴다 —
        // 그 공격도 유효했으므로 표식은 남아야 하고, 방금 깔린 표식을 걷어내면 안 된다
        bool stale = ctx.FiringId < ctx.Instance.LastSearchFiringId;

        // 이번 발동의 첫 표식이면 지난 발동의 표식부터 걷어낸다.
        // 모듈이 아니라 증강 단위로 재야 같은 발동의 Search 끼리 서로 지우지 않는다
        if (!stale && ctx.Instance.LastSearchFiringId != ctx.FiringId)
        {
            ctx.Instance.LastSearchFiringId = ctx.FiringId;

            if (releaseOnRefire) ReleasePrevious(ctx.Instance);
        }

        float amount = bonus.Of(ctx.Stat.effectDamage);
        float life = duration.Of(ctx.Stat.duration);

        // 표식 오브젝트 생성은 MarkerHolder 가 맡는다. 적 프리팹의 자리를 알아야 하므로
        holder.Apply(new SearchMark
        {
            Owner         = ctx.Instance,
            Bonus         = amount,
            IsPercent     = isPercent,
            ExpireAt      = life > 0f ? Time.time + life : 0f,
            VisualPrefab  = markVfx,
            BurstFx       = burstFx,
            BurstInterval = burstInterval
        });

        // 광원은 증강 단위로 하나다. 표식이 붙을 때마다 불려도 처음 한 번만 만들어진다
        if (searchLight != null && SearchLightController.Current != null)
            SearchLightController.Current.Register(ctx.Instance, searchLight);

        Vector2 origin = ctx.Owner != null ? (Vector2)ctx.Owner.position : (Vector2)hit.Target.position;
        AugmentConceptJuice.OnSearchMarked(ctx, hit.Target, origin);
    }

    /// <summary>이 증강이 남긴 표식을 전부 해제한다.</summary>
    static void ReleasePrevious(AugmentInstance owner)
    {
        // 해제하면 레지스트리가 바뀌므로 먼저 복사해두고 순회한다
        SearchRegistry.CollectBy(owner, releaseBuffer);

        for (int i = 0; i < releaseBuffer.Count; i++)
            if (releaseBuffer[i] != null &&
                releaseBuffer[i].TryGetComponent(out MarkerHolder holder))
                holder.RemoveByOwner(owner);
    }
}
