using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 캐릭터별 고유 액티브 필살기 (<c>Space</c>).
/// - BASH (1): <c>sudo kill -9</c> — 광역 충격파 + 4초 ROOT ACCESS (공속·치명타·이속 폭주)
/// - Zsh (2): <c>zsh --warp</c> — 3.5초 적 시간 슬로우 + 대시 쿨타임 0 + 대시 시 도트 번개 연쇄
/// - CMD (3): <c>format C: /f</c> — 2.6초 방화벽 돔(완전 무적 + 피해 흡수) 후 반사 대폭발
/// </summary>
public class KernelOverdrive : MonoBehaviour
{
    public const float ActiveDuration = 4.0f;

    const float ShockwaveRadius = 10f;
    const float BulletClearRadius = 12f;
    const float ExpPullRadius = 16f;
    const float PulseRingInterval = 0.55f;

    static KernelOverdrive current;
    public static KernelOverdrive Current => current;

    public static float ChargeRateMultiplier { get; set; } = 1f;
    public static float Charge { get; private set; }
    public static float ActiveRemain { get; private set; }
    public static int Activations { get; private set; }

    public static bool IsReady => Charge >= 1f && !IsActive;
    public static bool IsActive => ActiveRemain > 0f;

    public static int ActiveCharacterId
    {
        get
        {
            if (GameManager.instance != null && GameManager.instance.player != null &&
                GameManager.instance.player.TryGetComponent(out PlayerSetup setup) &&
                setup.Character != null)
            {
                return setup.Character.characterId;
            }
            return CharacterContext.Selected != null ? CharacterContext.Selected.characterId : 1;
        }
    }

    public static string UltName => ActiveCharacterId switch
    {
        2 => "zsh --warp",
        3 => "format C: /f",
        _ => "sudo kill -9"
    };

    public static string ActiveStateLabel => ActiveCharacterId switch
    {
        2 => "WARP OVERCLOCK",
        3 => "FIREWALL DOME",
        _ => "ROOT ACCESS"
    };

    public static Color UltColor => ActiveCharacterId switch
    {
        2 => new Color(0.133f, 0.941f, 1.000f), // #22F0FF
        3 => new Color(1.000f, 0.561f, 0.122f), // #FF8F1F
        _ => TerminalUi.BashMagenta             // #FF3DDC
    };

    public static float CurrentActiveDuration => ActiveCharacterId switch
    {
        2 => 3.5f,
        3 => 2.6f,
        _ => 4.0f
    };

    public static float BonusCritChance => IsActive && ActiveCharacterId == 1 ? 0.20f : 0f;
    public static float MoveSpeedMultiplier => IsActive ? (ActiveCharacterId == 2 ? 1.24f : ActiveCharacterId == 1 ? 1.18f : 1.05f) : 1f;
    public static float DashRechargeMultiplier => IsActive ? (ActiveCharacterId == 2 ? 12f : 1.60f) : 1f;
    public static bool IsShieldDomeActive => IsActive && ActiveCharacterId == 3;

    public static float EnemySpeedMultiplier(bool isBoss)
    {
        if (!IsActive || ActiveCharacterId != 2) return 1f;
        return isBoss ? 0.65f : 0.34f;
    }

    static bool announcedReady;
    static bool appliedActive;
    static int activeCharAtCast = 1;
    static float absorbedDamage;
    static float lastAbsorbFeedbackTime = -10f;
    static float lastCritChargeTime = -10f;
    static CombatVfx.PixelDomeRunner activeDome;
    float pulseTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void OnSubsystemReset()
    {
        current = null;
        ResetStatics();
    }

    public static void ResetStatics()
    {
        ChargeRateMultiplier = 1f;
        Charge = 0f;
        ActiveRemain = 0f;
        Activations = 0;
        announcedReady = false;
        appliedActive = false;
        activeCharAtCast = 1;
        absorbedDamage = 0f;
        lastAbsorbFeedbackTime = -10f;
        lastCritChargeTime = -10f;
        activeDome = null;
    }

    public static void Ensure(Component host)
    {
        if (current != null || host == null) return;

        if (!host.TryGetComponent(out KernelOverdrive comp))
            comp = host.gameObject.AddComponent<KernelOverdrive>();

        current = comp;
    }

    void Awake()
    {
        current = this;
        appliedActive = false;
    }

    void OnDestroy()
    {
        if (PlayerStats.Current != null)
            PlayerStats.Current.Remove(this);

        if (current == this) current = null;
    }

