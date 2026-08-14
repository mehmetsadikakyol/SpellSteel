using System.IO;
using UnityEditor;
using UnityEngine;

namespace ForgeOfMagic.EditorTools
{
    // SaberSimple shader için "baked SDF texture" üretir.
    // Kaynak = çerçeve sprite'ı (ALFA = şekil; tek başına bir texture olmalı, atlas değil).
    // Çıktı = kenara-işaretli-mesafe PNG (0.5 = kenar, >0.5 içeri, <0.5 dışarı).
    // Shader bunu piksel başına TEK sample okur → eski ~400-sample aramanın yerine geçer.
    // Menü: Tools ▸ Spellsteel ▸ SDF Baker
    public class SdfBaker : EditorWindow
    {
        Texture2D _source;
        int       _spread = 48;   // normalize aralığı (px). Büyük = daha yumuşak/geniş mesafe geçişi.

        [MenuItem("Tools/Spellsteel/SDF Baker")]
        static void Open() => GetWindow<SdfBaker>("SDF Baker");

        void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Çerçeve sprite'ının ALFASINDAN signed-distance-field üretir (0.5 = kenar).\n" +
                "Kaynak tek başına bir texture olmalı (sprite atlas değil).\n" +
                "Çıktı PNG'yi SaberSimple materyalinin 'SDF Texture' slotuna ata; glow ince/kalınsa _SdfScale'i ayarla.",
                MessageType.Info);

            _source = (Texture2D)EditorGUILayout.ObjectField("Source (frame alpha)", _source, typeof(Texture2D), false);
            _spread = EditorGUILayout.IntSlider("Spread (px)", _spread, 4, 256);

            using (new EditorGUI.DisabledScope(_source == null))
                if (GUILayout.Button("Bake SDF"))
                    Bake(_source, _spread);
        }

        static void Bake(Texture2D source, int spread)
        {
            int w = source.width, h = source.height;

            // Kaynağı RT'ye blit + ReadPixels → alfa (kaynak Read/Write kapalı olsa bile çalışır).
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(source, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var readable = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            readable.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            readable.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            var px = readable.GetPixels32();
            DestroyImmediate(readable);

            bool[] inside = new bool[w * h];
            for (int i = 0; i < inside.Length; i++) inside[i] = px[i].a >= 128;   // alfa ≥ 0.5 → içeri

            float[] dist = SignedDistance(inside, w, h);   // + dışarı, - içeri (pixel)

            // Normalize: 0.5 = kenar; içeri > 0.5, dışarı < 0.5
            var outPx = new Color32[w * h];
            for (int i = 0; i < outPx.Length; i++)
            {
                float n = Mathf.Clamp01(0.5f - dist[i] / (2f * spread));
                byte  b = (byte)Mathf.RoundToInt(n * 255f);
                outPx[i] = new Color32(b, b, b, 255);
            }

            var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            outTex.SetPixels32(outPx);
            outTex.Apply();
            byte[] png = outTex.EncodeToPNG();
            DestroyImmediate(outTex);

            string srcPath = AssetDatabase.GetAssetPath(source);
            string dir     = string.IsNullOrEmpty(srcPath) ? "Assets" : Path.GetDirectoryName(srcPath);
            string name    = string.IsNullOrEmpty(srcPath) ? source.name : Path.GetFileNameWithoutExtension(srcPath);
            string outPath = Path.Combine(dir, name + "_SDF.png").Replace('\\', '/');

            File.WriteAllBytes(outPath, png);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);

            // SDF import ayarları: linear (sRGB kapalı) + bilinear + clamp + sıkıştırmasız → mesafe bozulmasın.
            if (AssetImporter.GetAtPath(outPath) is TextureImporter imp)
            {
                imp.textureType        = TextureImporterType.Default;
                imp.sRGBTexture        = false;
                imp.mipmapEnabled      = false;
                imp.wrapMode           = TextureWrapMode.Clamp;
                imp.filterMode         = FilterMode.Bilinear;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }

            Debug.Log($"SDF baked → {outPath}  (spread={spread}px). Materyalin 'SDF Texture' slotuna ata.");
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(outPath));
        }

        // ── 8SSEDT: iki nokta-grid, imzalı Öklid mesafe (pixel). + dışarı, - içeri. ──
        static float[] SignedDistance(bool[] inside, int w, int h)
        {
            var g1  = new Point[w * h];   // seeds = içeri  → her piksel için içeriye uzaklık
            var g2  = new Point[w * h];   // seeds = dışarı → her piksel için dışarıya uzaklık
            var zero = new Point { dx = 0, dy = 0 };
            var far  = new Point { dx = 9999, dy = 9999 };
            for (int i = 0; i < inside.Length; i++)
            {
                g1[i] = inside[i] ? zero : far;
                g2[i] = inside[i] ? far  : zero;
            }
            Propagate(g1, w, h);
            Propagate(g2, w, h);

            var dist = new float[w * h];
            for (int i = 0; i < dist.Length; i++)
                dist[i] = Mathf.Sqrt(g1[i].DistSq) - Mathf.Sqrt(g2[i].DistSq);   // dışarı +, içeri -
            return dist;
        }

        struct Point { public int dx, dy; public int DistSq => dx * dx + dy * dy; }

        static void Propagate(Point[] g, int w, int h)
        {
            Point Get(int x, int y) =>
                (x < 0 || y < 0 || x >= w || y >= h) ? new Point { dx = 9999, dy = 9999 } : g[y * w + x];

            void Compare(ref Point p, int x, int y, int ox, int oy)
            {
                var o = Get(x + ox, y + oy);
                o.dx += ox; o.dy += oy;
                if (o.DistSq < p.DistSq) p = o;
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var p = g[y * w + x];
                    Compare(ref p, x, y, -1, 0);
                    Compare(ref p, x, y, 0, -1);
                    Compare(ref p, x, y, -1, -1);
                    Compare(ref p, x, y, 1, -1);
                    g[y * w + x] = p;
                }
                for (int x = w - 1; x >= 0; x--)
                {
                    var p = g[y * w + x];
                    Compare(ref p, x, y, 1, 0);
                    g[y * w + x] = p;
                }
            }
            for (int y = h - 1; y >= 0; y--)
            {
                for (int x = w - 1; x >= 0; x--)
                {
                    var p = g[y * w + x];
                    Compare(ref p, x, y, 1, 0);
                    Compare(ref p, x, y, 0, 1);
                    Compare(ref p, x, y, -1, 1);
                    Compare(ref p, x, y, 1, 1);
                    g[y * w + x] = p;
                }
                for (int x = 0; x < w; x++)
                {
                    var p = g[y * w + x];
                    Compare(ref p, x, y, -1, 0);
                    g[y * w + x] = p;
                }
            }
        }
    }
}
