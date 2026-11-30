using UnityEngine;

/// <summary>
/// 런 중 킬 스트릭, 오버클럭 티어, 저스트 회피 오버드라이브, 크리티컬 통계를 관리한다.
///
/// <b>어디에 붙나</b> — <see cref="RunDirector"/> 가 시작할 때 <see cref="Ensure"/> 로 자동 부착한다.
/// 씬을 수정하지 않으며, <see cref="RunLifecycle.ResetStatics"/> 에서 런 사이 상태를 비운다.
/// </summary>
public class CombatMomentum : MonoBehaviour
{
    public const float BaseCritChance = 0.06f;
    public const float EvadeDuration = 1.8f;

    const float SurgeCooldown = 15f;
    const int SurgeMilestoneStep = 60;
    const float SurgeEnemyRadius = 6.5f;
    const float SurgeBulletRadius = 7.5f;
    const float SurgeExpRadius = 14f;

    static CombatMomentum current;

    public static CombatMomentum Current => current;

    public static float CharacterCritBonus { get; set; }
    public static int Streak { get; private set; }
    public static int BestStreak { get; private set; }
    public static int PerfectDodges { get; private set; }
    public static int CritCount { get; private set; }

    public static int Tier { get; private set; }
    public static float EvadeBuffRemain { get; private set; }
    public static bool IsEvadeActive => EvadeBuffRemain > 0f;

    static float streakRemain;
    static float streakDuration = 3.2f;
    static float lastHitComboAt = -10f;
    static float lastSurgeTime = -100f;
    static int nextSurgeMilestone = SurgeMilestoneStep;

    static int appliedTier = -1;
    static bool appliedEvade;

    public static float DecayRemain => Streak > 0 ? Mathf.Max(0f, streakRemain) : 0f;

    public static float LastHitPunchTime { get; private set; }

    public static float DecayRatio
        => Streak > 0 && streakDuration > 0f ? Mathf.Clamp01(streakRemain / streakDuration) : 0f;

    static float ComputeDecayDuration(int streak)
        => streak >= 140 ? 2.1f : streak >= 75 ? 2.4f : streak >= 35 ? 2.8f : 3.2f;

    public static string TierName => Tier switch
    {
        1 => "HOT CACHE",
        2 => "JIT COMPILED",
        3 => "OVERCLOCKED",
        4 => "MAX CLOCK",
        _ => "IDLE"
    };

    public static Color TierColor => Tier switch
    {
        1 => TerminalUi.TerminalCyan,  // #4DD0E1
        2 => TerminalUi.NeonGreen,     // #3EFF5C
        3 => TerminalUi.RansomGold,    // #FFE14D
        4 => TerminalUi.BashMagenta,   // #FF3DDC
        _ => new Color(0.784f, 0.827f, 0.878f)
    };

    public static float TierCritBonus => Tier switch
    {
        1 => 0.04f,
        2 => 0.08f,
        3 => 0.13f,
        4 => 0.18f,
        _ => 0f
    };

    public static float TierHasteBonus => Tier switch
    {
        1 => 0.05f,
        2 => 0.10f,
        3 => 0.16f,
        4 => 0.22f,
        _ => 0f
    };

    public static float TierSpeedBonus => Tier switch
    {
        1 => 0.04f,
        2 => 0.07f,
        3 => 0.10f,
        4 => 0.12f,
        _ => 0f
    };

    public static float TierDamageBonus => Tier switch
    {
        3 => 0.08f,
        4 => 0.14f,
        _ => 0f
    };

    public static float CritChance
    {
        get
        {
            float raw = BaseCritChance + CharacterCritBonus + TierCritBonus + HardwareBonus.CritChanceBonus
                      + KernelOverdrive.BonusCritChance + AugmentSynergy.BonusCritChance
                      + KernelPatches.BonusCritChance + RunDifficulty.BonusCritChance
                      + (IsEvadeActive ? 0.35f : 0f);
            float cap = (IsEvadeActive || KernelOverdrive.IsActive) ? 0.85f : 0.75f;
            return Mathf.Clamp(raw, 0f, cap);
        }
    }

    public static float CritMultiplier => Tier >= 3 ? 1.65f : 1.50f;

    public static float DamageMultiplier => 1f + TierDamageBonus;

    public static float MoveSpeedMultiplier
        => 1f + TierSpeedBonus + (IsEvadeActive ? 0.12f : 0f);

    public static float HasteBonus
        => TierHasteBonus + (IsEvadeActive ? 0.15f : 0f);

    public static event System.Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void OnSubsystemReset()
    {
        current = null;
        ResetStatics();
    }

    public static void ResetStatics()
    {
        CharacterCritBonus = 0f;
        Streak = 0;
        BestStreak = 0;
        PerfectDodges = 0;
        CritCount = 0;
        Tier = 0;
        EvadeBuffRemain = 0f;
        streakRemain = 0f;
        streakDuration = 3.2f;
        lastHitComboAt = -10f;
        LastHitPunchTime = 0f;
        lastSurgeTime = -100f;
        nextSurgeMilestone = SurgeMilestoneStep;
        appliedTier = -1;
        appliedEvade = false;
        Changed = null;
    }

