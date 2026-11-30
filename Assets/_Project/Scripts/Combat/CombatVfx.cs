using TMPro;
using UnityEngine;

/// <summary>
/// 프리팹 없이 즉시 소환하는 도트 아트(<see cref="FilterMode.Point"/>) 전투 연출.
/// 픽셀 링, 픽셀 스파크 버스트, 크리티컬 4각 별 플래시, 도트 번개 아크, 쉴드 돔, 월드 콜아웃을 제공한다.
/// </summary>
public static class CombatVfx
{
    static Sprite ringSprite;
    static Sprite pixelSprite;
    static Sprite starSprite;
    static Sprite domeSprite;
    static Material lineMat;

    static float lastSkillHitTime = -10f;
    static float lastCritHitTime = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void OnSubsystemReset() => ResetStatics();

    public static void ResetStatics()
    {
        ringSprite = null;
        pixelSprite = null;
        starSprite = null;
        domeSprite = null;
        lineMat = null;
        lastSkillHitTime = -10f;
        lastCritHitTime = -10f;
    }

    public static void SpawnRing(
        Vector2 center,
        float startRadius,
        float endRadius,
        float duration,
        Color color,
        int sortingOrder = 55)
    {
        Sprite sprite = GetRingSprite();
        if (sprite == null || duration <= 0f) return;

        var go = new GameObject("CombatRingVfx");
        go.transform.position = center;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = "Effect";
        sr.sortingOrder = sortingOrder;
        sr.color = color;

        go.AddComponent<RingRunner>().Init(sr, startRadius * 2f, endRadius * 2f, duration, color);
    }

    public static void SpawnPixelBurst(
        Vector2 pos,
        Color color,
        int count = 8,
        float speed = 5.5f,
        float life = 0.26f,
        float pixelSize = 0.22f,
        int sortingOrder = 58)
    {
        Sprite sprite = GetPixelSprite();
        if (sprite == null || count <= 0 || life <= 0f) return;

        var go = new GameObject("PixelBurstVfx");
        go.transform.position = pos;
        go.AddComponent<PixelBurstRunner>().Init(sprite, color, count, speed, life, pixelSize, sortingOrder);
    }

    public static void SpawnPixelStar(
        Vector2 pos,
        Color color,
        float scale = 0.9f,
        float duration = 0.16f,
        int sortingOrder = 60)
    {
        Sprite sprite = GetStarSprite();
        if (sprite == null || duration <= 0f) return;

        var go = new GameObject("PixelStarVfx");
        go.transform.position = pos;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = "Effect";
        sr.sortingOrder = sortingOrder;
        sr.color = color;

        go.AddComponent<StarRunner>().Init(sr, scale, duration, color);
    }

    public static void SpawnPixelLightning(
        Vector2 from,
        Vector2 to,
        Color color,
        float duration = 0.16f,
        float width = 0.14f,
        int sortingOrder = 59)
    {
        if (duration <= 0f) return;

        var go = new GameObject("PixelLightningVfx");
        var outer = go.AddComponent<LineRenderer>();
        outer.useWorldSpace = true;
        outer.numCapVertices = 0;
        outer.numCornerVertices = 0;
        outer.sharedMaterial = GetLineMaterial();
        outer.sortingLayerName = "Effect";
        outer.sortingOrder = sortingOrder;

        var coreGo = new GameObject("Core");
        coreGo.transform.SetParent(go.transform, false);
        var core = coreGo.AddComponent<LineRenderer>();
        core.useWorldSpace = true;
        core.numCapVertices = 0;
        core.numCornerVertices = 0;
        core.sharedMaterial = GetLineMaterial();
        core.sortingLayerName = "Effect";
        core.sortingOrder = sortingOrder + 1;

        Vector2 delta = to - from;
        float dist = delta.magnitude;
        int segments = Mathf.Clamp(Mathf.RoundToInt(dist / 0.85f), 4, 10);
        Vector2 dir = dist > 0.0001f ? delta / dist : Vector2.right;
        Vector2 perp = new(-dir.y, dir.x);

        var pts = new Vector3[segments + 1];
        pts[0] = from;
        pts[segments] = to;
        for (int i = 1; i < segments; i++)
        {
            float t = (float)i / segments;
            float jitter = ((i % 2 == 0) ? 1f : -1f) * Random.Range(0.18f, 0.45f);
            Vector2 p = Vector2.Lerp(from, to, t) + perp * jitter;
            // 도트 그리드(0.125 유닛)로 스냅해 계단형 픽셀 번개 느낌을 낸다
            p.x = Mathf.Round(p.x * 8f) * 0.125f;
            p.y = Mathf.Round(p.y * 8f) * 0.125f;
            pts[i] = p;
        }

        outer.positionCount = pts.Length;
        outer.SetPositions(pts);
        core.positionCount = pts.Length;
        core.SetPositions(pts);

        go.AddComponent<LightningRunner>().Init(outer, core, color, duration, width);
    }

