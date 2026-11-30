using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Cinemachine 파이프라인 끝에 얹는 카메라 타격감 확장.
///
/// <b>씬을 수정하지 않는다</b> — <see cref="Ensure"/> 가 씬의 <see cref="CinemachineCamera"/> 에
/// 자동으로 붙이고, 어디서든 <see cref="Shake"/> · <see cref="Nudge"/> · <see cref="ZoomPunch"/> 를 부른다.
/// 일시정지(<see cref="TimeControl.IsFrozen"/>) 중에는 즉시 0으로 수렴시켜 UI가 흔들리지 않는다.
/// </summary>
public class CameraJuice : CinemachineExtension
{
    static CameraJuice instance;

    static float shakeIntensity;
    static float shakeRemain;
    static float shakeDuration;

    static Vector2 nudgeDir;
    static float nudgeDistance;
    static float nudgeRemain;
    static float nudgeDuration;

    static float zoomDelta;
    static float zoomRemain;
    static float zoomDuration;

    Vector2 currentOffset;
    float currentZoom;
    float noiseSeed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void OnSubsystemReset()
    {
        instance = null;
        ResetState();
    }

    /// <summary>씬의 CinemachineCamera 를 찾아 확장을 붙인다. 이미 있으면 아무것도 안 한다.</summary>
    public static void Ensure()
    {
        if (instance != null) return;

        var vcam = FindAnyObjectByType<CinemachineCamera>();
        if (vcam == null) return;

        if (!vcam.TryGetComponent(out CameraJuice juice))
            juice = vcam.gameObject.AddComponent<CameraJuice>();

        instance = juice;
    }

    public static void ResetState()
    {
        shakeIntensity = 0f;
        shakeRemain = 0f;
        shakeDuration = 0f;

        nudgeDir = Vector2.zero;
        nudgeDistance = 0f;
        nudgeRemain = 0f;
        nudgeDuration = 0f;

        zoomDelta = 0f;
        zoomRemain = 0f;
        zoomDuration = 0f;

        if (instance != null)
        {
            instance.currentOffset = Vector2.zero;
            instance.currentZoom = 0f;
        }
    }

    /// <summary>카메라를 흔든다. 더 약한 흔들림이 강한 흔들림을 덮어쓰지 않는다.</summary>
    public static void Shake(float intensity, float duration = 0.16f)
    {
        if (intensity <= 0f || duration <= 0f) return;
        Ensure();

        float current = shakeRemain > 0f && shakeDuration > 0f
            ? shakeIntensity * (shakeRemain / shakeDuration)
            : 0f;

        shakeIntensity = Mathf.Clamp(Mathf.Max(current, intensity) + Mathf.Min(current, intensity) * 0.25f, 0f, 1.0f);
        shakeDuration = Mathf.Max(duration, shakeRemain);
        shakeRemain = shakeDuration;
    }

    /// <summary>대시·피격 방향으로 카메라를 살짝 튕긴다.</summary>
    public static void Nudge(Vector2 direction, float distance, float duration = 0.12f)
    {
        if (direction.sqrMagnitude < 0.0001f || distance <= 0f || duration <= 0f) return;
        Ensure();

        nudgeDir = direction.normalized;
        nudgeDistance = distance;
        nudgeDuration = duration;
        nudgeRemain = duration;
    }

    /// <summary>직교 카메라 크기를 잠깐 조였다가(음수 = 줌인) 탄성 복귀한다.</summary>
    public static void ZoomPunch(float deltaOrtho, float duration = 0.22f)
    {
        if (Mathf.Approximately(deltaOrtho, 0f) || duration <= 0f) return;
        Ensure();

        zoomDelta = deltaOrtho;
        zoomDuration = duration;
        zoomRemain = duration;
    }

    protected override void Awake()
    {
        base.Awake();
        instance = this;
        noiseSeed = Random.Range(0f, 100f);
    }

    protected override void OnDestroy()
    {
        if (instance == this) instance = null;
        base.OnDestroy();
    }

    void Update()
    {
        if (TimeControl.IsFrozen)
        {
            currentOffset = Vector2.zero;
            currentZoom = 0f;
            return;
        }

        float dt = Time.unscaledDeltaTime;
        Vector2 offset = Vector2.zero;

        if (shakeRemain > 0f)
        {
            shakeRemain = Mathf.Max(0f, shakeRemain - dt);
            float t = shakeDuration > 0f ? shakeRemain / shakeDuration : 0f;
            float mag = shakeIntensity * t * t;
            float time = Time.unscaledTime * 38f;

            float nx = (Mathf.PerlinNoise(noiseSeed, time) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(noiseSeed + 31.7f, time) - 0.5f) * 2f;
            offset += new Vector2(nx, ny) * mag;
        }

        if (nudgeRemain > 0f)
        {
            nudgeRemain = Mathf.Max(0f, nudgeRemain - dt);
            float p = nudgeDuration > 0f ? 1f - nudgeRemain / nudgeDuration : 1f;
            float env = Mathf.Sin(p * Mathf.PI);
            offset += nudgeDir * (nudgeDistance * env);
        }

        currentOffset = offset;

        if (zoomRemain > 0f)
        {
            zoomRemain = Mathf.Max(0f, zoomRemain - dt);
            float p = zoomDuration > 0f ? 1f - zoomRemain / zoomDuration : 1f;
            float env = Mathf.Sin(p * Mathf.PI) * (1f - p * 0.35f);
            currentZoom = zoomDelta * env;
        }
        else
        {
            currentZoom = 0f;
        }
    }

    protected override void PostPipelineStageCallback(
        CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage,
        ref CameraState state,
        float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize) return;

        if (currentOffset.sqrMagnitude > 0.000001f)
            state.PositionCorrection += (Vector3)currentOffset;

        if (!Mathf.Approximately(currentZoom, 0f))
        {
            Camera cam = Camera.main;
            if (cam == null || cam.orthographic)
                state.Lens.OrthographicSize = Mathf.Max(2f, state.Lens.OrthographicSize + currentZoom);
        }
    }
}
