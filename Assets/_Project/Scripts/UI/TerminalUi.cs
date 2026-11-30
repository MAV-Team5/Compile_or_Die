using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 프로젝트의 도트 터미널·네온 아트 언어(Bash/CMD/HardwareUpgradePanel/UiTheme)에 맞춘
/// 공용 9-슬라이스 픽셀 베벨 창, 게이지 필, 상태 LED, 버튼 조립 헬퍼.
/// </summary>
public static class TerminalUi
{
    public static readonly Color BgDeep = new(0.024f, 0.039f, 0.063f, 1f);        // #060A10
    public static readonly Color CardFace = new(0.043f, 0.059f, 0.086f, 0.96f);   // #0B0F16
    public static readonly Color InsetFace = new(0.059f, 0.086f, 0.141f, 0.96f);  // #0F1624

    public static readonly Color NeonGreen = new(0.243f, 1.000f, 0.361f, 1f);     // #3EFF5C
    public static readonly Color MidGreen = new(0.110f, 0.400f, 0.180f, 1f);      // #1C662E
    public static readonly Color SoftGreen = new(0.353f, 0.780f, 0.459f, 1f);     // #5AC775

    public static readonly Color TerminalCyan = new(0.302f, 0.816f, 0.882f, 1f);  // #4DD0E1
    public static readonly Color IceHighlight = new(0.722f, 0.973f, 1.000f, 1f);  // #B8F8FF
    public static readonly Color DeepTeal = new(0.106f, 0.369f, 0.431f, 1f);      // #1B5E6E

    public static readonly Color RansomCrimson = new(1.000f, 0.149f, 0.361f, 1f); // #FF265C
    public static readonly Color RansomGold = new(1.000f, 0.882f, 0.302f, 1f);    // #FFE14D
    public static readonly Color BashMagenta = new(1.000f, 0.239f, 0.863f, 1f);   // #FF3DDC