    public static void AddCritCharge()
    {
        if (Time.unscaledTime - lastCritChargeTime < 0.15f) return;
        lastCritChargeTime = Time.unscaledTime;
        AddCharge(0.0025f);
    }

    public static void AddCharge(float amount)
    {
        if (amount <= 0f || !RunDirector.IsPlaying || IsActive) return;

        float prev = Charge;
        Charge = Mathf.Clamp01(Charge + amount * ChargeRateMultiplier);

        if (prev < 1f && Charge >= 1f && !announcedReady)
        {
            announcedReady = true;
            SynthSfx.PlayUltReady();
            EventBannerHud.Show(
                $"{UltName} READY",
                $"PRESS [SPACE] FOR {ActiveStateLabel}",
                UltColor,
                3.0f);

            if (LogManager.Instance != null)
                LogManager.Instance.System($"ULTIMATE READY -> PRESS [SPACE] ({UltName})");
        }
    }

    public static void RecordAbsorbedHit(float amount)
    {
        if (!IsShieldDomeActive || amount <= 0f) return;

        absorbedDamage += amount;
        if (activeDome != null) activeDome.Pulse();

        if (Time.unscaledTime - lastAbsorbFeedbackTime < 0.25f) return;
        lastAbsorbFeedbackTime = Time.unscaledTime;

        SynthSfx.PlayDomeBlock();
        Player p = GameManager.instance != null ? GameManager.instance.player : null;
        if (p != null)
            CombatVfx.ShowCallout((Vector2)p.transform.position + Vector2.up * 1.2f, "BLOCKED!", UltColor, 4.8f, 0.55f);
    }

