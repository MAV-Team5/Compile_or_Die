using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 중앙 상단에 뜨는 리듬 아케이드 스타일 컴파일 콤보 &amp; 오버클럭 티어 HUD.
/// 공격·처치를 이어갈수록 콤보와 게이지가 유지되며, 남은 시간이 0.32 이하로 떨어지면 긴박하게 깜빡인다.
/// </summary>
public class ComboHud : MonoBehaviour
{
    CanvasGroup group;
    Image bevelFrame;
    Image statusLed;
    TMP_Text streakText;
    TMP_Text tierText;
    TMP_Text timerText;
    TMP_Text bonusText;
    TMP_Text evadeBadge;
    TMP_Text synergyListText;
    RectTransform decayFill;
    Image decayFillImg;
    RectTransform streakRect;

    UiTheme theme;
    int lastStreak = -1;
    float lastPunchSeen;
    int lastSynergyCount = -1;
    int lastPatchCount = -1;
    float punchScale = 1f;

    public static ComboHud Create(Transform canvasTransform, UiTheme theme, TMP_FontAsset font)
    {
        if (canvasTransform == null) return null;

        TerminalUi.PanelParts win = TerminalUi.CreateWindow(
            "ComboHud",
            canvasTransform,
            TerminalUi.TerminalCyan,
            TerminalUi.CardFace,
            withLed: true,
            ledColor: TerminalUi.NeonGreen);

        RectTransform rect = win.Root;
        UiFactory.Place(rect,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -18f), new Vector2(1080f, 200f));

        ComboHud hud = win.Root.gameObject.AddComponent<ComboHud>();
        hud.theme = theme;
        hud.bevelFrame = win.BevelFrame;
        hud.statusLed = win.StatusLed;

        hud.group = win.Root.gameObject.AddComponent<CanvasGroup>();
        hud.group.alpha = 0f;
        hud.group.interactable = false;
        hud.group.blocksRaycasts = false;

        Transform body = win.InnerFace.transform;

        // 상단 좌측: x42 COMBO
        hud.streakText = UiFactory.CreateText("Streak", body, font, 78f, TerminalUi.TerminalCyan, TextAlignmentOptions.Left);
        hud.streakText.fontStyle = FontStyles.Bold;
        hud.streakText.enableAutoSizing = true;
        hud.streakText.fontSizeMin = 52f;
        hud.streakText.fontSizeMax = 78f;
        hud.streakText.textWrappingMode = TextWrappingModes.NoWrap;
        hud.streakRect = (RectTransform)hud.streakText.transform;
        UiFactory.Place(hud.streakRect, new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(34f, -14f), new Vector2(480f, 82f));
        hud.streakRect.pivot = new Vector2(0f, 1f);

        // 상단 중우측: 티어 이름
        hud.tierText = UiFactory.CreateText("Tier", body, font, 42f, theme.text, TextAlignmentOptions.Right);
        hud.tierText.fontStyle = FontStyles.Bold;
        hud.tierText.enableAutoSizing = true;
        hud.tierText.fontSizeMin = 28f;
        hud.tierText.fontSizeMax = 42f;
        hud.tierText.textWrappingMode = TextWrappingModes.NoWrap;
        UiFactory.Place((RectTransform)hud.tierText.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                        new Vector2(-190f, -22f), new Vector2(380f, 62f));

        // 상단 우측: 남은 유지 시간 (2.4s)
        hud.timerText = UiFactory.CreateText("Timer", body, font, 44f, TerminalUi.RansomGold, TextAlignmentOptions.Right);
        hud.timerText.fontStyle = FontStyles.Bold;
        hud.timerText.enableAutoSizing = true;
        hud.timerText.fontSizeMin = 30f;
        hud.timerText.fontSizeMax = 44f;
        hud.timerText.textWrappingMode = TextWrappingModes.NoWrap;
        UiFactory.Place((RectTransform)hud.timerText.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                        new Vector2(-30f, -22f), new Vector2(140f, 62f));

