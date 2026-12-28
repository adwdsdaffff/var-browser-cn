using System.Collections.Generic;
using UnityEngine;

namespace var_browser
{
    /// <summary>
    /// 0.20.1: 运行时生成的圆角 / 胶囊 / 圆形 Sprite（9-slice），用于 SwiftUI 风格的卡片与胶囊。
    /// 只生成一次并缓存（静态），不引用外部资源；world-space uGUI 直接 Image.sprite 使用。
    /// </summary>
    static class UiSprites
    {
        static readonly Dictionary<string, Sprite> s_Cache = new Dictionary<string, Sprite>();

        static string ColKey(Color c)
        {
            return ((int)(c.r * 255) + "." + (int)(c.g * 255) + "." + (int)(c.b * 255) + "." + (int)(c.a * 255));
        }

        static float Cov(float d)
        {
            return Mathf.Clamp01(0.5f - d);
        }

        static Texture2D NewTex(int w, int h)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }

        /// <summary>圆角矩形 9-slice：radius 圆角(px)；fill 填充；border 描边色(alpha=0 不描边)；borderW 描边宽；pad 外留白；ext 中间可拉伸段长度的一半。</summary>
        public static Sprite Rounded(int radius, Color fill, Color border, float borderW = 0f, int pad = 2, int ext = 4)
        {
            string key = "r" + radius + "_" + ColKey(fill) + "_" + ColKey(border) + "_" + borderW + "_" + pad + "_" + ext;
            Sprite sp;
            if (s_Cache.TryGetValue(key, out sp) && sp != null) return sp;

            int size = 2 * (radius + pad) + 2 * ext;
            int b = radius + pad;
            Texture2D tex = NewTex(size, size);
            Color32[] px = new Color32[size * size];
            float half = size * 0.5f;
            float ir = half - pad;                    // 圆角矩形的半边长
            float inner = ir - radius;                // 直线段的半长
            bool hasBorder = borderW > 0f && border.a > 0f;
            float fillA = fill.a;
            float borderA = border.a;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cov = 0f, bcov = 0f;
                    for (int sy = 0; sy < 4; sy++)
                    {
                        for (int sx = 0; sx < 4; sx++)
                        {
                            float fx = x + (sx + 0.5f) * 0.25f - half;
                            float fy = y + (sy + 0.5f) * 0.25f - half;
                            float qx = Mathf.Abs(fx) - inner;
                            float qy = Mathf.Abs(fy) - inner;
                            float ax = qx > 0f ? qx : 0f;
                            float ay = qy > 0f ? qy : 0f;
                            float d = Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                            cov += Cov(d);
                            if (hasBorder) bcov += Cov(d) * Cov(-(d + borderW));
                        }
                    }
                    cov *= 0.0625f;
                    if (cov <= 0.001f) { px[y * size + x] = new Color32(0, 0, 0, 0); continue; }
                    float a, r, g, bl;
                    if (hasBorder)
                    {
                        bcov *= 0.0625f;
                        float bf = bcov / cov;
                        if (bf > 1f) bf = 1f;
                        r = Mathf.Lerp(fill.r, border.r, bf);
                        g = Mathf.Lerp(fill.g, border.g, bf);
                        bl = Mathf.Lerp(fill.b, border.b, bf);
                        a = cov * Mathf.Lerp(fillA, borderA, bf);
                    }
                    else
                    {
                        r = fill.r; g = fill.g; bl = fill.b; a = cov * fillA;
                    }
                    px[y * size + x] = new Color32((byte)(r * 255f + 0.5f), (byte)(g * 255f + 0.5f), (byte)(bl * 255f + 0.5f), (byte)(a * 255f + 0.5f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sp.hideFlags = HideFlags.HideAndDontSave;
            s_Cache[key] = sp;
            return sp;
        }

        /// <summary>胶囊（高度 = height 时正圆角；横向 9-slice，左右 caps 固定）。</summary>
        public static Sprite Pill(Color fill, int height = 22, int ext = 8)
        {
            string key = "p" + height + "_" + ColKey(fill) + "_" + ext;
            Sprite sp;
            if (s_Cache.TryGetValue(key, out sp) && sp != null) return sp;

            int r = height / 2;
            int w = 2 * r + ext;
            Texture2D tex = NewTex(w, height);
            Color32[] px = new Color32[w * height];
            float halfW = w * 0.5f;
            float halfH = height * 0.5f;
            float inner = halfW - r;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float cov = 0f;
                    for (int sy = 0; sy < 4; sy++)
                    {
                        for (int sx = 0; sx < 4; sx++)
                        {
                            float fx = x + (sx + 0.5f) * 0.25f - halfW;
                            float fy = y + (sy + 0.5f) * 0.25f - halfH;
                            float qx = Mathf.Abs(fx) - inner;
                            float qy = Mathf.Abs(fy) - (halfH - r);
                            float ax = qx > 0f ? qx : 0f;
                            float ay = qy > 0f ? qy : 0f;
                            float d = Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                            cov += Cov(d);
                        }
                    }
                    cov *= 0.0625f;
                    px[y * w + x] = new Color32((byte)(fill.r * 255f + 0.5f), (byte)(fill.g * 255f + 0.5f), (byte)(fill.b * 255f + 0.5f), (byte)(fill.a * cov * 255f + 0.5f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            sp = Sprite.Create(tex, new Rect(0, 0, w, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, 0, r, 0));
            sp.hideFlags = HideFlags.HideAndDontSave;
            s_Cache[key] = sp;
            return sp;
        }

        /// <summary>实心圆（Icon 底 / 小圆点），非 9-slice，按像素方形缩放。</summary>
        public static Sprite Circle(int diameter, Color fill)
        {
            string key = "c" + diameter + "_" + ColKey(fill);
            Sprite sp;
            if (s_Cache.TryGetValue(key, out sp) && sp != null) return sp;
            int size = diameter;
            Texture2D tex = NewTex(size, size);
            Color32[] px = new Color32[size * size];
            float half = size * 0.5f;
            float r = half - 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cov = 0f;
                    for (int sy = 0; sy < 4; sy++)
                    {
                        for (int sx = 0; sx < 4; sx++)
                        {
                            float fx = x + (sx + 0.5f) * 0.25f - half;
                            float fy = y + (sy + 0.5f) * 0.25f - half;
                            float d = Mathf.Sqrt(fx * fx + fy * fy) - r;
                            cov += Cov(d);
                        }
                    }
                    cov *= 0.0625f;
                    px[y * size + x] = new Color32((byte)(fill.r * 255f + 0.5f), (byte)(fill.g * 255f + 0.5f), (byte)(fill.b * 255f + 0.5f), (byte)(fill.a * cov * 255f + 0.5f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            s_Cache[key] = sp;
            return sp;
        }
    }
}
