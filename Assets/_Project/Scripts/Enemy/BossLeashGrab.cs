using System.Collections;
using UnityEngine;

/// <summary>
/// 보스전 중 플레이어가 보스에게서 너무 멀어져 화면 밖으로 벗어나면,
/// 보스가 픽셀 쇠사슬(테더)로 플레이어를 붙잡아 자기 앞으로 끌어오는 기믹.
/// 동시에 <see cref="OffscreenTarget"/> 마커를 붙여 화면 밖 보스 방향도 항상 알린다.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class BossLeashGrab : MonoBehaviour
{
    const float SpawnGrace = 2.8f;
    const float TriggerHoldSeconds = 1.3f;
    const float MaxAllowedDistance = 19.0f;
    const float TelegraphDuration = 0.40f;
    const float PullDuration = 0.34f;
    const float ArrivalGraceInvuln = 0.22f;
    const float Cooldown = 5.0f;
    const float StandoffClearance = 3.2f;

    static Material tetherMat;

    Enemy body;
    RansomwareBoss ransomware;
    Collider2D bodyCol;

    float spawnTime;
    float offscreenTimer;
    float cooldownRemain;
    bool grabbing;
    bool heldInvuln;

    GameObject tetherGo;
    LineRenderer outerLine;
    LineRenderer coreLine;
    PlayerHealth heldHealth;
    Player activePlayer;
    Coroutine routine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => tetherMat = null;

    void Awake()
    {
        body = GetComponent<Enemy>();
        ransomware = GetComponent<RansomwareBoss>();
        bodyCol = GetComponent<Collider2D>();

        if (!TryGetComponent(out OffscreenTarget marker))
        {
            marker = gameObject.AddComponent<OffscreenTarget>();
            marker.tint = new Color(1f, 0.25f, 0.45f, 1f);
            marker.showWithin = 80f;
            marker.showDistance = true;
        }
    }

    void OnEnable()
    {
        spawnTime = Time.time;
        offscreenTimer = 0f;
        cooldownRemain = 0f;
        grabbing = false;
        heldInvuln = false;
    }

    void Update()
    {
        if (!RunDirector.IsPlaying || body == null || !body.IsAlive) return;
        if (grabbing) return;
        if (Time.time - spawnTime < SpawnGrace) return;

        if (cooldownRemain > 0f)
        {
            cooldownRemain = Mathf.Max(0f, cooldownRemain - Time.deltaTime);
            return;
        }

        if (ransomware != null && ransomware.SuppressLeashGrab)
        {
            offscreenTimer = 0f;
            return;
        }

        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) return;

        if (player.TryGetComponent(out PlayerHealth ph) && ph.IsDead) return;

        if (IsBossTooFarOrOffscreen(player.transform.position))
        {
            offscreenTimer += Time.deltaTime;
            if (offscreenTimer >= TriggerHoldSeconds)
            {
                offscreenTimer = 0f;
                routine = StartCoroutine(GrabRoutine(player, ph));
            }
        }
        else
        {
            offscreenTimer = Mathf.Max(0f, offscreenTimer - Time.deltaTime * 1.5f);
        }
    }

    bool IsBossTooFarOrOffscreen(Vector2 playerPos)
    {
        Vector2 bossPos = transform.position;
        if (Vector2.Distance(playerPos, bossPos) > MaxAllowedDistance)
            return true;

        Camera cam = Camera.main;
        if (cam == null) return false;

        Vector3 vp = cam.WorldToViewportPoint(bossPos);
        if (vp.z < 0f) return true;
        return vp.x < -0.02f || vp.x > 1.02f || vp.y < -0.02f || vp.y > 1.02f;
    }

    IEnumerator GrabRoutine(Player player, PlayerHealth ph)
    {
        grabbing = true;
        activePlayer = player;
        heldHealth = ph;

        Color crimson = new(1f, 0.22f, 0.48f, 1f);
        CreateTether(crimson);

        CameraJuice.Shake(0.18f, 0.14f);
        SynthSfx.PlayLeashLock();
        CombatVfx.SpawnRing(player.transform.position, 0.35f, 2.6f, TelegraphDuration, crimson, 60);
        CombatVfx.ShowCallout((Vector2)player.transform.position + Vector2.up * 1.2f, "GRABBED!", crimson, 5.8f, 0.75f);

        if (LogManager.Instance != null)
            LogManager.Instance.Warning("BOSS TETHER -> PULLING PLAYER IN!");

        // 1) 예고: 보스 -> 플레이어로 도트 테더가 이어지며 잠금
        for (float t = 0f; t < TelegraphDuration; t += Time.deltaTime)
        {
            if (body == null || !body.IsAlive || player == null || (ph != null && ph.IsDead))
            {
                AbortGrab();
                yield break;
            }
            UpdateTetherPositions(transform.position, player.transform.position, jagged: true, crimson, 0.9f);
            yield return null;
        }

        // 2) 끌어오기: 무적 부여 후 보스 바로 앞 안전 거리로 고속 견인
        if (ph != null && !heldInvuln)
        {
            ph.PushInvulnerable();
            heldInvuln = true;
        }

        Vector2 bossPos = transform.position;
        Vector2 toPlayer = (Vector2)player.transform.position - bossPos;
        if (toPlayer.sqrMagnitude < 0.0001f) toPlayer = Vector2.down;
        float bossRadius = bodyCol != null ? Mathf.Max(1.0f, Mathf.Min(bodyCol.bounds.extents.x, bodyCol.bounds.extents.y)) : 1.5f;
        Vector2 landing = bossPos + toPlayer.normalized * (bossRadius + StandoffClearance);

        player.StartPull(landing, PullDuration);

        float sparkTimer = 0f;
        for (float t = 0f; t < PullDuration; t += Time.deltaTime)
        {
            if (body == null || !body.IsAlive || player == null || (ph != null && ph.IsDead))
            {
                AbortGrab();
                yield break;
            }

            UpdateTetherPositions(transform.position, player.transform.position, jagged: false, Color.white, 1f);
            sparkTimer -= Time.deltaTime;
            if (sparkTimer <= 0f)
            {
                sparkTimer = 0.06f;
                CombatVfx.SpawnPixelBurst(player.transform.position, crimson, 3, 4f, 0.16f, 0.15f, 60);
            }
            yield return null;
        }

        // 3) 착지 임팩트
        DestroyTether();
        Vector2 arrivalPos = player != null ? (Vector2)player.transform.position : landing;
        CameraJuice.Shake(0.32f, 0.18f);
        CameraJuice.ZoomPunch(-0.22f, 0.16f);
        CombatVfx.SpawnRing(arrivalPos, 0.4f, 3.8f, 0.28f, crimson, 60);
        CombatVfx.SpawnPixelBurst(arrivalPos, crimson, 12, 6.5f, 0.28f, 0.22f, 61);
        CombatVfx.ShowCallout(arrivalPos + Vector2.up * 1.2f, "FORCED RECONNECT!", crimson, 5.6f, 0.9f);
        SynthSfx.PlayLeashSnap();

        yield return new WaitForSeconds(ArrivalGraceInvuln);

        ReleaseInvuln();
        cooldownRemain = Cooldown;
        grabbing = false;
        routine = null;
    }

    void CreateTether(Color color)
    {
        DestroyTether();
        tetherGo = new GameObject("BossLeashTether");
        Material mat = GetLineMaterial();

        outerLine = tetherGo.AddComponent<LineRenderer>();
        outerLine.useWorldSpace = true;
        outerLine.numCapVertices = 0;
        outerLine.numCornerVertices = 0;
        outerLine.sharedMaterial = mat;
        outerLine.sortingLayerName = "Effect";
        outerLine.sortingOrder = 58;
        outerLine.startWidth = outerLine.endWidth = 0.26f;
        outerLine.startColor = outerLine.endColor = color;

        var coreGo = new GameObject("Core");
        coreGo.transform.SetParent(tetherGo.transform, false);
        coreLine = coreGo.AddComponent<LineRenderer>();
        coreLine.useWorldSpace = true;
        coreLine.numCapVertices = 0;
        coreLine.numCornerVertices = 0;
        coreLine.sharedMaterial = mat;
        coreLine.sortingLayerName = "Effect";
        coreLine.sortingOrder = 59;
        coreLine.startWidth = coreLine.endWidth = 0.10f;
        coreLine.startColor = coreLine.endColor = Color.white;
    }

    void UpdateTetherPositions(Vector2 from, Vector2 to, bool jagged, Color color, float alpha)
    {
        if (outerLine == null || coreLine == null) return;

        const int segments = 8;
        Vector2 delta = to - from;
        float dist = delta.magnitude;
        Vector2 dir = dist > 0.0001f ? delta / dist : Vector2.right;
        Vector2 perp = new(-dir.y, dir.x);

        outerLine.positionCount = segments + 1;
        coreLine.positionCount = segments + 1;

        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            Vector2 p = Vector2.Lerp(from, to, t);
            if (jagged && i > 0 && i < segments)
            {
                float jitter = Mathf.Sin(Time.time * 42f + i * 2.1f) * 0.28f;
                p += perp * jitter;
                p.x = Mathf.Round(p.x * 8f) * 0.125f;
                p.y = Mathf.Round(p.y * 8f) * 0.125f;
            }
            outerLine.SetPosition(i, p);
            coreLine.SetPosition(i, p);
        }

        Color oc = color;
        oc.a = alpha;
        outerLine.startColor = outerLine.endColor = oc;
    }

    void DestroyTether()
    {
        if (tetherGo != null) Destroy(tetherGo);
        tetherGo = null;
        outerLine = null;
        coreLine = null;
    }

    void ReleaseInvuln()
    {
        if (heldInvuln && heldHealth != null)
            heldHealth.PopInvulnerable();
        heldInvuln = false;
        heldHealth = null;
    }

    void AbortGrab()
    {
        DestroyTether();
        if (activePlayer != null && activePlayer.IsBeingPulled)
            activePlayer.CancelPull();
        ReleaseInvuln();
        grabbing = false;
        routine = null;
    }

    void OnDisable()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        AbortGrab();
    }

    void OnDestroy()
    {
        AbortGrab();
    }

    static Material GetLineMaterial()
    {
        if (tetherMat != null) return tetherMat;
        Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (s == null) s = Shader.Find("Sprites/Default");
        tetherMat = new Material(s);
        return tetherMat;
    }
}
