using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임 시간이 흐르는지를 정하는 유일한 곳. <c>Time.timeScale</c> 을 대입하는 코드는 여기뿐이다.
///
/// <b>왜 따로 두나</b> — 멈추는 이유가 여럿이고 서로 겹친다.
/// 레벨업 카드가 떠 있는데 일시정지를 눌렀다 풀면, 각자 timeScale 을 만지던 시절에는
/// <b>카드가 떠 있는 채로 게임이 다시 돌아갔다.</b>
///
/// 그래서 "멈춰라"가 아니라 <b>"내 이유로 붙잡는다"</b>로 다룬다.
/// 붙잡은 이유가 하나라도 남아 있으면 시간은 안 흐른다.
///
/// <code>
/// TimeControl.Hold(this);      // 내가 붙잡는다
/// TimeControl.Release(this);   // 내 볼일은 끝났다 (남이 붙잡고 있으면 여전히 멈춤)
/// </code>
/// </summary>
public static class TimeControl
{
    /// <summary>지금 시간을 붙잡고 있는 것들. 비면 시간이 흐른다.</summary>
    static readonly HashSet<object> holders = new();

    static float hitStopRemain;
    static float hitStopScale = 0.04f;
    static HitStopUpdater updater;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        holders.Clear();
        hitStopRemain = 0f;
        hitStopScale = 0.04f;
        updater = null;
    }

    public static bool IsFrozen => holders.Count > 0;

    /// <summary>지금 붙잡고 있는 수. 디버그용.</summary>
    public static int HoldCount => holders.Count;

    /// <summary>이 이유로 시간을 멈춘다. 같은 이유로 여러 번 불러도 한 번으로 친다.</summary>
    public static void Hold(object reason)
    {
        if (reason == null) return;

        holders.Add(reason);
        Apply();
    }

    /// <summary>이 이유를 놓는다. 다른 이유가 남아 있으면 여전히 멈춰 있다.</summary>
    public static void Release(object reason)
    {
        if (reason == null) return;

        holders.Remove(reason);
        Apply();
    }

    /// <summary>
    /// 전부 놓고 시간을 흐르게 한다. 씬이 바뀔 때 부른다 —
    /// 붙잡고 있던 오브젝트가 씬과 함께 파괴되면 스스로 놓을 수 없기 때문.
    /// </summary>
    public static void ReleaseAll()
    {
        holders.Clear();
        hitStopRemain = 0f;
        Apply();
    }

    /// <summary>
    /// 짧은 마이크로 히트스톱을 건다.
    /// <see cref="holders"/> 가 비어 있을 때만 <paramref name="slowScale"/> 을 적용하므로
    /// 일시정지/증강 선택/피날레 중에는 절대 시간을 덮어쓰지 않는다.
    /// </summary>
    public static void PulseHitStop(float unscaledSeconds, float slowScale = 0.04f)
    {
        if (unscaledSeconds <= 0f || holders.Count > 0) return;

        EnsureUpdater();
        hitStopRemain = Mathf.Max(hitStopRemain, unscaledSeconds);
        hitStopScale = Mathf.Clamp(slowScale, 0.01f, 1f);
        Apply();
    }

    static void Apply()
    {
        if (holders.Count > 0) Time.timeScale = 0f;
        else if (hitStopRemain > 0f) Time.timeScale = hitStopScale;
        else Time.timeScale = 1f;
    }

    static void EnsureUpdater()
    {
        if (updater != null) return;

        var go = new GameObject("TimeControlHitStop") { hideFlags = HideFlags.HideAndDontSave };
        Object.DontDestroyOnLoad(go);
        updater = go.AddComponent<HitStopUpdater>();
    }

    sealed class HitStopUpdater : MonoBehaviour
    {
        void Update()
        {
            if (hitStopRemain <= 0f) return;

            if (holders.Count > 0)
            {
                hitStopRemain = 0f;
                Apply();
                return;
            }

            hitStopRemain -= Time.unscaledDeltaTime;
            if (hitStopRemain <= 0f)
            {
                hitStopRemain = 0f;
                Apply();
            }
        }
    }
}
