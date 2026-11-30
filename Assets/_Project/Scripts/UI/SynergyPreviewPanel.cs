using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 증강 선택 화면 우측 대형 시너지 프리뷰 패널.
/// 보유 조각 수(0/2·1/2·2/2), 각 증강 아이콘의 현재 레벨(Lv.X / 미보유),
/// 대형 아이콘 연결도(138~156px), 그리고 아이콘과 절대 겹치지 않는 고대비 설명 영역을 표시한다.
/// </summary>
public class SynergyPreviewPanel : MonoBehaviour
{
    const float PanelWidth = 790f;
    const float HeaderHeight = 76f;
    const float BlockWidth = PanelWidth - 48f;
    const float BlockHeight = 560f;
    const float BlockGap = 24f;
    const float MarginRight = 28f;

    UiTheme theme;
    TMP_FontAsset font;
    CanvasGroup group;
    RectTransform panelRoot;
    RectTransform headerBarRt;
    RectTransform contentRoot;
    TerminalUi.PanelParts frameParts;

    readonly Dictionary<string, AugmentData> catalog = new();
    readonly List<GameObject> spawnedRows = new();

    bool visible;
    float targetAlpha;

    public static SynergyPreviewPanel Create(Transform parent, UiTheme theme, TMP_FontAsset font)
    {
        TerminalUi.PanelParts parts = TerminalUi.CreateWindow(
            "SynergyPreviewPanel",
            parent,
            TerminalUi.TerminalCyan,
            TerminalUi.CardFace,
            withLed: true,
            ledColor: TerminalUi.RansomGold);

        RectTransform rt = parts.Root;
        UiFactory.Place(rt,
                        new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                        new Vector2(-MarginRight, 0f),
                        new Vector2(PanelWidth, 700f));
        rt.pivot = new Vector2(1f, 0.5f);

        CanvasGroup cg = rt.gameObject.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.interactable = false;
        cg.blocksRaycasts = false;

        Image headerBg = UiFactory.CreateImage("HeaderBar", rt, new Color(0.06f, 0.14f, 0.22f, 0.98f));
        headerBg.raycastTarget = false;
        UiFactory.Place(headerBg.rectTransform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -10f), new Vector2(PanelWidth - 20f, HeaderHeight));
        headerBg.rectTransform.pivot = new Vector2(0.5f, 1f);

        TMP_Text headerLabel = UiFactory.CreateText("HeaderTitle", headerBg.transform, font,
                                                    38f, TerminalUi.RansomGold, TextAlignmentOptions.Left);
        headerLabel.fontStyle = FontStyles.Bold;
        headerLabel.text = "◈ SYNERGY LINK";
        UiFactory.Stretch(headerLabel.rectTransform, Vector2.zero, Vector2.one,
                          new Vector2(24f, 0f), new Vector2(-24f, 0f));

        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(rt, false);
        RectTransform contentRt = (RectTransform)contentGo.transform;
        UiFactory.Stretch(contentRt, Vector2.zero, Vector2.one,
                          new Vector2(24f, 22f), new Vector2(-24f, -(HeaderHeight + 24f)));

