using System;
using UnityEngine;

/// <summary>
/// 인터랙티브 튜토리얼의 ON/OFF 설정과 현재 런 완료 상태를 관리한다.
/// ON/OFF 여부는 PlayerPrefs 에 저장되지만, 기본값은 매판 자동 실행(ON)이며
/// ESC 일시정지 메뉴에서 언제든 켜고 끄거나 다시 시작할 수 있다.
/// </summary>
public static class TutorialSettings
{
    const string EnabledKey = "CoD.InteractiveTutorial.EnabledV2";

    static bool completedThisRun;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        completedThisRun = false;
        EnabledChanged = null;
        RestartRequested = null;
    }

    public static event Action<bool> EnabledChanged;
    public static event Action RestartRequested;

    public static bool Enabled => PlayerPrefs.GetInt(EnabledKey, 1) != 0;
    public static bool Completed => completedThisRun;

    public static void ResetRunCompletion()
    {
        completedThisRun = false;
    }

    public static void SetEnabled(bool on)
    {
        bool prev = Enabled;
        PlayerPrefs.SetInt(EnabledKey, on ? 1 : 0);

        if (on && completedThisRun)
        {
            completedThisRun = false;
            PlayerPrefs.Save();
            if (prev != on) EnabledChanged?.Invoke(true);
            RestartRequested?.Invoke();
            return;
        }

        PlayerPrefs.Save();
        if (prev != on)
            EnabledChanged?.Invoke(on);
    }

    public static void MarkCompleted()
    {
        completedThisRun = true;
    }

    public static void Restart()
    {
        PlayerPrefs.SetInt(EnabledKey, 1);
        completedThisRun = false;
        PlayerPrefs.Save();
        EnabledChanged?.Invoke(true);
        RestartRequested?.Invoke();
    }
}
