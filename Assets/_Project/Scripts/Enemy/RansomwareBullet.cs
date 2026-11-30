using TMPro;
using UnityEngine;

/// <summary>
/// 랜섬웨어 보스의 탄. <b>$</b> 글자 또는 <b>자물쇠</b> 모양으로 직선으로 날아간다.
///
/// 콜라이더 없이 플레이어와의 거리로만 맞힌다 — 키 노드·해독 키 같은 "Enemy" 레이어 표적을
/// 보스 탄이 대신 부숴버리지 않게. 수가 적어(한 번에 수십 발) 풀 없이 만들고 지운다.
/// </summary>
public class RansomwareBullet : MonoBehaviour
{
    Vector2 velocity;
    float damage;
    float hitRadius;
    float life;

    Transform player;
    PlayerHealth playerHealth;

    /// <summary>탄 하나를 만든다. <paramref name="lockShape"/> 가 참이면 자물쇠, 아니면 $.</summary>
    public static RansomwareBullet Spawn(Vector2 from, Vector2 direction, float speed, float damage,
                                         bool lockShape, Color color, Material lineMaterial, float lifetime = 5f,
                                         Sprite[] frames = null, float frameRate = 8f)
    {
        var go = new GameObject(lockShape ? "Ransom Bullet (lock)" : "Ransom Bullet ($)");
        go.transform.position = from;

        var b = go.AddComponent<RansomwareBullet>();
        b.velocity = (direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right) * speed;
        b.damage = damage;
        b.hitRadius = 0.55f;
        b.life = lifetime;

        if (GameManager.instance != null && GameManager.instance.player != null)
        {
            b.player = GameManager.instance.player.transform;
            b.playerHealth = GameManager.instance.player.GetComponent<PlayerHealth>();
        }

        if (frames != null && frames.Length > 0 && frames[0] != null)
        {
            // 도트 프레임 — $ 동전은 돌고, 자물쇠는 반짝인다
            b.frames = frames;
            b.frameRate = frameRate;
            b.frameOffset = Random.Range(0, frames.Length);   // 한 무리가 똑같이 돌면 기계적으로 보인다
            b.sprite = go.AddComponent<SpriteRenderer>();
            b.sprite.sprite = frames[b.frameOffset];
            b.sprite.sortingLayerName = "Effect";
            b.sprite.sortingOrder = 45;
        }
        else if (lockShape) BuildLock(go.transform, color, lineMaterial);
        else BuildDollar(go.transform, color);

        return b;
    }

    Sprite[] frames;
    float frameRate;
    int frameOffset;
    float age;
    SpriteRenderer sprite;

    void Update()
    {
        if (sprite != null)
        {
            age += Time.deltaTime;
            sprite.sprite = frames[(frameOffset + (int)(age * frameRate)) % frames.Length];
        }

        transform.position += (Vector3)(velocity * Time.deltaTime);

        life -= Time.deltaTime;
        if (life <= 0f) { Destroy(gameObject); return; }

        if (player == null) return;

        // 탄을 키우면 판정도 같이 커진다
        float r = hitRadius * transform.localScale.x;
        if (((Vector2)player.position - (Vector2)transform.position).sqrMagnitude <= r * r)
        {
            if (playerHealth != null)
            {
                if (!playerHealth.AcceptsDamage)
                {
                    if (playerHealth.IsDashInvulnerable)
                        playerHealth.TryTriggerPerfectDodge(transform.position, isProjectileOrHazard: true);
                    return;
                }
                playerHealth.TakeDamage(damage);
            }
            Destroy(gameObject);
        }
    }

    // ── 모양 ────────────────────────────────────────────────

    static void BuildDollar(Transform parent, Color color)
    {
        var go = new GameObject("Glyph");
        go.transform.SetParent(parent, false);

        var text = go.AddComponent<TextMeshPro>();
        text.text = "$";
        text.fontSize = 6f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.rectTransform.sizeDelta = new Vector2(2f, 2f);

        var r = go.GetComponent<MeshRenderer>();
        r.sortingLayerName = "Effect";
        r.sortingOrder = 45;
    }

    static void BuildLock(Transform parent, Color color, Material mat)
    {
        // 몸통 — 굵은 짧은 선이 곧 꽉 찬 사각형이다
        LineRenderer body = Line(parent, "Body", 0.42f, color, mat);
        body.positionCount = 2;
        body.SetPosition(0, new Vector3(-0.26f, -0.12f, 0f));
        body.SetPosition(1, new Vector3(0.26f, -0.12f, 0f));

        // 고리 — 몸통 위 반원
        LineRenderer shackle = Line(parent, "Shackle", 0.09f, color, mat);
        const int n = 10;
        shackle.positionCount = n + 1;
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.PI * i / n;
            shackle.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.17f, 0.1f + Mathf.Sin(a) * 0.2f, 0f));
        }
    }

    static LineRenderer Line(Transform parent, string name, float width, Color color, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.startWidth = lr.endWidth = width;
        lr.startColor = lr.endColor = color;
        lr.sharedMaterial = mat;
        lr.sortingLayerName = "Effect";
        lr.sortingOrder = 45;
        return lr;
    }
}
