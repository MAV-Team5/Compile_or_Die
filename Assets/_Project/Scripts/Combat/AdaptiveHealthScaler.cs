using UnityEngine;

/// <summary>
/// 플레이어의 최근 8초 실전 DPS 와 보유 증강/시너지/하드웨어 화력을 실시간으로 측정해
/// 매 구간 스폰되는 몬스터의 체력을 동적으로 조율한다.
/// 너무 순식간에 녹지도, 지나치게 단단해지지도 않는 적정 TTK(교전 호흡)를 유지한다.
/// </summary>
public class AdaptiveHealthScaler : MonoBehaviour
{
    const int WindowSeconds = 8;

    static AdaptiveHealthScaler current;
    static readonly float[] buckets = new float[WindowSeconds];
    static readonly bool[] activeBuckets = new bool[WindowSeconds];
    static int lastBucketSecond = -1;

    public static float CurrentDps { get; private set; }
    public static float CurrentMultiplier { get; private set; } = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void OnSubsystemReset()
    {
        current = null;
        ResetStatics();
    }

    public static void ResetStatics()
    {
        for (int i = 0; i < WindowSeconds; i++)
        {
            buckets[i] = 0f;
            activeBuckets[i] = false;
        }
        lastBucketSecond = -1;
        CurrentDps = 0f;
        CurrentMultiplier = 1f;
    }

    public static void Ensure(Component host)
    {
        if (current != null || host == null) return;
        if (!host.TryGetComponent(out AdaptiveHealthScaler scaler))
            scaler = host.gameObject.AddComponent<AdaptiveHealthScaler>();
        current = scaler;
    }

    void Awake() => current = this;

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    public static void RecordDamage(float amount)
    {
        if (amount <= 0f || !RunDirector.IsPlaying) return;

        int sec = Mathf.FloorToInt(RunDirector.RunTime);
        AdvanceBuckets(sec);

        int slot = sec % WindowSeconds;
        buckets[slot] += amount;
        activeBuckets[slot] = true;
    }

    static void AdvanceBuckets(int sec)
    {
        if (sec < 0) return;
        if (lastBucketSecond < 0)
        {
            lastBucketSecond = sec;
            return;
        }
        if (sec <= lastBucketSecond) return;

        int steps = Mathf.Min(WindowSeconds, sec - lastBucketSecond);
        for (int i = 1; i <= steps; i++)
        {
            int idx = (lastBucketSecond + i) % WindowSeconds;
            buckets[idx] = 0f;
            activeBuckets[idx] = false;
        }
        lastBucketSecond = sec;
    }

    void Update()
    {
        if (!RunDirector.IsPlaying) return;

        float t = RunDirector.RunTime;
        int sec = Mathf.FloorToInt(t);
        AdvanceBuckets(sec);

        float sum = 0f;
        int activeSecs = 0;
        for (int i = 0; i < WindowSeconds; i++)
        {
            sum += buckets[i];
            if (activeBuckets[i]) activeSecs++;
        }

        CurrentDps = sum / Mathf.Max(3.0f, activeSecs);

        // 구간별 기대 DPS 커브 (0초: 14 -> 60초: 50 -> 120초: 119 -> 180초: 221)
        float expectedDps = 14f + 0.32f * t + 0.0046f * t * t;
        float dpsRatio = expectedDps > 0f ? CurrentDps / expectedDps : 1f;

        // 빌드 파워 기반 기준선 (보유 증강 총 레벨 + 시너지 + 하드웨어)
        int totalLevels = 0;
        if (AugmentManager.Current != null)
        {
            foreach (AugmentRunner r in AugmentManager.Current.Runners)
                if (r?.Instance != null) totalLevels += r.Instance.Level;
        }
        float expectedLevels = 1f + t / 14f;
        float buildPower = ((totalLevels + AugmentSynergy.ActiveCount * 2.2f) / Mathf.Max(1f, expectedLevels))
                         * HardwareBonus.DamageMultiplier;
        float buildRatio = Mathf.Clamp(buildPower, 0.55f, 4.5f);

        float blend = Mathf.Clamp01(activeSecs / 5f);
        float effectiveRatio = Mathf.Lerp(buildRatio, dpsRatio, blend);

        // 0.72 지수 완화로 강할수록 체력이 따라오되, 플레이어 성장 체감은 반드시 남긴다
        float targetMult = Mathf.Clamp(Mathf.Pow(Mathf.Clamp(effectiveRatio, 0.35f, 12f), 0.72f), 0.72f, 6.0f);
        CurrentMultiplier = Mathf.MoveTowards(CurrentMultiplier, targetMult, Time.deltaTime * 0.35f);
    }

    public static float MultiplierFor(EnemyData.Rank rank) => rank switch
    {
        EnemyData.Rank.Boss => Mathf.Clamp(CurrentMultiplier, 1.0f, 3.0f),
        EnemyData.Rank.Elite => Mathf.Clamp(CurrentMultiplier * 1.12f, 0.85f, 6.5f),
        _ => CurrentMultiplier
    };
}