    public static void Ensure(Component host)
    {
        if (current != null) return;
        if (host == null) return;

        if (!host.TryGetComponent(out CombatMomentum momentum))
            momentum = host.gameObject.AddComponent<CombatMomentum>();

        current = momentum;
    }

    void Awake()
    {
        current = this;
        appliedTier = -1;
        appliedEvade = false;
    }

    void OnDestroy()
    {
        if (PlayerStats.Current != null)
            PlayerStats.Current.Remove(this);

        if (current == this) current = null;
    }

    void Update()
    {
        if (!RunDirector.IsPlaying) return;

        float dt = Time.deltaTime;
        bool changed = false;

        if (EvadeBuffRemain > 0f)
        {
            EvadeBuffRemain = Mathf.Max(0f, EvadeBuffRemain - dt);
            if (EvadeBuffRemain <= 0f) changed = true;
        }

        if (Streak > 0)
        {
            streakRemain -= dt;
            if (streakRemain <= 0f)
            {
                Streak = 0;
                streakRemain = 0f;
                Tier = 0;
                nextSurgeMilestone = SurgeMilestoneStep;
                changed = true;
            }
        }

        if (changed)
        {
            SyncPlayerStats();
            Changed?.Invoke();
        }
    }

    public static void RecordCrit() => CritCount++;

    public static void OnEnemyHit(bool isCritical)
    {
        if (!RunDirector.IsPlaying) return;

        float now = Time.time;
        if (now - lastHitComboAt < 0.16f)
        {
            if (Streak > 0)
                streakRemain = Mathf.Max(streakRemain, streakDuration * 0.85f);
            return;
        }

        lastHitComboAt = now;
        Streak += isCritical ? 2 : 1;
        if (Streak > BestStreak) BestStreak = Streak;
        RunAchievements.NotifyStreak(Streak);

        streakDuration = ComputeDecayDuration(Streak);
        streakRemain = streakDuration;
        LastHitPunchTime = Time.unscaledTime;

        int oldTier = Tier;
        Tier = ComputeTier(Streak);
        if (Tier > oldTier) OnTierUp(Tier);

        if (Streak >= nextSurgeMilestone)
        {
            while (nextSurgeMilestone <= Streak) nextSurgeMilestone += SurgeMilestoneStep;
            if (RunDirector.RunTime - lastSurgeTime >= SurgeCooldown)
            {
                lastSurgeTime = RunDirector.RunTime;
                TriggerOverclockSurge();
            }
        }

        SyncPlayerStatsStatic();
        Changed?.Invoke();
    }

    public static void OnEnemyKilled(Vector2 pos, EnemyData.Rank rank)
    {
        if (!RunDirector.IsPlaying) return;

        int gain = rank switch
        {
            EnemyData.Rank.Elite => 6,
            EnemyData.Rank.Boss => 25,
            _ => 2
        };

        Streak += gain;
        if (Streak > BestStreak) BestStreak = Streak;
        RunAchievements.NotifyStreak(Streak);

        streakDuration = ComputeDecayDuration(Streak);
        streakRemain = streakDuration;
        LastHitPunchTime = Time.unscaledTime;

        int oldTier = Tier;
        Tier = ComputeTier(Streak);

        if (Tier > oldTier)
        {
            OnTierUp(Tier);
        }

        if (Streak >= nextSurgeMilestone)
        {
            while (nextSurgeMilestone <= Streak) nextSurgeMilestone += SurgeMilestoneStep;
            if (RunDirector.RunTime - lastSurgeTime >= SurgeCooldown)
            {
                lastSurgeTime = RunDirector.RunTime;
                TriggerOverclockSurge();
            }
        }

        SyncPlayerStatsStatic();
        Changed?.Invoke();
    }

    public static void TriggerEvade(Vector2 pos)
    {
        if (!RunDirector.IsPlaying) return;

        PerfectDodges++;
        EvadeBuffRemain = EvadeDuration;
        RunAchievements.NotifyEvade(PerfectDodges);

        Streak += 3;
        if (Streak > BestStreak) BestStreak = Streak;
        RunAchievements.NotifyStreak(Streak);

        streakDuration = ComputeDecayDuration(Streak);
        streakRemain = streakDuration;

        int oldTier = Tier;
        Tier = ComputeTier(Streak);
        if (Tier > oldTier) OnTierUp(Tier);

        SyncPlayerStatsStatic();
        Changed?.Invoke();
    }

    public static void AddBonusStreak(int amount)
    {
        if (amount <= 0 || !RunDirector.IsPlaying) return;

        Streak += amount;
        if (Streak > BestStreak) BestStreak = Streak;
        RunAchievements.NotifyStreak(Streak);

        streakDuration = ComputeDecayDuration(Streak);
        streakRemain = streakDuration;

        int oldTier = Tier;
        Tier = ComputeTier(Streak);
        if (Tier > oldTier) OnTierUp(Tier);

        SyncPlayerStatsStatic();
        Changed?.Invoke();
    }

