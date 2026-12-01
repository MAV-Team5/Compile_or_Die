using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 스테이지의 웨이브대로 적을 내보낸다.
///
/// <b>수치는 여기 없다.</b> 무엇이 언제 몇 마리 나오는지는 전부
/// <see cref="StageData.waves"/> 에 있다. 이 파일은 그 표를 읽고 시간을 재는 일만 한다.
///
/// <b>플레이어의 자식이어야 한다.</b> 스폰 지점(Point)이 자식으로 달려 있어
/// 플레이어를 따라다닌다 — 어디로 걸어가든 주변에서 적이 나오게 하려는 것이다.
/// </summary>
public class Spawner : MonoBehaviour
{
    [Tooltip("적이 나올 자리. 비우면 자식 오브젝트를 자동으로 모은다.\n" +
             "자기 자신은 빠지므로 Point 들만 자식으로 두면 된다.")]
    [SerializeField] Transform[] spawnPoints;

    [Header("동시 생존 상한")]
    [Tooltip("화면에 동시에 살아 있을 수 있는 적의 수. 0이면 제한 없음.\n\n" +
             "★ 웨이브의 maxSpawns 는 <b>누적</b>이라 동시 수를 못 막는다.\n" +
             "  처치 속도가 스폰 속도를 못 따라가면 개체가 끝없이 늘어 결국 프레임이 죽는다.\n" +
             "  회수(Recycle)는 자리만 옮기지 수를 줄이지 않으므로 상한이 따로 필요하다.\n\n" +
             "＊ 설치물(상자)은 이 상한을 안 센다 — 잡몹이 상한을 채우면\n" +
             "  상자가 영영 안 나오게 된다.")]
    [Min(0)] [SerializeField] int maxAlive = 75;

    [Tooltip("상한 때문에 못 나온 적을 콘솔에 몇 초마다 모아서 알릴지. 0이면 알리지 않는다.")]
    [Min(0f)] [SerializeField] float capLogInterval = 5f;

    [Header("멀어진 적 회수")]
    [Tooltip("플레이어에게서 이만큼 멀어지면 앞쪽 스폰 지점으로 옮긴다.\n\n" +
             "★ 화면 대각선보다 넉넉히 크게 둘 것 — 보이는 자리에서 사라지면 순간이동이 들킨다.\n" +
             "0이면 회수하지 않는다.")]
    [SerializeField] float recycleDistance = 30f;

    [Tooltip("몇 초마다 훑어볼지. 매 프레임 볼 이유가 없고,\n" +
             "경계에 걸친 적이 붙었다 떨어졌다 하는 것도 막아준다.")]
    [SerializeField] float recycleInterval = 1f;

    [Tooltip("한 번에 옮길 최대 마릿수. 0이면 제한 없음.\n\n" +
             "★ 이게 없으면 뒤에 늘어선 꼬리가 한꺼번에 앞으로 와서 벽처럼 쏟아진다.\n" +
             "조금씩 나눠 옮겨야 사방에서 스며드는 모양이 된다.")]
    [SerializeField] int recycleBatch = 3;

    [Header("오래 산 적 정리")]
    [Tooltip("이만큼(초) 살아 있고 화면 밖에 있는 적은 보상 없이 거둔다. 0이면 끈다.\n\n" +
             "★ 화면 안에 있으면 건드리지 않는다 — 눈앞에서 사라지면 버그로 보인다.")]
    [Min(0f)] [SerializeField] float maxEnemyAge = 100f;

    [Tooltip("화면 밖 판정 여유(뷰포트 비율). 0.1이면 화면 가장자리에서 10% 더 나가야 밖으로 친다.")]
    [Min(0f)] [SerializeField] float offscreenMargin = 0.1f;

    [Header("설치물(상자) 배치")]
    [Tooltip("플레이어에게서 최소 이만큼 떨어져 나온다.\n\n" +
             "★ 화면 밖이 기본이다 — 화면 안에 두면 몇 발짝이라 지나가다 저절로 먹히고,\n" +
             "  \"주우러 갈까\" 라는 판단이 사라진다. 어디 있는지는 OffscreenTarget 이 알려준다.")]
    [SerializeField] float stationaryMinDistance = 10f;

