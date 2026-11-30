// 랜섬웨어 보스 도트 그림을 프리팹에 연결한다.
//   Textures/Enemies/Ransomware_V1.png              → 본체 스프라이트(1페이즈 정지 그림)
//   Textures/Enemies/Ransomware_V2.png              → phase2Sprite (프레임이 없을 때의 2페이즈)
//   Textures/Enemies/Anim/Ransomware_P1_00..        → phase1Frames  (6fps 대기)
//   Textures/Enemies/Anim/Ransomware_P2_00..        → phase2Frames  (6fps 대기)
//   Textures/Enemies/Anim/Ransomware_T_00..         → transitionFrames (8fps, 후드 벗기)
//   Textures/Enemies/Projectiles/Ransom_Dollar_00.. → dollarFrames, Ransom_Lock_00.. → lockFrames
// 그림은 Assets/_Project/Art/Boss/Ransomware/ransom_sprite.py~ 로 다시 뽑을 수 있다.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;

[InitializeOnLoad]
public static class RansomwareBossSetup
{
    const string Root = "Assets/_Project/Textures/Enemies/";
    const string PrefabPath = "Assets/_Project/Prefabs/Enemy_Prefabs/RansomwareBoss.prefab";

    static RansomwareBossSetup()
    {
        EditorApplication.delayCall += AssignSprites;
    }

    [MenuItem("Tools/Ransomware Boss/Assign Sprites")]
    static void AssignSprites()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null || !prefab.TryGetComponent(out RansomwareBoss boss)) return;

        bool changed = false;

        var phase1 = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Ransomware_V1.png");
        if (phase1 != null && prefab.TryGetComponent(out SpriteRenderer renderer) && renderer.sprite != phase1)
        {
            renderer.sprite = phase1;
            renderer.color = Color.white;   // 임시로 붉게 물들였던 것을 원래 색으로
            EditorUtility.SetDirty(renderer);
            changed = true;
        }

        var so = new SerializedObject(boss);
        changed |= SetSprite(so, "phase2Sprite", AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Ransomware_V2.png"));
        changed |= SetFrames(so, "phase1Frames", Root + "Anim", "Ransomware_P1_");
        changed |= SetFrames(so, "phase2Frames", Root + "Anim", "Ransomware_P2_");
        changed |= SetFrames(so, "transitionFrames", Root + "Anim", "Ransomware_T_");
        changed |= SetFrames(so, "dollarFrames", Root + "Projectiles", "Ransom_Dollar_");
        changed |= SetFrames(so, "lockFrames", Root + "Projectiles", "Ransom_Lock_");
        changed |= SetFrames(so, "groggyFrames", Root + "Anim", "Ransomware_G1_");
        changed |= SetFrames(so, "groggyFramesPhase2", Root + "Anim", "Ransomware_G2_");
        changed |= SetFrames(so, "healFrames", Root + "Pickups", "Ransom_Heal_");
        so.ApplyModifiedPropertiesWithoutUndo();

        if (!changed) return;

        PrefabUtility.SavePrefabAsset(prefab);
        Debug.Log("[RansomwareBossSetup] 랜섬웨어 보스 스프라이트·애니메이션 프레임 연결 완료");
    }

    static bool SetSprite(SerializedObject so, string field, Sprite sprite)
    {
        var prop = so.FindProperty(field);
        if (prop == null || sprite == null || prop.objectReferenceValue == sprite) return false;
        prop.objectReferenceValue = sprite;
        return true;
    }

    /// <summary>폴더에서 이름이 prefix 로 시작하는 PNG 를 번호순으로 모아 배열에 넣는다. 이미 같으면 손대지 않는다.</summary>
    static bool SetFrames(SerializedObject so, string field, string folder, string prefix)
    {
        var prop = so.FindProperty(field);
        if (prop == null || !Directory.Exists(folder)) return false;

        var paths = new List<string>(Directory.GetFiles(folder, prefix + "*.png"));
        paths.Sort(System.StringComparer.Ordinal);

        var sprites = new List<Sprite>();
        foreach (string p in paths)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(p.Replace('\\', '/'));
            if (s != null) sprites.Add(s);
        }
        if (sprites.Count == 0) return false;

        bool same = prop.arraySize == sprites.Count;
        for (int i = 0; same && i < sprites.Count; i++)
            same = prop.GetArrayElementAtIndex(i).objectReferenceValue == sprites[i];
        if (same) return false;

        prop.arraySize = sprites.Count;
        for (int i = 0; i < sprites.Count; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        return true;
    }
}
