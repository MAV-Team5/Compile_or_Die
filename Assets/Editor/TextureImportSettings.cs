// Auto-set texture import settings for enemy sprites
using UnityEditor;
using UnityEngine;

public class TextureImportSettings : AssetPostprocessor
{
    // ★ 이 폴더 안의 텍스처만 건드린다. 범위를 안 정하면 프로젝트의 모든 텍스처(UI·캐릭터·폰트 아틀라스)가
    //   재임포트될 때마다 Point/무압축 스프라이트로 바뀌어 버린다
    const string Folder = "Assets/_Project/Textures/Enemies/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder)) return;

        TextureImporter ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.isReadable = false;
        ti.alphaIsTransparency = true;

        // 64px 보스 도트는 기존 보스 그림(약 4.5 유닛)과 같은 크기로 — 프리팹 콜라이더·배율을 그대로 쓴다.
        // 12px 탄은 약 0.75 유닛 — 플레이어 피격 반경(0.55)보다 조금 크게
        ti.spritePixelsPerUnit = assetPath.Contains("/Projectiles/") ? 16f : 14f;
    }
}
