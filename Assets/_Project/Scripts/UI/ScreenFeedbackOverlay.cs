using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 가장자리 비네트 오버레이.
/// 피격 시 붉은 번쩍임, 저체력 위험 맥동, 저스트 회피/오버클럭/보스 처치 시 강조 색 번쩍임을 맡는다.
/// </summary>
public class ScreenFeedbackOverlay : MonoBehaviour
{
    static ScreenFeedbackOverlay current;
    static Sprite vignetteSprite;

    Image overlay;
    PlayerHealth playerHealth;

    float damageAlpha;
    Color accentColor;
    float accentAlpha;
    float accentFadeRate = 2f;

    Color zoneColor;
    float zoneTargetAlpha;
    float zoneCurrentAlpha;
    float zoneHoldTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        current = null;
        vignetteSprite = null;
    }

    public static ScreenFeedbackOverlay Create(Transform canvasTransform, UiTheme theme)
    {
        if (canvasTransform == null) return null;

        var go = new GameObject("ScreenFeedbackOverlay", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvasTransform, false);
        go.transform.SetAsFirstSibling();

        RectTransform rt = (RectTransform)go.transform;
        UiFactory.Stretch(rt, Vector2.zero, Vector2.one);

        Image img = go.GetComponent<Image>();
        img.sprite = GetVignetteSprite();
        img.type = Image.Type.Simple;
        img.color = Color.clear;
        img.raycastTarget = false;

        ScreenFeedbackOverlay comp = go.AddComponent<ScreenFeedbackOverlay>();
        comp.overlay = img;
        current = comp;

        if (GameManager.instance != null && GameManager.instance.player != null)
            comp.playerHealth = GameManager.instance.player.GetComponent<PlayerHealth>();

        return comp;
    }

    public static void FlashDamage(float strength = 0.55f)
    {
        if (current == null) return;
        current.damageAlpha = Mathf.Max(current.damageAlpha, Mathf.Clamp01(strength));
    }

    public static void FlashAccent(Color color, float alpha = 0.35f, float duration = 0.25f)
    {
        if (current == null) return;
        current.accentColor = color;
        current.accentAlpha = Mathf.Max(current.accentAlpha, Mathf.Clamp01(alpha));
        current.accentFadeRate = duration > 0f ? alpha / duration : 4f;
    }

    /// <summary>집중 영역(SYNC / 피의 제단 / 저주 상자) 진입 중 화면 가장자리 분위기 색조를 유지한다.</summary>
    public static void SetZoneAtmosphere(Color color, float alpha)
    {
        if (current == null) return;
        current.zoneColor = color;
        current.zoneTargetAlpha = Mathf.Clamp(alpha, 0f, 0.45f);
        current.zoneHoldTimer = 0.16f;
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    void Update()
    {
        if (overlay == null) return;

        float dt = Time.unscaledDeltaTime;

        if (damageAlpha > 0f)
            damageAlpha = Mathf.Max(0f, damageAlpha - dt * 2.4f);

        if (accentAlpha > 0f)
            accentAlpha = Mathf.Max(0f, accentAlpha - dt * accentFadeRate);

        if (zoneHoldTimer > 0f)
            zoneHoldTimer = Mathf.Max(0f, zoneHoldTimer - dt);
        else
            zoneTargetAlpha = 0f;

        zoneCurrentAlpha = Mathf.MoveTowards(zoneCurrentAlpha, zoneTargetAlpha, dt * 3.5f);

        float lowHpAlpha = 0f;
        if (playerHealth != null && !playerHealth.IsDead && playerHealth.Max > 0f)
        {
            float ratio = playerHealth.Current / playerHealth.Max;
            if (ratio <= 0.30f)
            {
                float urgency = 1f - ratio / 0.30f;
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.5f);
                lowHpAlpha = Mathf.Lerp(0.08f, 0.28f, urgency) * (0.55f + 0.45f * pulse);
            }
        }

        float redAlpha = Mathf.Max(damageAlpha, lowHpAlpha);
        if (accentAlpha > redAlpha && accentAlpha > 0.01f)
        {
            overlay.color = new Color(accentColor.r, accentColor.g, accentColor.b, accentAlpha);
        }
        else if (redAlpha > 0.01f)
        {
            overlay.color = new Color(1f, 0.14f, 0.16f, redAlpha);
        }
        else if (zoneCurrentAlpha > 0.01f)
        {
            overlay.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b, zoneCurrentAlpha);
        }
        else
        {
            overlay.color = Color.clear;
        }
    }

    static Sprite GetVignetteSprite()
    {
        if (vignetteSprite != null) return vignetteSprite;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - half) / half;
                float dy = Mathf.Abs(y - half) / half;
                float edge = Mathf.Max(dx, dy);
                float a = Mathf.Pow(Mathf.Clamp01((edge - 0.52f) / 0.48f), 1.8f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        vignetteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return vignetteSprite;
    }
}