    public static void OnPlayerDashed(Vector2 pos, Vector2 dir)
    {
        if (!IsActive || ActiveCharacterId != 2 || !RunDirector.IsPlaying) return;

        Color cyan = new(0.28f, 0.94f, 1f, 1f);
        CombatVfx.SpawnRing(pos, 0.35f, 3.2f, 0.22f, cyan, 58);

        int enemyMask = LayerMask.GetMask("Enemy");
        Collider2D[] hits = Physics2D.OverlapCircleAll(pos, 6.5f, enemyMask);
        int zapped = 0;

        for (int i = 0; i < hits.Length && zapped < 4; i++)
        {
            Collider2D col = hits[i];
            if (col == null) continue;
            if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || e.IsStationary || !e.AcceptsDamage) continue;

            float dmg = e.IsBoss
                ? Mathf.Clamp(e.MaxHealth * 0.025f, 20f, 65f)
                : e.IsElite
                    ? Mathf.Max(25f, e.MaxHealth * 0.12f)
                    : Mathf.Max(20f, e.MaxHealth * 0.22f);

            DamagePipeline.Process(new DamageContext(null, e, dmg, e.transform));
            CombatVfx.SpawnPixelLightning(pos, e.transform.position, cyan, 0.16f, 0.15f, 60);
            zapped++;
        }
    }

    void Update()
    {
        if (!RunDirector.IsPlaying) return;

        if (IsActive)
        {
            ActiveRemain = Mathf.Max(0f, ActiveRemain - Time.deltaTime);

            pulseTimer -= Time.deltaTime;
            if (pulseTimer <= 0f)
            {
                pulseTimer = PulseRingInterval;
                Player p = GameManager.instance != null ? GameManager.instance.player : null;
                if (p != null)
                {
                    Color col = UltColor;
                    col.a = 0.65f;
                    CombatVfx.SpawnRing(p.transform.position, 0.4f, 3.2f, 0.32f, col, 50);
                    if (activeCharAtCast == 2) p.RefillAllDashCharges();
                }
            }

            if (ActiveRemain <= 0f)
            {
                if (activeCharAtCast == 3)
                    DetonateFirewallDome();
                activeDome = null;
                SyncStats();
            }

            return;
        }

        if (TimeControl.IsFrozen || Time.timeScale <= 0f) return;

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.spaceKey.wasPressedThisFrame && IsReady)
            Activate();
    }

    public static bool TryActivateFromTutorial()
    {
        if (current == null || !IsReady) return false;
        current.Activate();
        return true;
    }

    void Activate()
    {
        Charge = 0f;
        announcedReady = false;
        activeCharAtCast = ActiveCharacterId;
        ActiveRemain = CurrentActiveDuration;
        Activations++;
        pulseTimer = activeCharAtCast == 2 ? 0.18f : PulseRingInterval;
        absorbedDamage = 0f;
        RunAchievements.NotifyOverdrive();
        KernelPatches.OnOverdriveActivated();

        SyncStats();

        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) return;

        if (player.TryGetComponent(out PlayerRebootController reboot) && reboot.IsRebooting)
            reboot.ForceClear();

        Vector2 center = player.transform.position;
        Color col = UltColor;

        if (activeCharAtCast == 2)
        {
            // Zsh: zsh --warp (즉시 대시 완충 + 적 슬로우 + 경량 전기 파동)
            player.RefillAllDashCharges();
            ClearNearbyBullets(center, BulletClearRadius * 0.7f);
            PullNearbyExp(center, ExpPullRadius);

            TimeControl.PulseHitStop(0.045f);
            CameraJuice.Shake(0.38f, 0.24f);
            CameraJuice.ZoomPunch(-0.42f, 0.24f);
            CombatVfx.SpawnRing(center, 0.5f, 7.5f, 0.35f, col, 62);
            CombatVfx.SpawnPixelBurst(center, col, 14, 7.5f, 0.30f, 0.24f, 63);
            CombatVfx.ShowCallout(center + Vector2.up * 1.4f, "zsh --warp!", col, 7.0f, 1.0f);
            ScreenFeedbackOverlay.FlashAccent(col, 0.42f, 0.30f);
            SynthSfx.PlayOverdriveZsh();

            if (LogManager.Instance != null)
                LogManager.Instance.System("$ zsh --warp // WARP OVERCLOCK (3.5s)");
            return;
        }

        if (activeCharAtCast == 3)
        {
            // CMD: format C: /f (방화벽 돔 전개 -> 종료 시 반사 대폭발)
            ClearNearbyBullets(center, BulletClearRadius * 0.85f);
            PullNearbyExp(center, ExpPullRadius);
            activeDome = CombatVfx.SpawnPixelDome(player.transform, 2.35f, ActiveRemain + 0.1f, new Color(col.r, col.g, col.b, 0.85f));

            TimeControl.PulseHitStop(0.045f);
            CameraJuice.Shake(0.32f, 0.20f);
            CameraJuice.ZoomPunch(-0.32f, 0.22f);
            CombatVfx.SpawnRing(center, 0.4f, 5.5f, 0.30f, col, 62);
            CombatVfx.ShowCallout(center + Vector2.up * 1.4f, "format C: /f", col, 6.8f, 1.0f);
            ScreenFeedbackOverlay.FlashAccent(col, 0.38f, 0.28f);
            SynthSfx.PlayOverdriveCmd();

            if (LogManager.Instance != null)
                LogManager.Instance.System("$ format C: /f // FIREWALL DOME ENGAGED (2.6s)");
            return;
        }

        // BASH: sudo kill -9 (광역 충격파 + ROOT ACCESS)
        ShockwaveBlast(center, ShockwaveRadius, 1f, col, "sudo kill -9!");
        ClearNearbyBullets(center, BulletClearRadius);
        PullNearbyExp(center, ExpPullRadius);

        if (LogManager.Instance != null)
            LogManager.Instance.System("$ sudo kill -9 --all // ROOT ACCESS (4.0s)");
    }

    void DetonateFirewallDome()
    {
        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) return;

        Vector2 center = player.transform.position;
        float bonus = Mathf.Min(120f, absorbedDamage * 1.4f);
        Color amber = new(1f, 0.62f, 0.20f, 1f);

        int enemyMask = LayerMask.GetMask("Enemy");
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, 10.5f, enemyMask);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];
            if (col == null) continue;
            if (!col.TryGetComponent(out Enemy e)) e = col.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || e.IsStationary) continue;

            if (e.TryGetComponent(out DeadlockCycle dl) && dl.IsLocked)
                dl.BreakLock();

            Vector2 away = (Vector2)e.transform.position - center;
            if (away.sqrMagnitude < 0.0001f) away = Random.insideUnitCircle.normalized;
            e.Displace(away.normalized * 5.2f, 0.38f);

            if (e.AcceptsDamage)
            {
                float dmg = e.IsBoss
                    ? Mathf.Clamp(40f + absorbedDamage * 0.9f, 40f, 180f)
                    : e.IsElite
                        ? Mathf.Min(e.MaxHealth * 0.25f, 45f + bonus)
                        : Mathf.Max(35f, e.MaxHealth * 0.45f + bonus);
                e.TakeDamage(dmg);
            }
        }

        ClearNearbyBullets(center, BulletClearRadius);

        TimeControl.PulseHitStop(0.065f);
        CameraJuice.Shake(0.60f, 0.34f);
        CameraJuice.ZoomPunch(-0.48f, 0.28f);
        CombatVfx.SpawnRing(center, 0.6f, 10.5f, 0.44f, amber, 62);
        CombatVfx.SpawnPixelBurst(center, amber, 18, 9.0f, 0.38f, 0.28f, 63);
        CombatVfx.ShowCallout(center + Vector2.up * 1.4f, "FORMAT DETONATION!", amber, 7.2f, 1.1f);
        ScreenFeedbackOverlay.FlashAccent(amber, 0.50f, 0.35f);
        SynthSfx.PlayDomeDetonate();
    }

    static void ShockwaveBlast(Vector2 center, float radius, float dmgScale, Color col, string callout)
    {
        int enemyMask = LayerMask.GetMask("Enemy");
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius, enemyMask);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D c = hits[i];
            if (c == null) continue;
            if (!c.TryGetComponent(out Enemy e)) e = c.GetComponentInParent<Enemy>();
            if (e == null || !e.IsAlive || e.IsStationary) continue;

            if (e.TryGetComponent(out DeadlockCycle dl) && dl.IsLocked)
                dl.BreakLock();

            Vector2 away = (Vector2)e.transform.position - center;
            if (away.sqrMagnitude < 0.0001f) away = Random.insideUnitCircle.normalized;
            e.Displace(away.normalized * 4.5f, 0.35f);

            if (e.AcceptsDamage)
            {
                float dmg = e.IsBoss
                    ? Mathf.Clamp(e.MaxHealth * 0.04f * dmgScale, 25f, 100f)
                    : e.IsElite
                        ? Mathf.Max(30f, e.MaxHealth * 0.15f * dmgScale)
                        : Mathf.Max(22f, e.MaxHealth * 0.30f * dmgScale);
                e.TakeDamage(dmg);
            }
        }

        TimeControl.PulseHitStop(0.06f);
        CameraJuice.Shake(0.55f, 0.32f);
        CameraJuice.ZoomPunch(-0.5f, 0.28f);
        CombatVfx.SpawnRing(center, 0.6f, radius, 0.45f, col, 62);
        CombatVfx.SpawnPixelBurst(center, col, 16, 8.2f, 0.36f, 0.26f, 63);
        CombatVfx.ShowCallout(center + Vector2.up * 1.4f, callout, col, 7.2f, 1.1f);
        ScreenFeedbackOverlay.FlashAccent(col, 0.5f, 0.35f);
        SynthSfx.PlayOverdriveBash();
    }

    static void ClearNearbyBullets(Vector2 center, float radius)
    {
        float r2 = radius * radius;
        SemicolonProjectile[] semiBullets = Object.FindObjectsByType<SemicolonProjectile>();
        for (int i = 0; i < semiBullets.Length; i++)
        {
            SemicolonProjectile b = semiBullets[i];
            if (b == null || !b.gameObject.activeInHierarchy) continue;
            if (((Vector2)b.transform.position - center).sqrMagnitude <= r2)
                PooledSpawner.Despawn(b.gameObject);
        }

        RansomwareBullet[] bossBullets = Object.FindObjectsByType<RansomwareBullet>();
        for (int i = 0; i < bossBullets.Length; i++)
        {
            RansomwareBullet b = bossBullets[i];
            if (b == null) continue;
            if (((Vector2)b.transform.position - center).sqrMagnitude <= r2)
                Object.Destroy(b.gameObject);
        }
    }

    static void PullNearbyExp(Vector2 center, float radius)
    {
        float r2 = radius * radius;
        ExpMove[] orbs = Object.FindObjectsByType<ExpMove>();
        for (int i = 0; i < orbs.Length; i++)
        {
            ExpMove orb = orbs[i];
            if (orb == null || !orb.gameObject.activeInHierarchy) continue;
            if (((Vector2)orb.transform.position - center).sqrMagnitude <= r2)
                orb.ForcePull();
        }
    }

    void SyncStats()
    {
        bool active = IsActive && activeCharAtCast == 1;
        if (appliedActive == active) return;

        appliedActive = active;
        if (PlayerStats.Current == null) return;

        PlayerStats.Current.Remove(this);
        if (active)
            PlayerStats.Current.Add(new StatModifier(StatKind.Cooldown, this, percent: 0.30f));
    }
}
