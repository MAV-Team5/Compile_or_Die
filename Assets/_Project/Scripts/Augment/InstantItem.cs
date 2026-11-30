using UnityEngine;

/// <summary>
/// 보유 개념 없이 <b>얻는 순간 한 번</b> 적용되고 사라지는 아이템 효과.
///
/// <b>왜 UI 밖에 있나</b> — 예전에는 AugmentSelectUI 안에 있었다. 그때는 얻는 길이
/// 레벨업 카드뿐이었기 때문이다. 지금은 상자에서 떨어진 것을 주워서도 얻으므로,
/// 픽업이 UI 를 참조하는 거꾸로 된 그림이 된다. 얻는 길이 또 늘어도 여기만 부르면 된다.
///
/// <see cref="AugmentManager"/> 에 등록하지 않는다 — 레벨도 HUD 슬롯도 없다.
/// </summary>
public static class InstantItem
{
    /// <summary>효과를 지금 적용한다. 적용할 것이 없었으면 false.</summary>
    public static bool Apply(AugmentData data)
    {
        if (data == null || data.instantEffect == InstantItemEffect.None) return false;

        Player player = GameManager.instance != null ? GameManager.instance.player : null;
        if (player == null) return false;

        switch (data.instantEffect)
        {
            case InstantItemEffect.Heal:
                return Heal(player, data);

            case InstantItemEffect.SpeedBoost:
                return SpeedBoost(player, data);

            case InstantItemEffect.CollectExp:
                return CollectExp(player, data);
        }

        return false;
    }

    /// <summary>
    /// 흩어진 경험치를 전부 끌어온다. 오브를 순간이동시키지 않고 <b>끌리게만</b> 한다 —
    /// 사방에서 빨려오는 그림이 곧 이 아이템의 보상이고, 즉시 사라지면 뭘 먹었는지 모른다.
    ///
    /// <paramref name="data"/>.instantValue 가 0보다 크면 그 반경 안만 부른다.
    /// </summary>
    static bool CollectExp(Player player, AugmentData data)
    {
        ExpMove[] orbs = Object.FindObjectsByType<ExpMove>();

        if (orbs.Length == 0) return false;

        float limit = data.instantValue;
        Vector2 from = player.transform.position;

        int pulled = 0;

        for (int i = 0; i < orbs.Length; i++)
        {
            if (orbs[i] == null) continue;

            if (limit > 0f &&
                Vector2.Distance(from, orbs[i].transform.position) > limit) continue;

            orbs[i].ForcePull();
            pulled++;
        }

        Log($"{data.displayName}: collected {pulled} object(s)");

        if (pulled > 0)
        {
            Color col = new(0.65f, 0.55f, 1f, 0.9f);
            CombatVfx.SpawnRing(from, 0.4f, 6.0f, 0.32f, col, 55);
            CombatVfx.ShowCallout(from + Vector2.up * 1.0f, $"GC: {pulled} EXP!", col, 5.2f, 0.85f);
            CameraJuice.Shake(0.14f, 0.10f);
        }

        return pulled > 0;
    }

    static bool Heal(Player player, AugmentData data)
    {
        if (!player.TryGetComponent(out PlayerHealth health)) return false;

        bool isOverheal = health.Max > 0f && health.Current >= health.Max * 0.95f;
        float amount = health.Max * data.instantValue;
        health.Heal(amount);

        Vector2 pos = player.transform.position;
        if (isOverheal)
        {
            Color gold = new(1f, 0.85f, 0.30f, 0.95f);
            KernelOverdrive.AddCharge(0.25f);
            RunDirector.Current?.AddBits(25);
            CombatVfx.SpawnRing(pos, 0.3f, 3.2f, 0.30f, gold, 55);
            CombatVfx.ShowCallout(pos + Vector2.up * 1.1f, "OVERHEAL! +25% ULT +25 BIT", gold, 5.2f, 0.95f);
            ScreenFeedbackOverlay.FlashAccent(gold, 0.28f, 0.22f);
            Log($"{data.displayName}: OVERHEAL -> +25% ULT, +25 BIT");
        }
        else
        {
            Color good = new(0.45f, 1f, 0.62f, 0.95f);
            CombatVfx.SpawnRing(pos, 0.3f, 2.8f, 0.28f, good, 55);
            CombatVfx.ShowCallout(pos + Vector2.up * 1.0f, $"+{amount:0} HP!", good, 5.2f, 0.85f);
            ScreenFeedbackOverlay.FlashAccent(good, 0.26f, 0.22f);
            Log($"{data.displayName}: HP +{amount:0} ({data.instantValue:P0})");
        }

        return true;
    }

    static bool SpeedBoost(Player player, AugmentData data)
    {
        player.ApplySpeedBoost(1f + data.instantValue, data.instantDuration);

        Color cyan = new(0.30f, 0.90f, 1f, 0.95f);
        Vector2 pos = player.transform.position;
        CombatVfx.SpawnRing(pos, 0.3f, 2.8f, 0.26f, cyan, 55);
        CombatVfx.ShowCallout(pos + Vector2.up * 1.0f, "SPEED UP!", cyan, 5.2f, 0.85f);
        CameraJuice.ZoomPunch(-0.18f, 0.16f);

        Log($"{data.displayName}: SPEED +{data.instantValue:P0} ({data.instantDuration:0}s)");

        return true;
    }

    static void Log(string line)
    {
        if (LogManager.Instance != null) LogManager.Instance.Skill(line);
    }
}