        // 중단: 리듬 감쇠 게이지 바
        Image track = UiFactory.CreateImage("DecayTrack", body, TerminalUi.BgDeep);
        track.raycastTarget = false;
        UiFactory.Place(track.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -104f), new Vector2(1000f, 28f));

        Image fill = UiFactory.CreateImage("DecayFill", track.transform, TerminalUi.TerminalCyan);
        fill.sprite = TerminalUi.GetGaugeFillSprite();
        fill.type = Image.Type.Sliced;
        fill.raycastTarget = false;
        hud.decayFillImg = fill;
        hud.decayFill = fill.rectTransform;
        UiFactory.Stretch(hud.decayFill, Vector2.zero, Vector2.one);

        TerminalUi.AddGaugeTicks(track.rectTransform, 8, new Color(0.02f, 0.04f, 0.06f, 0.8f));

        // 하단: 버프 요약 또는 JUST EVADE 배지
        hud.bonusText = UiFactory.CreateText("Bonus", body, font, 34f, theme.dim, TextAlignmentOptions.Left);
        hud.bonusText.enableAutoSizing = true;
        hud.bonusText.fontSizeMin = 24f;
        hud.bonusText.fontSizeMax = 34f;
        hud.bonusText.textWrappingMode = TextWrappingModes.NoWrap;
        UiFactory.Place((RectTransform)hud.bonusText.transform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                        new Vector2(34f, 14f), new Vector2(580f, 44f));

        hud.evadeBadge = UiFactory.CreateText("EvadeBadge", body, font, 36f, TerminalUi.IceHighlight, TextAlignmentOptions.Right);
        hud.evadeBadge.fontStyle = FontStyles.Bold;
        hud.evadeBadge.enableAutoSizing = true;
        hud.evadeBadge.fontSizeMin = 24f;
        hud.evadeBadge.fontSizeMax = 36f;
        hud.evadeBadge.textWrappingMode = TextWrappingModes.NoWrap;
        UiFactory.Place((RectTransform)hud.evadeBadge.transform, new Vector2(1f, 0f), new Vector2(1f, 0f),
                        new Vector2(-34f, 14f), new Vector2(420f, 44f));
        hud.evadeBadge.gameObject.SetActive(false);

        // 우상단: 활성 시너지 + 커널 패치 목록 (중앙 상단 ComboHud 와 분리)
        TMP_Text synList = UiFactory.CreateText("SynergyList", canvasTransform, font, 38f, TerminalUi.RansomGold, TextAlignmentOptions.TopRight);
        synList.raycastTarget = false;
        synList.textWrappingMode = TextWrappingModes.NoWrap;
        UiFactory.Place((RectTransform)synList.transform,
                        new Vector2(1f, 1f), new Vector2(1f, 1f),
                        new Vector2(-48f, -32f), new Vector2(680f, 420f));
        synList.gameObject.SetActive(false);
        hud.synergyListText = synList;

        return hud;
    }

    void Update()
    {
        RefreshSynergyList();

        int streak = CombatMomentum.Streak;
        bool evade = CombatMomentum.IsEvadeActive;
        bool visible = streak >= 1 || evade;

        float targetAlpha = visible ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, Time.unscaledDeltaTime * 9f);

        if (group.alpha <= 0.01f && !visible) return;

        float punchAt = CombatMomentum.LastHitPunchTime;
        if (streak != lastStreak || punchAt > lastPunchSeen)
        {
            if (streak > lastStreak || punchAt > lastPunchSeen)
                punchScale = 1.18f;
            lastStreak = streak;
            lastPunchSeen = punchAt;
            streakText.text = streak > 0 ? $"x{streak} COMBO" : "EVADE!";
        }

        punchScale = Mathf.Lerp(punchScale, 1f, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
        if (streakRect != null) streakRect.localScale = Vector3.one * punchScale;

        Color tierCol = CombatMomentum.TierColor;
        float ratio = CombatMomentum.DecayRatio;
        bool urgent = streak > 0 && ratio < 0.32f;
        float urgentBlink = urgent ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 22f)) : 0f;
        Color barCol = urgent ? Color.Lerp(TerminalUi.RansomCrimson, TerminalUi.RansomGold, urgentBlink) : tierCol;

        streakText.color = tierCol;
        tierText.text = CombatMomentum.Tier > 0 ? CombatMomentum.TierName : "KEEP ATTACKING";
        tierText.color = CombatMomentum.Tier > 0 ? tierCol : theme.dim;

        if (timerText != null)
        {
            timerText.text = streak > 0 ? $"{CombatMomentum.DecayRemain:0.0}s" : "";
            timerText.color = urgent ? barCol : theme.text;
        }

        if (bevelFrame != null)
            bevelFrame.color = evade ? TerminalUi.IceHighlight : (urgent ? barCol : tierCol);
        if (statusLed != null)
            statusLed.color = evade ? TerminalUi.IceHighlight : barCol;

        decayFill.anchorMax = new Vector2(ratio, 1f);
        decayFillImg.color = barCol;

        float critPct = CombatMomentum.CritChance * 100f;
        float hastePct = CombatMomentum.HasteBonus * 100f;
        float dmgPct = CombatMomentum.TierDamageBonus * 100f;
        bonusText.text = dmgPct > 0f
            ? $"CRIT {critPct:0}% · HASTE +{hastePct:0}% · DMG +{dmgPct:0}%"
            : $"CRIT {critPct:0}% · HASTE +{hastePct:0}%";
        bonusText.color = CombatMomentum.Tier > 0 ? theme.text : theme.dim;

        if (evade)
        {
            if (!evadeBadge.gameObject.activeSelf) evadeBadge.gameObject.SetActive(true);
            evadeBadge.text = $">> JUST EVADE {CombatMomentum.EvadeBuffRemain:0.0}s";
        }
        else if (evadeBadge.gameObject.activeSelf)
        {
            evadeBadge.gameObject.SetActive(false);
        }
    }

    void RefreshSynergyList()
    {
        if (synergyListText == null) return;

        int synCount = AugmentSynergy.ActiveCount;
        int patchCount = KernelPatches.ActiveCount;
        if (synCount == lastSynergyCount && patchCount == lastPatchCount) return;

        lastSynergyCount = synCount;
        lastPatchCount = patchCount;
        if (synCount <= 0 && patchCount <= 0)
        {
            synergyListText.gameObject.SetActive(false);
            return;
        }

        var sb = new System.Text.StringBuilder();
        if (synCount > 0)
        {
            var names = AugmentSynergy.GetActiveNames();
            for (int i = 0; i < names.Count; i++)
                sb.Append("★ ").AppendLine(names[i]);
        }

        if (patchCount > 0)
        {
            var patches = KernelPatches.GetActiveNames();
            for (int i = 0; i < patches.Count; i++)
                sb.Append("<color=#4DD0E1>◆ ").Append(patches[i]).AppendLine("</color>");
        }

        synergyListText.text = sb.ToString().TrimEnd();
        synergyListText.gameObject.SetActive(true);
    }
}
