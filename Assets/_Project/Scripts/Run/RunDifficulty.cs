using UnityEngine;

/// <summary>
/// 컴파일러 플래그 기반 런 난이도/변주 모드.
/// 로비 스테이지 선택 화면에서 고르며, <see cref="PlayerPrefs"/> 에 기억된다.
/// </summary>
public static class RunDifficulty
{
    public enum Mode
    {
        Normal = 0,      // -O0 NORMAL
        Optimize = 1,    // -O2 OPTIMIZE
        Overclock = 2,   // -O3 OVERCLOCK
        GlassCannon = 3  // -Wall GLASS CANNON
    }

    const string PrefKey = "CoD.Difficulty";

    static Mode? cached;

    public static Mode Current
    {
        get
        {
            if (!cached.HasValue)
            {
                int raw = PlayerPrefs.GetInt(PrefKey, 0);
                cached = System.Enum.IsDefined(typeof(Mode), raw) ? (Mode)raw : Mode.Normal;
            }
            return cached.Value;
        }
        set
        {
            cached = value;
            PlayerPrefs.SetInt(PrefKey, (int)value);
            PlayerPrefs.Save();
        }
    }

    public static string ShortFlag => Current switch
    {
        Mode.Optimize => "-O2",
        Mode.Overclock => "-O3",
        Mode.GlassCannon => "-Wall",
        _ => "-O0"
    };

    public static string FlagLabel => Current switch
    {
        Mode.Optimize => "-O2 OPTIMIZE",
        Mode.Overclock => "-O3 OVERCLOCK",
        Mode.GlassCannon => "-Wall GLASS",
        _ => "-O0 NORMAL"
    };

    public static string Summary => Current switch
    {
        Mode.Optimize => "적 HP ×1.35 · 속도 ×1.12 · 피해 ×1.20  |  보상 +50% BIT",
        Mode.Overclock => "적 HP ×1.75 · 속도 ×1.22 · 피해 ×1.40  |  시작 선택 +1 · 보상 +120% BIT",
        Mode.GlassCannon => "내 체력 ×0.50 · 내 피해 ×1.40 · 치명타 +12%  |  보상 +80% BIT",
        _ => "기본 컴파일 밸런스 (적 ×1.0 · 보상 ×1.0)"
    };

    public static float EnemyHealthScale => Current switch
    {
        Mode.Optimize => 1.35f,
        Mode.Overclock => 1.75f,
        _ => 1f
    };

    public static float EnemySpeedScale => Current switch
    {
        Mode.Optimize => 1.12f,
        Mode.Overclock => 1.22f,
        _ => 1f
    };

    public static float EnemyDamageScale => Current switch
    {
        Mode.Optimize => 1.20f,
        Mode.Overclock => 1.40f,
        _ => 1f
    };

    public static float PlayerHealthScale => Current == Mode.GlassCannon ? 0.50f : 1f;
    public static float PlayerDamageScale => Current == Mode.GlassCannon ? 1.40f : 1f;
    public static float BonusCritChance => Current == Mode.GlassCannon ? 0.12f : 0f;
    public static int ExtraStartRounds => Current == Mode.Overclock ? 1 : 0;

    public static float RewardMultiplier => Current switch
    {
        Mode.Optimize => 1.50f,
        Mode.Overclock => 2.20f,
        Mode.GlassCannon => 1.80f,
        _ => 1f
    };
}
