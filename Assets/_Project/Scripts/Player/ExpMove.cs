using UnityEngine;

public class ExpMove : MonoBehaviour
{

    public int exp = 1;
    public float baseSpeed = 1f;
    public float accel = 5f;

    private float currentSpeed = 0f;
    private bool isMagneted = false;
    private float kickRemain = 0f;
    private Vector2 kickDir = Vector2.zero;

    static float lastPickupTime = -10f;
    static int pitchCombo = 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetPitchCombo()
    {
        lastPickupTime = -10f;
        pitchCombo = 0;
    }

    /// <summary>
    /// 거리와 무관하게 끌려오는 상태. GC 아이템이 켠다.
    ///
    /// <b>풀에서 재사용되므로 켜질 때마다 반드시 꺼야 한다.</b>
    /// 안 그러면 다음에 나온 오브가 스폰되자마자 플레이어에게 날아온다.
    /// </summary>
    public bool forcedMagnet { get; private set; }

    /// <summary>강제로 끌려오는 중인 오브 수. 다 도착할 때까지 증강 선택을 미룬다.</summary>
    public static int PulledInFlight { get; private set; }

    /// <summary>끌려오던 오브가 전부 도착했다.</summary>
    public static event System.Action PullFinished;

    /// <summary>거리와 무관하게 끌어온다. GC 아이템이 부른다.</summary>
    public void ForcePull()
    {
        if (forcedMagnet) return;

        forcedMagnet = true;
        PulledInFlight++;
    }

    void OnDisable()
    {
        if (!forcedMagnet) return;

        forcedMagnet = false;
        PulledInFlight = Mathf.Max(0, PulledInFlight - 1);

        if (PulledInFlight == 0) PullFinished?.Invoke();
    }

    private Player player;

    void OnEnable()
    {
        forcedMagnet = false;
        isMagneted = false;
        currentSpeed = 0f;
        kickRemain = 0f;
        kickDir = Vector2.zero;
    }

    public FxGroup fxG = new();

    [Header("획득 소리")]
    [Tooltip("여러 개 넣으면 매번 하나를 랜덤으로 고른다. 비우면 소리가 안 난다.")]
    [SerializeField] AudioClip[] pickupClips;

    [Range(0f, 1f)] [SerializeField] float pickupVolume = 0.35f;

    [Tooltip("최소 간격(초). ＊ 이걸 짧게 두면 안 된다 —\n" +
             "자석 범위에 들어오면 오브 수십 개가 한꺼번에 빨려와서 소리가 폭발한다.\n" +
             "0.08 쯤이면 여러 개를 먹어도 \"드르륵\" 한 번으로 들린다.")]
    [Min(0f)] [SerializeField] float pickupInterval = 0.08f;

    void Start()
    {
        player = GameManager.instance != null ? GameManager.instance.player : null;
    }

    void Update()
    {
        if (player == null)
        {
            Debug.Log("PLAYER NULL");
            return;
        }

        float distance = Vector2.Distance(transform.position, player.transform.position);

        // 한 번 강제로 끌리기 시작하면 거리와 무관하게 끝까지 온다.
        // 도중에 풀리면 화면 밖에서 멈춰 서 있는 오브가 생긴다
        if (forcedMagnet || distance < player.pickupRange)
        {
            if (!isMagneted)
            {
                isMagneted = true;
                currentSpeed = baseSpeed;
                kickRemain = 0.08f;
                Vector2 away = (Vector2)transform.position - (Vector2)player.transform.position;
                kickDir = away.sqrMagnitude > 0.0001f ? away.normalized : Random.insideUnitCircle.normalized;
            }
        }
        else
        {
            isMagneted = false;
            currentSpeed = 0f;
            kickRemain = 0f;
        }

        if (isMagneted)
        {
            if (kickRemain > 0f)
            {
                kickRemain -= Time.deltaTime;
                transform.position += (Vector3)(kickDir * (4.2f * Time.deltaTime));
                return;
            }

            currentSpeed += (accel * 1.45f) * Time.deltaTime;

            Vector2 dir = (player.transform.position - transform.position).normalized;

            transform.position += (Vector3)(dir * currentSpeed * Time.deltaTime);
        }
    }

    /// <summary>
    /// 겸험치 획득
    /// </summary>
    /// <param name="other"></param>
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        if (GameManager.instance == null || GameManager.instance.player == null) return;

        GameManager.instance.player.GetExp(exp);
        fxG.PlayAt(Vector2.zero);

        float now = Time.unscaledTime;
        if (now - lastPickupTime <= 0.38f)
            pitchCombo = Mathf.Min(14, pitchCombo + 1);
        else
            pitchCombo = 0;

        lastPickupTime = now;
        float pitch = 0.94f + pitchCombo * 0.045f;
        SfxPlayer.PlayAnyPitched(pickupClips, pickupVolume, pitch, pickupInterval, SfxTier.Ambient);

        gameObject.SetActive(false);
    }
}