        SynergyPreviewPanel panel = rt.gameObject.AddComponent<SynergyPreviewPanel>();
        panel.theme = theme;
        panel.font = font != null ? font : (UiTheme.Current != null ? UiTheme.Current.mono : null);
        panel.group = cg;
        panel.panelRoot = rt;
        panel.headerBarRt = headerBg.rectTransform;
        panel.contentRoot = contentRt;
        panel.frameParts = parts;
        rt.gameObject.SetActive(false);
        return panel;
    }

    public void SetCatalog(AugmentPool mainPool, AugmentPool earlyPool, AugmentManager owned)
    {
        catalog.Clear();
        RegisterPool(mainPool);
        RegisterPool(earlyPool);

        if (owned != null)
        {
            for (int i = 0; i < owned.Runners.Count; i++)
                RegisterAugment(owned.Runners[i]?.Instance?.Data);
        }
    }

    void RegisterPool(AugmentPool pool)
    {
        if (pool == null || pool.All == null) return;
        for (int i = 0; i < pool.All.Count; i++)
            RegisterAugment(pool.All[i]);
    }

    void RegisterAugment(AugmentData data)
    {
        if (data == null) return;
        AugmentData root = data.rootAugment != null && data.rootAugment != data ? data.rootAugment : data;
        string id = AugmentSynergy.RootIdOfPublic(root);
        if (string.IsNullOrEmpty(id)) return;
        if (!catalog.ContainsKey(id)) catalog[id] = root;
    }

    public void ShowFor(AugmentData candidate, AugmentManager owned)
    {
        if (candidate == null)
        {
            Hide();
            return;
        }

        RegisterAugment(candidate);
        List<AugmentSynergy.SynergyPreviewEntry> entries = AugmentSynergy.GetPreviewsFor(candidate, owned);
        if (entries == null || entries.Count == 0)
        {
            Hide();
            return;
        }

        RebuildRows(candidate, owned, entries);
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        visible = true;
        targetAlpha = 1f;
    }

    public void Hide()
    {
        visible = false;
        targetAlpha = 0f;
        if (group != null) group.alpha = 0f;
        gameObject.SetActive(false);
    }

    void Update()
    {
        if (!visible || group == null) return;
        group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, Time.unscaledDeltaTime * 9f);
    }

    void ClearRows()
    {
        for (int i = 0; i < spawnedRows.Count; i++)
            if (spawnedRows[i] != null) Destroy(spawnedRows[i]);
        spawnedRows.Clear();
    }

    void RebuildRows(AugmentData candidate, AugmentManager owned, List<AugmentSynergy.SynergyPreviewEntry> entries)
    {
        ClearRows();

        int count = Mathf.Min(2, entries.Count);
        float panelHeight = HeaderHeight + 48f + count * BlockHeight + Mathf.Max(0, count - 1) * BlockGap;
        if (panelRoot != null) panelRoot.sizeDelta = new Vector2(PanelWidth, panelHeight);
        if (headerBarRt != null) headerBarRt.sizeDelta = new Vector2(PanelWidth - 20f, HeaderHeight);

        bool anyUnlock = false;
        for (int i = 0; i < count; i++)
            if (entries[i].WillUnlockNow || entries[i].AlreadyUnlocked) anyUnlock = true;

        if (frameParts.BevelFrame != null)
            frameParts.BevelFrame.color = anyUnlock ? TerminalUi.RansomGold : TerminalUi.TerminalCyan;

        for (int i = 0; i < count; i++)
            BuildSynergyBlock(entries[i], candidate, owned, -i * (BlockHeight + BlockGap));
    }

    void BuildSynergyBlock(
        AugmentSynergy.SynergyPreviewEntry entry,
        AugmentData candidate,
        AugmentManager owned,
        float topY)
    {
        Color accent = entry.WillUnlockNow
            ? TerminalUi.RansomGold
            : entry.AlreadyUnlocked
                ? TerminalUi.NeonGreen
                : TerminalUi.TerminalCyan;

        TerminalUi.PanelParts block = TerminalUi.CreateWindow(
            $"Syn_{entry.Id}",
            contentRoot,
            accent,
            new Color(0.05f, 0.08f, 0.13f, 0.98f),
            withLed: false);

        RectTransform rt = block.Root;
        UiFactory.Place(rt,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, topY), new Vector2(BlockWidth, BlockHeight));
        rt.pivot = new Vector2(0.5f, 1f);
        spawnedRows.Add(rt.gameObject);

        // 1) 상단 헤더 행 (시너지 이름 + 보유 개수/상태) : Y = -18 .. -76
        TMP_Text title = UiFactory.CreateText("Title", rt, font, 36f, accent, TextAlignmentOptions.Left);
        title.fontStyle = FontStyles.Bold;
        title.text = entry.Name;
        title.enableAutoSizing = true;
        title.fontSizeMin = 26f;
        title.fontSizeMax = 36f;
        UiFactory.Place(title.rectTransform,
                        new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(22f, -18f), new Vector2(410f, 54f));
        title.rectTransform.pivot = new Vector2(0f, 1f);

        string statusText = entry.WillUnlockNow
            ? $"<color=#FFD54A>★ 완성 ({entry.OwnedPieces}/{entry.RequiredPieces}→2/2)</color>"
            : entry.AlreadyUnlocked
                ? $"<color=#4DFF9E>활성 ({entry.OwnedPieces}/{entry.RequiredPieces})</color>"
                : $"<color=#7DD3FC>보유 {entry.OwnedPieces}/{entry.RequiredPieces}</color>";

        TMP_Text countBadge = UiFactory.CreateText("CountBadge", rt, font, 32f, Color.white, TextAlignmentOptions.Right);
        countBadge.fontStyle = FontStyles.Bold;
        countBadge.text = statusText;
        countBadge.enableAutoSizing = true;
        countBadge.fontSizeMin = 24f;
        countBadge.fontSizeMax = 32f;
        UiFactory.Place(countBadge.rectTransform,
                        new Vector2(1f, 1f), new Vector2(1f, 1f),
                        new Vector2(-22f, -20f), new Vector2(290f, 50f));
        countBadge.rectTransform.pivot = new Vector2(1f, 1f);

        // 2) 대형 아이콘 연결 행 : Y = -88 .. -(88 + iconSize)
        int partnerCount = entry.PartnerIds != null ? Mathf.Min(3, entry.PartnerIds.Length) : 0;
        float iconSize = partnerCount >= 3 ? 138f : 156f;
        float iconTopY = -88f;
        float plusGap = 44f;
        float iconGap = 16f;
        float totalWidth = iconSize + plusGap + partnerCount * iconSize + Mathf.Max(0, partnerCount - 1) * iconGap;
        float startX = -totalWidth * 0.5f + iconSize * 0.5f;

        // 후보 아이콘
        string candId = AugmentSynergy.RootIdOfPublic(candidate);
        int candLv = AugmentSynergy.GetLevelOfId(candId, owned, out int candMax);
        string candLvText = candLv > 0
            ? (candLv >= candMax ? $"Lv.{candLv} MAX" : $"Lv.{candLv}→{candLv + 1}")
            : "신규 Lv.1";
        BuildIconSlot(rt, candidate, isOwned: true, highlightGold: true,
                      new Vector2(startX, iconTopY), iconSize,
                      candLvText, "#FFD54A", fallbackId: candId);

        // '+' 연결 기호
        TMP_Text plus = UiFactory.CreateText("Plus", rt, font, 56f, accent, TextAlignmentOptions.Center);
        plus.fontStyle = FontStyles.Bold;
        plus.text = "+";
        float plusX = startX + iconSize * 0.5f + plusGap * 0.5f;
        UiFactory.Place(plus.rectTransform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(plusX, iconTopY - iconSize * 0.5f), new Vector2(44f, 64f));

        // 파트너 아이콘들
        float partnerStartX = plusX + plusGap * 0.5f + iconSize * 0.5f;
        for (int p = 0; p < partnerCount; p++)
        {
            string pid = entry.PartnerIds[p];
            catalog.TryGetValue(pid, out AugmentData partnerData);
            int pLv = AugmentSynergy.GetLevelOfId(pid, owned, out int pMax);
            bool pOwned = pLv > 0;
            string pLvText = pOwned
                ? (pMax > 0 && pLv >= pMax ? $"Lv.{pLv} MAX" : $"Lv.{pLv}")
                : "미보유";
            string pCol = pOwned ? "#4DFF9E" : "#9AB4CC";

            float px = partnerStartX + p * (iconSize + iconGap);
            BuildIconSlot(rt, partnerData, pOwned, pOwned,
                          new Vector2(px, iconTopY), iconSize,
                          pLvText, pCol, fallbackId: pid);
        }

        // 3) 아이콘 하단 고정 설명 박스 (아이콘+이름 아래 18px 이상 여유) : Y = -318 .. -540
        float descTopY = iconTopY - iconSize - 66f;
        float descHeight = BlockHeight + descTopY - 18f;

        Image descBox = UiFactory.CreateImage("DescBox", rt, new Color(0.03f, 0.06f, 0.10f, 0.96f));
        descBox.raycastTarget = false;
        UiFactory.Place(descBox.rectTransform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, descTopY), new Vector2(BlockWidth - 36f, descHeight));
        descBox.rectTransform.pivot = new Vector2(0.5f, 1f);

        Image descBar = UiFactory.CreateImage("Bar", descBox.transform, accent);
        descBar.raycastTarget = false;
        UiFactory.Place(descBar.rectTransform,
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                        new Vector2(0f, 0f), new Vector2(5f, descHeight));

        TMP_Text descHeader = UiFactory.CreateText("DescHeader", descBox.transform, font,
                                                   24f, accent, TextAlignmentOptions.Left);
        descHeader.fontStyle = FontStyles.Bold;
        descHeader.text = "시너지 효과";
        UiFactory.Place(descHeader.rectTransform,
                        new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(20f, -12f), new Vector2(300f, 32f));
        descHeader.rectTransform.pivot = new Vector2(0f, 1f);

        TMP_Text desc = UiFactory.CreateText("Desc", descBox.transform, font,
                                             36f, new Color(0.96f, 0.98f, 1f, 1f), TextAlignmentOptions.TopLeft);
        desc.textWrappingMode = TextWrappingModes.Normal;
        desc.enableAutoSizing = true;
        desc.fontSizeMin = 28f;
        desc.fontSizeMax = 38f;
        desc.lineSpacing = 8f;
        desc.text = entry.Description;
        UiFactory.Stretch(desc.rectTransform, Vector2.zero, Vector2.one,
                          new Vector2(20f, 14f), new Vector2(-18f, -50f));
    }

    void BuildIconSlot(
        Transform parent,
        AugmentData data,
        bool isOwned,
        bool highlightGold,
        Vector2 topCenterOffset,
        float size,
        string levelLabel,
        string levelColorHex,
        string fallbackId = null)
    {
        Color borderCol = highlightGold
            ? (levelColorHex == "#4DFF9E" ? TerminalUi.NeonGreen : TerminalUi.RansomGold)
            : new Color(0.36f, 0.52f, 0.68f, 0.95f);

        Image frame = UiFactory.CreateImage("IconFrame", parent, borderCol);
        frame.raycastTarget = false;
        UiFactory.Place(frame.rectTransform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        topCenterOffset, new Vector2(size, size));
        frame.rectTransform.pivot = new Vector2(0.5f, 1f);

        Image bg = UiFactory.CreateImage("Inner", frame.transform,
                                         isOwned ? new Color(0.08f, 0.13f, 0.18f, 1f) : new Color(0.05f, 0.07f, 0.11f, 1f));
        bg.raycastTarget = false;
        UiFactory.Stretch(bg.rectTransform, Vector2.zero, Vector2.one, new Vector2(5f, 5f), new Vector2(-5f, -5f));

        // 상단 아이콘 영역 (하단 36px 레벨 배지와 겹치지 않도록 분리)
        Sprite sprite = data != null ? data.icon : null;
        if (sprite != null)
        {
            Image iconImg = UiFactory.CreateImage("Icon", bg.transform,
                                                  isOwned ? Color.white : new Color(0.86f, 0.91f, 0.98f, 0.85f));
            iconImg.sprite = sprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            UiFactory.Stretch(iconImg.rectTransform, Vector2.zero, Vector2.one,
                              new Vector2(8f, 40f), new Vector2(-8f, -6f));
        }
        else
        {
            TMP_Text fb = UiFactory.CreateText("Fallback", bg.transform, font, 32f, Color.white, TextAlignmentOptions.Center);
            fb.text = data != null ? data.displayName : (fallbackId ?? "?");
            UiFactory.Stretch(fb.rectTransform, Vector2.zero, Vector2.one,
                              new Vector2(6f, 40f), new Vector2(-6f, -6f));
        }

        // 하단 내장 레벨 배지 스트립
        Image lvStrip = UiFactory.CreateImage("LevelBar", bg.transform, new Color(0.02f, 0.04f, 0.07f, 0.96f));
        lvStrip.raycastTarget = false;
        UiFactory.Place(lvStrip.rectTransform,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        Vector2.zero, new Vector2(size - 10f, 36f));
        lvStrip.rectTransform.pivot = new Vector2(0.5f, 0f);

        TMP_Text lvLbl = UiFactory.CreateText("LevelText", lvStrip.transform, font,
                                              22f, Color.white, TextAlignmentOptions.Center);
        lvLbl.fontStyle = FontStyles.Bold;
        lvLbl.textWrappingMode = TextWrappingModes.NoWrap;
        lvLbl.enableAutoSizing = true;
        lvLbl.fontSizeMin = 15f;
        lvLbl.fontSizeMax = 22f;
        lvLbl.text = $"<color={levelColorHex}>{levelLabel}</color>";
        UiFactory.Stretch(lvLbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f));

        // 프레임 아래 이름 라벨 (1줄 고정)
        string labelName = data != null && !string.IsNullOrEmpty(data.displayName)
            ? data.displayName
            : (fallbackId ?? "?");

        TMP_Text nameLbl = UiFactory.CreateText("Name", parent, font, 26f, new Color(0.94f, 0.97f, 1f, 1f), TextAlignmentOptions.Center);
        nameLbl.fontStyle = FontStyles.Bold;
        nameLbl.textWrappingMode = TextWrappingModes.NoWrap;
        nameLbl.enableAutoSizing = true;
        nameLbl.fontSizeMin = 18f;
        nameLbl.fontSizeMax = 26f;
        nameLbl.text = labelName;
        UiFactory.Place(nameLbl.rectTransform,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        topCenterOffset + new Vector2(0f, -(size + 8f)),
                        new Vector2(size + 20f, 40f));
        nameLbl.rectTransform.pivot = new Vector2(0.5f, 1f);
    }
}
