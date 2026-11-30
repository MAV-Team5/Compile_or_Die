using UnityEngine;

/// <summary>
/// 런 중 실시간으로 해금되는 터미널 업적(8종).
/// 해금 즉시 영구 비트를 지급·저장하고 상단 토스트와 팡파르를 띄운다.
/// </summary>
public static class RunAchievements
{
    public readonly struct Info
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string Desc;
        public readonly int RewardBits;

        public Info(string id, string title, string desc, int rewardBits)
        {
            Id = id;
            Title = title;
            Desc = desc;
            RewardBits = rewardBits;
        }
    }

    public static readonly Info[] All =
    {
        new("FIRST_EVADE", "ZERO-DAY INITIATE", "첫 저스트 회피 성공", 30),
        new("EVADE_5", "UNTOUCHABLE", "한 런에서 저스트 회피 5회", 80),
        new("STREAK_50", "OVERCLOCKER", "50 킬 스트릭 달성", 60),
        new("STREAK_100", "MAX CLOCK", "100 킬 스트릭 달성", 150),
        new("SYNERGY_1", "CLEAN ARCHITECTURE", "첫 증강 시너지 완성", 50),
        new("SYNERGY_3", "FULL-STACK ARCHITECT", "한 런에서 시너지 3종 동시 완성", 150),
        new("OVERDRIVE_1", "ROOT PRIVILEGE", "sudo kill -9 첫 발동", 40),
        new("FIRST_CLEAR", "BUILD SUCCEEDED", "스테이지 클리어 달성", 200),
    };

    public static int TotalCount => All.Length;

    public static void NotifyEvade(int runEvades)
    {
        if (runEvades >= 1)
            Unlock("FIRST_EVADE", "ZERO-DAY INITIATE", "첫 저스트 회피 성공", 30);
        if (runEvades >= 5)
            Unlock("EVADE_5", "UNTOUCHABLE", "한 런에서 저스트 회피 5회", 80);
    }

    public static void NotifyStreak(int streak)
    {
        if (streak >= 50)
            Unlock("STREAK_50", "OVERCLOCKER", "50 킬 스트릭 달성", 60);
        if (streak >= 100)
            Unlock("STREAK_100", "MAX CLOCK", "100 킬 스트릭 달성", 150);
    }

    public static void NotifySynergyCount(int count)
    {
        if (count >= 1)
            Unlock("SYNERGY_1", "CLEAN ARCHITECTURE", "첫 증강 시너지 완성", 50);
        if (count >= 3)
            Unlock("SYNERGY_3", "FULL-STACK ARCHITECT", "한 런에서 시너지 3종 동시 완성", 150);
    }

    public static void NotifyOverdrive()
    {
        Unlock("OVERDRIVE_1", "ROOT PRIVILEGE", "sudo kill -9 첫 발동", 40);
    }

    public static void NotifyClear()
    {
        Unlock("FIRST_CLEAR", "BUILD SUCCEEDED", "스테이지 클리어 달성", 200);
    }

    static void Unlock(string id, string title, string desc, int rewardBits)
    {
        if (!PlayerProgress.TryUnlockAchievement(id, rewardBits)) return;

        Color gold = new(1f, 0.85f, 0.30f);
        SynthSfx.PlayAchievement();
        EventBannerHud.Show($"ACHIEVEMENT: {title}", $"{desc} (+{rewardBits} BIT)", gold, 3.6f);

        if (LogManager.Instance != null)
            LogManager.Instance.AddLog(GameLogType.Loot, $"ACHIEVEMENT UNLOCKED: {title} (+{rewardBits} BIT)");
    }
}
