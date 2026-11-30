using UnityEngine;

/// <summary>
/// 캐릭터 비주얼 프리팹의 월드 크기와 배경 레이어 불일치를 런타임에서 즉시 정규화한다.
/// Zsh / CMD 처럼 아이콘 PPU(32)가 달라 Bash(PPU 48, 2.0 유닛)보다 1.5배 크게 보이는 문제와
/// 아이콘 내부 배경 뒤에 Bash 배경이 겹쳐 보이는 문제를 함께 해결한다.
/// </summary>
public static class CharacterVisualNormalizer
{
    public static void Normalize(GameObject visual, float targetWorldSize = 2.0f)
    {
        if (visual == null) return;

        SpriteRenderer[] renderers = visual.GetComponentsInChildren<SpriteRenderer>(true);
        if (renderers == null || renderers.Length == 0) return;

        bool hasStandaloneIcon = false;
        float maxWorldExtent = 0f;

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer sr = renderers[i];
            if (sr == null || !sr.enabled || sr.sprite == null) continue;

            string spName = sr.sprite.name;
            if (spName.Contains("_icon") && !spName.StartsWith("Bash_"))
                hasStandaloneIcon = true;

            Vector3 boundsSize = sr.sprite.bounds.size;
            Vector3 lossy = sr.transform.lossyScale;
            float w = Mathf.Abs(boundsSize.x * lossy.x);
            float h = Mathf.Abs(boundsSize.y * lossy.y);
            maxWorldExtent = Mathf.Max(maxWorldExtent, Mathf.Max(w, h));
        }

        if (hasStandaloneIcon)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer sr = renderers[i];
                if (sr == null || sr.transform == visual.transform) continue;

                string goName = sr.gameObject.name;
                if (goName.Contains("Backgournd") || goName.Contains("Background"))
                    sr.enabled = false;
            }
        }

        if (maxWorldExtent > targetWorldSize * 1.06f)
        {
            float factor = targetWorldSize / maxWorldExtent;
            visual.transform.localScale *= factor;
        }
    }
}
