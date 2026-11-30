using UnityEngine;

/// <summary>
/// <see cref="Animator"/> 의 <c>Bash_Idle.anim</c> 을 쓰지 않는 도트 캐릭터(<c>Player_Zsh</c>, <c>Player_CMD</c>)용
/// 경량 픽셀 대기 호흡 및 타격·스킬 스쿼시/스트레치 애니메이션 컴포넌트.
/// <see cref="SpriteRenderer.sprite"/> 를 건드리지 않으므로 각 캐릭터의 고유 스프라이트가 유지된다.
/// </summary>
public class CharacterIdlePulse : MonoBehaviour, IAnimationDriver
{
    [SerializeField] float bobAmplitude = 0.045f;
    [SerializeField] float bobFrequency = 3.8f;
    [SerializeField] float breatheAmount = 0.035f;

    Vector3 baseLocalPos;
    Vector3 baseLocalScale = Vector3.one;
    bool initialized;
    float punch;

    void Awake()
    {
        CaptureBase();
    }

    void OnEnable()
    {
        CaptureBase();
        punch = 0f;
    }

    void CaptureBase()
    {
        if (initialized) return;
        baseLocalPos = transform.localPosition;
        baseLocalScale = transform.localScale;
        initialized = true;
    }

    public void SetMotion(string parameter, float value)
    {
        if (string.IsNullOrEmpty(parameter)) return;
        if (!Mathf.Approximately(value, 0f))
            punch = Mathf.Max(punch, 0.14f);
    }

    void LateUpdate()
    {
        if (!initialized) CaptureBase();

        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;

        float wave = Mathf.Sin(t * bobFrequency);
        // 도트 감성을 살리기 위해 2프레임 감각의 미세 부유
        float bob = Mathf.Round(wave * 4f) / 4f * bobAmplitude;

        float breathe = 1f + Mathf.Sin(t * bobFrequency * 0.5f) * breatheAmount;
        if (punch > 0.001f)
            punch = Mathf.Lerp(punch, 0f, 1f - Mathf.Exp(-14f * dt));
        else
            punch = 0f;

        float sx = breathe * (1f - punch * 0.6f);
        float sy = breathe * (1f + punch);

        transform.localPosition = baseLocalPos + new Vector3(0f, bob, 0f);
        transform.localScale = new Vector3(baseLocalScale.x * sx, baseLocalScale.y * sy, baseLocalScale.z);
    }
}