    [Tooltip("최대 이만큼. 화살표가 뜨는 거리(OffscreenTarget.showWithin)보다 작아야\n" +
             "나오자마자 표시된다.")]
    [SerializeField] float stationaryMaxDistance = 18f;

    [Header("경험치 오브 나열")]
    [Tooltip("한 처치에서 오브가 여러 개 나올 때 서로 떨어질 간격(유닛).\n\n" +
             "한 줄로 나란히 놓는다 — 무작위로 흩뿌리면 겹쳐서 몇 개인지 안 읽힌다.")]
    [SerializeField] float orbSpacing = 0.45f;

    /// <summary>
    /// 씬에 하나. 적이 죽을 때 자기를 낸 웨이브를 찾아오는 통로다.
    ///
    /// <b>스스로 관리한다</b> — Awake 에서 잡고 OnDestroy 에서 놓는다.
    /// RunLifecycle 에 넣지 않은 이유는 그쪽이 RunDirector.Awake 에서 도는데,
    /// 순서에 따라 막 잡은 참조를 도로 비울 수 있기 때문이다.
    /// </summary>
    public static Spawner Current { get; private set; }

    /// <summary>동시 생존 상한. 0이면 제한 없음.</summary>
    public int MaxAlive => maxAlive;

    /// <summary>
    /// 지금 살아 있는 적 수. 설치물(상자)과 죽는 연출 중인 적은 빼고 센다 — 진행률의 "버그 수" 다.
    /// 부를 때마다 목록을 훑으므로 매 프레임 부르지 말 것.
    /// </summary>
    public int AliveCount
    {
        get
        {
            int count = 0;

            for (int i = 0; i < alive.Count; i++)
            {
                Transform t = alive[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (!t.TryGetComponent(out Enemy enemy) || !enemy.IsAlive || enemy.IsStationary) continue;

                count++;
            }

            return count;
        }
    }

    StageData stage;

    /// <summary>이 스포너가 내보낸 적들. 죽은 것은 훑을 때 걸러낸다.</summary>
    readonly List<Transform> alive = new();

    float recycleTimer;

    /// <summary>상한에 막힌 수. 웨이브 번호별로 모았다가 한 번에 알린다.</summary>
    int[] capSkipped;
    float capLogTimer;

    /// <summary>
    /// 다음에 훑기 시작할 자리. 매번 앞에서부터 보면
    /// 상한에 걸려 뒤쪽 적은 영영 차례가 안 온다.
    /// </summary>
    int scanCursor;

    /// <summary>스폰 지점을 도는 순번. 섞어놓고 한 바퀴씩 쓴다.</summary>
    int[] pointOrder;

    int pointCursor;
    float surroundAngle;

    void Awake()
    {
        Current = this;
        maxAlive = Mathf.Max(maxAlive, 160);
        recycleBatch = Mathf.Max(recycleBatch, 6);

        if (spawnPoints == null || spawnPoints.Length == 0) CollectPoints();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    void Start()
    {
        // StageSetup 이 Awake 에서 확정한다. 그래서 여기는 Start 여야 한다
        stage = StageContext.Active;

        if (stage == null)
        {
            Debug.LogError("[Spawner] 스테이지가 없다. 적이 안 나온다.", this);
            enabled = false;
            return;
        }

        // 지난 런의 진행도가 남아 있으면 웨이브가 시작하자마자 끝난 것으로 잡힌다
        for (int i = 0; i < stage.waves.Count; i++)
        {
            if (stage.waves[i] == null) continue;

            stage.waves[i].Spawned = 0;
            stage.waves[i].Timer = 0f;
            stage.waves[i].ExpCarry = 0f;
        }

        capSkipped = new int[stage.waves.Count];
    }

    /// <summary>
    /// 웨이브 스폰을 멈춘다. 보스전처럼 무대가 따로 몬스터를 내보내는 동안 켠다.
    /// 이미 나온 적·재배치는 그대로 돈다.
    /// </summary>
    public bool WavesPaused { get; set; }

    bool endlessActive;
    float endlessTimer;
    float endlessSpawnTimer;
    float endlessEliteTimer;
    int endlessWave = 1;
    readonly List<EnemyData> endlessMinions = new();
    readonly List<EnemyData> endlessElites = new();
    GameObject endlessExpOrb;

    public void StartEndless()
    {
        endlessMinions.Clear();
        endlessElites.Clear();
        endlessExpOrb = null;

        if (stage != null)
        {
            for (int i = 0; i < stage.waves.Count; i++)
            {
                StageWave w = stage.waves[i];
                if (w == null || !w.IsValid || w.enemy.stationary) continue;

                if (endlessExpOrb == null && w.expOrb != null) endlessExpOrb = w.expOrb;

                if (w.enemy.rank == EnemyData.Rank.Elite)
                {
                    if (!endlessElites.Contains(w.enemy)) endlessElites.Add(w.enemy);
                }
                else if (w.enemy.rank == EnemyData.Rank.Minion)
                {
                    if (!endlessMinions.Contains(w.enemy)) endlessMinions.Add(w.enemy);
                }
            }
        }

        endlessActive = endlessMinions.Count > 0 || endlessElites.Count > 0;
        endlessTimer = 0f;
        endlessSpawnTimer = 0.5f;
        endlessEliteTimer = 14f;
        endlessWave = 1;
        RunDirector.SetEndlessWave(1);
    }

    void TickEndless(float dt)
    {
        endlessTimer += dt;
        int targetWave = 1 + Mathf.FloorToInt(endlessTimer / 35f);
        if (targetWave > endlessWave)
        {
            endlessWave = targetWave;
            RunDirector.SetEndlessWave(endlessWave);
            RunDirector.Current?.AddBits(35);
            EventBannerHud.Show($"while(true) // LOOP #{endlessWave}",
                                $"적 체력 ×{1f + 0.25f * endlessWave:0.0} · +35 BIT",
                                new Color(1f, 0.34f, 0.68f), 2.8f);
            SpawnEndlessGroup(endlessElites.Count > 0 ? endlessElites : endlessMinions, 2);
        }

        float hpScale = 1.3f + 0.25f * endlessWave;
        float spdScale = Mathf.Min(1.65f, 1.05f + 0.04f * endlessWave);
        float dmgScale = 1.0f + 0.12f * endlessWave;

        endlessSpawnTimer -= dt;
        if (endlessSpawnTimer <= 0f && endlessMinions.Count > 0)
        {
            endlessSpawnTimer = Mathf.Max(0.75f, 2.2f - endlessWave * 0.14f);
            SpawnEndlessGroup(endlessMinions, Mathf.Min(6, 3 + endlessWave / 2), hpScale, spdScale, dmgScale);
        }

        endlessEliteTimer -= dt;
        if (endlessEliteTimer <= 0f && endlessElites.Count > 0)
        {
            endlessEliteTimer = Mathf.Max(8f, 16f - endlessWave * 0.8f);
            SpawnEndlessGroup(endlessElites, 1 + endlessWave / 3, hpScale, spdScale, dmgScale);
        }
    }

    void SpawnEndlessGroup(List<EnemyData> pool, int count, float hpScale = 1.5f, float spdScale = 1.1f, float dmgScale = 1.1f)
    {
        if (pool == null || pool.Count == 0) return;
        EnemyScale scale = EnemyScale.Of(hpScale, spdScale, dmgScale, 1f);

        for (int i = 0; i < count; i++)
        {
            if (maxAlive > 0 && alive.Count >= maxAlive) return;

            EnemyData data = pool[Random.Range(0, pool.Count)];
            GameObject go = GameManager.instance.poolManager.Get(data.prefab, PoolType.Enemy);
            if (go == null) continue;

            go.transform.position = PickPoint();
            Physics2D.SyncTransforms();
            if (go.TryGetComponent(out Enemy enemy)) enemy.Init(data, scale, -1);
            alive.Add(go.transform);
        }
    }

    void Update()
    {
        if (!RunDirector.IsPlaying) return;

        float now = RunDirector.RunTime;
        float dt = Time.deltaTime;

        Recycle(dt);
        TickCapLog(dt);

        if (WavesPaused) return;

        if (endlessActive)
        {
            TickEndless(dt);
            return;
        }

        for (int i = 0; i < stage.waves.Count; i++)
        {
            StageWave wave = stage.waves[i];

            if (wave == null || !wave.IsValid) continue;
            if (!wave.IsActive(now)) continue;

            Advance(wave, i, dt);
        }
    }

    /// <summary>웨이브 하나의 시계를 굴린다. 때가 되면 사방에서 한 무더기 내보낸다.</summary>
    void Advance(StageWave wave, int index, float dt)
    {
        wave.Timer -= dt;
        if (wave.Timer > 0f) return;

        bool stationary = wave.enemy.stationary;
        // 일반 적은 간격을 20% 좁히고 물량을 45% 늘려 사방에서 몰려드는 긴장감을 만든다
        wave.Timer = stationary ? Mathf.Max(0.05f, wave.interval) : Mathf.Max(0.16f, wave.interval * 0.80f);

        int count = Mathf.Max(1, wave.burst);
        if (!stationary && wave.maxSpawns == 0)
            count = Mathf.CeilToInt(count * 1.45f);

        // 상한이 있으면 넘겨서 내보내지 않는다
        if (wave.maxSpawns > 0) count = Mathf.Min(count, wave.maxSpawns - wave.Spawned);
        if (count <= 0) return;

        if (stationary)
        {
            for (int i = 0; i < count; i++) Release(wave, index, null);
            return;
        }

        float baseAngle = surroundAngle;
        surroundAngle = (surroundAngle + 2.39996323f) % (Mathf.PI * 2f);

        if (wave.clusterSpawn && count > 1)
        {
            // 무리 스폰도 한 방향이 아니라 2~4방향 대칭으로 동시에 몰려오게 분할한다
            int groups = Mathf.Clamp(count / 3, 2, 4);
            var origins = new Vector3[groups];
            for (int g = 0; g < groups; g++)
            {
                float ang = baseAngle + (Mathf.PI * 2f / groups) * g + Random.Range(-0.18f, 0.18f);
                origins[g] = PickSurroundRingPoint(ang);
            }
            for (int i = 0; i < count; i++)
                Release(wave, index, origins[i % groups]);
        }
        else if (count > 1)
        {
            float step = Mathf.PI * 2f / count;
            for (int i = 0; i < count; i++)
            {
                float ang = baseAngle + step * i + Random.Range(-0.22f, 0.22f);
                ReleaseAt(wave, index, PickSurroundRingPoint(ang));
            }
        }
        else
        {
            ReleaseAt(wave, index, PickSurroundRingPoint(baseAngle));
        }
    }

    Vector3 PickSurroundRingPoint(float angleRad)
    {
        Camera cam = Camera.main;
        float halfH = (cam != null && cam.orthographic) ? cam.orthographicSize : 14.4f;
        float halfW = halfH * (cam != null ? cam.aspect : (16f / 9f));
        float margin = Random.Range(2.8f, 6.2f);
        Vector2 dir = new(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
        float tx = Mathf.Abs(dir.x) > 0.0001f ? (halfW + margin) / Mathf.Abs(dir.x) : float.PositiveInfinity;
        float ty = Mathf.Abs(dir.y) > 0.0001f ? (halfH + margin) / Mathf.Abs(dir.y) : float.PositiveInfinity;
        float dist = Mathf.Min(tx, ty);
        return transform.position + (Vector3)(dir * dist);
    }

    void ReleaseAt(StageWave wave, int index, Vector3 worldPos)
    {
        if (maxAlive > 0 && !wave.enemy.stationary && alive.Count >= maxAlive)
        {
            if (capSkipped != null && index < capSkipped.Length) capSkipped[index]++;
            return;
        }

        GameObject go = GameManager.instance.poolManager.Get(wave.enemy.prefab, PoolType.Enemy);
        if (go == null) return;

        go.transform.position = worldPos;
        Physics2D.SyncTransforms();

        if (go.TryGetComponent(out Enemy enemy)) enemy.Init(wave.enemy, wave.Scale, index);

        alive.Add(go.transform);
        wave.Spawned++;
    }

    void Release(StageWave wave, int index, Vector3? clusterOrigin = null)
    {
        // 상한에 걸리면 이번 마리는 그냥 건너뛴다. 웨이브 시계는 계속 돌아가므로
        // 자리가 나면 다음 주기에 알아서 다시 나온다
        if (maxAlive > 0 && !wave.enemy.stationary && alive.Count >= maxAlive)
        {
            if (capSkipped != null && index < capSkipped.Length) capSkipped[index]++;
            return;
        }

        GameObject go = GameManager.instance.poolManager.Get(wave.enemy.prefab, PoolType.Enemy);
        if (go == null) return;

        // 설치물은 안 움직이므로 화면 밖 링에 두면 영영 못 본다. 눈에 보이는 자리에 놓는다
        if (wave.enemy.stationary)
            go.transform.position = PickNearPoint();
        else if (clusterOrigin.HasValue)
            go.transform.position = clusterOrigin.Value + (Vector3)(Random.insideUnitCircle * wave.clusterRadius);
        else
            go.transform.position = PickPoint();

        // 물리 좌표는 다음 FixedUpdate 까지 transform 을 따라오지 않는다.
        // 그 사이에 증강이 사거리 검색을 하면 갓 스폰한 적이 원점에 있는 것으로 잡힌다
        Physics2D.SyncTransforms();

        // 웨이브 번호를 새겨 둔다. 죽을 때 이 번호로 어느 웨이브가 낸 적인지 찾는다
        if (go.TryGetComponent(out Enemy enemy)) enemy.Init(wave.enemy, wave.Scale, index);

        alive.Add(go.transform);

        wave.Spawned++;
    }

    /// <summary>
    /// 지금 나와 있는 일반 몬스터(움직이는 하수인)를 걷는다. 보스전 시작에 판을 비우는 용도.
    /// 설치물과 보스는 남긴다. 경험치는 안 떨어진다 — 직전에 맵의 경험치를 몰아주므로.
    /// </summary>
    public void ClearMinions()
    {
        for (int i = alive.Count - 1; i >= 0; i--)
        {
            Transform t = alive[i];
            if (t == null) { alive.RemoveAt(i); continue; }
            if (!t.gameObject.activeInHierarchy) continue;
            if (!t.TryGetComponent(out Enemy e) || !e.IsAlive || e.IsStationary || !e.IsMinion) continue;

            t.gameObject.SetActive(false);
            alive.RemoveAt(i);
        }
    }

    /// <summary>
    /// 맵에 남은 적을 <b>전부</b> 걷는다 — 잡몹뿐 아니라 엘리트(블루스크린·데드락·트로이 목마)·설치형(DATA_BOX 등)까지.
    /// 웨이브가 낸 것 말고(분열·소환 등) 따로 생긴 적도 씬에서 찾아 걷는다. <paramref name="keep"/> 은 남긴다(보스 자신).
    /// 잡은 게 아니라 치운 것이라 보상은 없다 — <see cref="ClearMinions"/> 와 같다.
    /// </summary>
    /// <returns>걷어낸 수.</returns>
    public int ClearAllEnemies(GameObject keep)
    {
        int n = 0;
        foreach (Enemy e in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (e == null || e.gameObject == keep || !e.gameObject.activeInHierarchy) continue;
            e.gameObject.SetActive(false);
            n++;
        }

        alive.RemoveAll(t => t == null || !t.gameObject.activeInHierarchy);
        return n;
    }

    /// <summary>
    /// 한 자리에 무리를 지어 내보낸다(보스전 "버그 소환"). 동시 생존 상한은 무시한다 — 기믹이라 반드시 나와야 한다.
    /// 어떤 적이 나올지는 지금 시각에 돌던(혹은 마지막으로 돌았던) 움직이는 웨이브 중에서 고른다.
    /// 그 웨이브 번호로 새겨 두므로 잡으면 그 웨이브의 경험치가 떨어진다.
    /// </summary>
    /// <returns>실제로 내보낸 수.</returns>
    public int SpawnSwarm(Vector2 center, float radius, int count, List<Enemy> outSpawned = null)
    {
        if (stage == null || count <= 0 || GameManager.instance == null) return 0;

        // 후보: 움직이는 적을 내는 웨이브. 지금 이미 시작한 것만(소개만 하고 안 나온 적이 튀어나오지 않게)
        float now = RunDirector.RunTime;
        var pool = new List<int>();
        for (int i = 0; i < stage.waves.Count; i++)
        {
            StageWave w = stage.waves[i];
            if (w == null || !w.IsValid || w.enemy.stationary) continue;
            if (w.startAt > now) continue;
            pool.Add(i);
        }
        if (pool.Count == 0) return 0;

        int index = pool[Random.Range(0, pool.Count)];
        StageWave wave = stage.waves[index];

        int made = 0;
        for (int i = 0; i < count; i++)
        {
            GameObject go = GameManager.instance.poolManager.Get(wave.enemy.prefab, PoolType.Enemy);
            if (go == null) break;

            go.transform.position = center + Random.insideUnitCircle * radius;
            Physics2D.SyncTransforms();

            if (go.TryGetComponent(out Enemy enemy))
            {
                enemy.Init(wave.enemy, wave.Scale, index);
                outSpawned?.Add(enemy);
            }

            alive.Add(go.transform);
            made++;
        }

        return made;
    }

    /// <summary>
    /// 상한에 막힌 스폰을 모아서 알린다. 매번 찍으면 초당 수십 줄이라 콘솔이 묻힌다.
    /// 처치 속도가 스폰을 못 따라가는 구간이 어디인지 찾는 용도다.
    /// </summary>
    void TickCapLog(float dt)
    {
        if (capLogInterval <= 0f || capSkipped == null) return;

        capLogTimer -= dt;
        if (capLogTimer > 0f) return;

        capLogTimer = capLogInterval;

        int total = 0;
        var detail = new System.Text.StringBuilder();

        for (int i = 0; i < capSkipped.Length; i++)
        {
            if (capSkipped[i] == 0) continue;

            total += capSkipped[i];
            detail.Append($"  {stage.waves[i].label}:{capSkipped[i]}");
            capSkipped[i] = 0;
        }

        if (total == 0) return;

        float t = RunDirector.RunTime;
        Debug.LogWarning($"[Spawner] {Mathf.FloorToInt(t / 60f)}:{Mathf.FloorToInt(t % 60f):00} " +
                         $"동시 생존 상한 {maxAlive} — 최근 {capLogInterval:0}초간 {total}마리 못 나옴 ({detail.ToString().Trim()})", this);
    }

    // ── 경험치 ────────────────────────────────────────────

    /// <summary>
    /// 적이 죽었다고 알려온다. 그 적을 낸 웨이브가 이번에 오브를 몇 개 낼지 정한다.
    ///
    /// <b>왜 적이 직접 안 꺼내나</b> — 못 준 소수를 다음 처치로 넘겨야 총량이 정확해지는데,
    /// 죽으면 사라지는 적은 그 값을 들고 있을 수 없다. 웨이브가 들어야 한다.
    /// </summary>
    /// <param name="waveIndex">보스처럼 웨이브 소속이 아니면 -1.</param>
    public void ReportKill(int waveIndex, Vector3 at)
    {
        if (stage == null) return;
        if (endlessActive && waveIndex < 0 && endlessExpOrb != null)
        {
            DropOrbs(endlessExpOrb, 1, at);
            return;
        }
        if (waveIndex < 0 || waveIndex >= stage.waves.Count) return;

        StageWave wave = stage.waves[waveIndex];
        if (wave == null) return;

        int count = wave.TakeOrbCount();
        if (count <= 0) return;

        DropOrbs(wave.expOrb, count, at);
    }

    /// <summary>
    /// 오브를 한 줄로 나란히 놓는다.
    ///
    /// <b>무작위로 흩뿌리지 않는다.</b> 겹치면 몇 개가 떨어졌는지 안 읽히고,
    /// 같은 총량인데 매번 달라 보여 밸런싱할 때 눈으로 확인할 수가 없다.
    /// </summary>
    void DropOrbs(GameObject prefab, int count, Vector3 at)
    {
        // 가운데를 죽은 자리에 맞춘다. 1개면 정확히 그 자리
        float start = -(count - 1) * 0.5f * orbSpacing;

        for (int i = 0; i < count; i++)
        {
            GameObject orb = GameManager.instance.poolManager.Get(prefab, PoolType.Exp);
            if (orb == null) return;

            orb.transform.position = at + new Vector3(start + orbSpacing * i, 0f, 0f);
        }
    }

    // ── 회수 ──────────────────────────────────────────────

    /// <summary>
    /// 플레이어에게서 너무 멀어진 적을 앞쪽으로 옮긴다.
    ///
    /// <b>왜 필요한가</b> — 플레이어가 한 방향으로 달리면 적들이 뒤에 길게 늘어선다.
    /// 그 꼬리는 영영 못 따라오면서 계산만 잡아먹고, 뒤늦게 뭉쳐서 도착하면
    /// 사방에서 몰려오는 느낌이 아니라 한 덩어리로 밀려오는 모양이 된다.
    ///
    /// 풀에 반납했다가 다시 꺼내지 않고 <b>자리만 옮긴다</b> — 더 싸고,
    /// 웨이브의 누적 마릿수도 건드리지 않는다.
    /// </summary>
    void Recycle(float dt)
    {
        if ((recycleDistance <= 0f && maxEnemyAge <= 0f) || alive.Count == 0) return;

        recycleTimer -= dt;
        if (recycleTimer > 0f) return;

        recycleTimer = Mathf.Max(0.1f, recycleInterval);

        Prune();
        if (alive.Count == 0) return;

        // 스포너가 플레이어의 자식이라 여기가 곧 플레이어 자리다
        Vector3 center = transform.position;
        float now = RunDirector.RunTime;
        Camera cam = Camera.main;
        float effectiveDist = Mathf.Max(recycleDistance, (cam != null && cam.orthographic ? cam.orthographicSize * cam.aspect : 29f) + 14f);
        float limit = effectiveDist * effectiveDist;

        int budget = recycleBatch > 0 ? recycleBatch : alive.Count;
        int moved = 0;
        int step = 0;

        // 지난번에 멈춘 자리부터 이어서 훑는다. 한 바퀴가 최대다
        for (; step < alive.Count && moved < budget; step++)
        {
            Transform t = alive[(scanCursor + step) % alive.Count];
            if (t == null) continue;

            // 설치물은 옮기지도 거두지도 않는다. 주우러 걸어가는 중에 눈앞에서 사라지면 최악이다 —
            // 멀어진 것은 그냥 두고, 플레이어가 돌아오면 그 자리에 그대로 있다
            t.TryGetComponent(out Enemy body);
            if (body != null && body.IsStationary) continue;

            // 오래 산 잡몹은 옮기지 않고 거둔다. 화면 밖일 때만.
            // 빈자리는 지금 도는 웨이브가 채우므로, 초반 약한 적이 후반까지 남지 않는다
            if (body != null && body.IsMinion && maxEnemyAge > 0f && now - body.SpawnedAt >= maxEnemyAge &&
                IsOffscreen(cam, t.position))
            {
                body.Retire();
                moved++;
                continue;
            }

            if (recycleDistance <= 0f || (t.position - center).sqrMagnitude < limit) continue;

            // 자리만 옮기면 간선이 따라와 화면을 가로지른다. 옮기기 전에 끊는다
            if (t.TryGetComponent(out LinkHolder links)) links.CutAll();

            t.position = PickPoint();
            moved++;
        }

        // 본 만큼 커서를 밀어둔다. 다음 차례는 여기서 이어진다
        scanCursor = (scanCursor + step) % alive.Count;

        // 옮긴 것이 있을 때만. 매번 부르면 헛일이다
        if (moved > 0) Physics2D.SyncTransforms();
    }

    bool IsOffscreen(Camera cam, Vector3 position)
    {
        if (cam == null) return false;

        Vector3 v = cam.WorldToViewportPoint(position);

        return v.x < -offscreenMargin || v.x > 1f + offscreenMargin ||
               v.y < -offscreenMargin || v.y > 1f + offscreenMargin;
    }

    /// <summary>죽어서 풀로 돌아간 것을 목록에서 뺀다.</summary>
    void Prune()
    {
        for (int i = alive.Count - 1; i >= 0; i--)
        {
            Transform t = alive[i];

            if (t == null || !t.gameObject.activeInHierarchy) alive.RemoveAt(i);
        }

        // 목록이 줄면 커서가 범위를 벗어난다
        if (alive.Count > 0) scanCursor %= alive.Count;
        else scanCursor = 0;
    }

    /// <summary>
    /// 설치물이 나올 자리. 플레이어 주변 <b>화면 밖</b>이다.
    ///
    /// 안 움직이는 것을 화면 안에 두면 몇 발짝이라 그냥 지나가다 먹힌다 —
    /// 상자가 "가끔 뜨는 버프" 가 되고 만다. 화면 밖에 두어야
    /// <b>갈까 말까</b> 라는 판단이 생기고, 어디 있는지는 화면 가장자리 화살표가 알려준다.
    /// </summary>
    Vector3 PickNearPoint()
    {
        Vector2 dir = Random.insideUnitCircle;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        dir.Normalize();

        Camera cam = Camera.main;
        float halfH = (cam != null && cam.orthographic) ? cam.orthographicSize : 14.4f;
        float halfW = halfH * (cam != null ? cam.aspect : (16f / 9f));
        float tx = Mathf.Abs(dir.x) > 0.0001f ? (halfW + 3.5f) / Mathf.Abs(dir.x) : float.PositiveInfinity;
        float ty = Mathf.Abs(dir.y) > 0.0001f ? (halfH + 3.5f) / Mathf.Abs(dir.y) : float.PositiveInfinity;
        float edgeDist = Mathf.Min(tx, ty);

        float distance = Mathf.Max(Random.Range(stationaryMinDistance, stationaryMaxDistance),
                                   edgeDist + Random.Range(1.5f, 6.5f));

        return transform.position + (Vector3)(dir * distance);
    }

    /// <summary>
    /// 다음 스폰 지점. <b>매번 무작위로 고르지 않는다.</b>
    ///
    /// 무작위는 중복 추출이라 16곳이 있어도 16마리를 내보내면 평균 10곳쯤만 쓰고
    /// 어떤 지점은 서너 번 겹친다 — 한쪽에서 뭉텅이로 쏟아지고 반대쪽은 조용해진다.
    /// 그래서 <b>순번을 섞어놓고 한 바퀴를 다 돈 뒤에 다시 섞는다.</b>
    /// 모든 지점이 정확히 한 번씩 쓰이면서도 순서는 매번 달라진다.
    /// </summary>
    Vector3 PickPoint()
    {
        return PickSurroundRingPoint(Random.Range(0f, Mathf.PI * 2f));
    }

    /// <summary>순번을 새로 섞는다(피셔-예이츠).</summary>
    void ShufflePoints()
    {
        if (pointOrder == null || pointOrder.Length != spawnPoints.Length)
            pointOrder = new int[spawnPoints.Length];

        for (int i = 0; i < pointOrder.Length; i++) pointOrder[i] = i;

        for (int i = pointOrder.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);

            (pointOrder[i], pointOrder[j]) = (pointOrder[j], pointOrder[i]);
        }

        pointCursor = 0;
    }

    /// <summary>
    /// 직계 자식만 모은다. GetComponentInChildren 은 재귀라서
    /// Point 밑에 스프라이트를 하나만 넣어도 그것까지 스폰 지점이 된다.
    /// </summary>
    void CollectPoints()
    {
        spawnPoints = new Transform[transform.childCount];

        for (int i = 0; i < transform.childCount; i++)
            spawnPoints[i] = transform.GetChild(i);

        if (spawnPoints.Length == 0)
            Debug.LogWarning("[Spawner] 스폰 지점이 없다. 적이 스포너 자리에서 나온다.", this);
    }
}
