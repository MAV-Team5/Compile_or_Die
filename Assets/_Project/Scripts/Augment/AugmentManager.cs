using System.Collections.Generic;
using UnityEngine;

/// <summary>보유 증강 관리. 싱글톤 아님 — 오브젝트마다 존재 가능.</summary>
public class AugmentManager : MonoBehaviour
{
    [Header("시작 시 지급 (테스트용)")]
    [SerializeField] List<AugmentData> startingAugments = new();

    [Header("Targeting Layer")]
    [SerializeField] LayerMask enemyLayer;

    readonly List<AugmentRunner> runners = new();

    public IReadOnlyList<AugmentRunner> Runners => runners;

    /// <summary>증강이 새로 추가되거나 레벨업할 때 알린다.</summary>
    public event System.Action Changed;

    /// <summary>
    /// 플레이어의 증강 관리자. 확장 슬롯이 "나를 뿌리로 삼는 증강" 을 찾아올 통로다.
    ///
    /// 소환물처럼 관리자가 여럿 있을 수 있으므로 <b>가장 마지막에 깨어난 것</b>이 잡힌다 —
    /// 플레이어 것이 씬에 먼저 있으므로 실제로는 플레이어 것이다.
    /// </summary>
    public static AugmentManager Current { get; private set; }

    void Awake()
    {
        Current = this;

        TargetQuery.SetLayer(enemyLayer);
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    /// <summary>
    /// 씬에 물려둔 것만 조용히 지급한다. 시험용 통로다.
    ///
    /// 캐릭터 고정 증강과 메인보드 추가 선택은 여기서 처리하지 않는다 —
    /// 그것들은 <see cref="AugmentSelectUI"/> 가 카드로 보여주고 플레이어가 누른다.
    /// </summary>
    void Start()
    {
        foreach (AugmentData data in startingAugments)
            Grant(data);
    }

    void Update()
    {
        float dt = Time.deltaTime;

        for (int i = 0; i < runners.Count; i++)
            if (!locked.Contains(runners[i])) runners[i].Tick(dt);
    }

    // ── 잠금(랜섬웨어 보스) ──────────────────────────────────

    /// <summary>발동이 멈춘 증강. 보유는 그대로라 레벨업·확장은 계속 붙는다 — 돌지만 않는다.</summary>
    readonly HashSet<AugmentRunner> locked = new();

    public bool IsLocked(AugmentRunner runner) => locked.Contains(runner);

    public int LockedCount => locked.Count;

    /// <summary>잠글 수 있는(스스로 발동하는 뿌리 증강 중 아직 안 잠긴) 개수.</summary>
    public int LockableCount
    {
        get
        {
            int n = 0;
            foreach (AugmentRunner r in runners) if (IsLockable(r)) n++;
            return n;
        }
    }

    // 내부 증강은 스스로 돌지 않으므로 잠가봐야 아무 일도 없다
    bool IsLockable(AugmentRunner r)
        => r != null && r.Instance != null && r.Instance.Data != null
        && r.Instance.Data.rootAugment == null && !locked.Contains(r);

    /// <summary>안 잠긴 뿌리 증강 중 무작위로 <paramref name="count"/> 개를 잠근다. 잠근 증강 이름을 돌려준다.</summary>
    public List<string> LockRandom(int count)
    {
        var names = new List<string>();
        foreach (AugmentData d in LockRandomData(count))
            names.Add(string.IsNullOrEmpty(d.displayName) ? d.name : d.displayName);
        return names;
    }

    /// <summary><see cref="LockRandom"/> 과 같되, 잠근 증강의 데이터를 돌려준다(아이콘을 띄울 때).</summary>
    public List<AugmentData> LockRandomData(int count)
    {
        var candidates = runners.FindAll(IsLockable);
        var result = new List<AugmentData>();

        for (int i = 0; i < count && candidates.Count > 0; i++)
        {
            int pick = Random.Range(0, candidates.Count);
            AugmentRunner r = candidates[pick];
            candidates.RemoveAt(pick);

            locked.Add(r);
            r.Locked = true;
            result.Add(r.Instance.Data);
        }

        return result;
    }

    /// <summary>잠긴 증강을 전부 푼다. 푼 개수를 돌려준다.</summary>
    public int UnlockAll()
    {
        int n = locked.Count;
        foreach (AugmentRunner r in locked) if (r != null) r.Locked = false;
        locked.Clear();
        return n;
    }

    public AugmentRunner Grant(AugmentData data, int level = 1)
    {
        if (data == null) return null;

        if (data.levelStats == null || data.levelStats.Length == 0)
        {
            Debug.LogError($"[{data.name}] levelStats 가 비어있습니다", this);
            return null;
        }

        // 이미 보유 중이면 레벨업
        AugmentRunner existing = Find(data);
        if (existing != null)
        {
            int before = existing.Instance.Level;
            existing.Instance.LevelUp();

            // 내부 증강이 올랐으면 뿌리의 보정도 같이 커진다
            RebuildDerived();
            Changed?.Invoke();

            if (before < existing.Instance.MaxLevel && existing.Instance.Level >= existing.Instance.MaxLevel)
                CelebrateMaxLevel(existing.Instance);

            return existing;
        }

        // 최초 획득 — 오브젝트 생성
        string label = string.IsNullOrEmpty(data.displayName) ? data.name : data.displayName;

        var go = new GameObject(label);
        go.transform.SetParent(transform, false);

        var runner = go.AddComponent<AugmentRunner>();
        runner.Setup(new AugmentInstance(data, level));

        runners.Add(runner);

        RebuildDerived();
        Changed?.Invoke();
        return runner;
    }
    public AugmentRunner Find(AugmentData data)
        => runners.Find(r => r.Instance != null && r.Instance.Data == data);

    /// <summary>
    /// <paramref name="root"/> 의 <paramref name="slot"/> 자리에 꽂힌 내부 증강. 없으면 null.
    ///
    /// <b>없는 것이 정상이다</b> — 아직 안 뽑았다는 뜻이므로 부르는 쪽은 조용히 넘어간다.
    /// 보유 증강이 열 몇 개뿐이라 매번 훑어도 비용이 없다.
    /// </summary>
    public AugmentRunner FindExtension(AugmentData root, string slot)
    {
        if (root == null || string.IsNullOrEmpty(slot)) return null;

        return runners.Find(r => r.Instance != null
                              && r.Instance.Data != null
                              && r.Instance.Data.rootAugment == root
                              && r.Instance.Data.extensionSlot == slot);
    }

    // ── 내부 증강 반영 ────────────────────────────────────

    /// <summary>
    /// 보유 증강 전체를 훑어 내부 증강의 보정과 조립 덮어쓰기를 다시 접는다.
    ///
    /// <b>증강이 늘거나 레벨업할 때만 부른다.</b> 그때 말고는 결과가 안 변하는데,
    /// AugmentInstance.Stat 은 매 프레임 여러 번 읽히므로 거기서 계산하면 낭비다.
    /// </summary>
    void RebuildDerived()
    {
        // 먼저 전부 원래대로 되돌린다. 지난번에 덮어쓴 것이 남으면
        // 내부 증강을 잃어도 효과가 계속 붙어 있게 된다
        for (int i = 0; i < runners.Count; i++)
        {
            AugmentInstance inst = runners[i].Instance;
            if (inst == null) continue;

            StatMath.Clear(inst.BonusAdd);
            StatMath.Clear(inst.BonusPercent);
            inst.Build = AugmentBuild.Of(inst.Data);

            // 트리거를 갈아끼운 내부 증강을 잃으면 수치 출처도 같이 놓아야 한다
            inst.TriggerSource = null;
        }

        for (int i = 0; i < runners.Count; i++)
        {
            AugmentInstance inner = runners[i].Instance;
            if (inner?.Data == null || inner.Data.rootAugment == null) continue;

            AugmentRunner rootRunner = Find(inner.Data.rootAugment);
            if (rootRunner?.Instance == null) continue;

            ApplyBonus(rootRunner.Instance, inner);
            ApplyPatch(rootRunner.Instance, inner);
        }
    }

    /// <summary>내부 증강의 레벨 수치가 곧 뿌리의 보정치다.</summary>
    static void ApplyBonus(AugmentInstance root, AugmentInstance inner)
    {
        // 자기 수치를 자기 효과에만 쓰는 내부 증강은 뿌리에 안 섞는다.
        // 안 그러면 "직전 피해의 30%" 가 뿌리의 효과피해에도 더해져 평타까지 세진다
        if (!inner.Data.mergeStatsIntoRoot) return;

        if (inner.Data.levelStats == null || inner.Data.levelStats.Length == 0) return;

        StatMath.Accumulate(inner.BaseStat, inner.Data.bonusIsPercent,
                            root.BonusAdd, root.BonusPercent);

        AddContributor(root, inner);
    }

    /// <summary>내부 증강이 뿌리의 3축을 덮거나 이어 붙인다.</summary>
    static void ApplyPatch(AugmentInstance root, AugmentInstance inner)
    {
        AugmentData d = inner.Data;

        if (d.triggerPatch == BuildPatch.Replace && d.trigger != null)
        {
            root.Build.Trigger = d.trigger;

            // 갈아끼운 트리거가 자기 시트를 읽을 수 있게 출처를 남긴다.
            // 이게 없으면 while 반경 같은 값이 뿌리 수치로 계산돼 엉뚱한 크기가 된다
            root.TriggerSource = inner;
            AddContributor(root, inner);
        }

        if (d.targetingPatch == BuildPatch.Replace && d.targeting != null)
        {
            root.Build.Targeting = d.targeting;
            AddContributor(root, inner);
        }

        root.Build.Deliveries = Merge(root.Build.Deliveries, d.deliveries, d.deliveryPatch);
        root.Build.Effects = Merge(root.Build.Effects, d.effects, d.effectPatch);

        // 덧붙인 모듈로 난 피해는 내부 증강 몫이다. 뿌리 이름으로 섞으면 내부 증강을 왜 골랐는지 안 보인다
        Credit(root, d.deliveries, d.deliveryPatch, inner);
        Credit(root, d.effects, d.effectPatch, inner);
    }

    static void Credit<T>(AugmentInstance root, List<T> modules, BuildPatch mode, AugmentInstance inner) where T : class
    {
        if (mode == BuildPatch.None || modules == null) return;

        root.Build.Credits ??= new Dictionary<object, AugmentInstance>();

        foreach (T module in modules)
            if (module != null) root.Build.Credits[module] = inner;
    }

    static void AddContributor(AugmentInstance root, AugmentInstance inner)
    {
        root.Build.Contributors ??= new List<AugmentInstance>();

        if (!root.Build.Contributors.Contains(inner)) root.Build.Contributors.Add(inner);
    }

    /// <summary>
    /// 목록 축 합치기. <b>뿌리 목록을 직접 안 건드린다</b> —
    /// Add 는 새 리스트를 만든다. 뿌리 에셋의 리스트에 넣으면 에셋이 오염된다.
    /// </summary>
    static List<T> Merge<T>(List<T> current, List<T> patch, BuildPatch mode)
    {
        if (mode == BuildPatch.None || patch == null || patch.Count == 0) return current;

        if (mode == BuildPatch.Replace) return patch;

        var merged = new List<T>(current ?? new List<T>());
        merged.AddRange(patch);

        return merged;
    }

    public void LevelUp(AugmentData data)
    {
        AugmentRunner runner = Find(data);
        if (runner?.Instance == null) return;

        int before = runner.Instance.Level;
        runner.Instance.LevelUp();

        RebuildDerived();
        Changed?.Invoke();

        if (before < runner.Instance.MaxLevel && runner.Instance.Level >= runner.Instance.MaxLevel)
            CelebrateMaxLevel(runner.Instance);
    }

    static void CelebrateMaxLevel(AugmentInstance inst)
    {
        if (inst?.Data == null || !RunDirector.IsPlaying) return;

        string name = string.IsNullOrEmpty(inst.Data.displayName) ? inst.Data.name : inst.Data.displayName;
        Color gold = new(1f, 0.86f, 0.30f, 1f);

        SynthSfx.PlayOverclockUp(4);
        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player != null)
        {
            CombatVfx.SpawnRing(player.transform.position, 0.4f, 4.2f, 0.32f, gold, 58);
            CombatVfx.ShowCallout((Vector2)player.transform.position + Vector2.up * 1.25f, $"MAXED: {name}!", gold, 5.6f, 1.05f);
        }

        if (LogManager.Instance != null)
            LogManager.Instance.System($"AUGMENT MAXED -> {name} (Lv {inst.MaxLevel})");
    }
}