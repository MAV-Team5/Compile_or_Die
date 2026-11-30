using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AugmentOverhaulTool
{
    const string GalmuriSdfPath = "Assets/_Project/Art/Fonts/Galmuri11 SDF.asset";

    [MenuItem("Compile or Die/Apply Augment Overhaul & UI Fonts")]
    public static void ApplyAndVerify()
    {
        TMP_FontAsset galmuri = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GalmuriSdfPath);
        if (galmuri == null)
            throw new Exception($"Galmuri11 SDF missing at {GalmuriSdfPath}");

        RenewAugmentAssets();
        UpdateCardPrefabFont(galmuri);
        UpdateRunSceneFonts(galmuri);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Verify();
    }

    static void RenewAugmentAssets()
    {
        // 1) BASH: Unix Pipeline + 종단 kill -9 폭발
        UpdateAugment("Assets/_Project/Data/Augment_Data/001 Bash.asset",
            "Unix Pipeline(|)을 발사한다.\n적중마다 다음 파이프로 연결되며 피해가 증폭되고, 마지막 대상에서 <b>kill -9</b> 폭발이 터진다.\n피해량 : {damage}  |  연쇄 : {depth}\n연쇄 증폭 : +{effectDamage * 100}%  |  쿨타임 : {cooldown}",
            levels =>
            {
                float[] dmg = { 9f, 13f, 18f, 24f, 29f, 33f, 38f };
                float[] ed = { 0.35f, 0.40f, 0.45f, 0.50f, 0.55f, 0.60f, 0.65f };
                float[] cd = { 1.55f, 1.45f, 1.38f, 1.30f, 1.22f, 1.16f, 1.10f };
                float[] rng = { 13f, 14f, 15f, 16f, 17f, 18f, 19f };
                int[] dep = { 5, 5, 6, 6, 7, 7, 8 };
                ApplyTable(levels, dmg, ed, cd, rng, dep);
            });

        UpdateAugment("Assets/_Project/Data/Augment_Data/201 Bash_Kill.asset",
            "파이프 연쇄의 마지막 적중 대상에게 <b>kill -9</b> 처형 추가 폭발이 강하게 한 번 더 터진다.\n추가 피해율 : {effectDamage * 100}%",
            levels =>
            {
                float[] ed = { 0.90f, 1.15f, 1.40f, 1.60f, 1.80f };
                ApplyEffectDamageOnly(levels, ed);
            });

        // 2) C: 관통 포인터 + 표식 SEGFAULT + 3점프 Memory Snap
        UpdateAugment("Assets/_Project/Data/Augment_Data/007 C.asset",
            "<b>Pointer(0x->)</b> 를 발사해 적들을 관통·연쇄한다.\n탐색 표식이 걸린 적을 찌르면 <b>SEGFAULT!</b> 치명 폭딜, 3점프마다 <b>Memory Snap</b> 으로 적을 모은다.\n피해량 : {damage}  |  연쇄 : {depth}  |  쿨타임 : {cooldown}",
            levels =>
            {
                float[] dmg = { 10f, 14f, 19f, 25f, 31f, 36f, 42f };
                float[] cd = { 1.75f, 1.65f, 1.55f, 1.45f, 1.35f, 1.28f, 1.20f };
                float[] rng = { 15f, 16f, 17f, 18f, 19f, 20f, 21f };
                int[] dep = { 4, 5, 5, 6, 7, 7, 8 };
                ApplyTable(levels, dmg, null, cd, rng, dep);
            });

        // 3) 탐색 증강 (DFS / BFS / LinearSearch): 탐침 타격 + 받는 피해 증폭 + 처치 시 Scan Echo 전파
        UpdateAugment("Assets/_Project/Data/Augment_Data/002 DFS.asset",
            "깊이 우선 탐침을 발사해 직선 깊숙이 표식을 새긴다.\n표식 적은 추가 피해를 받고, 처치 시 주변 적에게 <b>Scan Echo</b> 로 표식이 전파된다.\n표식 증폭 : +{effectDamage * 100}%  |  쿨타임 : {cooldown}",
            levels =>
            {
                float[] ed = { 0.45f, 0.55f, 0.65f, 0.78f, 0.90f, 1.00f, 1.10f };
                float[] cd = { 2.1f, 1.95f, 1.85f, 1.72f, 1.60f, 1.50f, 1.40f };
                ApplyTable(levels, null, ed, cd, null, null);
            });

        UpdateAugment("Assets/_Project/Data/Augment_Data/003 BFS.asset",
            "주변 넓은 범위로 너비 우선 파동을 펼쳐 다수를 동시에 표식한다.\n처치 시 <b>Scan Echo</b> 로 주변 미표식 적에게 전파된다.\n표식 증폭 : +{effectDamage * 100}%  |  쿨타임 : {cooldown}",
            levels =>
            {
                float[] ed = { 0.30f, 0.38f, 0.46f, 0.54f, 0.62f, 0.68f, 0.75f };
                float[] cd = { 2.3f, 2.15f, 2.0f, 1.88f, 1.75f, 1.65f, 1.55f };
                ApplyTable(levels, null, ed, cd, null, null);
            });

        UpdateAugment("Assets/_Project/Data/Augment_Data/008 LinearSearch.asset",
            "가로·세로 선형 스캔 빔으로 일직선 적을 고정 표식(<b>SCAN LOCK</b>)한다.\n처치 시 <b>Scan Echo</b> 로 표식이 전파된다.\n표식 증폭 : +{effectDamage * 100}%  |  쿨타임 : {cooldown}",
            levels =>
            {
                float[] ed = { 0.40f, 0.48f, 0.58f, 0.68f, 0.78f, 0.86f, 0.95f };
                float[] cd = { 2.2f, 2.05f, 1.95f, 1.82f, 1.70f, 1.60f, 1.50f };
                ApplyTable(levels, null, ed, cd, null, null);
            });

        // 4) 전파 증강 (Graph / Tree): 고시인성 간선 + 공명 증폭 / 잎사귀 폭발
        UpdateAugment("Assets/_Project/Data/Augment_Data/004 Graph.asset",
            "탐색된 적들을 <b>Graph 간선</b>으로 연결해 피해를 전이한다.\n간선이 2개 이상 연결된 노드는 <b>Graph 공명</b>으로 전이 피해가 최대 +48% 폭증한다.\n피해 전이율 : {effectDamage * 100}%  |  전이 깊이 : {depth}",
            levels =>
            {
                float[] ed = { 0.45f, 0.52f, 0.58f, 0.65f, 0.70f, 0.75f, 0.80f };
                ApplyEffectDamageOnly(levels, ed);
            });

        UpdateAugment("Assets/_Project/Data/Augment_Data/005 Tree.asset",
            "루트 노드에 맞춘 뒤 자식 노드로 <b>Tree 간선</b>을 뻗어 피해를 전이한다.\n트리 노드가 죽으면 주변에 <b>LEAF BURST!</b> 2차 폭발이 터진다.\n피해 전이율 : {effectDamage * 100}%  |  트리 깊이 : {depth}",
            levels =>
            {
                float[] ed = { 0.50f, 0.56f, 0.62f, 0.68f, 0.74f, 0.80f, 0.85f };
                ApplyEffectDamageOnly(levels, ed);
            });

        // 5) 제어 증강 (Quick sort / Bubble Sort / Firewall)
        UpdateAugment("Assets/_Project/Data/Augment_Data/014 Quick sort.asset",
            "<b>PIVOT</b> 을 던져 주변 적을 체력 기준으로 좌우 분할 탄도 투척 후 둔화시킨다.\n피해량 : {damage}  |  쿨타임 : {cooldown}  |  분할 깊이 : {depth}",
            null);

        UpdateAugment("Assets/_Project/Data/Augment_Data/011 Bubble Sort.asset",
            "거품을 던져 적들을 끌어모은 뒤 가장 체력이 높은 적을 연속으로 튕겨 착지 충격을 준다.\n피해량 : {damage}  |  쿨타임 : {cooldown}  |  반복 : {depth}",
            null);

        UpdateAugment("Assets/_Project/Data/Augment_Data/010 Firewall.asset",
            "주기적으로 화염 방화벽 파동을 펼쳐 주변 적에게 피해를 주고 강하게 밀어낸다.\n피해량 : {damage}  |  쿨타임 : {cooldown}  |  범위 : {effectRange}",
            null);
    }

    static void UpdateAugment(string path, string description, Action<SerializedProperty> editLevels)
    {
        AugmentData data = AssetDatabase.LoadAssetAtPath<AugmentData>(path);
        if (data == null) return;

        var so = new SerializedObject(data);
        so.FindProperty("descriptionTemplate").stringValue = description;
        if (editLevels != null)
            editLevels(so.FindProperty("levelStats"));
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
    }

    static void ApplyTable(SerializedProperty levels, float[] dmg, float[] ed, float[] cd, float[] rng, int[] dep)
    {
        if (levels == null) return;
        for (int i = 0; i < levels.arraySize; i++)
        {
            SerializedProperty el = levels.GetArrayElementAtIndex(i);
            if (dmg != null && i < dmg.Length) el.FindPropertyRelative("damage").floatValue = dmg[i];
            if (ed != null && i < ed.Length) el.FindPropertyRelative("effectDamage").floatValue = ed[i];
            if (cd != null && i < cd.Length) el.FindPropertyRelative("cooldown").floatValue = cd[i];
            if (rng != null && i < rng.Length) el.FindPropertyRelative("range").floatValue = rng[i];
            if (dep != null && i < dep.Length) el.FindPropertyRelative("depth").intValue = dep[i];
        }
    }

    static void ApplyEffectDamageOnly(SerializedProperty levels, float[] ed)
    {
        if (levels == null || ed == null) return;
        for (int i = 0; i < levels.arraySize && i < ed.Length; i++)
            levels.GetArrayElementAtIndex(i).FindPropertyRelative("effectDamage").floatValue = ed[i];
    }

    static void UpdateCardPrefabFont(TMP_FontAsset font)
    {
        string path = "Assets/_Project/Prefabs/UI_Prefabs/AugmentCard.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                t.font = font;
                EditorUtility.SetDirty(t);
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void UpdateRunSceneFonts(TMP_FontAsset font)
    {
        string runPath = "Assets/_Project/Scenes/Run.unity";
        Scene scene = EditorSceneManager.OpenScene(runPath, OpenSceneMode.Single);
        bool dirty = false;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (GameHud hud in root.GetComponentsInChildren<GameHud>(true))
            {
                var so = new SerializedObject(hud);
                so.FindProperty("font").objectReferenceValue = font;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hud);
                dirty = true;
            }
            foreach (AugmentSelectUI sel in root.GetComponentsInChildren<AugmentSelectUI>(true))
            {
                var so = new SerializedObject(sel);
                so.FindProperty("font").objectReferenceValue = font;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(sel);
                dirty = true;
            }
        }

        if (dirty) EditorSceneManager.SaveScene(scene);
    }

    public static void Verify()
    {
        AugmentData bash = AssetDatabase.LoadAssetAtPath<AugmentData>("Assets/_Project/Data/Augment_Data/001 Bash.asset");
        AugmentData cLan = AssetDatabase.LoadAssetAtPath<AugmentData>("Assets/_Project/Data/Augment_Data/007 C.asset");
        if (bash == null || cLan == null || bash.icon == null || cLan.icon == null)
            throw new Exception("AUGMENT OVERHAUL AUDIT FAIL: Bash or C asset/icon null");
        if (!bash.descriptionTemplate.Contains("kill -9") || !cLan.descriptionTemplate.Contains("SEGFAULT"))
            throw new Exception("AUGMENT OVERHAUL AUDIT FAIL: Updated descriptions missing");

        GameObject card = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI_Prefabs/AugmentCard.prefab");
        TMP_Text[] texts = card.GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text t in texts)
        {
            if (t.font == null || t.font.name != "Galmuri11 SDF")
                throw new Exception($"AUGMENT OVERHAUL AUDIT FAIL: AugmentCard text '{t.name}' font is '{t.font?.name}'");
        }

        Debug.Log($"AUGMENT_OVERHAUL_PASS: BashDmg0={bash.levelStats[0].damage}, CDmg0={cLan.levelStats[0].damage}, CardTexts={texts.Length} on Galmuri11 SDF");
    }
}
