using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 랜섬웨어 보스의 기믹. <see cref="Enemy"/> 옆에 붙는 부품이다 — 이동·피격·사망·보상은 Enemy 가 그대로 맡는다.
///
/// <b>패턴</b> (2페이즈는 이름에 v2.0 이 붙고, 장판·레이저 색이 보라로 바뀌며 전부 세진다)
/// <list type="number">
/// <item><b>① FILE ENCRYPTION</b> — 자물쇠 경고 원 → 잠금 장판. 밟으면 감속 + 지속 피해.
///       1페이즈: 플레이어·보스·예측 위치 3곳 / 2페이즈: 플레이어 발밑 + 사방을 막는 4곳.</item>
/// <item><b>② KEY EXCHANGE BEAM</b> — Key Node 투척 → 노드를 잇는 30유닛 레이저가 회전. 노드를 부수면 그 줄이 꺼진다.
///       2페이즈: 십자로 두 줄, 더 빠르게.</item>
/// <item><b>③ RANSOM DEMAND</b>(2페이즈) — 5초 안에 Decrypt Key 를 먹으면 증강 복호화(그로기는 없다), 실패하면 피해·넉백·보스 무적.</item>
/// <item><b>④ CIPHER BARRAGE / CHAIN DASH</b> — 1페이즈: $·자물쇠 탄 14발 부채꼴 3연사 + 원형 탄막.
///       2페이즈: 예고선 → 고속 돌진 2~3회, 도착할 때마다 24발 원형 탄막.</item>
/// <item><b>⑤ SYSTEM LOCKDOWN</b> — 플레이어를 방화벽 우리에 가두고(밖으로 못 나감) 대시를 봉인한다.
///       2페이즈: 우리가 더 좁고 길며, 중간에 3초간 조작이 반전된다. 레이저(②·⑦)·충격파와는 동시에 나오지 않는다.</item>
/// <item><b>⑦ TRACE LASER</b> — 맵 어딘가(매번 다름)의 발사대에서 피해 없는 조준선이 플레이어를 따라가다 멈추고, 그 방향으로 레이저가 발사된다.
///       1페이즈: 한 바퀴에 한 발 / 2페이즈: 쉬지 않고 연속(우리·충격파·기절 동안만 쉰다).</item>
/// <item><b>SYSTEM CRASH</b>(2페이즈 필살기) — 시작할 때 + 35~45초마다. 안내 배너 → 보스 둘레 삼각형 꼭짓점 3곳에
///       초록 안전지대 → 카운트다운 → 세 겹 충격파. 안전지대 안이면 안 맞는다.</item>
/// </list>
/// 그로기(기절)는 초록 키 조각을 다 모았을 때만 걸린다.
///
/// <b>⑥ AUGMENT ENCRYPTION</b> — 기를 모았다가 증강을 <b>하나씩</b> 잠근다(1페이즈 한 바퀴에 1번, 2페이즈 2번·더 빨리).
/// 등장·2페이즈 전환·몸값 실패·복호화 실패 때도 하나씩 잠근다. 잠길 때마다 아이콘과 이름을 화면 가운데 크게 띄우고,
/// HUD 칸에 LOCK 이 보인다.
/// 해제: 플레이어 근처(5~9유닛)에 흩어진 <b>초록 키 조각</b>을 제한 시간 안에 모두 밟는다(1페이즈 3개/12초, 2페이즈 4개/10초).
/// 화살표가 가장 가까운 조각을 가리킨다. 성공하면 증강 전부 복구 + 보스 5초 기절(받는 피해 1.5배).
/// 키 조각은 잠금 2~3번에 한 번 나온다. 실패하면 하나 더 잠긴다. 공격으로는 못 먹는다 — 직접 가야 한다.
///
/// <b>회복 패치</b> — 보스전 동안 14~20초마다 맵에 하나 생긴다. 밟으면 최대 체력 20% 회복.
///
/// <b>페이즈 전환</b> — 1페이즈 체력을 다 깎으면 돌던 패턴을 끊고 즉시 넘어간다. 2페이즈 패턴을 다 쓰기 전에는
/// 죽기 직전 체력에서 보호막(무적)이 켜진다.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class RansomwareBoss : MonoBehaviour
{
    enum Pattern { FileEncryption, KeyExchangeBeam, RansomDemand, CipherBarrage, SystemLockdown, AugmentEncrypt, TraceLaser, Shockwave }

    // 증강 암호화는 한 번에 하나씩 잠근다. 2페이즈는 한 바퀴에 두 번 나온다(더 자주).
    // 추적 레이저는 1페이즈엔 한 바퀴에 한 번, 2페이즈엔 순서와 상관없이 쉬지 않고 돈다(LaserStorm).
    // 충격파(필살기)는 2페이즈에 긴 주기로 끼어든다 — 순서표에는 없다
    static readonly Pattern[] Phase1Order =
        { Pattern.FileEncryption, Pattern.KeyExchangeBeam, Pattern.AugmentEncrypt, Pattern.CipherBarrage,
          Pattern.TraceLaser, Pattern.SystemLockdown };
    static readonly Pattern[] Phase2Order =
        { Pattern.FileEncryption, Pattern.AugmentEncrypt, Pattern.KeyExchangeBeam, Pattern.RansomDemand,
          Pattern.AugmentEncrypt, Pattern.CipherBarrage, Pattern.SystemLockdown };

    [Header("① FILE ENCRYPTION — 암호화 장판")]
    [SerializeField] float zoneWarn = 0.9f;
    [SerializeField] float zoneRadius = 4f;
    [SerializeField] float zoneRadiusPhase2 = 4.8f;
    [SerializeField] float zoneActive = 5f;
    [Range(0.1f, 1f)] [SerializeField] float zoneSlow = 0.6f;
    [Range(0.1f, 1f)] [SerializeField] float zoneSlowPhase2 = 0.45f;
    [SerializeField] float zoneDps = 10f;
    [Tooltip("2페이즈는 장판이 5곳·더 넓어서 한 장의 피해는 오히려 낮춘다.")]
    [SerializeField] float zoneDpsPhase2 = 8f;

    [Header("② KEY EXCHANGE BEAM — 키 노드 & 회전 레이저")]
    [SerializeField] float nodeThrowTime = 0.8f;
    [Tooltip("보스 중심에서 노드까지 거리. 레이저 길이는 이 값의 두 배.")]
    [SerializeField] float nodeDistance = 26f;
    [SerializeField] float nodeHealthRatio = 0.02f;
    [SerializeField] float nodeHealthMin = 25f;
    [SerializeField] float beamDuration = 5f;
    [SerializeField] float beamSpin = 35f;
    [SerializeField] float beamSpinPhase2 = 50f;
    [SerializeField] float beamWidth = 2.4f;
    [SerializeField] float beamWidthPhase2 = 3f;
    [SerializeField] float beamDps = 30f;
    [SerializeField] float beamDpsPhase2 = 40f;

    [Header("③ RANSOM DEMAND — 2페이즈")]
    [SerializeField] float ransomTime = 5f;
    [SerializeField] Vector2 keyDistance = new(9f, 13f);
    [SerializeField] float keyPickupRadius = 1.3f;
    [Tooltip("그로기(초록 키 조각을 다 모았을 때만) 동안 받는 피해 배율.")]
    [SerializeField] float groggyDamageMultiplier = 1.5f;
    [SerializeField] Vector2 failDamage = new(20f, 25f);
    [SerializeField] float failKnockback = 5f;
    [SerializeField] float failShieldTime = 1.5f;

    [Header("④ CIPHER BARRAGE / CHAIN DASH")]
    [SerializeField] int fanBullets = 14;
    [SerializeField] float fanSpread = 7f;
    [SerializeField] int fanVolleys = 3;
    [SerializeField] float fanInterval = 0.3f;
    [SerializeField] int barrageRingBullets = 16;
    [SerializeField] float bulletSpeed = 10f;
    [SerializeField] float bulletDamage = 8f;
    [SerializeField] float bulletScale = 1.4f;
    [SerializeField] float dashWarn = 0.6f;
    [SerializeField] float dashSpeed = 45f;
    [SerializeField] float dashOvershoot = 6f;
    [SerializeField] float dashMaxDistance = 24f;
    [SerializeField] float dashDamage = 20f;
    [SerializeField] int dashRingBullets = 24;

    [Header("⑤ SYSTEM LOCKDOWN — 행동 제약")]
    [SerializeField] float cageWarn = 0.8f;
    [Tooltip("카메라 세로가 약 ±12 유닛이라 이보다 크면 위아래 벽이 화면 밖으로 나간다.")]
    [SerializeField] float cageRadius = 12.5f;
    [SerializeField] float cageRadiusPhase2 = 10.5f;
    [SerializeField] float cageDuration = 6f;
    [SerializeField] float cageDurationPhase2 = 7f;
    [SerializeField] float cageWallDamage = 10f;
    [Tooltip("2페이즈 우리 안에서 조작이 뒤집히는 시간.")]
    [SerializeField] float invertDuration = 3f;
    [SerializeField] float cageRingInterval = 1.5f;

    [Header("⑦ TRACE LASER — 추적 조준 레이저")]
    [Tooltip("조준선(피해 없음)이 플레이어를 따라가는 시간.")]
    [SerializeField] float laserTrackTime = 2f;
    [SerializeField] float laserTrackTimePhase2 = 1.3f;
    [Tooltip("조준이 멈추고 발사되기까지 — 이 순간에 옆으로 비켜야 한다.")]
    [SerializeField] float laserLockTime = 0.3f;
    [SerializeField] float laserFireTime = 0.35f;
    [Tooltip("레이저 발사대가 생기는 거리(플레이어 기준, 최소~최대). 보스와는 상관없이 매번 다른 곳.")]
    [SerializeField] Vector2 laserEmitterDistance = new(10f, 15f);
    [Tooltip("발사대에서 플레이어를 지나 뻗는 길이.")]
    [SerializeField] float laserLength = 45f;
    [SerializeField] float laserWidth = 1.6f;
    [SerializeField] float laserDamage = 22f;
    [SerializeField] float laserDamagePhase2 = 16f;
    [Tooltip("2페이즈 — 발사가 끝나고 다음 조준선이 나오기까지.")]
    [SerializeField] float laserGapPhase2 = 0.15f;

    [Header("증강 암호화 · 복호화 키 조각")]
    [Tooltip("증강 암호화 패턴이 걸리기 전 기 모으는 시간.")]
    [SerializeField] float encryptChannel = 1f;
    [SerializeField] float encryptChannelPhase2 = 0.6f;
    [SerializeField] int fragments = 3;
    [SerializeField] int fragmentsPhase2 = 4;
    [SerializeField] float fragmentTime = 12f;
    [SerializeField] float fragmentTimePhase2 = 10f;
    [SerializeField] Vector2 fragmentDistance = new(5f, 9f);
    [SerializeField] float fragmentPickupRadius = 1.2f;
    [Tooltip("키 조각은 증강 잠금 이 횟수(최소~최대, 무작위)마다 한 번 나온다. 실패해도 바로 다시 안 나온다.")]
    [SerializeField] Vector2Int fragmentEveryLocks = new(2, 3);
    [Tooltip("키 조각을 다 모아 증강을 되찾으면 보스가 이만큼 기절한다.")]
    [SerializeField] float fragmentGroggyTime = 5f;

    [Header("회복 패치 — 보스전 중 가끔 맵에 생긴다")]
    [SerializeField] Vector2 healInterval = new(14f, 20f);
    [SerializeField] Vector2 healDistance = new(7f, 12f);
    [SerializeField] float healLifetime = 12f;
    [Tooltip("최대 체력의 몇 % 를 채우나.")]
    [Range(0.05f, 1f)] [SerializeField] float healRatio = 0.2f;
    [SerializeField] float healPickupRadius = 1.8f;
    [Tooltip("회복 패치 그림 배율 — 멀리서도 바로 보이게 크게.")]
    [SerializeField] float healScale = 2.2f;
    [SerializeField] Color healColor = new(0.55f, 1f, 0.75f, 1f);
    [SerializeField] Sprite[] healFrames;

    [Header("흐름")]
    [SerializeField] Vector2 patternDelay = new(1.2f, 2f);
    [Range(0.1f, 1f)] [SerializeField] float phase2CooldownScale = 0.6f;
    [SerializeField] float firstPatternDelay = 1.5f;
    [SerializeField] bool pauseWavesDuringFight = true;

    [Header("애니메이션 — 도트 프레임 (Tools > Ransomware Boss > Assign Sprites 가 채운다)")]
    [SerializeField] Sprite[] phase1Frames;
    [SerializeField] Sprite[] phase2Frames;
    [SerializeField] Sprite[] transitionFrames;
    [Tooltip("그로기(기절) — X 눈, 머리 위로 별이 돈다.")]
    [SerializeField] Sprite[] groggyFrames;
    [SerializeField] Sprite[] groggyFramesPhase2;
    [SerializeField] float frameRate = 6f;
    [SerializeField] float transitionFrameRate = 8f;
    [SerializeField] Sprite[] dollarFrames;
    [SerializeField] Sprite[] lockFrames;
    [SerializeField] float bulletFrameRate = 8f;

    [Header("페이즈 전환")]
    [Tooltip("2페이즈 프레임이 없을 때 쓰는 한 장짜리 2페이즈 모습. 전환 컷인 얼굴로도 쓴다.")]
    [SerializeField] Sprite phase2Sprite;
    [Range(0.05f, 0.95f)] [SerializeField] float phase2Ratio = 0.5f;
    [Tooltip("2페이즈를 이 정도 시간(초) 안에 잡게 체력을 맞춘다.\n" +
             "1페이즈 동안 보스에게 실제로 넣은 초당 피해(DPS) × 이 시간 = 2페이즈 체력.")]
    [Min(5f)] [SerializeField] float phase2TargetSeconds = 45f;
    [Tooltip("2페이즈 체력 배율의 하한·상한. 원래 남은 체력(50%) 기준.\n" +
             "하한 1 = 약한 빌드도 원래보다 쉬워지지는 않는다. 상한 = 너무 센 빌드에서 끝없이 불어나지 않게.")]
    [Min(1f)] [SerializeField] float phase2MinScale = 1f;
    [Min(1f)] [SerializeField] float phase2MaxScale = 8f;
    [Tooltip("1페이즈가 이보다 짧게 끝나면 DPS 측정이 불안정하다고 보고 이 배율을 쓴다.")]
    [Min(1f)] [SerializeField] float phase2FallbackScale = 3f;
    [Tooltip("2페이즈에 몸이 이만큼 커진다.")]
    [SerializeField] float phase2SizeScale = 1.2f;
    [SerializeField] float shockwaveSpeed = 22f;
    [SerializeField] float shockwaveRadius = 36f;
    [SerializeField] float shockwaveDamage = 12f;
    [SerializeField] float shockwaveKnockback = 4f;
    [Range(0.01f, 0.3f)] [SerializeField] float deathGuardRatio = 0.08f;
    [Tooltip("충격파 전 안전지대 반지름.")]
    [SerializeField] float safeZoneRadius = 3f;
    [Tooltip("보스 중심에서 안전지대(삼각형 꼭짓점)까지 거리. 멀어서 화면 밖일 수 있어 화살표가 가장 가까운 곳을 가리킨다.")]
    [SerializeField] float safeZoneDistance = 26f;
    [Tooltip("안전지대가 생기고 충격파가 터지기까지(초). 멀리 뛰어가야 해서 넉넉히.")]
    [SerializeField] float safeZoneTime = 5.5f;
    [Tooltip("2페이즈 충격파 필살기 주기(초, 최소~최대).")]
    [SerializeField] Vector2 shockwaveInterval = new(35f, 45f);

    [Header("색 — 1페이즈 붉은 주황 / 2페이즈 보라")]
    [SerializeField] Color warnColor = new(1f, 0.45f, 0.15f, 0.6f);
    [SerializeField] Color hitColor = new(1f, 0.12f, 0.15f, 0.95f);
    [SerializeField] Color warnColorPhase2 = new(0.85f, 0.35f, 1f, 0.6f);
    [SerializeField] Color hitColorPhase2 = new(0.75f, 0.1f, 1f, 0.95f);
    [SerializeField] Color nodeColor = new(1f, 0.75f, 0.2f, 1f);
    [SerializeField] Color keyColor = new(0.3f, 1f, 1f, 1f);
    [SerializeField] Color fragmentColor = new(0.35f, 1f, 0.55f, 1f);
    [SerializeField] Color bulletColor = new(1f, 0.85f, 0.25f, 1f);
    [SerializeField] Color pulseColor = new(1f, 0.15f, 0.2f, 0.85f);
    [SerializeField] Color shieldColor = new(0.3f, 1f, 0.45f, 0.95f);
    [SerializeField] Color groggyColor = new(1f, 1f, 0.6f, 0.9f);

    [Header("Audio")]
    [SerializeField] AudioClip dashClip;
    [SerializeField] AudioClip laserWarnClip;
    [SerializeField] AudioClip laserFireClip;
    [SerializeField] AudioClip cageLockClip;
    [SerializeField] AudioClip shockwaveClip;
    [SerializeField] AudioClip shieldClip;
    [SerializeField] AudioClip groggyClip;
    [SerializeField] AudioClip phase2GlitchClip;
    [SerializeField] AudioClip bulletClip;

    const float DamageTick = 0.2f;
    const int CircleSegments = 64;
    const float HitWindow = 1f;

    Enemy body;
    Collider2D bodyCollider;
    Rigidbody2D rigid;
    SpriteRenderer bodyRenderer;
    Sprite phase1Sprite;
    Vector3 baseScale;
    float transitionAnimStart = -1f;
    SpriteRenderer aura;
    AugmentManager augments;
    Player player;
    PlayerHealth playerHealth;
    Material lineMaterial;
    HalloweenBossBar bar;

    int phase = 1;
    float phase1Time;          // 보스를 때리고 있던 시간 합
    float bossClock;           // 보스 등장 후 흐른 게임 시간
    float lastBossHit = -999f; // 마지막으로 보스 체력이 깎인 시각(bossClock 기준)
    float lastBossHealth = -1f;
    bool started;
    bool pausedWaves;
    bool phaseChangePending;
    bool transitioning;
    bool dashing;
    bool invertedByMe;

    bool shielded;
    float invulnerableRemain;
    float groggyRemain;

    // 복호화 키 조각
    bool fragmentRunActive;

    // 키 조각과 방화벽 우리는 동시에 나오지 않는다 — 우리에 갇혀서는 조각을 주우러 갈 수 없다
    bool cageActive;
    bool pendingFragments;   // 우리가 걷히면 깔 키 조각

    // 방화벽 우리는 레이저(키 교환 빔·추적 레이저)와 동시에 나오지 않는다 — 갇힌 채로는 못 피한다
    bool laserActive;        // 추적 레이저 한 발이 조준~발사 중
    bool lockdownPending;    // 가두기가 레이저가 끝나기를 기다리는 중 — 새 레이저를 시작하지 않는다
    bool ultimateActive;     // 충격파 필살기 중 — 레이저를 쉬고 보스는 제자리
    float nextUltimateAt = float.MaxValue;

    readonly HashSet<Pattern> seenPhase1 = new();
    readonly HashSet<Pattern> seenPhase2 = new();

    readonly List<GameObject> hazards = new();
    readonly List<GameObject> overlays = new();
    TextMeshPro bossLabel;
    TextMeshPro playerLabel;
    string statusText;    // 키 조각 진행
    string channelText;   // 증강 암호화 기 모으기

    public int Phase => phase;
    public bool SuppressLeashGrab => !started || transitioning || phaseChangePending || groggyRemain > 0f || ultimateActive || cageActive || dashing;

    Color Warn => phase == 2 ? warnColorPhase2 : warnColor;
    Color Hit => phase == 2 ? hitColorPhase2 : hitColor;

    // ── 생명 주기 ───────────────────────────────────────────

    void Awake()
    {
        body = GetComponent<Enemy>();
        bodyCollider = GetComponent<Collider2D>();
        rigid = GetComponent<Rigidbody2D>();
        bodyRenderer = GetComponent<SpriteRenderer>();
        phase1Sprite = bodyRenderer != null ? bodyRenderer.sprite : null;
        aura = transform.Find("Aura")?.GetComponent<SpriteRenderer>();

        if (aura != null)
        {
            aura.sortingLayerName = "Effect";
            aura.sortingOrder = 50;
            aura.color = Color.clear;
        }

        ApplyAggressiveTuning();
    }

    void ApplyAggressiveTuning()
    {
        patternDelay = new Vector2(Mathf.Min(patternDelay.x, 0.45f), Mathf.Min(patternDelay.y, 0.85f));
        phase2CooldownScale = Mathf.Min(phase2CooldownScale, 0.45f);
        firstPatternDelay = Mathf.Min(firstPatternDelay, 0.65f);
        zoneWarn = Mathf.Min(zoneWarn, 0.65f);
        zoneDps = Mathf.Max(zoneDps, 18f);
        zoneDpsPhase2 = Mathf.Max(zoneDpsPhase2, 22f);
        beamSpin = Mathf.Max(beamSpin, 46f);
        beamSpinPhase2 = Mathf.Max(beamSpinPhase2, 65f);
        beamDps = Mathf.Max(beamDps, 36f);
        beamDpsPhase2 = Mathf.Max(beamDpsPhase2, 48f);
        fanBullets = Mathf.Max(fanBullets, 18);
        fanVolleys = Mathf.Max(fanVolleys, 4);
        fanInterval = Mathf.Min(fanInterval, 0.20f);
        barrageRingBullets = Mathf.Max(barrageRingBullets, 22);
        bulletSpeed = Mathf.Max(bulletSpeed, 13.5f);
        bulletDamage = Mathf.Max(bulletDamage, 12f);
        dashWarn = Mathf.Min(dashWarn, 0.42f);
        dashSpeed = Mathf.Max(dashSpeed, 52f);
        dashDamage = Mathf.Max(dashDamage, 20f);
        dashRingBullets = Mathf.Max(dashRingBullets, 28);
        cageWallDamage = Mathf.Max(cageWallDamage, 14f);
        cageRingInterval = Mathf.Min(cageRingInterval, 1.05f);
        laserTrackTime = Mathf.Min(laserTrackTime, 1.40f);
        laserTrackTimePhase2 = Mathf.Min(laserTrackTimePhase2, 0.90f);
        laserDamage = Mathf.Max(laserDamage, 22f);
        laserDamagePhase2 = Mathf.Max(laserDamagePhase2, 17f);
        shockwaveDamage = Mathf.Max(shockwaveDamage, 24f);
    }

    void OnEnable()
    {
        phase = 1;
        phase1Time = 0f;
        bossClock = 0f;
        lastBossHit = -999f;
        lastBossHealth = -1f;
        started = false;
        phaseChangePending = transitioning = dashing = shielded = false;
        invulnerableRemain = groggyRemain = 0f;
        fragmentRunActive = false;
        laserActive = lockdownPending = ultimateActive = false;
        nextUltimateAt = float.MaxValue;
        locksSinceFragments = 0;
        locksUntilFragments = Random.Range(fragmentEveryLocks.x, fragmentEveryLocks.y + 1);
        seenPhase1.Clear();
        seenPhase2.Clear();

        transitionAnimStart = -1f;
        if (bodyRenderer != null && phase1Sprite != null) bodyRenderer.sprite = phase1Sprite;

        StartCoroutine(MainLoop());
    }

    void OnDisable()
    {
        StopAllCoroutines();

        // 보스가 사라지면 몸값은 무효다. 안 풀면 보스를 잡고도 증강을 영영 못 쓴다
        if (augments != null) augments.UnlockAll();
        fragmentRunActive = false;

        if (pausedWaves && Spawner.Current != null) Spawner.Current.WavesPaused = false;
        pausedWaves = false;

        // 걸어둔 행동 제약도 같이 푼다
        if (invertedByMe && player != null) player.invertX = false;
        invertedByMe = false;

        ClearHazards();
        foreach (GameObject o in overlays) if (o != null) Destroy(o);
        overlays.Clear();
        bannerQueue.Clear();
        bannerShowing = false;
        cageActive = pendingFragments = false;
        laserActive = lockdownPending = ultimateActive = false;
        safeZones.Clear();
        if (bossLabel != null) Destroy(bossLabel.gameObject);
        if (playerLabel != null) Destroy(playerLabel.gameObject);
        if (playerStatus != null) Destroy(playerStatus.gameObject);
        channelText = statusText = null;
        if (bar != null) Destroy(bar.gameObject);

        if (body != null)
        {
            body.Invulnerable = false;
            body.movementLocked = false;
            body.damageTakenMultiplier = 1f;
            body.minHealthRatioFloor = 0f;
        }
        if (aura != null) aura.color = Color.clear;
    }

    void OnDestroy()
    {
        if (lineMaterial != null) Destroy(lineMaterial);
    }

    void Update()
    {
        if (body.IsAlive) AnimateBody();

        // Init 전에는 최대 체력이 0 이라 비율이 0 으로 읽힌다 — 시작하자마자 2페이즈로 넘어가지 않게
        if (!started || !body.IsAlive) return;

        float dt = Time.deltaTime;
        if (phase == 1 && !phaseChangePending) TrackEngagement(dt);
        if (invulnerableRemain > 0f) invulnerableRemain -= dt;
        if (groggyRemain > 0f) groggyRemain -= dt;

        bool groggy = groggyRemain > 0f;
        body.minHealthRatioFloor = phase == 1
            ? phase2Ratio
            : ((groggy || AllSeen(Phase2Order, seenPhase2)) ? 0f : deathGuardRatio);

        UpdateGuards();

        // 기절하면 방화벽(보호막)이 꺼져 무조건 피해가 들어간다. 연출 중(전환)만 예외
        body.Invulnerable = transitioning || phaseChangePending || (!groggy && (shielded || invulnerableRemain > 0f));
        body.movementLocked = dashing || groggy || transitioning || ultimateActive;
        body.damageTakenMultiplier = groggy ? groggyDamageMultiplier : 1f;

        UpdateAura(groggy);
        UpdateFirewall(groggy);
        UpdateBossLabel();
    }

    // ── 방화벽(보호막) 표시 — 피가 안 닳는 동안은 한눈에 알아보게 ──

    GameObject firewallGo;
    LineRenderer firewallHex, firewallGlow;

    /// <summary>지금 방화벽 때문에 피해가 막히는가(연출 중 무적은 따로).</summary>
    bool FirewallUp(bool groggy) => !groggy && !transitioning && !phaseChangePending && (shielded || invulnerableRemain > 0f);

    string FirewallText()
    {
        if (shielded) return "FIREWALL ON — 피해 차단\n남은 패턴을 버티거나 초록 키 조각으로 기절시켜라";
        return $"FIREWALL ON — 피해 차단 {invulnerableRemain:0.0}s";
    }

    void UpdateFirewall(bool groggy)
    {
        bool on = FirewallUp(groggy);
        if (!on)
        {
            if (firewallGo != null) firewallGo.SetActive(false);
            return;
        }

        if (firewallGo == null)
        {
            firewallGo = new GameObject("Boss Firewall");
            overlays.Add(firewallGo);
            firewallGlow = AddLine(firewallGo, "Glow", 1.2f, new Color(1f, 0.45f, 0.1f, 0.25f));
            firewallHex = AddLine(firewallGo, "Hex", 0.35f, new Color(1f, 0.5f, 0.1f, 1f));
            firewallGlow.sortingOrder = firewallHex.sortingOrder = 60;
            firewallGlow.positionCount = firewallHex.positionCount = 7;
            firewallHex.numCapVertices = firewallGlow.numCapVertices = 0;
        }
        firewallGo.SetActive(true);

        // 몸을 감싸는 육각 방화벽 — 천천히 돌며 깜빡이는 벽돌색
        Vector2 c = transform.position;
        float r = BodyRadius() * 1.7f + 1f;
        float spin = Time.time * 40f;
        for (int i = 0; i < 7; i++)
        {
            float a = (spin + 60f * i) * Mathf.Deg2Rad;
            Vector3 v = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            firewallHex.SetPosition(i, v);
            firewallGlow.SetPosition(i, v);
        }
        float pulse = 0.6f + 0.4f * Mathf.Sin(Time.time * 8f);
        SetColor(firewallHex, new Color(1f, 0.5f, 0.1f, pulse));
        SetColor(firewallGlow, new Color(1f, 0.3f, 0.05f, 0.3f * pulse));
    }

    // ── 애니메이션 ──────────────────────────────────────────

    void AnimateBody()
    {
        if (bodyRenderer == null) return;

        if (transitionAnimStart >= 0f && transitionFrames != null && transitionFrames.Length > 0)
        {
            int t = (int)((Time.time - transitionAnimStart) * transitionFrameRate);
            if (t < transitionFrames.Length)
            {
                if (transitionFrames[t] != null) bodyRenderer.sprite = transitionFrames[t];
                return;
            }
            transitionAnimStart = -1f;
        }

        // 그로기 — 기절한 모습이 우선
        if (groggyRemain > 0f)
        {
            Sprite[] g = phase == 2 ? groggyFramesPhase2 : groggyFrames;
            if (g != null && g.Length > 0)
            {
                Sprite gs = g[(int)(Time.time * frameRate) % g.Length];
                if (gs != null) { bodyRenderer.sprite = gs; return; }
            }
        }

        Sprite[] frames = phase == 2 ? phase2Frames : phase1Frames;
        if (frames == null || frames.Length == 0)
        {
            if (phase == 2 && phase2Sprite != null) bodyRenderer.sprite = phase2Sprite;
            return;
        }

        // 2페이즈는 숨이 가쁘다 — 같은 프레임을 1.5배 빨리 넘긴다
        float rate = frameRate * (phase == 2 ? 1.5f : 1f);
        Sprite s = frames[(int)(Time.time * rate) % frames.Length];
        if (s != null) bodyRenderer.sprite = s;
    }

    // ── 흐름 ────────────────────────────────────────────────

    IEnumerator MainLoop()
    {
        yield return null;
        started = true;
        body.minHealthRatioFloor = phase2Ratio;
        baseScale = transform.localScale;

        if (GameManager.instance != null && GameManager.instance.player != null)
        {
            player = GameManager.instance.player;
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        BeginBossFight();

        augments = FindPlayerAugments();
        StartCoroutine(HealPatches());

        // 등장 인사로 하나 — 처음 안내(경고 배너)가 완전히 끝난 뒤에 잠근다. 키 조각도 그때 깔린다
        while (BannerBusy && !phaseChangePending) yield return null;
        if (!phaseChangePending) EncryptAugments(1, "YOUR FILES HAVE BEEN ENCRYPTED");

        for (float t = 0f; t < firstPatternDelay && !phaseChangePending; t += Time.deltaTime)
            yield return null;

        int index = 0;
        while (body.IsAlive)
        {
            if (phaseChangePending)
            {
                phaseChangePending = false;
                yield return EnterPhase2();
                index = 0;
            }

            // 기절 중엔 어떤 패턴도 시작하지 않는다
            while (groggyRemain > 0f && !phaseChangePending) yield return null;
            if (!body.IsAlive) yield break;
            if (phaseChangePending) continue;   // 기절 중에 체력을 다 깎았으면 바로 전환

            Pattern[] order = phase == 1 ? Phase1Order : Phase2Order;
            Pattern p = order[index % order.Length];
            bool ultimate = false;

            // 2페이즈 필살기 — 때가 되면 순서표를 끊고 끼어든다(순서는 그대로 이어진다)
            if (phase == 2 && Time.time >= nextUltimateAt)
            {
                p = Pattern.Shockwave;
                ultimate = true;
            }

            // 키 조각을 줍는 중이거나 곧 깔릴 참이면 가두기를 건너뛴다 — 다음 바퀴에 다시 온다
            if (p == Pattern.SystemLockdown && (fragmentRunActive || pendingFragments))
            {
                Log(l => l.System("SYSTEM LOCKDOWN deferred — decrypt keys on the field."));
                index++;
                continue;
            }

            // 레이저·충격파는 방화벽 우리가 걷힌 뒤에 — 갇힌 채로는 피할 수도, 안전지대로 갈 수도 없다
            if (p == Pattern.KeyExchangeBeam || p == Pattern.TraceLaser || p == Pattern.Shockwave)
                while (cageActive && body.IsAlive && !phaseChangePending) yield return null;
            if (!body.IsAlive) yield break;
            if (phaseChangePending) continue;

            int slot = index % order.Length + 1;
            string title = Describe(p);
            Log(l => l.Warning(ultimate ? $"[PHASE 2] ULTIMATE: {title}" : $"[PHASE {phase}] PATTERN {slot}/{order.Length}: {title}"));
            ShowPatternName(title);

            // 패턴을 따로 돌려 두고 지켜본다 — 기절하면 그 자리에서 끊는다(StopPatternForGroggy)
            patternDone = false;
            patternRoutine = StartCoroutine(RunTracked(p));
            while (!patternDone && !phaseChangePending) yield return null;

            // 패턴 도중 1페이즈 체력을 다 깎았다 — 끊고 바로 2페이즈로
            if (!patternDone)
            {
                AbortPattern();
                continue;
            }
            patternRoutine = null;

            if (ultimate)
            {
                // 기절로 끊겼어도 다음 필살기는 주기를 새로 센다 — 연달아 쓰지 않게
                nextUltimateAt = Time.time + Random.Range(shockwaveInterval.x, shockwaveInterval.y);
                ultimateActive = false;
            }
            else
            {
                (phase == 1 ? seenPhase1 : seenPhase2).Add(p);
                index++;
            }

            float wait = Random.Range(patternDelay.x, patternDelay.y) * (phase == 2 ? phase2CooldownScale : 1f);
            for (float t = 0f; t < wait && !phaseChangePending; t += Time.deltaTime)
                yield return null;
        }
    }

    Coroutine patternRoutine;
    bool patternDone;

    IEnumerator RunTracked(Pattern p)
    {
        yield return RunPattern(p);
        patternDone = true;
    }

    /// <summary>
    /// 보스를 기절시킨다. 기절 동안은 <b>어떤 패턴도</b> 쓰지 않는다 — 돌던 패턴을 끊고,
    /// 깔려 있던 장판·레이저·방화벽 우리·기 모으기 줄까지 걷는다. 이미 날아간 탄은 그대로 둔다.
    /// </summary>
    void EnterGroggy(float duration, bool stopPattern)
    {
        groggyRemain = Mathf.Max(groggyRemain, duration);
        SfxPlayer.Play(groggyClip, 1f, 0.3f, SfxTier.Priority);
        CameraJuice.ZoomPunch(-0.28f, 0.20f);
        CombatVfx.SpawnRing(transform.position, 0.5f, 4.5f, 0.32f, fragmentColor, 60);
        CombatVfx.SpawnPixelBurst(transform.position, fragmentColor, 12, 6.5f, 0.32f, 0.24f, 61);
        CombatVfx.ShowCallout((Vector2)transform.position + Vector2.up * 2.0f, "SYSTEM STUNNED!", fragmentColor, 6.4f, 1.0f);

        if (stopPattern) AbortPattern();
        else CleanupPatternState();
    }

    /// <summary>돌던 패턴을 그 자리에서 끊고, 깔린 장판·레이저·우리·안전지대를 걷는다(기절·페이즈 전환).</summary>
    void AbortPattern()
    {
        if (patternRoutine != null) StopCoroutine(patternRoutine);
        patternRoutine = null;
        patternDone = true;
        CleanupPatternState();
    }

    void CleanupPatternState()
    {
        dashing = false;
        channelText = null;
        // 끊긴 패턴이 세워 둔 깃발도 내린다 — 안 내리면 레이저·가두기가 영영 기다린다
        laserActive = lockdownPending = ultimateActive = false;
        safeZones.Clear();
        ClearHazards();   // 방화벽 우리 · 조작 반전 · 레이저 · 안전지대도 여기서 걷힌다
        if (playerLabel != null) playerLabel.gameObject.SetActive(false);
    }

    IEnumerator RunPattern(Pattern p)
    {
        switch (p)
        {
            case Pattern.FileEncryption: yield return FileEncryption(); break;
            case Pattern.KeyExchangeBeam: yield return KeyExchangeBeam(); break;
            case Pattern.RansomDemand: yield return RansomDemand(); break;
            case Pattern.CipherBarrage:
                if (phase == 1) yield return CipherBarrage();
                else yield return ChainDash();
                break;
            case Pattern.SystemLockdown: yield return SystemLockdown(); break;
            case Pattern.AugmentEncrypt: yield return AugmentEncrypt(); break;
            case Pattern.TraceLaser: yield return LaserShot(); break;
            case Pattern.Shockwave: yield return ShockwaveUltimate(); break;
        }
    }

    string Describe(Pattern p)
    {
        string n = p switch
        {
            Pattern.FileEncryption => "FILE ENCRYPTION",
            Pattern.KeyExchangeBeam => "KEY EXCHANGE BEAM",
            Pattern.RansomDemand => "RANSOM DEMAND",
            Pattern.SystemLockdown => "SYSTEM LOCKDOWN",
            Pattern.AugmentEncrypt => "AUGMENT ENCRYPTION",
            Pattern.TraceLaser => "TRACE LASER",
            Pattern.Shockwave => "SYSTEM CRASH",
            _ => phase == 1 ? "CIPHER BARRAGE" : "CHAIN DASH",
        };
        return phase == 2 ? n + " v2.0" : n;
    }

    void BeginBossFight()
    {
        if (Spawner.Current != null)
        {
            if (pauseWavesDuringFight)
            {
                Spawner.Current.WavesPaused = true;
                pausedWaves = true;
            }
            // 잡몹만이 아니라 엘리트·설치형까지 맵의 모든 몬스터를 걷는다 — 보스와 1:1
            int cleared = Spawner.Current.ClearAllEnemies(gameObject);
            Log(l => l.System($"BOSS INCOMING — {cleared} process(es) terminated."));
        }

        foreach (ExpMove orb in FindObjectsByType<ExpMove>())
            if (orb != null) orb.ForcePull();

        // 화면 상단 체력바 — 할로윈 보스와 같은 것을 쓴다(체력 비율만 읽는다)
        var barGo = new GameObject("Ransomware Boss Bar");
        bar = barGo.AddComponent<HalloweenBossBar>();
        bar.Build(body, "RANSOMWARE", phase2Ratio);

        CameraJuice.Shake(0.45f, 0.30f);
        CameraJuice.ZoomPunch(-0.35f, 0.25f);
        CombatVfx.SpawnRing(transform.position, 0.6f, 6.2f, 0.40f, hitColor, 60);
        CombatVfx.SpawnPixelBurst(transform.position, hitColor, 14, 7f, 0.35f, 0.28f, 61);
        ScreenFeedbackOverlay.FlashAccent(hitColor, 0.32f, 0.25f);

        ShowBanner("WARNING: RANSOMWARE DETECTED", "증강이 암호화된다 — 초록 키 조각을 모아 되찾아라", hitColor, 2.5f);
    }

    // ── 페이즈 ──────────────────────────────────────────────

    void UpdateGuards()
    {
        float ratio = body.HealthRatio;

        // 1페이즈 체력을 다 깎으면 그 자리에서 넘어간다 — 패턴이 끝나기를 기다리지 않는다(MainLoop 가 끊는다)
        if (phase == 1 && !phaseChangePending && ratio <= phase2Ratio + 0.001f)
        {
            SetShield(false);
            phaseChangePending = true;
        }
        else if (phase == 2 && ratio <= deathGuardRatio + 0.001f)
        {
            SetShield(!AllSeen(Phase2Order, seenPhase2), "ENCRYPTED SHIELD — final sequence running.");
        }
    }

    // 순서표에 같은 패턴이 두 번 들어 있을 수 있다(2페이즈 증강 암호화) — 개수로 세면 영영 안 찬다
    static bool AllSeen(Pattern[] order, HashSet<Pattern> seen)
    {
        foreach (Pattern p in order) if (!seen.Contains(p)) return false;
        return true;
    }

    void SetShield(bool on, string message = null)
    {
        if (shielded == on) return;
        shielded = on;

        if (on) SfxPlayer.Play(shieldClip, 0.9f, 0.2f, SfxTier.Priority);
        if (on && message != null) Log(l => l.Warning(message));
        if (on) ShowBanner("FIREWALL ON", "보스가 방화벽 뒤에 숨었다 — 남은 패턴을 버티거나, 초록 키 조각으로 기절시켜 뚫어라", new Color(1f, 0.5f, 0.1f, 1f), 2.4f);
        if (!on && phase == 2) Log(l => l.System("SHIELD DOWN — finish it."));
    }

    /// <summary>보스 체력이 깎였는지 보고, 교전 중이면 1페이즈 시간을 늘린다.</summary>
    void TrackEngagement(float dt)
    {
        bossClock += dt;

        float hp = body.Health;
        if (lastBossHealth >= 0f && hp < lastBossHealth) lastBossHit = bossClock;
        lastBossHealth = hp;

        if (bossClock - lastBossHit <= HitWindow) phase1Time += dt;
    }

    /// <summary>
    /// 2페이즈 체력 배율. 1페이즈에 보스에게 실제로 들어간 피해 ÷ 보스를 때리고 있던 시간 = 보스 대상 DPS.
    /// 그 DPS 로 <see cref="phase2TargetSeconds"/> 초 걸리는 체력이 되도록 남은 체력에 곱할 값을 낸다.
    /// </summary>
    float Phase2Scale()
    {
        float ratio = body.HealthRatio;
        float remaining = body.Health;
        if (ratio <= 0f || remaining <= 0f) return phase2FallbackScale;

        float max = remaining / ratio;
        float dealt = max - remaining;     // 1페이즈 동안 깎은 체력

        if (phase1Time < 3f || dealt <= 0f)
        {
            Debug.Log($"[RansomwareBoss] 2페이즈 — 1페이즈가 너무 짧아(교전 {phase1Time:0.0}초) 기본 배율 ×{phase2FallbackScale}");
            return phase2FallbackScale;
        }

        float dps = dealt / phase1Time;
        float wanted = dps * phase2TargetSeconds;
        float scale = Mathf.Clamp(wanted / remaining, phase2MinScale, phase2MaxScale);

        Debug.Log($"[RansomwareBoss] 2페이즈 — 보스 대상 DPS {dps:0.#} (교전 {phase1Time:0.0}초 / 전체 {bossClock:0.0}초, {dealt:0}피해) → " +
                  $"목표 {phase2TargetSeconds:0}초 · 체력 ×{scale:0.00} ({remaining:0} → {remaining * scale:0})");
        return scale;
    }

    IEnumerator EnterPhase2()
    {
        phase = 2;
        SetShield(false);
        transitioning = true;
        groggyRemain = 0f;   // 기절 중에 넘어와도 2페이즈는 깨어난 채로 시작한다

        // 남은 체력만 늘린다 — 비율은 그대로라 체력바는 50% 에서 이어진다
        body.ScaleHealth(Phase2Scale());

        ClearHazards();
        // 날아가던 탄도 걷는다 — 연출이 끝나고 게임이 다시 돌 때 뒤통수를 맞지 않게
        foreach (RansomwareBullet b in FindObjectsByType<RansomwareBullet>())
            if (b != null) Destroy(b.gameObject);

        // 0) 복호화 키 타이핑 → 가짜 STAGE CLEAR → 화면이 깨지고 흔들리며 "아직 안 끝났다" (게임 정지)
        bool? keyTyped = null;
        var finaleGo = new GameObject("Ransomware Finale");
        finaleGo.AddComponent<RansomwareFinale>().Play(body, ok => keyTyped = ok);
        while (keyTyped == null && finaleGo != null) yield return null;
        bool decrypted = keyTyped == true;
        if (!body.IsAlive) yield break;

        Log(l => l.Error("FATAL: YOUR FILES ARE ENCRYPTED"));

        // 1) 후드를 벗는 전환 프레임 — 0.5초, 몸이 떨린다 + 도트 번개 스파크
        SfxPlayer.Play(phase2GlitchClip, 1f, 0.5f, SfxTier.Priority);
        transitionAnimStart = Time.time;
        Vector3 home = transform.position;
        float burstTimer = 0f;
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            transform.position = home + (Vector3)(Random.insideUnitCircle * 0.25f);
            burstTimer -= Time.deltaTime;
            if (burstTimer <= 0f)
            {
                burstTimer = 0.12f;
                Vector2 sparkAt = (Vector2)home + Random.insideUnitCircle * 2.8f;
                CombatVfx.SpawnPixelLightning(home, sparkAt, hitColorPhase2, 0.14f, 0.14f, 62);
                CombatVfx.SpawnPixelBurst(home, hitColorPhase2, 5, 6f, 0.22f, 0.20f, 62);
            }
            yield return null;
        }
        transform.position = home;

        // 2) 세이렌과 같은 컷인 — 게임 정지, 2페이즈 얼굴이 크게 박힌다
        Sprite face = phase2Sprite != null ? phase2Sprite : (bodyRenderer != null ? bodyRenderer.sprite : null);
        if (face != null)
        {
            bool done = false;
            var cut = new GameObject("Ransomware Phase Cut-in");
            cut.AddComponent<HalloweenPhaseCutin>().Play(face, body, () => done = true);
            while (!done && cut != null) yield return null;
        }
        if (!body.IsAlive) yield break;

        // 3) 몸이 커지고, 체력바가 붉게 다시 차오르고, 큰 배너 + 세 겹 충격파
        transform.localScale = baseScale * phase2SizeScale;
        if (bar != null) bar.SetPhase(2);
        CameraJuice.Shake(0.55f, 0.35f);
        ScreenFeedbackOverlay.FlashAccent(hitColorPhase2, 0.45f, 0.35f);
        CombatVfx.SpawnRing(transform.position, 0.6f, 7.5f, 0.42f, hitColorPhase2, 62);
        CombatVfx.SpawnPixelBurst(transform.position, hitColorPhase2, 16, 8f, 0.36f, 0.28f, 63);
        ShowBanner("PHASE 2 — FATAL: YOUR FILES ARE ENCRYPTED", "모든 패턴 v2.0 · 몸값 요구 해금", hitColorPhase2, 1.8f);

        // 타이핑 결과 — 성공하면 잠긴 증강을 전부 풀고 2페이즈 시작 잠금도 면한다
        if (decrypted)
        {
            int freed = augments != null ? augments.UnlockAll() : 0;
            Log(l => l.System($"DECRYPTION KEY ACCEPTED — {freed} augment(s) restored."));
            ShowBanner("DECRYPTION KEY ACCEPTED", freed > 0 ? $"증강 {freed}개 복구 · 2페이즈 시작 잠금 면제" : "2페이즈 시작 잠금 면제", fragmentColor, 1.8f);
        }
        // 전환 연출은 여기까지 — 충격파를 기다리는 동안은 때릴 수 있다(보스는 제자리)
        transitioning = false;

        // 전환 직후 첫 필살기 — 이후로는 긴 주기마다 같은 안내·안전지대로 다시 쓴다
        yield return ShockwaveUltimate();
        ultimateActive = false;
        nextUltimateAt = Time.time + Random.Range(shockwaveInterval.x, shockwaveInterval.y);

        if (!decrypted) EncryptAugments(1, "DECRYPTION KEY REJECTED");

        yield return new WaitForSeconds(0.6f);
        transitioning = false;

        // 2페이즈 추적 레이저 — 패턴 순서와 상관없이 쉬지 않고 돈다
        StartCoroutine(LaserStorm());
    }

    readonly List<Vector2> safeZones = new();

    bool InSafeZone(Vector2 p)
    {
        foreach (Vector2 z in safeZones)
            if ((p - z).sqrMagnitude <= safeZoneRadius * safeZoneRadius) return true;
        return false;
    }

    /// <summary>
    /// 충격파 필살기(SYSTEM CRASH) — 2페이즈 시작 때 한 번, 이후 긴 주기마다.
    /// 매번 같은 순서다: 안내 배너 → 보스를 중심으로 한 삼각형 꼭짓점 3곳에 초록 안전지대 → 카운트다운 → 세 겹 충격파.
    /// 안전지대 안에 있으면 충격파 피해·넉백을 안 받는다. 그동안 보스는 제자리, 추적 레이저는 쉰다.
    /// 안전지대는 장판 목록에 둔다 — 기절로 끊기면 같이 걷힌다.
    /// </summary>
    IEnumerator ShockwaveUltimate()
    {
        ultimateActive = true;

        // 쏘던 레이저 한 발은 마저 끝낸다 — 안전지대로 뛰는 중에 맞으면 억울하다
        while (laserActive) yield return null;
        // 안내가 다른 큰 글씨 뒤에 밀려 늦게 뜨지 않게, 앞의 배너가 다 지나간 뒤 바로 띄운다
        while (BannerBusy) yield return null;

        ShowBanner("SHOCKWAVE INCOMING", "충격파 주의! 보스 둘레 초록 안전지대 안으로 들어가라", fragmentColor, 2.4f, important: true);

        Vector2 center = transform.position;
        safeZones.Clear();
        GameObject go = NewHazard("Safe Zones");
        var labels = new List<TextMeshPro>();

        // 정삼각형 꼭짓점 — 하나는 플레이어 쪽을 향하게 돌려 둔다(가장 가까운 곳이 늘 하나는 있다)
        Vector2 toPlayer = PlayerPosition() - center;
        float a0 = toPlayer.sqrMagnitude > 0.01f ? Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg : 90f;
        for (int i = 0; i < 3; i++)
        {
            float a = (a0 + 120f * i) * Mathf.Deg2Rad;
            Vector2 at = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * safeZoneDistance;
            safeZones.Add(at);

            LineRenderer fill = AddLine(go, "Fill", safeZoneRadius, new Color(fragmentColor.r, fragmentColor.g, fragmentColor.b, 0.22f));
            fill.sortingOrder = 24;
            Circle(fill, at, safeZoneRadius * 0.5f);
            LineRenderer edge = AddLine(go, "Edge", 0.3f, fragmentColor);
            Circle(edge, at, safeZoneRadius);
            AddBeacon(go, at, fragmentColor);

            TextMeshPro t = MakeLabel("Safe Label", 6f, fragmentColor);
            t.transform.SetParent(go.transform, false);
            t.transform.position = at;
            labels.Add(t);
        }

        // 삼각형 윤곽 — 세 곳이 한 세트라는 걸 보여준다
        LineRenderer tri = AddLine(go, "Triangle", 0.12f, new Color(fragmentColor.r, fragmentColor.g, fragmentColor.b, 0.35f));
        tri.positionCount = 4;
        for (int i = 0; i < 4; i++) tri.SetPosition(i, safeZones[i % 3]);

        // 가장 가까운 안전지대를 가리키는 화살표 — 꼭짓점이 멀어 화면 밖일 수 있다
        var arrowGo = new GameObject("Safe Arrow");
        arrowGo.transform.SetParent(go.transform, false);
        LineRenderer arrow = AddLine(arrowGo, "Arrow", 0.34f, fragmentColor);
        arrow.positionCount = 3;
        arrow.numCapVertices = 0;
        TextMeshPro arrowTag = MakeLabel("Safe Arrow Tag", 5f, fragmentColor);
        arrowTag.transform.SetParent(arrowGo.transform, false);
        arrowTag.text = "SAFE";

        // 카운트다운 — 안전지대마다 남은 초를 띄운다
        for (float t = safeZoneTime; t > 0f; t -= Time.deltaTime)
        {
            if (go == null) yield break;
            foreach (TextMeshPro l in labels) if (l != null) l.text = $"SAFE\n{t:0.0}";

            Vector2 me = PlayerPosition();
            if (InSafeZone(me)) arrowGo.SetActive(false);
            else
            {
                Vector2 nearest = safeZones[0];
                foreach (Vector2 z in safeZones)
                    if ((z - me).sqrMagnitude < (nearest - me).sqrMagnitude) nearest = z;

                arrowGo.SetActive(true);
                Vector2 dir = (nearest - me).normalized;
                Vector2 side = new(-dir.y, dir.x);
                Vector2 tip = me + dir * 3.6f;
                arrow.SetPosition(0, tip - dir * 0.8f + side * 0.7f);
                arrow.SetPosition(1, tip);
                arrow.SetPosition(2, tip - dir * 0.8f - side * 0.7f);
                arrowTag.transform.position = tip - dir * 1.6f;
                SetColor(arrow, t < 1.5f && Mathf.Sin(Time.time * 20f) > 0f ? hitColorPhase2 : fragmentColor);
            }
            yield return null;
        }
        foreach (TextMeshPro l in labels) if (l != null) l.text = "SAFE";
        if (arrowGo != null) arrowGo.SetActive(false);

        for (int i = 0; i < 3; i++)
        {
            StartCoroutine(Shockwave(transform.position));
            yield return new WaitForSeconds(0.35f);
        }

        // 마지막 충격파가 다 퍼질 때까지 안전지대를 남겨 둔다
        yield return new WaitForSeconds(shockwaveRadius / shockwaveSpeed);
        RemoveHazard(go);
        safeZones.Clear();
        ultimateActive = false;
    }

    IEnumerator Shockwave(Vector2 center)
    {
        SfxPlayer.Play(shockwaveClip, 1f, 0.2f, SfxTier.Priority);
        CameraJuice.Shake(0.32f, 0.20f);
        CombatVfx.SpawnRing(center, 0.8f, shockwaveRadius, shockwaveRadius / Mathf.Max(1f, shockwaveSpeed), hitColorPhase2, 52);
        CombatVfx.SpawnPixelBurst(center, hitColorPhase2, 12, 8f, 0.32f, 0.26f, 54);
        GameObject go = NewHazard("Phase Shockwave");
        LineRenderer ring = AddLine(go, "Ring", 1.1f, hitColorPhase2);
        bool hit = false;

        for (float r = 0.5f; r < shockwaveRadius; r += shockwaveSpeed * Time.deltaTime)
        {
            if (go == null) yield break;

            Circle(ring, center, r);
            Color c = hitColorPhase2;
            c.a *= 1f - r / shockwaveRadius;
            SetColor(ring, c);

            if (!hit)
            {
                Vector2 toPlayer = PlayerPosition() - center;
                if (Mathf.Abs(toPlayer.magnitude - r) <= 1.1f)
                {
                    hit = true;   // 이 고리는 한 번만 판정한다 — 안전지대에서 통과시켰으면 끝
                    if (!InSafeZone(PlayerPosition()))
                    {
                        Hurt(shockwaveDamage);
                        if (player != null) player.Knockback(toPlayer, shockwaveKnockback);
                    }
                }
            }
            yield return null;
        }

        RemoveHazard(go);
    }

    // ── ① FILE ENCRYPTION ───────────────────────────────────

    IEnumerator FileEncryption()
    {
        Vector2 p = PlayerPosition();
        float r = phase == 2 ? zoneRadiusPhase2 : zoneRadius;

        if (phase == 1)
        {
            // 발밑 · 보스 · 가던 방향 앞(예측)
            Vector2 ahead = player != null && player.inputVec.sqrMagnitude > 0.01f
                ? p + player.inputVec.normalized * 7f
                : p + Random.insideUnitCircle.normalized * 7f;
            StartCoroutine(Zone(p, r));
            StartCoroutine(Zone(transform.position, r));
            StartCoroutine(Zone(ahead, r));
        }
        else
        {
            // 발밑 + 사방 4곳 — 빠져나갈 틈이 대각선뿐이다
            StartCoroutine(Zone(p, r));
            float a0 = Random.Range(0f, 90f);
            for (int i = 0; i < 4; i++)
            {
                float a = (a0 + 90f * i) * Mathf.Deg2Rad;
                StartCoroutine(Zone(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r * 2.1f), r));
            }
        }

        yield return new WaitForSeconds(zoneWarn);
    }

    IEnumerator Zone(Vector2 center, float radius)
    {
        Color warn = Warn, hit = Hit;
        float dps = phase == 2 ? zoneDpsPhase2 : zoneDps;
        float slow = phase == 2 ? zoneSlowPhase2 : zoneSlow;

        GameObject go = NewHazard("Encryption Zone");
        LineRenderer edge = AddLine(go, "Edge", 0.3f, warn);
        Circle(edge, center, radius);
        LineRenderer[] lockIcon = DrawLock(go, center, radius * 0.4f, warn);

        for (float t = 0f; t < zoneWarn; t += Time.deltaTime)
        {
            if (go == null) yield break;
            Color c = warn;
            c.a *= 0.5f + 0.5f * Mathf.Sin(t * 25f);
            SetColor(edge, c);
            Circle(edge, center, radius * (1.25f - 0.25f * t / zoneWarn));
            foreach (LineRenderer l in lockIcon) SetColor(l, c);
            yield return null;
        }
        if (go == null) yield break;

        LineRenderer fill = AddLine(go, "Fill", radius, new Color(hit.r, hit.g, hit.b, 0.3f));
        fill.sortingOrder = 25;
        Circle(fill, center, radius * 0.5f);
        Circle(edge, center, radius);
        SetColor(edge, hit);
        foreach (LineRenderer l in lockIcon) SetColor(l, hit);
        CombatVfx.SpawnRing(center, radius * 0.4f, radius, 0.24f, hit, 50);
        CombatVfx.SpawnPixelBurst(center, hit, 8, 5f, 0.26f, 0.22f, 51);

        float tick = 0f;
        for (float t = 0f; t < zoneActive; t += Time.deltaTime)
        {
            if (go == null) yield break;

            tick += Time.deltaTime;
            if (tick >= DamageTick)
            {
                tick -= DamageTick;
                if ((PlayerPosition() - center).sqrMagnitude <= radius * radius)
                {
                    Hurt(dps * DamageTick);
                    if (player != null) player.ApplySlow(slow, DamageTick + 0.1f);
                }
            }

            float fade = Mathf.Clamp01((zoneActive - t) / 0.5f);
            SetColor(fill, new Color(hit.r, hit.g, hit.b, 0.3f * fade));
            yield return null;
        }

        RemoveHazard(go);
    }

    // ── ② KEY EXCHANGE BEAM ─────────────────────────────────

    IEnumerator KeyExchangeBeam()
    {
        Vector2 center = transform.position;
        Vector2 toPlayer = PlayerPosition() - center;
        if (toPlayer.sqrMagnitude < 0.001f) toPlayer = Vector2.up;

        float angle = Mathf.Atan2(-toPlayer.x, toPlayer.y) * Mathf.Rad2Deg;   // 플레이어 방향에 수직
        float spin = (phase == 2 ? beamSpinPhase2 : beamSpin) * (Random.value < 0.5f ? 1f : -1f);

        StartCoroutine(Beam(center, angle, spin));
        if (phase == 2) StartCoroutine(Beam(center, angle + 90f, spin));   // 십자

        yield return new WaitForSeconds(nodeThrowTime + beamDuration);
    }

    IEnumerator Beam(Vector2 center, float angle, float spin)
    {
        Color warn = Warn, hit = Hit;
        float width = phase == 2 ? beamWidthPhase2 : beamWidth;
        float dps = phase == 2 ? beamDpsPhase2 : beamDps;

        float rad0 = angle * Mathf.Deg2Rad;
        Vector2 side = new(Mathf.Cos(rad0), Mathf.Sin(rad0));

        GameObject go = NewHazard("Key Exchange Beam");
        float nodeHealth = Mathf.Max(nodeHealthMin, body.MaxHealth * nodeHealthRatio);
        RansomwareKeyNode a = MakeKeyNode(go, "Key Node A", center, nodeHealth, 1.1f, nodeColor);
        RansomwareKeyNode b = MakeKeyNode(go, "Key Node B", center, nodeHealth, 1.1f, nodeColor);
        a.hittable = b.hittable = false;

        Vector2 targetA = center + side * nodeDistance;
        Vector2 targetB = center - side * nodeDistance;
        LineRenderer markA = AddLine(go, "Landing A", 0.2f, warn);
        LineRenderer markB = AddLine(go, "Landing B", 0.2f, warn);
        LineRenderer preview = AddLine(go, "Preview", 0.15f, warn);
        preview.positionCount = 2;

        for (float t = 0f; t < nodeThrowTime; t += Time.deltaTime)
        {
            if (go == null) yield break;
            float k = t / nodeThrowTime;
            float lift = Mathf.Sin(k * Mathf.PI) * 4f;
            a.transform.position = Vector2.Lerp(center, targetA, k) + Vector2.up * lift;
            b.transform.position = Vector2.Lerp(center, targetB, k) + Vector2.up * lift;
            Circle(markA, targetA, Mathf.Lerp(3f, 1.2f, k));
            Circle(markB, targetB, Mathf.Lerp(3f, 1.2f, k));
            // 레이저가 지나갈 줄을 미리 깜빡여 보여준다
            preview.SetPosition(0, targetA);
            preview.SetPosition(1, targetB);
            Color c = warn; c.a *= 0.4f + 0.6f * Mathf.Abs(Mathf.Sin(t * 20f));
            SetColor(preview, c);
            yield return null;
        }
        if (go == null) yield break;

        Destroy(markA.gameObject);
        Destroy(markB.gameObject);
        Destroy(preview.gameObject);
        a.hittable = b.hittable = true;
        SfxPlayer.Play(laserFireClip, 0.85f, 0.1f, SfxTier.Hazard);

        LineRenderer glow = AddLine(go, "Glow", width * 2.2f, new Color(hit.r, hit.g, hit.b, 0.25f));
        LineRenderer beam = AddLine(go, "Beam", width, hit);
        glow.positionCount = beam.positionCount = 2;
        float half = width * 0.5f + 0.35f;
        float tick = 0f;
        bool broken = false;

        for (float t = 0f; t < beamDuration; t += Time.deltaTime)
        {
            if (go == null) yield break;
            if (!a.Alive || !b.Alive) { broken = true; break; }

            angle += spin * Time.deltaTime;
            float rad = angle * Mathf.Deg2Rad;
            Vector2 dir = new(Mathf.Cos(rad), Mathf.Sin(rad));
            Vector2 pa = center + dir * nodeDistance;
            Vector2 pb = center - dir * nodeDistance;
            a.transform.position = pa;
            b.transform.position = pb;

            beam.SetPosition(0, pa); beam.SetPosition(1, pb);
            glow.SetPosition(0, pa); glow.SetPosition(1, pb);
            Color c = hit;
            c.a *= 0.8f + 0.2f * Mathf.Sin(t * 40f);
            SetColor(beam, c);

            tick += Time.deltaTime;
            if (tick >= DamageTick)
            {
                tick -= DamageTick;
                if (DistanceToSegment(PlayerPosition(), pa, pb) <= half) Hurt(dps * DamageTick);
            }
            yield return null;
        }

        if (broken) Log(l => l.System("KEY NODE DESTROYED — exchange aborted."));
        RemoveHazard(go);
    }

    // ── ③ RANSOM DEMAND ─────────────────────────────────────

    IEnumerator RansomDemand()
    {
        Vector2 from = PlayerPosition();
        Vector2 keyAt = from + Random.insideUnitCircle.normalized * Random.Range(keyDistance.x, keyDistance.y);

        GameObject go = NewHazard("Decrypt Key");
        RansomwareKeyNode key = MakeKeyNode(go, "Decrypt Key", keyAt, 0.01f, 0.9f, keyColor, diamond: true);
        AddBeacon(go, keyAt, keyColor);

        playerLabel = playerLabel != null ? playerLabel : MakeLabel("Ransom Countdown", 5f, hitColor);
        playerLabel.gameObject.SetActive(true);

        Log(l => l.Error($"ENCRYPTING... {ransomTime:0.0}s — reach the Decrypt Key!"));

        bool collected = false;
        for (float t = ransomTime; t > 0f; t -= Time.deltaTime)
        {
            if (go == null || !body.IsAlive) break;

            if (key.Alive && (PlayerPosition() - keyAt).sqrMagnitude <= keyPickupRadius * keyPickupRadius)
                key.Break();
            if (!key.Alive) { collected = true; break; }

            key.transform.position = keyAt + Vector2.up * (Mathf.Sin(Time.time * 4f) * 0.3f);
            playerLabel.text = $"ENCRYPTING... {t:0.0}s";
            playerLabel.transform.position = PlayerPosition() + Vector2.up * 1.8f;
            yield return null;
        }

        playerLabel.gameObject.SetActive(false);
        RemoveHazard(go);
        if (!body.IsAlive) yield break;

        if (collected)
        {
            // 그로기는 초록 키 조각을 다 모았을 때만 — 여기선 벌을 피하고 증강만 되찾는다
            int freed = augments != null ? augments.UnlockAll() : 0;
            Log(l => l.System($"DECRYPTED — payment avoided, {freed} augment(s) restored."));
            ShowBanner("DECRYPTED", freed > 0 ? $"몸값 회피 · 증강 {freed}개 복구" : "몸값 회피", keyColor, 1.6f);
            yield break;
        }

        Hurt(Random.Range(failDamage.x, failDamage.y));
        if (player != null) player.Knockback(PlayerPosition() - (Vector2)transform.position, failKnockback);
        invulnerableRemain = Mathf.Max(invulnerableRemain, failShieldTime);
        EncryptAugments(1, "PAYMENT FAILED");
    }

    // ── ④ CIPHER BARRAGE / CHAIN DASH ───────────────────────

    IEnumerator CipherBarrage()
    {
        for (int v = 0; v < fanVolleys; v++)
        {
            Vector2 from = transform.position;
            Vector2 toPlayer = PlayerPosition() - from;
            // 연사마다 살짝 비튼다 — 같은 자리에 서 있으면 맞게
            float twist = (v - (fanVolleys - 1) * 0.5f) * fanSpread * 0.5f;

            for (int i = 0; i < fanBullets; i++)
            {
                float spread = (i - (fanBullets - 1) * 0.5f) * fanSpread + twist;
                Vector2 dir = Quaternion.Euler(0f, 0f, spread) * toPlayer;
                Shoot(from, dir, i % 2 == 1);
            }
            SfxPlayer.Play(bulletClip, 0.7f, 0.08f, SfxTier.Combat);
            yield return new WaitForSeconds(fanInterval);
        }

        FireRing(transform.position, barrageRingBullets, Random.Range(0f, 360f));
        yield return new WaitForSeconds(0.3f);
    }

    IEnumerator ChainDash()
    {
        int dashes = Random.Range(2, 4);

        for (int d = 0; d < dashes && body.IsAlive; d++)
        {
            Vector2 start = rigid.position;
            Vector2 toPlayer = PlayerPosition() - start;
            if (toPlayer.sqrMagnitude < 0.001f) toPlayer = Vector2.right;
            float length = Mathf.Min(toPlayer.magnitude + dashOvershoot, dashMaxDistance);
            Vector2 end = start + toPlayer.normalized * length;

            dashing = true;
            GameObject go = NewHazard("Chain Dash Warning");
            LineRenderer line = AddLine(go, "Line", BodyRadius() * 2f, Warn);
            line.positionCount = 2;
            line.SetPosition(0, start);
            line.SetPosition(1, end);

            for (float t = 0f; t < dashWarn; t += Time.deltaTime)
            {
                if (go == null) { dashing = false; yield break; }
                Color c = Warn;
                c.a *= 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 20f));
                SetColor(line, c);
                yield return null;
            }
            RemoveHazard(go);

            SfxPlayer.Play(dashClip, 0.95f, 0.05f, SfxTier.Hazard);
            bool hit = false;
            float hitRadius = BodyRadius();
            float ghostClock = 0f;
            while (body.IsAlive)
            {
                yield return new WaitForFixedUpdate();

                ghostClock -= Time.fixedDeltaTime;
                if (ghostClock <= 0f)
                {
                    ghostClock = 0.05f;
                    DashGhost.Spawn(transform, Hit, 0.22f);
                }

                Vector2 pos = rigid.position;
                Vector2 next = Vector2.MoveTowards(pos, end, dashSpeed * Time.fixedDeltaTime);
                rigid.MovePosition(next);

                if (!hit && DistanceToSegment(PlayerPosition(), pos, next) <= hitRadius)
                {
                    hit = true;
                    Hurt(dashDamage);
                    if (player != null) player.Knockback(PlayerPosition() - next, 4f);
                }

                if ((next - end).sqrMagnitude < 0.01f) break;
            }

            CameraJuice.Shake(0.24f, 0.14f);
            CombatVfx.SpawnPixelBurst(end, Hit, 10, 6.5f, 0.26f, 0.24f, 56);
            FireRing(end, dashRingBullets, Random.Range(0f, 360f));
            dashing = false;
            yield return new WaitForSeconds(0.3f);
        }

        dashing = false;
    }

    void FireRing(Vector2 center, int count, float offsetDeg)
    {
        SfxPlayer.Play(bulletClip, 0.7f, 0.08f, SfxTier.Combat);
        for (int i = 0; i < count; i++)
        {
            float a = (offsetDeg + 360f * i / count) * Mathf.Deg2Rad;
            Shoot(center, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), i % 2 == 1);
        }
    }

    void Shoot(Vector2 from, Vector2 dir, bool lockShape)
    {
        Sprite[] frames = lockShape ? lockFrames : dollarFrames;
        RansomwareBullet b = RansomwareBullet.Spawn(from, dir, bulletSpeed, bulletDamage, lockShape, bulletColor, LineMat(),
                                                    frames: frames, frameRate: bulletFrameRate);
        if (b != null) b.transform.localScale = Vector3.one * bulletScale;
    }

    float BodyRadius()
    {
        if (bodyCollider == null) return 1.5f;
        Vector3 e = bodyCollider.bounds.extents;
        return Mathf.Max(0.8f, Mathf.Min(e.x, e.y));
    }

    // ── ⑤ SYSTEM LOCKDOWN ───────────────────────────────────

    /// <summary>
    /// 방화벽 우리 — 플레이어 둘레에 원형 벽을 세운다. 벽 밖으로 나가려 하면 안으로 튕기고 아프다.
    /// 그동안 대시가 봉인된다. 2페이즈는 더 좁고 길며, 중간에 조작이 반전된다.
    /// 패턴은 경고만 기다리고 넘어간다 — 우리 안에서 다음 패턴을 맞게.
    /// </summary>
    IEnumerator SystemLockdown()
    {
        // 그새 키 조각이 깔렸으면 가두지 않는다(MainLoop 가 미리 거르지만, 같은 프레임에 깔릴 수 있다)
        if (fragmentRunActive || pendingFragments) yield break;

        // 레이저와 동시에 나오지 않는다 — 쏘던 한 발이 끝날 때까지 기다리고, 그동안 새 조준은 막는다
        lockdownPending = true;
        while (laserActive && body.IsAlive) yield return null;
        if (!body.IsAlive) { lockdownPending = false; yield break; }

        StartCoroutine(CageGuarded(PlayerPosition()));   // 첫 줄에서 cageActive 가 바로 켜진다
        lockdownPending = false;
        yield return new WaitForSeconds(cageWarn + 1f);
    }

    // ── ⑦ TRACE LASER ───────────────────────────────────────

    /// <summary>레이저를 새로 조준해도 되는가. 방화벽 우리·필살기·기절·전환 중엔 쉰다.</summary>
    bool LaserAllowed => !cageActive && !lockdownPending && !ultimateActive && groggyRemain <= 0f && !transitioning;

    /// <summary>
    /// 2페이즈 내내 도는 추적 레이저 — 한 발이 끝나면 바로 다음 조준선이 나온다.
    /// 다른 패턴과 겹쳐 돈다. 방화벽 우리·충격파 필살기·기절 동안만 쉰다.
    /// </summary>
    IEnumerator LaserStorm()
    {
        while (body.IsAlive && phase == 2)
        {
            while (!LaserAllowed && body.IsAlive) yield return null;
            if (!body.IsAlive) yield break;

            yield return LaserShot();
            if (laserGapPhase2 > 0f) yield return new WaitForSeconds(laserGapPhase2);
        }
    }

    /// <summary>
    /// 한 발: 맵 어딘가(매번 다른 곳, 보스와 무관)에 발사대가 생기고, 거기서 뻗은 얇은 조준선(피해 없음)이 일정 시간 플레이어를 따라간다 →
    /// 잠깐 멈춰 굳는다(이때 비켜야 한다) → 굳은 방향으로 굵은 레이저가 발사된다(따라가지 않는다). 한 번만 맞는다.
    /// </summary>
    IEnumerator LaserShot()
    {
        laserActive = true;

        Color warn = Warn, hit = Hit;
        float track = phase == 2 ? laserTrackTimePhase2 : laserTrackTime;
        float damage = phase == 2 ? laserDamagePhase2 : laserDamage;

        GameObject go = NewHazard("Trace Laser");

        // 발사대는 보스가 아니라 맵 어딘가 — 매번 플레이어 둘레의 다른 곳에 생긴다
        float ea = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        Vector2 from = PlayerPosition() + new Vector2(Mathf.Cos(ea), Mathf.Sin(ea)) * Random.Range(laserEmitterDistance.x, laserEmitterDistance.y);
        LineRenderer emitterRing = AddLine(go, "Emitter Ring", 0.2f, warn);
        Circle(emitterRing, from, 0.9f);
        LineRenderer emitterCore = AddLine(go, "Emitter Core", 0.6f, hit);
        Circle(emitterCore, from, 0.3f);

        LineRenderer sight = AddLine(go, "Sight", 0.12f, warn);
        sight.positionCount = 2;
        sight.numCapVertices = 0;

        Vector2 dir = Vector2.up;

        // 1) 조준 — 발사대는 그 자리, 조준선만 플레이어를 따라간다. 끝나 갈수록 굵어지고 빨리 깜빡인다
        for (float t = 0f; t < track; t += Time.deltaTime)
        {
            if (go == null) { laserActive = false; yield break; }

            Circle(emitterRing, from, 0.9f + 0.3f * Mathf.Sin(t * 12f));
            Vector2 to = PlayerPosition() - from;
            if (to.sqrMagnitude > 0.001f) dir = to.normalized;

            sight.SetPosition(0, from);
            sight.SetPosition(1, from + dir * laserLength);
            float k = t / track;
            sight.startWidth = sight.endWidth = Mathf.Lerp(0.1f, 0.3f, k);
            Color c = warn; c.a *= 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * Mathf.Lerp(8f, 30f, k)));
            SetColor(sight, c);
            yield return null;
        }

        // 2) 고정 — 더는 안 따라간다. 붉게 굳어 "지금 비켜라" 를 알린다
        // 조준 마지막 프레임 사이에 페이즈 전환 등으로 장판이 걷혔을 수 있다
        if (go == null) { laserActive = false; yield break; }
        SfxPlayer.Play(laserWarnClip, 0.85f, 0.08f, SfxTier.Hazard);
        Vector2 end = from + dir * laserLength;
        sight.SetPosition(0, from);
        sight.SetPosition(1, end);
        sight.startWidth = sight.endWidth = 0.35f;
        for (float t = 0f; t < laserLockTime; t += Time.deltaTime)
        {
            if (go == null) { laserActive = false; yield break; }
            SetColor(sight, Mathf.Sin(t * 60f) > 0f ? hit : Color.white);
            yield return null;
        }
        if (go == null) { laserActive = false; yield break; }
        Destroy(sight.gameObject);

        // 3) 발사 — 굳은 방향 그대로. 판정은 발사 동안 한 번만
        SfxPlayer.Play(laserFireClip, 0.95f, 0.08f, SfxTier.Hazard);
        CameraJuice.Shake(0.26f, 0.15f);
        CombatVfx.SpawnPixelStar(from, hit, 1.4f, 0.22f, 60);
        CombatVfx.SpawnPixelLightning(from, end, hit, 0.22f, 0.20f, 59);
        LineRenderer glow = AddLine(go, "Glow", laserWidth * 2.4f, new Color(hit.r, hit.g, hit.b, 0.3f));
        LineRenderer beam = AddLine(go, "Beam", laserWidth, hit);
        LineRenderer core = AddLine(go, "Core", laserWidth * 0.35f, Color.white);
        foreach (LineRenderer lr in new[] { glow, beam, core })
        {
            lr.positionCount = 2;
            lr.SetPosition(0, from);
            lr.SetPosition(1, end);
        }

        bool struck = false;
        float half = laserWidth * 0.5f + 0.3f;
        for (float t = 0f; t < laserFireTime; t += Time.deltaTime)
        {
            if (go == null) { laserActive = false; yield break; }

            if (!struck && DistanceToSegment(PlayerPosition(), from, end) <= half)
            {
                struck = true;
                Hurt(damage);
            }

            float fade = 1f - t / laserFireTime;
            float w = laserWidth * (0.6f + 0.4f * fade);
            beam.startWidth = beam.endWidth = w;
            glow.startWidth = glow.endWidth = w * 2.4f;
            SetColor(beam, new Color(hit.r, hit.g, hit.b, hit.a * fade));
            SetColor(glow, new Color(hit.r, hit.g, hit.b, 0.3f * fade));
            SetColor(core, new Color(1f, 1f, 1f, fade));
            yield return null;
        }

        RemoveHazard(go);
        laserActive = false;
    }

    /// <summary>우리가 서 있는 동안 표시를 켜 두고, 걷히면 미뤄 둔 키 조각을 깐다.</summary>
    IEnumerator CageGuarded(Vector2 center)
    {
        cageActive = true;
        yield return Cage(center);
        cageActive = false;

        if (pendingFragments)
        {
            pendingFragments = false;
            if (body.IsAlive && augments != null && augments.LockedCount > 0 && !fragmentRunActive)
                StartCoroutine(FragmentRun());
        }
    }

    IEnumerator Cage(Vector2 center)
    {
        Color warn = Warn, hit = Hit;
        float radius = phase == 2 ? cageRadiusPhase2 : cageRadius;
        float duration = phase == 2 ? cageDurationPhase2 : cageDuration;
        bool invert = phase == 2;

        GameObject go = NewHazard("Firewall Cage");
        LineRenderer wall = AddLine(go, "Wall", 0.5f, warn);
        LineRenderer wallGlow = AddLine(go, "Wall Glow", 1.4f, new Color(warn.r, warn.g, warn.b, 0.2f));

        // 경고 — 바깥에서 좁혀 들어온다
        for (float t = 0f; t < cageWarn; t += Time.deltaTime)
        {
            if (go == null) yield break;
            float r = Mathf.Lerp(radius * 2f, radius, t / cageWarn);
            Circle(wall, center, r);
            Circle(wallGlow, center, r);
            yield return null;
        }
        if (go == null) yield break;

        SetColor(wall, hit);
        SetColor(wallGlow, new Color(hit.r, hit.g, hit.b, 0.3f));
        Circle(wall, center, radius);
        Circle(wallGlow, center, radius);

        SfxPlayer.Play(cageLockClip, 0.95f, 0.2f, SfxTier.Hazard);
        if (player != null) player.LockDash(duration);
        ShowBanner("SYSTEM LOCKDOWN", invert ? "대시 봉인 · 곧 조작이 뒤집힌다" : "대시 봉인 · 방화벽 밖으로 못 나간다", hit, 1.6f);

        float nextRing = cageRingInterval * 0.5f;
        float invertAt = invert ? duration * 0.35f : -1f;
        float invertEnd = invertAt + invertDuration;
        float lastWallHit = -10f;

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (go == null) break;

            // 벽 — 밖으로 나가면 안쪽으로 튕겨 들어오고 아프다
            Vector2 off = PlayerPosition() - center;
            if (off.magnitude > radius - 0.4f)
            {
                if (player != null) player.Knockback(-off, 2.5f, 0.12f);
                if (Time.time - lastWallHit > 0.4f) { lastWallHit = Time.time; Hurt(cageWallDamage); }
            }

            // 우리 안으로 탄막 — 보스는 바깥에서 쏜다
            nextRing -= Time.deltaTime;
            if (nextRing <= 0f)
            {
                nextRing = cageRingInterval * (phase == 2 ? 0.7f : 1f);
                FireRing(transform.position, phase == 2 ? 20 : 14, Random.Range(0f, 360f));
            }

            // 2페이즈 — 조작 반전
            if (invert && player != null)
            {
                if (t >= invertAt && t < invertEnd && !invertedByMe && !player.invertX)
                {
                    player.invertX = true;
                    invertedByMe = true;
                    ShowBanner("INPUT HIJACKED", "조작이 반전됐다", hitColorPhase2, 1.2f);
                }
                else if (t >= invertEnd && invertedByMe)
                {
                    player.invertX = false;
                    invertedByMe = false;
                }
            }

            // 끝나 갈 때 깜빡여 알려준다
            if (duration - t < 1f)
            {
                Color c = hit; c.a *= 0.3f + 0.7f * Mathf.Abs(Mathf.Sin(t * 18f));
                SetColor(wall, c);
            }
            yield return null;
        }

        if (invertedByMe && player != null) { player.invertX = false; invertedByMe = false; }
        RemoveHazard(go);
    }

    // ── 증강 암호화 · 복호화 키 조각 ────────────────────────

    const string UnlockHint = "초록 키 조각을 모두 먹어야 잠긴 증강이 풀린다";

    /// <summary>
    /// 증강을 잠근다(한 번에 하나씩 부르는 것이 원칙). 잠긴 증강마다 아이콘과 이름을 화면 가운데 크게 한 번 띄우고,
    /// 키 조각이 깔려 있지 않으면 바로 깐다.
    /// </summary>
    void EncryptAugments(int count, string headline, bool startFragments = true)
    {
        if (augments == null) return;

        List<AugmentData> lockedNow = augments.LockRandomData(count);
        if (lockedNow.Count == 0) return;

        // 키 조각은 잠금 2~3번에 한 번 — 매번 나오면 잠금이 아무 위협도 안 된다
        locksSinceFragments += lockedNow.Count;
        bool due = startFragments && locksSinceFragments >= locksUntilFragments
                && !fragmentRunActive && !pendingFragments;

        int left = Mathf.Max(0, locksUntilFragments - locksSinceFragments);
        foreach (AugmentData d in lockedNow)
        {
            string n = string.IsNullOrEmpty(d.displayName) ? d.name : d.displayName;
            Log(l => l.Error($"{headline}: {n} LOCKED"));
            string hint = due
                ? $"{headline} — 초록 키 조각이 나타났다! {UnlockHint}"
                : $"{headline} — {UnlockHint} (키 조각까지 잠금 {left}번 더)";
            ShowBanner($"LOCKED : {n}", hint, hitColor, 2.6f, d.icon);
        }

        if (!due) return;

        locksSinceFragments = 0;
        locksUntilFragments = Random.Range(fragmentEveryLocks.x, fragmentEveryLocks.y + 1);

        // 우리 안이면 우리가 걷힌 뒤에 깐다
        if (cageActive) pendingFragments = true;
        else StartCoroutine(FragmentRun());
    }

    int locksSinceFragments;
    int locksUntilFragments = 2;

    /// <summary>증강 암호화 패턴 — 보스가 기를 모았다가 증강 하나를 잠근다. 2페이즈는 더 빨리 모은다.</summary>
    IEnumerator AugmentEncrypt()
    {
        if (augments == null || augments.LockableCount == 0) yield break;   // 잠글 게 없으면 넘어간다

        float channel = phase == 2 ? encryptChannelPhase2 : encryptChannel;
        SfxPlayer.Play(laserWarnClip, 0.8f, 0.2f, SfxTier.Hazard);

        // 예고 — 보스에서 플레이어로 이어지는 깜빡이는 줄 + 머리 위 진행
        GameObject go = NewHazard("Encrypt Channel");
        LineRenderer link = AddLine(go, "Link", 0.25f, Warn);
        link.positionCount = 2;
        for (float t = 0f; t < channel; t += Time.deltaTime)
        {
            if (go == null) yield break;
            link.SetPosition(0, transform.position);
            link.SetPosition(1, PlayerPosition());
            Color c = Hit; c.a *= 0.3f + 0.7f * Mathf.Abs(Mathf.Sin(t * 22f));
            SetColor(link, c);
            channelText = $"ENCRYPTING AUGMENT... {Mathf.RoundToInt(t / channel * 100f)}%";
            yield return null;
        }
        channelText = null;
        RemoveHazard(go);

        EncryptAugments(1, "AUGMENT ENCRYPTED");
    }

    /// <summary>
    /// 맵에 흩어진 키 조각을 제한 시간 안에 모두 밟으면 증강 전부 복호화.
    /// 공격으로는 못 먹는다(콜라이더가 없다) — 패턴을 피하며 직접 가야 한다.
    /// </summary>
    IEnumerator FragmentRun()
    {
        fragmentRunActive = true;

        int count = phase == 2 ? fragmentsPhase2 : fragments;
        float limit = phase == 2 ? fragmentTimePhase2 : fragmentTime;

        // 서로 반대편에 흩는다 — 한 방향으로만 가서는 다 못 먹는다
        Vector2 origin = PlayerPosition();
        float a0 = Random.Range(0f, 360f);
        var spots = new List<Vector2>();
        var objs = new List<GameObject>();
        for (int i = 0; i < count; i++)
        {
            float a = (a0 + 360f * i / count + Random.Range(-20f, 20f)) * Mathf.Deg2Rad;
            Vector2 at = origin + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(fragmentDistance.x, fragmentDistance.y);
            spots.Add(at);

            // 장판이 아니라 오버레이 목록에 둔다 — 2페이즈 전환이 장판을 걷을 때 같이 사라지면 억울한 실패가 된다
            var go = new GameObject("Decrypt Fragment");
            overlays.Add(go);
            go.transform.position = at;
            LineRenderer d = AddLocalLine(go, "Diamond", 0.2f, fragmentColor);
            d.positionCount = 5;
            d.SetPositions(new[] { new Vector3(0, 0.7f), new Vector3(0.45f, 0), new Vector3(0, -0.7f), new Vector3(-0.45f, 0), new Vector3(0, 0.7f) });
            AddBeacon(go, at, fragmentColor);
            objs.Add(go);
        }

        // 잠금 배너가 이미 "조각을 먹어야 풀린다" 를 말했다. 여기선 로그만 — 큰 글씨가 겹치면 아무것도 안 읽힌다
        Log(l => l.Warning($"DECRYPT: collect all {count} green key fragments in {limit:0}s to unlock augments."));

        // 가장 가까운 조각을 가리키는 화살표 — 플레이어 둘레를 돈다
        var arrowGo = new GameObject("Fragment Arrow");
        overlays.Add(arrowGo);
        LineRenderer arrow = AddLine(arrowGo, "Arrow", 0.28f, fragmentColor);
        arrow.positionCount = 3;
        arrow.numCapVertices = 0;

        int got = 0;
        float remain = limit;
        while (remain > 0f && got < count && body.IsAlive && augments != null && augments.LockedCount > 0)
        {
            Vector2 me = PlayerPosition();
            int nearest = -1;
            float best = float.MaxValue;

            for (int i = 0; i < spots.Count; i++)
            {
                if (objs[i] == null) continue;
                objs[i].transform.position = spots[i] + Vector2.up * (Mathf.Sin(Time.time * 3f + i) * 0.25f);

                float d2 = (me - spots[i]).sqrMagnitude;
                if (d2 <= fragmentPickupRadius * fragmentPickupRadius)
                {
                    overlays.Remove(objs[i]);
                    Destroy(objs[i]);
                    objs[i] = null;
                    got++;
                    continue;
                }
                if (d2 < best) { best = d2; nearest = i; }
            }

            // 화살표 — 가까이 가면(3유닛 안) 숨긴다. 남은 시간이 적으면 빨갛게 깜빡인다
            if (nearest >= 0 && best > 9f)
            {
                arrowGo.SetActive(true);
                Vector2 dir = (spots[nearest] - me).normalized;
                Vector2 side = new(-dir.y, dir.x);
                Vector2 tip = me + dir * 3.2f;
                arrow.SetPosition(0, tip - dir * 0.7f + side * 0.6f);
                arrow.SetPosition(1, tip);
                arrow.SetPosition(2, tip - dir * 0.7f - side * 0.6f);
                bool urgent = remain < 3f;
                Color c = urgent && Mathf.Sin(Time.time * 20f) > 0f ? hitColor : fragmentColor;
                SetColor(arrow, c);
            }
            else arrowGo.SetActive(false);

            statusText = $"KEY {got}/{count} · {remain:0.0}s\n조각을 모두 먹으면 증강 해제";
            remain -= Time.deltaTime;
            yield return null;
        }

        overlays.Remove(arrowGo);
        Destroy(arrowGo);
        foreach (GameObject o in objs) if (o != null) { overlays.Remove(o); Destroy(o); }
        statusText = null;
        fragmentRunActive = false;

        if (!body.IsAlive || augments == null || augments.LockedCount == 0) yield break;

        if (got >= count)
        {
            int freed = augments.UnlockAll();
            EnterGroggy(fragmentGroggyTime, stopPattern: true);
            Log(l => l.System($"DECRYPTION SUCCESS — {freed} augment(s) restored. Boss stunned {fragmentGroggyTime:0}s."));
            ShowBanner("DECRYPTION SUCCESS", $"증강 {freed}개 복구 · 보스 {fragmentGroggyTime:0}초 기절 — 지금 공격하라!", fragmentColor, 2.2f);
            yield break;
        }

        // 실패 — 하나 더 잠근다(큰 메시지). 바로 다시 깔지 않는다 — 다음 키 조각은 잠금 2~3번 뒤
        Log(l => l.Error("DECRYPTION FAILED — next key fragments after more encryptions."));
        EncryptAugments(1, "DECRYPTION FAILED", startFragments: false);
    }

    // ── 회복 패치 ───────────────────────────────────────────

    /// <summary>
    /// 보스전 동안 가끔 맵에 회복 패치가 생긴다. 한 번에 하나, 일정 시간 뒤 사라진다(끝나 갈 때 깜빡임).
    /// 밟으면 최대 체력의 일정 비율을 채운다. 패턴을 피하다가 줍게 위치는 플레이어에서 조금 떨어뜨린다.
    /// </summary>
    IEnumerator HealPatches()
    {
        while (body.IsAlive)
        {
            yield return new WaitForSeconds(Random.Range(healInterval.x, healInterval.y));
            if (!body.IsAlive || playerHealth == null) yield break;

            Vector2 at = PlayerPosition() + Random.insideUnitCircle.normalized * Random.Range(healDistance.x, healDistance.y);

            var go = new GameObject("Recovery Patch");
            overlays.Add(go);

            // 그림은 자식에 크게 — 월드 좌표 선(바닥 원·빛기둥)은 배율의 영향을 안 받게 따로 둔다
            var icon = new GameObject("Icon");
            icon.transform.SetParent(go.transform, false);
            icon.transform.position = at;
            icon.transform.localScale = Vector3.one * healScale;

            SpriteRenderer sr = null;
            if (healFrames != null && healFrames.Length > 0 && healFrames[0] != null)
            {
                sr = icon.AddComponent<SpriteRenderer>();
                sr.sprite = healFrames[0];
                sr.sortingLayerName = "Effect";
                sr.sortingOrder = 40;
            }
            else
            {
                // 그림이 없을 때 — 큰 초록 십자
                LineRenderer h = AddLocalLine(icon, "Cross H", 0.4f, healColor);
                h.positionCount = 2; h.SetPosition(0, new Vector3(-0.6f, 0)); h.SetPosition(1, new Vector3(0.6f, 0));
                LineRenderer v = AddLocalLine(icon, "Cross V", 0.4f, healColor);
                v.positionCount = 2; v.SetPosition(0, new Vector3(0, -0.6f)); v.SetPosition(1, new Vector3(0, 0.6f));
            }

            // 바닥에 퍼지는 고리 + 옅은 원판 + 굵고 긴 빛기둥 — 멀리서도 눈에 띄게
            LineRenderer padFill = AddLine(go, "Pad", healPickupRadius, new Color(healColor.r, healColor.g, healColor.b, 0.18f));
            padFill.sortingOrder = 24;
            Circle(padFill, at, healPickupRadius * 0.5f);
            LineRenderer padEdge = AddLine(go, "Pad Edge", 0.22f, healColor);
            Circle(padEdge, at, healPickupRadius);
            LineRenderer ripple = AddLine(go, "Ripple", 0.18f, healColor);
            LineRenderer pillar = AddLine(go, "Pillar", 1.1f, new Color(healColor.r, healColor.g, healColor.b, 0.5f));
            pillar.positionCount = 2;
            pillar.SetPosition(0, at);
            pillar.SetPosition(1, at + Vector2.up * 14f);
            pillar.endColor = new Color(healColor.r, healColor.g, healColor.b, 0f);
            pillar.sortingOrder = 23;

            TextMeshPro tag = MakeLabel("Heal Tag", 6f, healColor);
            tag.transform.SetParent(go.transform, false);
            tag.text = $"+HP {Mathf.RoundToInt(healRatio * 100f)}%";

            // 플레이어 둘레에서 패치를 가리키는 화살표 — 키 조각 화살표(3.2)보다 바깥, "+" 표시가 붙는다
            var arrowGo = new GameObject("Heal Arrow");
            arrowGo.transform.SetParent(go.transform, false);
            LineRenderer arrow = AddLine(arrowGo, "Arrow", 0.32f, healColor);
            arrow.positionCount = 3;
            arrow.numCapVertices = 0;
            TextMeshPro arrowTag = MakeLabel("Heal Arrow Tag", 5f, healColor);
            arrowTag.transform.SetParent(arrowGo.transform, false);
            arrowTag.text = "+HP";

            ShowFloatText("회복 패치 등장!", healColor);
            Log(l => l.System("RECOVERY PATCH DEPLOYED — HP 회복 패치가 생겼다"));

            bool taken = false;
            for (float t = 0f; t < healLifetime && body.IsAlive; t += Time.deltaTime)
            {
                if (go == null) break;

                if (sr != null) sr.sprite = healFrames[(int)(t * frameRate) % healFrames.Length];
                icon.transform.position = at + Vector2.up * (0.6f + Mathf.Sin(t * 3f) * 0.25f);
                tag.transform.position = at + Vector2.up * (2.4f + healScale * 0.4f);

                // 바닥 파문 — 1초마다 안에서 밖으로 번진다
                float k = t % 1f;
                Circle(ripple, at, Mathf.Lerp(0.4f, healPickupRadius * 2.2f, k));
                SetColor(ripple, new Color(healColor.r, healColor.g, healColor.b, 1f - k));

                // 사라지기 3초 전부터 깜빡인다
                bool visible = healLifetime - t > 3f || Mathf.Sin(t * 20f) > 0f;
                if (sr != null) sr.enabled = visible;
                tag.gameObject.SetActive(visible);

                // 화살표 — 가까우면(5유닛 안) 숨긴다
                Vector2 me = PlayerPosition();
                Vector2 to = at - me;
                if (to.sqrMagnitude > 25f)
                {
                    arrowGo.SetActive(true);
                    Vector2 dir = to.normalized;
                    Vector2 side = new(-dir.y, dir.x);
                    Vector2 tip = me + dir * 4.6f;
                    arrow.SetPosition(0, tip - dir * 0.8f + side * 0.7f);
                    arrow.SetPosition(1, tip);
                    arrow.SetPosition(2, tip - dir * 0.8f - side * 0.7f);
                    arrowTag.transform.position = tip - dir * 1.6f;
                    SetColor(arrow, visible ? healColor : Color.white);
                }
                else arrowGo.SetActive(false);

                if ((PlayerPosition() - at).sqrMagnitude <= healPickupRadius * healPickupRadius)
                {
                    float amount = playerHealth.Max * healRatio;
                    playerHealth.Heal(amount);
                    Log(l => l.System($"PATCH APPLIED — HP +{Mathf.RoundToInt(amount)}"));
                    taken = true;
                    break;
                }
                yield return null;
            }

            if (go != null) { overlays.Remove(go); Destroy(go); }
            if (taken) ShowFloatText($"+{Mathf.RoundToInt(playerHealth.Max * healRatio)} HP", fragmentColor);
        }
    }

    /// <summary>플레이어 머리 위로 떠오르는 짧은 글씨.</summary>
    void ShowFloatText(string text, Color color)
    {
        TextMeshPro t = MakeLabel("Float Text", 7f, color);
        t.text = text;
        overlays.Add(t.gameObject);
        StartCoroutine(FloatAbovePlayer(t, 1.2f));
    }

    IEnumerator FloatAbovePlayer(TextMeshPro t, float life)
    {
        Color baseColor = t.color;
        for (float k = 0f; k < life; k += Time.deltaTime)
        {
            if (t == null) yield break;
            t.transform.position = PlayerPosition() + Vector2.up * (2f + k * 1.2f);
            Color c = baseColor; c.a = 1f - k / life;
            t.color = c;
            yield return null;
        }
        if (t != null) { overlays.Remove(t.gameObject); Destroy(t.gameObject); }
    }

    // ── 표시 ────────────────────────────────────────────────

    void UpdateAura(bool groggy)
    {
        if (aura == null) return;

        Color c;
        if (body.Invulnerable)
        {
            c = shieldColor;
            c.a *= 0.6f + 0.4f * Mathf.Sin(Time.time * 10f);
        }
        else if (groggy)
        {
            c = groggyColor;
            c.a *= 0.5f + 0.5f * Mathf.Sin(Time.time * 16f);
        }
        else if (phase == 2)
        {
            // 2페이즈 — 보라·빨강이 번갈아 거세게 맥동
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
            c = Color.Lerp(hitColorPhase2, pulseColor, k);
            c.a = 0.75f + 0.25f * k;
        }
        else
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
            c = pulseColor;
            c.a *= pulse * 0.45f;
        }
        aura.color = c;
    }

    void UpdateBossLabel()
    {
        // 보스 머리 위: 기절 > 암호화 기 모으기 / 플레이어 머리 위: 키 조각 진행
        bool groggy = groggyRemain > 0f;
        string overBoss = groggy ? $"STUNNED {groggyRemain:0.0}s — 방화벽 해제 · 받는 피해 x{groggyDamageMultiplier:0.0}"
                        : FirewallUp(false) ? FirewallText()
                        : channelText;
        string overPlayer = statusText;

        bossLabel = ShowLabel(bossLabel, "Boss Status", overBoss,
            (Vector2)transform.position + Vector2.up * ((bodyCollider != null ? bodyCollider.bounds.extents.y : 2f) + 1f),
            groggy ? groggyColor : hitColor);
        playerStatus = ShowLabel(playerStatus, "Key Status", overPlayer, PlayerPosition() + Vector2.up * 2.8f, fragmentColor);
    }

    TextMeshPro playerStatus;

    TextMeshPro ShowLabel(TextMeshPro label, string name, string text, Vector2 at, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            if (label != null) label.gameObject.SetActive(false);
            return label;
        }
        if (label == null) label = MakeLabel(name, 6f, color);
        label.gameObject.SetActive(true);
        label.color = color;
        label.transform.position = at;
        label.text = text;
        return label;
    }

    /// <summary>패턴 이름을 보스 머리 위에 크게 띄운다. 2페이즈는 보라색 + v2.0.</summary>
    void ShowPatternName(string title)
    {
        TextMeshPro t = MakeLabel("Pattern Name", 9f, Hit);
        t.text = title;
        overlays.Add(t.gameObject);
        StartCoroutine(FloatLabel(t, 1.4f));
    }

    IEnumerator FloatLabel(TextMeshPro t, float life)
    {
        float top = bodyCollider != null ? bodyCollider.bounds.extents.y : 2f;
        Color baseColor = t.color;
        for (float k = 0f; k < life; k += Time.deltaTime)
        {
            if (t == null) yield break;
            t.transform.position = (Vector2)transform.position + Vector2.up * (top + 2f + k * 0.6f);
            Color c = baseColor; c.a = 1f - Mathf.Clamp01((k - life * 0.6f) / (life * 0.4f));
            t.color = c;
            yield return null;
        }
        if (t != null) { overlays.Remove(t.gameObject); Destroy(t.gameObject); }
    }

    /// <summary>화면 가운데 큰 글씨. 게임이 멈춰 있어도 흐르도록 실제 시간으로 사라진다.</summary>
    // ── 배너 줄 세우기 — 큰 글씨는 한 번에 하나씩. 겹치면 둘 다 안 읽힌다 ──

    struct BannerRequest
    {
        public string title, sub;
        public Color color;
        public float life;
        public Sprite icon;
    }

    readonly Queue<BannerRequest> bannerQueue = new();
    bool bannerShowing;

    /// <summary>배너가 떠 있거나 기다리는 중인가. 첫 잠금 안내가 처음 안내를 기다릴 때 본다.</summary>
    bool BannerBusy => bannerShowing || bannerQueue.Count > 0;

    void ShowBanner(string title, string sub, Color color, float life, Sprite icon = null, bool important = false)
    {
        // 너무 밀리면 가벼운 안내는 버린다 — 지나간 상황의 안내가 한참 뒤에 뜨면 오히려 헷갈린다.
        // 증강 잠금(아이콘 있는 배너)과 충격파 안내(important)는 절대 버리지 않는다
        if (icon == null && !important && bannerQueue.Count >= 2) return;

        bannerQueue.Enqueue(new BannerRequest { title = title, sub = sub, color = color, life = life, icon = icon });
        if (!bannerShowing) StartCoroutine(BannerPump());
    }

    IEnumerator BannerPump()
    {
        bannerShowing = true;
        while (bannerQueue.Count > 0)
        {
            BannerRequest r = bannerQueue.Dequeue();
            GameObject go = BuildBanner(r.title, r.sub, r.color, r.life, r.icon, out CanvasGroup group, out TextMeshProUGUI head);
            yield return FadeBanner(go, group, head, r.life);
        }
        bannerShowing = false;
    }

    GameObject BuildBanner(string title, string sub, Color color, float life, Sprite icon,
                           out CanvasGroup group, out TextMeshProUGUI head)
    {
        var go = new GameObject("Ransomware Banner");
        overlays.Add(go);

        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 480;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = go.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = 0f;

        var band = new GameObject("Band", typeof(RectTransform), typeof(Image));
        band.transform.SetParent(go.transform, false);
        var br = (RectTransform)band.transform;
        br.anchorMin = new Vector2(0f, 0.5f); br.anchorMax = new Vector2(1f, 0.5f);
        br.sizeDelta = new Vector2(0f, 170f);
        br.anchoredPosition = new Vector2(0f, 100f);
        band.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.62f);

        // 도트 터미널 스타일 상하단 네온 보더 라인
        foreach (float yNorm in new[] { 1f, 0f })
        {
            var edgeGo = new GameObject("EdgeLine", typeof(RectTransform), typeof(Image));
            edgeGo.transform.SetParent(band.transform, false);
            var er = (RectTransform)edgeGo.transform;
            er.anchorMin = new Vector2(0f, yNorm);
            er.anchorMax = new Vector2(1f, yNorm);
            er.pivot = new Vector2(0.5f, yNorm);
            er.sizeDelta = new Vector2(0f, 4f);
            er.anchoredPosition = Vector2.zero;
            var eImg = edgeGo.GetComponent<Image>();
            eImg.color = new Color(color.r, color.g, color.b, 0.85f);
            eImg.raycastTarget = false;
        }

        head = BannerText(band.transform, title, 64f, color, new Vector2(0f, 22f));
        if (!string.IsNullOrEmpty(sub)) BannerText(band.transform, sub, 30f, Color.white, new Vector2(0f, -42f));

        // 잠긴 증강 아이콘 — 이름만으로는 HUD 의 어느 칸인지 바로 안 읽힌다
        if (icon != null)
        {
            br.sizeDelta = new Vector2(0f, 230f);
            var ig = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            ig.transform.SetParent(band.transform, false);
            var ir = (RectTransform)ig.transform;
            ir.anchorMin = ir.anchorMax = new Vector2(0.5f, 0.5f);
            ir.sizeDelta = new Vector2(150f, 150f);
            ir.anchoredPosition = new Vector2(-560f, 0f);
            var img = ig.GetComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.color = new Color(1f, 0.55f, 0.6f, 1f);
        }

        return go;
    }

    static TextMeshProUGUI BannerText(Transform parent, string text, float size, Color color, Vector2 pos)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 0.5f); rt.anchorMax = new Vector2(1f, 0.5f);
        rt.sizeDelta = new Vector2(0f, size * 1.4f);
        rt.anchoredPosition = pos;
        var t = go.AddComponent<TextMeshProUGUI>();
        // 한글이 네모로 안 나오게 — 프로젝트 UI 글꼴(D2Coding)
        if (UiTheme.Current != null && UiTheme.Current.mono != null) t.font = UiTheme.Current.mono;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        return t;
    }

    IEnumerator FadeBanner(GameObject go, CanvasGroup group, TextMeshProUGUI head, float life)
    {
        for (float t = 0f; t < life; t += Time.unscaledDeltaTime)
        {
            if (go == null) yield break;
            group.alpha = t < 0.15f ? t / 0.15f : 1f - Mathf.Clamp01((t - life + 0.4f) / 0.4f);
            head.transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Max(0f, 1f - t * 5f));
            float glitchX = t < 0.18f ? Mathf.Sin(t * 95f) * 8f * (1f - t / 0.18f) : 0f;
            head.transform.localPosition = new Vector3(glitchX, 22f, 0f);
            yield return null;
        }
        if (go != null) { overlays.Remove(go); Destroy(go); }
    }

    TextMeshPro MakeLabel(string name, float size, Color color)
    {
        var go = new GameObject(name);
        var text = go.AddComponent<TextMeshPro>();
        if (UiTheme.Current != null && UiTheme.Current.mono != null) text.font = UiTheme.Current.mono;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.rectTransform.sizeDelta = new Vector2(24f, 3f);

        var r = go.GetComponent<MeshRenderer>();
        r.sortingLayerName = "Effect";
        r.sortingOrder = 110;
        return text;
    }

    // ── 도우미 ──────────────────────────────────────────────

    RansomwareKeyNode MakeKeyNode(GameObject parent, string name, Vector2 at, float health, float radius, Color color, bool diamond = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.position = at;

        var node = go.AddComponent<RansomwareKeyNode>();
        node.Setup(health, radius);

        if (diamond)
        {
            LineRenderer d = AddLocalLine(go, "Diamond", 0.2f, color);
            d.positionCount = 5;
            d.SetPositions(new[] { new Vector3(0, 0.9f), new Vector3(0.6f, 0), new Vector3(0, -0.9f), new Vector3(-0.6f, 0), new Vector3(0, 0.9f) });
            LineRenderer core = AddLocalLine(go, "Core", 0.4f, Color.Lerp(color, Color.yellow, 0.5f));
            core.positionCount = 2;
            core.SetPosition(0, new Vector3(0, 0.3f));
            core.SetPosition(1, new Vector3(0, -0.3f));
        }
        else
        {
            LineRenderer ring = AddLocalLine(go, "Ring", 0.2f, color);
            LocalCircle(ring, radius);
            LineRenderer core = AddLocalLine(go, "Core", radius * 0.5f, color);
            LocalCircle(core, radius * 0.25f);
        }

        node.CaptureLines();
        return node;
    }

    /// <summary>멀리서도 보이게 세로로 긴 빛기둥.</summary>
    void AddBeacon(GameObject parent, Vector2 at, Color color)
    {
        LineRenderer b = AddLine(parent, "Beacon", 0.35f, new Color(color.r, color.g, color.b, 0.45f));
        b.positionCount = 2;
        b.SetPosition(0, at);
        b.SetPosition(1, at + Vector2.up * 6f);
        b.endColor = new Color(color.r, color.g, color.b, 0f);
    }

    LineRenderer[] DrawLock(GameObject parent, Vector2 c, float s, Color color)
    {
        LineRenderer lockBody = AddLine(parent, "Lock Body", 0.55f * s, color);
        lockBody.positionCount = 2;
        lockBody.SetPosition(0, c + new Vector2(-0.35f, -0.2f) * s);
        lockBody.SetPosition(1, c + new Vector2(0.35f, -0.2f) * s);

        LineRenderer shackle = AddLine(parent, "Lock Shackle", 0.12f * s, color);
        const int n = 12;
        shackle.positionCount = n + 1;
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.PI * i / n;
            shackle.SetPosition(i, c + new Vector2(Mathf.Cos(a) * 0.22f, 0.15f + Mathf.Sin(a) * 0.28f) * s);
        }
        return new[] { lockBody, shackle };
    }

    Vector2 PlayerPosition()
    {
        if (body.target != null) return body.target.position;
        if (player != null) return player.transform.position;
        return transform.position;
    }

    void Hurt(float amount)
    {
        if (playerHealth == null) return;
        if (playerHealth.AcceptsDamage) playerHealth.TakeDamage(amount);
        else if (playerHealth.IsDashInvulnerable) playerHealth.TryTriggerPerfectDodge(transform.position, isProjectileOrHazard: true);
    }

    static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
        return Vector2.Distance(p, a + ab * t);
    }

    GameObject NewHazard(string name)
    {
        var go = new GameObject(name);
        hazards.Add(go);
        return go;
    }

    void RemoveHazard(GameObject go)
    {
        hazards.Remove(go);
        if (go != null) Destroy(go);
    }

    void ClearHazards()
    {
        foreach (GameObject h in hazards) if (h != null) Destroy(h);
        hazards.Clear();
        if (invertedByMe && player != null) { player.invertX = false; invertedByMe = false; }
    }

    Material LineMat()
    {
        if (lineMaterial == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (s == null) s = Shader.Find("Sprites/Default");
            lineMaterial = new Material(s);
        }
        return lineMaterial;
    }

    LineRenderer AddLine(GameObject parent, string name, float width, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.startWidth = lr.endWidth = width;
        lr.numCapVertices = 2;
        lr.sharedMaterial = LineMat();
        lr.sortingLayerName = "Effect";
        lr.sortingOrder = 30;
        SetColor(lr, color);
        return lr;
    }

    LineRenderer AddLocalLine(GameObject parent, string name, float width, Color color)
    {
        LineRenderer lr = AddLine(parent, name, width, color);
        lr.useWorldSpace = false;
        lr.sortingOrder = 35;
        return lr;
    }

    static void SetColor(LineRenderer lr, Color c) => lr.startColor = lr.endColor = c;

    static readonly Vector3[] circleBuf = new Vector3[CircleSegments + 1];

    static void Circle(LineRenderer lr, Vector2 center, float radius)
    {
        for (int i = 0; i <= CircleSegments; i++)
        {
            float a = i * Mathf.PI * 2f / CircleSegments;
            circleBuf[i] = new Vector3(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius, 0f);
        }
        lr.positionCount = CircleSegments + 1;
        lr.SetPositions(circleBuf);
    }

    static void LocalCircle(LineRenderer lr, float radius) => Circle(lr, Vector2.zero, radius);

    static AugmentManager FindPlayerAugments()
    {
        if (GameManager.instance != null && GameManager.instance.player != null)
        {
            var found = GameManager.instance.player.GetComponentInChildren<AugmentManager>(true);
            if (found != null) return found;
        }
        return AugmentManager.Current;
    }

    static void Log(System.Action<LogManager> write)
    {
        if (LogManager.Instance != null) write(LogManager.Instance);
    }
}