    public static void OnPlayerDamaged()
    {
        if (Streak <= 0) return;

        Streak = Mathf.FloorToInt(Streak * 0.65f);
        Tier = ComputeTier(Streak);

        if (Streak <= 0)
        {
            streakRemain = 0f;
            nextSurgeMilestone = SurgeMilestoneStep;
        }

        SyncPlayerStatsStatic();
        Changed?.Invoke();
    }

    static int ComputeTier(int streak)
    {
        if (streak >= 140) return 4;
        if (streak >= 75) return 3;
        if (streak >= 35) return 2;
        if (streak >= 12) return 1;
        return 0;
    }

    static void OnTierUp(int newTier)
    {
        SynthSfx.PlayOverclockUp(newTier);
        CameraJuice.ZoomPunch(-0.18f, 0.18f);

        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player != null)
        {
            CombatVfx.SpawnRing(player.transform.position, 0.4f, 3.6f, 0.28f, TierColor);
            CombatVfx.ShowCallout((Vector2)player.transform.position + Vector2.up * 1.1f, TierName + "!", TierColor, 5.4f, 0.85f);
        }

        if (LogManager.Instance != null)
            LogManager.Instance.System($"CLOCK UP -> {TierName} (x{Streak})");
    }

    static void TriggerOverclockSurge()
    {
        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) return;

        Vector2 center = player.transform.position;

        // 1) 반경 내 비보스 적 밀어내기 + 경량 충격 피해
        int enemyMask = LayerMask.GetMask("Enemy");
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, SurgeEnemyRadius, enemyMask);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];
            if (col == null) continue;
            if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || e.IsStationary) continue;

            Vector2 away = (Vector2)e.transform.position - center;
            if (away.sqrMagnitude < 0.0001f) away = Random.insideUnitCircle.normalized;
            e.Displace(away.normalized * 3.2f, 0.28f);

            if (e.AcceptsDamage)
                e.TakeDamage(Mathf.Max(4f, e.MaxHealth * 0.10f));
        }

        // 2) 주변 적 투사체 소거
        SemicolonProjectile[] semiBullets = Object.FindObjectsByType<SemicolonProjectile>();
        for (int i = 0; i < semiBullets.Length; i++)
        {
            SemicolonProjectile b = semiBullets[i];
            if (b == null || !b.gameObject.activeInHierarchy) continue;
            if (((Vector2)b.transform.position - center).sqrMagnitude <= SurgeBulletRadius * SurgeBulletRadius)
                PooledSpawner.Despawn(b.gameObject);
        }

        RansomwareBullet[] bossBullets = Object.FindObjectsByType<RansomwareBullet>();
        for (int i = 0; i < bossBullets.Length; i++)
        {
            RansomwareBullet b = bossBullets[i];
            if (b == null) continue;
            if (((Vector2)b.transform.position - center).sqrMagnitude <= SurgeBulletRadius * SurgeBulletRadius)
                Object.Destroy(b.gameObject);
        }

        // 3) 주변 경험치 오브 흡입
        ExpMove[] orbs = Object.FindObjectsByType<ExpMove>();
        for (int i = 0; i < orbs.Length; i++)
        {
            ExpMove orb = orbs[i];
            if (orb == null || !orb.gameObject.activeInHierarchy) continue;
            if (((Vector2)orb.transform.position - center).sqrMagnitude <= SurgeExpRadius * SurgeExpRadius)
                orb.ForcePull();
        }

        // 4) 시청각 연출
        TimeControl.PulseHitStop(0.045f);
        CameraJuice.Shake(0.42f, 0.25f);
        CameraJuice.ZoomPunch(-0.4f, 0.24f);
        CombatVfx.SpawnRing(center, 0.5f, SurgeEnemyRadius, 0.36f, TierColor, 60);
        CombatVfx.ShowCallout(center + Vector2.up * 1.3f, "OVERCLOCK SURGE!", TierColor, 6.4f, 1.0f);
        ScreenFeedbackOverlay.FlashAccent(TierColor, 0.38f, 0.26f);
        SynthSfx.PlayOverclockSurge();

        if (LogManager.Instance != null)
            LogManager.Instance.System($"OVERCLOCK SURGE! ({Streak} streak)");
    }

    static void SyncPlayerStatsStatic()
    {
        if (current != null) current.SyncPlayerStats();
    }

    void SyncPlayerStats()
    {
        bool evade = IsEvadeActive;
        if (appliedTier == Tier && appliedEvade == evade) return;

        appliedTier = Tier;
        appliedEvade = evade;

        if (PlayerStats.Current == null) return;

        PlayerStats.Current.Remove(this);
        float haste = HasteBonus;
        if (haste > 0f)
            PlayerStats.Current.Add(new StatModifier(StatKind.Cooldown, this, percent: haste));
    }
}
