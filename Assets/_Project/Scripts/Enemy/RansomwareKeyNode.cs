using UnityEngine;

/// <summary>
/// 랜섬웨어 보스가 깔아두는 작은 표적. 두 가지로 쓴다.
/// <list type="bullet">
/// <item><b>Key Node</b>(키 교환 빔) — 소형 체력. 부서지면 레이저가 즉시 꺼진다.</item>
/// <item><b>Decrypt Key</b>(몸값 요구) — 체력이 거의 없어 한 대만 맞아도 회수된다. 닿아도 회수된다(보스 쪽에서 거리로 판정).</item>
/// </list>
///
/// "Enemy" 레이어 + 콜라이더 + <see cref="IDamageReceiver"/> 라서 플레이어 증강이 적과 똑같이 겨누고 때린다.
/// <see cref="Enemy"/> 컴포넌트는 없다 — 처치 수·경험치·보상 경로에 안 섞이게.
/// 그림은 보스가 자식 LineRenderer 로 붙인다(로컬 좌표라 노드가 움직이면 같이 움직인다).
/// </summary>
public class RansomwareKeyNode : MonoBehaviour, IDamageReceiver
{
    public float Health { get; private set; }
    public bool Alive { get; private set; }

    /// <summary>부서지거나 회수된 순간 한 번.</summary>
    public event System.Action<RansomwareKeyNode> Broken;

    /// <summary>꺼두면 맞지 않는다(투척 중인 노드 등).</summary>
    [System.NonSerialized] public bool hittable = true;

    LineRenderer[] lines;
    Color[] baseColors;
    float flashUntil;

    public bool AcceptsDamage => Alive && hittable;

    /// <summary>만들자마자 부른다. 레이어·콜라이더를 갖춘다.</summary>
    public void Setup(float health, float radius)
    {
        Health = Mathf.Max(0.01f, health);
        Alive = true;

        int layer = LayerMask.NameToLayer("Enemy");
        if (layer >= 0) gameObject.layer = layer;

        var body = gameObject.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;

        var col = gameObject.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = radius;
    }

    /// <summary>그림이 다 붙은 뒤 부른다. 피격 번쩍임이 이 선들의 색을 바꾼다.</summary>
    public void CaptureLines()
    {
        lines = GetComponentsInChildren<LineRenderer>();
        baseColors = new Color[lines.Length];
        for (int i = 0; i < lines.Length; i++) baseColors[i] = lines[i].startColor;
    }

    public void TakeDamage(float amount)
    {
        if (!AcceptsDamage || amount <= 0f) return;

        Health -= amount;
        flashUntil = Time.time + 0.08f;

        if (Health <= 0f) Break();
    }

    /// <summary>회수·파괴. 보스가 "닿았다" 고 판정할 때도 이걸 부른다.</summary>
    public void Break()
    {
        if (!Alive) return;

        Alive = false;
        Broken?.Invoke(this);
    }

    void Update()
    {
        if (lines == null) return;

        bool flash = Time.time < flashUntil;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i] == null) continue;
            Color c = flash ? Color.white : baseColors[i];
            lines[i].startColor = lines[i].endColor = c;
        }
    }
}
