using UnityEngine;

/// <summary>
/// Overheat (V2 Thermal Bomb).
/// Chases the player; when within fuseRadius, starts a 3s countdown, chases faster toward the player,
/// attaches on contact (within attachRadius), pulses WarningRing to blastRadius, then explodes and retires.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class OverheatBomb : MonoBehaviour
{
    [Header("Fuse & Blast")]
    [Min(0.2f)] public float fuseRadius = 4.5f;
    [Min(0.2f)] public float fuseDuration = 2.0f;
    [Min(0.5f)] public float blastRadius = 5.4f;
    [Min(1f)] public float blastDamage = 28f;

    [Header("Fuse Chase & Attach")]
    [Min(0.5f)] public float fuseChaseSpeedMultiplier = 1.28f;
    [Min(0.5f)] public float fuseChaseSpeed = 9.2f;
    [Min(0.1f)] public float attachRadius = 0.9f;

    [Header("Visuals")]
    public Sprite[] walkFrames;
    public Sprite fuseSprite;
    public SpriteRenderer warningRing;
    [Min(0.05f)] public float frameInterval = 0.25f;

    [Header("FX (Optional)")]
    [Fx("Explode", "Self")] public FxGroup explodeFx = new();

    [Header("Audio")]
    [SerializeField] AudioClip[] beepClips;
    [SerializeField] AudioClip blastClip;

    Enemy enemy;
    SpriteRenderer spriter;
    Color baseColor = Color.white;
    Color ringBaseColor = new(1f, 0.882f, 0.302f, 0.75f);
    Vector3 baseScale = Vector3.one;

    static readonly Color RingGold = new(1f, 0.882f, 0.302f, 1f);    // #FFE14D
    static readonly Color RingOrange = new(1f, 0.561f, 0.122f, 1f);  // #FF8F1F
    static readonly Color RingWhite = Color.white;                   // #FFFFFF
    static readonly Color BlastRed = new(1f, 0.294f, 0.239f, 1f);    // #FF4B3D

    bool fusing;
    bool attached;
    bool latchedInvuln;
    bool earlyDashWarned;
    bool windowCued;
    Vector2 attachOffset;
    float detachCooldown;
    float fuseTimer;
    float beepTimer;
    float frameTimer;
    int frameIndex;

    Rigidbody2D cachedTarget;
    Player cachedPlayer;
    PlayerHealth cachedHealth;

    const float AttachOffsetDistance = 0.45f;
    const float PrecisionWindowSeconds = 0.18f;
    const float LungeWindowSeconds = 0.45f;
    static readonly Color PrecisionCyan = new(0.35f, 0.98f, 1f, 1f);

    void Awake()
    {
        enemy = GetComponent<Enemy>();
        spriter = GetComponent<SpriteRenderer>();
        if (spriter != null) baseColor = spriter.color;
        baseScale = transform.localScale;

        if (warningRing != null)
        {
            ringBaseColor = warningRing.color;
            warningRing.gameObject.SetActive(false);
        }
    }

    void OnEnable()
    {
        ResetState();
    }

    void OnDisable()
    {
        ResetState();
    }

    void SetLatchedInvuln(bool on)
    {
        if (on)
        {
            if (latchedInvuln || enemy == null) return;
            latchedInvuln = true;
            enemy.PushInvulnerable();
            enemy.Invulnerable = true;
        }
        else
        {
            if (!latchedInvuln) return;
            latchedInvuln = false;
            if (enemy != null)
            {
                enemy.PopInvulnerable();
                enemy.Invulnerable = false;
            }
        }
    }

    void ResetState()
    {
        SetLatchedInvuln(false);
        fusing = false;
        attached = false;
        earlyDashWarned = false;
        windowCued = false;
        attachOffset = Vector2.zero;
        detachCooldown = 0f;
        fuseTimer = 0f;
        beepTimer = 0f;
        frameTimer = 0f;
        frameIndex = 0;
        cachedTarget = null;
        cachedPlayer = null;
        cachedHealth = null;

        if (enemy != null) enemy.movementLocked = false;
        transform.localScale = baseScale;

        if (spriter != null)
        {
            spriter.color = baseColor;
            if (walkFrames != null && walkFrames.Length > 0)
                spriter.sprite = walkFrames[0];
        }

        if (warningRing != null)
        {
            warningRing.color = ringBaseColor;
            warningRing.transform.localScale = Vector3.one;
            warningRing.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (enemy == null || !enemy.IsAlive)
        {
            if (warningRing != null && warningRing.gameObject.activeSelf)
                warningRing.gameObject.SetActive(false);
            return;
        }

        if (!fusing)
        {
            TickWalkAnimation();

            if (enemy.target != null)
            {
                float distSq = ((Vector2)enemy.target.transform.position - (Vector2)transform.position).sqrMagnitude;
                if (distSq <= fuseRadius * fuseRadius)
                    BeginFuse();
            }
            return;
        }

        TickFuse();
    }

    void LateUpdate()
    {
        if (!fusing || !attached || enemy == null || !enemy.IsAlive || enemy.target == null)
            return;

        Vector2 playerPos = enemy.target.transform.position;
        transform.position = playerPos + attachOffset;
    }

    void TickWalkAnimation()
    {
        if (spriter == null || walkFrames == null || walkFrames.Length <= 1) return;

        frameTimer += Time.deltaTime;
        if (frameTimer < frameInterval) return;

        frameTimer -= frameInterval;
        frameIndex = (frameIndex + 1) % walkFrames.Length;
        spriter.sprite = walkFrames[frameIndex];
    }

    void BeginFuse()
    {
        fusing = true;
        attached = false;
        earlyDashWarned = false;
        windowCued = false;
        attachOffset = Vector2.zero;
        fuseTimer = 0f;
        beepTimer = 0f;
        enemy.movementLocked = true;

        SfxPlayer.PlayAny(beepClips, 0.7f, 0.08f, SfxTier.Hazard);

        if (fuseSprite != null && spriter != null)
            spriter.sprite = fuseSprite;

        if (warningRing != null)
        {
            warningRing.gameObject.SetActive(true);
            UpdateRingTransform(0f);
        }
    }

    float GetChaseSpeed()
    {
        if (enemy.target != cachedTarget)
        {
            cachedTarget = enemy.target;
            cachedPlayer = cachedTarget != null ? cachedTarget.GetComponent<Player>() : null;
            cachedHealth = cachedTarget != null ? cachedTarget.GetComponent<PlayerHealth>() : null;
        }

        if (cachedPlayer != null && cachedPlayer.CurrentSpeed > 0f)
            return cachedPlayer.CurrentSpeed * fuseChaseSpeedMultiplier;

        return fuseChaseSpeed;
    }

    void TickFuse()
    {
        fuseTimer += Time.deltaTime;
        float t = Mathf.Clamp01(fuseTimer / Mathf.Max(0.01f, fuseDuration));

        beepTimer += Time.deltaTime;
        float beepInterval = Mathf.Lerp(0.55f, 0.16f, t);
        if (beepTimer >= beepInterval)
        {
            beepTimer = 0f;
            SfxPlayer.PlayAny(beepClips, 0.7f, 0.08f, SfxTier.Hazard);
        }

        float remain = Mathf.Max(0f, fuseDuration - fuseTimer);
        bool inPrecisionWindow = remain <= PrecisionWindowSeconds;

        if (inPrecisionWindow && !windowCued)
        {
            windowCued = true;
            SfxPlayer.PlayAny(beepClips, 0.95f, 0.04f, SfxTier.Priority);
            CombatVfx.ShowCallout((Vector2)transform.position + Vector2.up * 0.9f, "NOW! [Shift]", PrecisionCyan, 5.2f, 0.42f);
        }

        if (detachCooldown > 0f)
            detachCooldown = Mathf.Max(0f, detachCooldown - Time.deltaTime);

        Player p = cachedPlayer != null ? cachedPlayer : (GameManager.instance != null ? GameManager.instance.player : null);
        PlayerHealth ph = cachedHealth != null ? cachedHealth : (p != null ? p.GetComponent<PlayerHealth>() : null);
        if (p != null && !p.IsDashing) earlyDashWarned = false;

        if (attached && p != null && p.IsDashing)
        {
            if (inPrecisionWindow && ph != null && ph.IsFreshDashWindow(0.12f))
            {
                // 마지막 0.18초 창 안에서 새로 누른 정밀 대시만 떼어낼 수 있다
                attached = false;
                SetLatchedInvuln(false);
                detachCooldown = 1.2f;
                Vector2 away = ((Vector2)transform.position - (Vector2)p.transform.position);
                if (away.sqrMagnitude < 0.0001f) away = Random.insideUnitCircle.normalized;
                transform.position = (Vector2)p.transform.position + away.normalized * 2.2f;

                ph.TryTriggerPerfectDodge(transform.position, isProjectileOrHazard: true);

                CombatVfx.SpawnRing(transform.position, 0.3f, 2.4f, 0.24f, PrecisionCyan, 58);
                CombatVfx.ShowCallout((Vector2)transform.position + Vector2.up * 0.8f, "JUST DETACH!", PrecisionCyan, 5.2f, 0.75f);
            }
            else if (!earlyDashWarned)
            {
                // 성급한 대시·이미 돌던 대시로는 절대 떨어지지 않고 그대로 붙어서 따라간다
                earlyDashWarned = true;
                SfxPlayer.PlayAny(beepClips, 0.85f, 0.05f, SfxTier.Hazard);
                CombatVfx.ShowCallout((Vector2)transform.position + Vector2.up * 0.9f, "STUCK!", BlastRed, 5.0f, 0.6f);
            }
        }

        if (!attached && detachCooldown <= 0f && enemy.target != null)
        {
            Vector2 playerPos = enemy.target.transform.position;
            Vector2 pos = transform.position;
            float distSq = (pos - playerPos).sqrMagnitude;

            if (distSq <= attachRadius * attachRadius)
            {
                attached = true;
                SetLatchedInvuln(true);
                Vector2 diff = pos - playerPos;
                attachOffset = diff.sqrMagnitude > 0.0001f
                    ? diff.normalized * AttachOffsetDistance
                    : Vector2.right * AttachOffsetDistance;
                transform.position = playerPos + attachOffset;
                CombatVfx.SpawnRing(transform.position, 0.25f, 1.8f, 0.22f, BlastRed, 56);
                CombatVfx.ShowCallout((Vector2)transform.position + Vector2.up * 0.9f, "LOCKED! [Shift]", BlastRed, 5.2f, 0.65f);
            }
            else
            {
                float lungeMult = remain <= LungeWindowSeconds ? 1.85f : 1f;
                transform.position = Vector2.MoveTowards(pos, playerPos, GetChaseSpeed() * lungeMult * Time.deltaTime);
            }
        }

        // Flash faster as detonation approaches.
        float freq = Mathf.Lerp(5f, 22f, t);
        float pulse = 0.5f + 0.5f * Mathf.Sin(fuseTimer * freq * Mathf.PI * 2f);

        if (spriter != null)
            spriter.color = inPrecisionWindow
                ? Color.Lerp(PrecisionCyan, RingWhite, pulse)
                : attached
                    ? Color.Lerp(BlastRed, RingGold, pulse * 0.75f)
                    : Color.Lerp(baseColor, RingWhite, pulse * (0.35f + 0.65f * t));

        // Pulse bomb body scale faster as detonation nears.
        float bodyPulse = Mathf.Lerp(1f, inPrecisionWindow ? 1.28f : 1.18f, pulse * (0.4f + 0.6f * t));
        transform.localScale = baseScale * bodyPulse;

        if (warningRing != null)
        {
            UpdateRingTransform(t, pulse);
            Color rc = inPrecisionWindow
                ? PrecisionCyan
                : (t < 0.5f
                    ? Color.Lerp(RingGold, RingOrange, t * 2f)
                    : Color.Lerp(RingOrange, BlastRed, (t - 0.5f) * 2f));
            rc.a = inPrecisionWindow ? 0.98f : Mathf.Lerp(0.5f, 0.95f, pulse);
            warningRing.color = rc;
        }

        if (fuseTimer >= fuseDuration)
            Explode();
    }

    void UpdateRingTransform(float t, float pulse = 0f)
    {
        // Overheat_ring.png is 384x384 at 192 PPU -> 2x2 world units (radius = 1.0 unit at localScale 1).
        float parentScale = Mathf.Max(0.01f, Mathf.Abs(transform.localScale.x));
        float expand = Mathf.Lerp(0.5f, 1f, t) * (1f + 0.05f * pulse);
        float targetLocalScale = (blastRadius / parentScale) * expand;
        warningRing.transform.localScale = new Vector3(targetLocalScale, targetLocalScale, 1f);
    }

    void Explode()
    {
        Vector2 center = transform.position;

        if (enemy.target != null)
        {
            float distSq = (enemy.target.position - center).sqrMagnitude;
            if (distSq <= blastRadius * blastRadius
                && enemy.target.TryGetComponent(out PlayerHealth ph))
            {
                float dmg = Mathf.Max(blastDamage, 26f);
                if (ph.IsFreshDashWindow(0.15f))
                    ph.TryTriggerPerfectDodge(center, isProjectileOrHazard: true);
                else if (ph.AcceptsDamage)
                    ph.TakeDamage(dmg);
                else if (ph.IsDashInvulnerable)
                    ph.TakeDamageBypassingDash(dmg * 0.70f);
            }

            float shakeRange = blastRadius * 3f;
            if (distSq <= shakeRange * shakeRange)
            {
                float prox = 1f - Mathf.Clamp01(Mathf.Sqrt(distSq) / shakeRange);
                CameraJuice.Shake(0.12f + 0.24f * prox, 0.16f);
            }
        }

        SfxPlayer.Play(blastClip, 1f, 0.05f, SfxTier.Hazard);

        explodeFx.PlayAt(center, default, blastRadius, transform);

        // Extra offset spark bursts for an unmistakable detonation.
        float burstOffset = Mathf.Min(0.8f, blastRadius * 0.2f);
        Vector2 burstDir = Random.insideUnitCircle;
        burstDir = burstDir.sqrMagnitude > 0.001f ? burstDir.normalized : Vector2.right;
        explodeFx.PlayAt(center + burstDir * burstOffset, default, blastRadius * 0.85f, transform);
        explodeFx.PlayAt(center - burstDir * burstOffset, default, blastRadius * 0.85f, transform);

        SpawnDetonationShockwave(center);
        SpawnThermalHazardZone(center);

        if (warningRing != null)
            warningRing.gameObject.SetActive(false);

        SetLatchedInvuln(false);
        enemy.Retire();
    }

    void SpawnThermalHazardZone(Vector2 center)
    {
        var go = new GameObject("ThermalHazardZone");
        go.transform.position = center;
        var zone = go.AddComponent<ThermalHazardZone>();
        zone.Init(2.8f, 3.2f, 10f, warningRing != null ? warningRing.sprite : null);
    }

    sealed class ThermalHazardZone : MonoBehaviour
    {
        float radius;
        float duration;
        float dps;
        float elapsed;
        float tickTimer;
        SpriteRenderer sr;

        public void Init(float zoneRadius, float zoneDuration, float zoneDps, Sprite ringSprite)
        {
            radius = zoneRadius;
            duration = zoneDuration;
            dps = zoneDps;

            if (ringSprite != null)
            {
                sr = gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = ringSprite;
                sr.sortingLayerName = "Effect";
                sr.sortingOrder = 18;
                sr.color = new Color(1f, 0.32f, 0.14f, 0.42f);
                transform.localScale = new Vector3(radius, radius, 1f);
            }
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= duration)
            {
                Destroy(gameObject);
                return;
            }

            if (sr != null)
            {
                float fade = 1f - Mathf.Clamp01((elapsed - (duration - 0.6f)) / 0.6f);
                float pulse = 0.72f + 0.28f * Mathf.Sin(elapsed * 14f);
                sr.color = new Color(1f, 0.34f, 0.14f, 0.42f * pulse * fade);
            }

            tickTimer -= Time.deltaTime;
            if (tickTimer > 0f) return;
            tickTimer = 0.35f;

            Player p = GameManager.instance != null ? GameManager.instance.player : null;
            if (p == null) return;
            if (((Vector2)p.transform.position - (Vector2)transform.position).sqrMagnitude <= radius * radius
                && p.TryGetComponent(out PlayerHealth ph) && ph.AcceptsDamage)
            {
                ph.TakeDamage(dps * 0.35f);
            }
        }
    }

    void SpawnDetonationShockwave(Vector2 center)
    {
        if (warningRing == null || warningRing.sprite == null)
            return;

        var go = new GameObject("OverheatShockwave");
        go.transform.position = center;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = warningRing.sprite;
        sr.sortingLayerName = "Effect";
        sr.sortingOrder = 55;
        sr.color = RingWhite;

        var fx = go.AddComponent<OverheatShockwaveFx>();
        fx.Init(sr, blastRadius * 0.6f, blastRadius * 1.35f, 0.25f);
    }

    sealed class OverheatShockwaveFx : MonoBehaviour
    {
        SpriteRenderer sr;
        float startScale;
        float endScale;
        float duration;
        float elapsed;

        public void Init(SpriteRenderer renderer, float fromScale, float toScale, float fxDuration)
        {
            sr = renderer;
            startScale = fromScale;
            endScale = toScale;
            duration = Mathf.Max(0.01f, fxDuration);
            elapsed = 0f;
            transform.localScale = new Vector3(startScale, startScale, 1f);
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            float s = Mathf.Lerp(startScale, endScale, t);
            transform.localScale = new Vector3(s, s, 1f);

            if (sr != null)
            {
                Color c = t < 0.5f
                    ? Color.Lerp(RingWhite, RingGold, t * 2f)
                    : Color.Lerp(RingGold, BlastRed, (t - 0.5f) * 2f);
                c.a = 1f - t;
                sr.color = c;
            }

            if (elapsed >= duration)
                Destroy(gameObject);
        }
    }
}