    public static void SpawnSkillHit(Vector2 pos, Color color, bool isCrit)
    {
        float now = Time.unscaledTime;
        if (isCrit)
        {
            if (now - lastCritHitTime < 0.04f) return;
            lastCritHitTime = now;
            Color goldWhite = Color.Lerp(color, new Color(1f, 0.92f, 0.45f, 1f), 0.65f);
            SpawnPixelStar(pos, goldWhite, 0.95f, 0.16f, 60);
            SpawnPixelBurst(pos, goldWhite, 6, 5.2f, 0.20f, 0.18f, 59);
            return;
        }

        if (now - lastSkillHitTime < 0.065f) return;
        lastSkillHitTime = now;
        SpawnPixelBurst(pos, color, 4, 4.2f, 0.17f, 0.15f, 57);
    }

    public static PixelDomeRunner SpawnPixelDome(Transform follow, float radius, float duration, Color color)
    {
        if (follow == null || duration <= 0f) return null;

        var go = new GameObject("PixelShieldDome");
        go.transform.position = follow.position;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetDomeSprite();
        sr.sortingLayerName = "Effect";
        sr.sortingOrder = 56;
        sr.color = color;

        PixelDomeRunner runner = go.AddComponent<PixelDomeRunner>();
        runner.Init(sr, follow, radius * 2f, duration, color);
        return runner;
    }

    public static void ShowCallout(
        Vector2 worldPos,
        string text,
        Color color,
        float fontSize = 5.5f,
        float duration = 0.85f)
    {
        if (string.IsNullOrEmpty(text) || duration <= 0f) return;

        var go = new GameObject("CombatCallout");
        go.transform.position = worldPos;

        var tmp = go.AddComponent<TextMeshPro>();
        if (UiTheme.Current != null && UiTheme.Current.mono != null)
            tmp.font = UiTheme.Current.mono;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(12f, 2f);

        if (tmp.TryGetComponent(out MeshRenderer mr))
        {
            mr.sortingLayerName = "Effect";
            mr.sortingOrder = 75;
        }

        go.AddComponent<CalloutRunner>().Init(tmp, color, duration);
    }

    static Material GetLineMaterial()
    {
        if (lineMat != null) return lineMat;
        Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (s == null) s = Shader.Find("Sprites/Default");
        lineMat = new Material(s);
        return lineMat;
    }

    static Sprite GetRingSprite()
    {
        if (ringSprite != null) return ringSprite;

        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);

                // Neon_BASH 스타일 3톤 도트 링: 1px 안쪽 하얀 심지 + 2px 네온 링 + 도트 디더링 잔광
                Color c = new(0f, 0f, 0f, 0f);
                if (r >= 0.87f && r <= 0.96f)
                    c = new Color(1f, 1f, 1f, 1f);
                else if (r >= 0.78f && r < 0.87f)
                    c = new Color(1f, 1f, 1f, 0.92f);
                else if (r >= 0.62f && r < 0.78f && ((x + y) % 2 == 0))
                    c = new Color(1f, 1f, 1f, 0.30f);