    static Sprite bevelFrameSprite;
    static Sprite gaugeFillSprite;
    static Sprite pixelSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        bevelFrameSprite = null;
        gaugeFillSprite = null;
        pixelSprite = null;
    }

    public struct PanelParts
    {
        public RectTransform Root;
        public Image OuterBack;
        public Image BevelFrame;
        public Image InnerFace;
        public Image StatusLed;
    }

    /// <summary>
    /// 24×24 도트 베벨 프레임(9-슬라이스). 바깥 1px 다크 아웃라인 + 상/좌 밝은 베벨 + 하/우 어두운 베벨 + 좌상단 하이라이트.
    /// </summary>
    public static Sprite GetBevelFrameSprite()
    {
        if (bevelFrameSprite != null) return bevelFrameSprite;

        const int s = 24;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color clear = new(0f, 0f, 0f, 0f);
        Color darkEdge = new(0.06f, 0.08f, 0.12f, 0.95f);
        Color bright = Color.white;
        Color shade = new(0.42f, 0.42f, 0.42f, 1f);
        Color glint = new(1f, 1f, 1f, 1f);

        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                bool isOuter = x == 0 || y == 0 || x == s - 1 || y == s - 1;
                if (isOuter)
                {
                    // 모서리 1px 깎아 도트 창 실루엣 강조
                    bool corner = (x == 0 || x == s - 1) && (y == 0 || y == s - 1);
                    tex.SetPixel(x, y, corner ? clear : darkEdge);
                    continue;
                }

                bool inBevel = x <= 2 || y <= 2 || x >= s - 3 || y >= s - 3;
                if (!inBevel)
                {
                    tex.SetPixel(x, y, clear);
                    continue;
                }

                // Unity 텍스처 y=0 은 아래쪽, y=s-1 은 위쪽
                bool topOrLeft = (y >= s - 3) || (x <= 2);
                if (x == 1 && y == s - 2)
                    tex.SetPixel(x, y, glint);
                else
                    tex.SetPixel(x, y, topOrLeft ? bright : shade);
            }
        }

        tex.Apply();
        bevelFrameSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s, 0,
                                         SpriteMeshType.FullRect, new Vector4(6, 6, 6, 6));
        return bevelFrameSprite;
    }

    /// <summary>상단 2px 하이라이트 + 하단 2px 그림자가 들어간 9-슬라이스 도트 게이지 필.</summary>
    public static Sprite GetGaugeFillSprite()
    {
        if (gaugeFillSprite != null) return gaugeFillSprite;

        const int s = 16;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color topHi = new(1f, 1f, 1f, 1f);
        Color mid = new(0.86f, 0.86f, 0.86f, 1f);
        Color botShade = new(0.54f, 0.54f, 0.54f, 1f);

        for (int y = 0; y < s; y++)
        {
            Color row = y >= s - 2 ? topHi : y <= 1 ? botShade : mid;
            for (int x = 0; x < s; x++)
                tex.SetPixel(x, y, row);
        }

        tex.Apply();
        gaugeFillSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s, 0,
                                        SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
        return gaugeFillSprite;
    }

    public static Sprite GetPixelSprite()
    {
        if (pixelSprite != null) return pixelSprite;

        const int s = 4;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        var cols = new Color[s * s];
        for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
        tex.SetPixels(cols);
        tex.Apply();
        pixelSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        return pixelSprite;
    }

    /// <summary>도트 터미널 창(어두운 외곽 + 내부 패널 + 9-슬라이스 베벨 프레임 + 우상단 상태 LED)을 만든다.</summary>
    public static PanelParts CreateWindow(
        string name,
        Transform parent,
        Color edgeColor,
        Color faceColor,
        bool withLed = true,
        Color? ledColor = null)
    {
        Image outer = UiFactory.CreateImage(name, parent, BgDeep);
        outer.raycastTarget = false;

        Image inner = UiFactory.CreateImage("Inner", outer.transform, faceColor);
        inner.raycastTarget = false;
        UiFactory.Stretch(inner.rectTransform, Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -4f));

        Image frame = UiFactory.CreateImage("BevelFrame", outer.transform, edgeColor);
        frame.sprite = GetBevelFrameSprite();
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = false;
        UiFactory.Stretch(frame.rectTransform, Vector2.zero, Vector2.one);

        Image led = null;
        if (withLed)
        {
            led = UiFactory.CreateImage("StatusLed", outer.transform, ledColor ?? NeonGreen);
            led.sprite = GetPixelSprite();
            led.raycastTarget = false;
            UiFactory.Place(led.rectTransform,
                            new Vector2(1f, 1f), new Vector2(1f, 1f),
                            new Vector2(-12f, -12f), new Vector2(10f, 10f));
        }

        return new PanelParts
        {
            Root = outer.rectTransform,
            OuterBack = outer,
            BevelFrame = frame,
            InnerFace = inner,
            StatusLed = led
        };
    }

    /// <summary>도트 베벨 버튼 + 선택적 <see cref="NeonTextButton"/> 을 함께 조립한다.</summary>
    public static Button CreateButton(
        string name,
        Transform parent,
        TMP_FontAsset font,
        string labelText,
        float fontSize,
        Color edgeColor,
        Color faceColor,
        UnityAction onClick,
        out TMP_Text labelOut,
        out Image bevelOut,
        bool attachNeon = true)
    {
        Image outer = UiFactory.CreateImage(name, parent, faceColor);
        outer.raycastTarget = true;

        Image frame = UiFactory.CreateImage("BevelFrame", outer.transform, edgeColor);
        frame.sprite = GetBevelFrameSprite();
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = false;
        UiFactory.Stretch(frame.rectTransform, Vector2.zero, Vector2.one);

        TMP_Text label = UiFactory.CreateText("Label", outer.transform, font, fontSize, Color.white, TextAlignmentOptions.Center);
        label.text = labelText;
        label.raycastTarget = false;
        UiFactory.Stretch(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 6f), new Vector2(-12f, -6f));

        Button btn = outer.gameObject.AddComponent<Button>();
        btn.targetGraphic = outer;
        btn.colors = UiTheme.Current != null ? UiTheme.Current.ButtonColors(faceColor) : ColorBlock.defaultColorBlock;
        if (onClick != null) btn.onClick.AddListener(onClick);

        if (attachNeon)
            outer.gameObject.AddComponent<NeonTextButton>().Bind(label, btn);

        labelOut = label;
        bevelOut = frame;
        return btn;
    }

    /// <summary>게이지 트랙 안에 일정 간격의 세로 도트 눈금선을 추가한다.</summary>
    public static void AddGaugeTicks(RectTransform track, int divisions, Color tickColor)
    {
        if (track == null || divisions <= 1) return;

        for (int i = 1; i < divisions; i++)
        {
            Image tick = UiFactory.CreateImage($"Tick_{i}", track, tickColor);
            tick.sprite = GetPixelSprite();
            tick.raycastTarget = false;
            float xNorm = (float)i / divisions;
            RectTransform rt = tick.rectTransform;
            rt.anchorMin = new Vector2(xNorm, 0f);
            rt.anchorMax = new Vector2(xNorm, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(2f, 0f);
        }
    }
}
