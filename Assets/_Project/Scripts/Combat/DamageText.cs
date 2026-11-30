using TMPro;
using UnityEngine;

/// <summary>
/// 데미지 텍스트 클래스. 색·크기·튀는 속도는 띄우는 쪽에서 정해 넘긴다.
/// </summary>
public class DamageText : MonoBehaviour
{
    [SerializeField] private TextMeshPro damageText;
    [SerializeField] private CanvasGroup canvasGroup;

    private const float MAX_LIFETIME = 0.78f;
    float lifeTime;

    Vector3 moveDirection;
    float moveSpeed;
    float baseScale;
    bool critical;

    /// <summary>텍스트를 받은 데미지로 수정하고 탄성 팝인 후 위로 이동.</summary>
    public void Initialize(float damage, DamageTextStyle style, bool isCritical = false)
    {
        critical = isCritical;
        damageText.text = isCritical ? $"{damage:F0}!" : damage.ToString("F0");
        damageText.color = style.color;

        lifeTime = MAX_LIFETIME;
        moveDirection = new Vector3(Random.Range(-0.28f, 0.28f), 1f, 0f).normalized;
        moveSpeed = style.riseSpeed;
        baseScale = style.scale;

        transform.localScale = Vector3.one * (baseScale * 0.7f);
        canvasGroup.alpha = 1.0f;
    }

    public void Initialize(float damage) => Initialize(damage, DamageTextStyle.Default, false);

    /// <summary>초반 팝인 → 선명 유지 → 후반 축소 페이드.</summary>
    private void Update()
    {
        float t = 1f - Mathf.Clamp01(lifeTime / MAX_LIFETIME);
        float speedEase = Mathf.Lerp(1.2f, 0.35f, t);
        transform.position += moveDirection * (moveSpeed * speedEase * Time.deltaTime);

        lifeTime -= Time.deltaTime;

        float peak = critical ? 1.5f : 1.25f;
        float scaleFactor;
        if (t < 0.14f)
            scaleFactor = Mathf.Lerp(0.7f, peak, t / 0.14f);
        else if (t < 0.30f)
            scaleFactor = Mathf.Lerp(peak, 1f, (t - 0.14f) / 0.16f);
        else if (t < 0.65f)
            scaleFactor = 1f;
        else
            scaleFactor = Mathf.Lerp(1f, 0.45f, (t - 0.65f) / 0.35f);

        transform.localScale = Vector3.one * (baseScale * scaleFactor);
        canvasGroup.alpha = t < 0.65f ? 1f : Mathf.Clamp01((1f - t) / 0.35f);

        if (lifeTime <= 0f)
        {
            gameObject.SetActive(false);
        }
    }
}