                tex.SetPixel(x, y, c);
            }
        }

        tex.Apply();
        ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return ringSprite;
    }

    static Sprite GetPixelSprite()
    {
        if (pixelSprite != null) return pixelSprite;

        // exp_0F 스타일 2톤 픽셀 스파크 (6×6 다이아/사각: 안쪽 밝은 흰색 + 바깥 색 테두리)
        const int size = 6;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool corner = (x == 0 || x == size - 1) && (y == 0 || y == size - 1);
                if (corner)
                {
                    tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                    continue;
                }

                bool core = x >= 2 && x <= 3 && y >= 2 && y <= 3;
                tex.SetPixel(x, y, core ? new Color(1f, 1f, 1f, 1f) : new Color(0.85f, 0.85f, 0.85f, 0.9f));
            }
        }
        tex.Apply();

        pixelSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return pixelSprite;
    }

    static Sprite GetStarSprite()
    {
        if (starSprite != null) return starSprite;

        const int size = 16;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float ax = Mathf.Abs(x - half);
                float ay = Mathf.Abs(y - half);
                bool core = ax + ay <= 2.2f;
                bool arm = (ax <= 1.0f && ay <= 7.2f) || (ay <= 1.0f && ax <= 7.2f);
                bool halo = !arm && ((ax <= 1.8f && ay <= 5.0f) || (ay <= 1.8f && ax <= 5.0f)) && ((x + y) % 2 == 0);
                float a = core ? 1f : arm ? 0.92f : halo ? 0.35f : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        starSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return starSprite;
    }

    static Sprite GetDomeSprite()
    {
        if (domeSprite != null) return domeSprite;

        const int size = 48;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);

                Color c = new(0f, 0f, 0f, 0f);
                if (r >= 0.94f && r <= 1.0f)
                    c = new Color(0.04f, 0.06f, 0.10f, 0.95f); // 1px 다크 아웃라인
                else if (r >= 0.84f && r < 0.94f)
                    c = new Color(1f, 1f, 1f, 0.95f);         // 밝은 도트 테두리
                else if (r < 0.84f && ((x % 4 == 0 && y % 2 == 0) || (y % 4 == 0 && x % 2 == 0)))
                    c = new Color(1f, 1f, 1f, 0.24f);
                else if (r < 0.84f && ((x + y) % 4 == 0))
                    c = new Color(1f, 1f, 1f, 0.08f);

                tex.SetPixel(x, y, c);
            }
        }

        tex.Apply();
        domeSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return domeSprite;
    }

    sealed class RingRunner : MonoBehaviour
    {
        SpriteRenderer sr;
        float startScale;
        float endScale;
        float duration;
        float elapsed;
        Color baseColor;

        public void Init(SpriteRenderer renderer, float from, float to, float dur, Color color)
        {
            sr = renderer;
            startScale = from;
            endScale = to;
            duration = Mathf.Max(0.01f, dur);
            baseColor = color;
            transform.localScale = new Vector3(startScale, startScale, 1f);
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float ease = 1f - (1f - t) * (1f - t);

            float s = Mathf.Lerp(startScale, endScale, ease);
            transform.localScale = new Vector3(s, s, 1f);

            if (sr != null)
            {
                Color c = baseColor;
                c.a = baseColor.a * (1f - t);
                sr.color = c;
            }

            if (elapsed >= duration) Destroy(gameObject);
        }
    }

    sealed class PixelBurstRunner : MonoBehaviour
    {
        struct Piece
        {
            public Transform Tf;
            public SpriteRenderer Sr;
            public Vector2 Vel;
            public float Size;
        }

        Piece[] pieces;
        Color baseColor;
        float duration;
        float elapsed;

        public void Init(Sprite sprite, Color color, int count, float speed, float life, float pixelSize, int sortingOrder)
        {
            baseColor = color;
            duration = Mathf.Max(0.02f, life);
            pieces = new Piece[count];

            float baseAngle = Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < count; i++)
            {
                var pGo = new GameObject("Px");
                pGo.transform.SetParent(transform, false);
                var sr = pGo.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingLayerName = "Effect";
                sr.sortingOrder = sortingOrder;
                sr.color = i % 3 == 0 ? Color.Lerp(color, Color.white, 0.55f) : color;

                float a = baseAngle + (Mathf.PI * 2f * i / count) + Random.Range(-0.28f, 0.28f);
                float spd = speed * Random.Range(0.55f, 1.25f);
                float sz = pixelSize * Random.Range(0.75f, 1.25f);
                pGo.transform.localScale = new Vector3(sz, sz, 1f);

                pieces[i] = new Piece
                {
                    Tf = pGo.transform,
                    Sr = sr,
                    Vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * spd,
                    Size = sz
                };
            }
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float drag = 1f - t * 0.7f;
            float stepScale = t < 0.45f ? 1f : t < 0.75f ? 0.65f : 0.35f;

            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i].Tf == null) continue;
                pieces[i].Tf.localPosition += (Vector3)(pieces[i].Vel * (drag * Time.deltaTime));
                pieces[i].Tf.localScale = Vector3.one * (pieces[i].Size * stepScale);

                Color c = baseColor;
                c.a = baseColor.a * (1f - t);
                pieces[i].Sr.color = c;
            }

            if (elapsed >= duration) Destroy(gameObject);
        }
    }

    sealed class StarRunner : MonoBehaviour
    {
        SpriteRenderer sr;
        float baseScale;
        float duration;
        float elapsed;
        Color baseColor;

        public void Init(SpriteRenderer renderer, float scale, float dur, Color color)
        {
            sr = renderer;
            baseScale = scale;
            duration = Mathf.Max(0.02f, dur);
            baseColor = color;
            transform.localScale = Vector3.one * (baseScale * 0.6f);
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float s = t < 0.3f
                ? Mathf.Lerp(0.6f, 1.25f, t / 0.3f)
                : Mathf.Lerp(1.25f, 0.3f, (t - 0.3f) / 0.7f);

            transform.localScale = Vector3.one * (baseScale * s);
            if (sr != null)
            {
                Color c = baseColor;
                c.a = baseColor.a * (1f - t * t);
                sr.color = c;
            }

            if (elapsed >= duration) Destroy(gameObject);
        }
    }

    sealed class LightningRunner : MonoBehaviour
    {
        LineRenderer outer;
        LineRenderer core;
        Color baseColor;
        float duration;
        float baseWidth;
        float elapsed;

        public void Init(LineRenderer outerLine, LineRenderer coreLine, Color color, float dur, float width)
        {
            outer = outerLine;
            core = coreLine;
            baseColor = color;
            duration = Mathf.Max(0.02f, dur);
            baseWidth = width;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float alpha = 1f - t;

            if (outer != null)
            {
                Color oc = baseColor;
                oc.a = baseColor.a * alpha;
                outer.startColor = outer.endColor = oc;
                outer.widthMultiplier = baseWidth * (1f - 0.5f * t);
            }

            if (core != null)
            {
                Color cc = new(1f, 1f, 1f, alpha);
                core.startColor = core.endColor = cc;
                core.widthMultiplier = baseWidth * 0.42f * (1f - 0.6f * t);
            }

            if (elapsed >= duration) Destroy(gameObject);
        }
    }

    public sealed class PixelDomeRunner : MonoBehaviour
    {
        SpriteRenderer sr;
        Transform follow;
        float baseScale;
        float duration;
        float elapsed;
        float pulseTimer;
        Color baseColor;

        public void Init(SpriteRenderer renderer, Transform target, float diameter, float dur, Color color)
        {
            sr = renderer;
            follow = target;
            baseScale = diameter;
            duration = Mathf.Max(0.1f, dur);
            baseColor = color;
            transform.localScale = new Vector3(baseScale, baseScale, 1f);
        }

        public void Pulse() => pulseTimer = 0.16f;

        void Update()
        {
            elapsed += Time.deltaTime;
            if (follow != null) transform.position = follow.position;

            if (pulseTimer > 0f) pulseTimer = Mathf.Max(0f, pulseTimer - Time.deltaTime);

            float p = pulseTimer > 0f ? pulseTimer / 0.16f : 0f;
            float s = baseScale * (1f + 0.06f * p + 0.02f * Mathf.Sin(elapsed * 10f));
            transform.localScale = new Vector3(s, s, 1f);

            if (sr != null)
            {
                Color c = Color.Lerp(baseColor, Color.white, p * 0.7f);
                float remain = Mathf.Clamp01((duration - elapsed) / 0.25f);
                c.a = baseColor.a * remain * (0.85f + 0.15f * p);
                sr.color = c;
            }

            if (elapsed >= duration) Destroy(gameObject);
        }
    }

    sealed class CalloutRunner : MonoBehaviour
    {
        TextMeshPro tmp;
        Color baseColor;
        float duration;
        float elapsed;

        public void Init(TextMeshPro textMesh, Color color, float dur)
        {
            tmp = textMesh;
            baseColor = color;
            duration = Mathf.Max(0.01f, dur);
            transform.localScale = Vector3.one * 0.5f;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            float scale = t < 0.16f
                ? Mathf.Lerp(0.55f, 1.22f, t / 0.16f)
                : t < 0.30f
                    ? Mathf.Lerp(1.22f, 1.0f, (t - 0.16f) / 0.14f)
                    : 1.0f;

            transform.localScale = Vector3.one * scale;
            transform.position += Vector3.up * (1.25f * (1f - t * 0.55f) * Time.deltaTime);

            if (tmp != null)
            {
                float alpha = t < 0.65f ? 1f : Mathf.Clamp01((1f - t) / 0.35f);
                Color c = baseColor;
                c.a = baseColor.a * alpha;
                tmp.color = c;
            }

            if (elapsed >= duration) Destroy(gameObject);
        }
    }
}
