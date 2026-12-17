using System.Collections.Generic;
using System.IO;
using SustainabilityGame.XR;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SustainabilityGame.EditorTools
{
    /// <summary>
    /// Builds the smartwatch model (meshes, materials, screen texture, prefab) in Assets/Models/Smartwatch
    /// and puts an instance on the right hand of the XR rig (Right Controller / Mano).
    /// Style: the chunky, colourful kids' watch of the reference (red case, light-blue bezel, black fabric
    /// strap with white edges and velcro tab) with a smartwatch touch screen.
    ///
    /// Model frame: +Y out of the back of the wrist, +Z towards the fingers, +X towards the thumb (top of
    /// the screen); origin on the axis of the wrist. Sizes in metres.
    /// </summary>
    public static class CreaSmartwatch
    {
        const string Cartella = "Assets/Models/Smartwatch";

        // case (X = across the wrist / screen height, Z = along the forearm / screen width)
        const float HX = 0.0215f, HZ = 0.0185f, R = 0.0075f;
        const float Y0 = 0.0232f, Y1 = 0.0302f;           // bottom and top of the case
        // strap: super-ellipse around the wrist
        const float AX = 0.0272f, BY = 0.0228f, ESP = 2.6f, SPESS = 0.0026f, LARGH = 0.0115f;

        [MenuItem("Sustainability/Crea smartwatch")]
        public static void Crea()
        {
            Directory.CreateDirectory(Cartella);
            var mRosso = Materiale("Smartwatch_Cassa", new Color(0.86f, 0.12f, 0.10f), 0.55f);
            var mAzzurro = Materiale("Smartwatch_Lunetta", new Color(0.36f, 0.62f, 0.88f), 0.6f);
            var mVetro = Materiale("Smartwatch_Vetro", new Color(0.03f, 0.03f, 0.04f), 0.92f);
            var mTessuto = Materiale("Smartwatch_Cinturino", new Color(0.07f, 0.07f, 0.08f), 0.08f);
            var mBianco = Materiale("Smartwatch_Bordi", new Color(0.90f, 0.88f, 0.82f), 0.1f);
            var mMetallo = Materiale("Smartwatch_Pulsanti", new Color(0.72f, 0.73f, 0.76f), 0.8f, 0.9f);
            var mDisplay = MaterialeDisplay();

            var radice = new GameObject("Smartwatch");
            Parte(radice, "Cassa", Cassa(), mRosso);
            Parte(radice, "Lunetta", Lunetta(), mAzzurro);
            Parte(radice, "Vetro", Piano(HX - 0.0036f, HZ - 0.0036f, R - 0.0032f, Y1 + 0.0010f, false), mVetro);
            var display = Parte(radice, "Display", Piano(HX - 0.0052f, HZ - 0.0048f, R - 0.0045f, Y1 + 0.00115f, true), mDisplay);
            Parte(radice, "Cinturino", Cinturino(0f, 360f, 0f, -LARGH + 0.0022f, LARGH - 0.0022f), mTessuto);
            Parte(radice, "Cinturino_Bordi", Bordi(), mBianco);
            // velcro tab folded over the strap on the palm side, with its white end
            Parte(radice, "Linguetta", Cinturino(205f, 300f, SPESS * 0.9f, -LARGH * 0.92f, LARGH * 0.92f), mTessuto);
            Parte(radice, "Linguetta_Punta", Cinturino(300f, 318f, SPESS * 0.9f, -LARGH * 0.92f, LARGH * 0.92f), mBianco);
            Parte(radice, "Passante", Cinturino(258f, 266f, SPESS * 1.9f, -LARGH - 0.0008f, LARGH + 0.0008f), mAzzurro);
            // buttons on the elbow side (the right of the screen), like the reference smartwatch
            Parte(radice, "Pulsante_Corona", Cilindro(new Vector3(0.0035f, (Y0 + Y1) * 0.5f + 0.0004f, -HZ), 0.0021f, 0.0026f, 16), mMetallo);
            Parte(radice, "Pulsante", Cilindro(new Vector3(-0.0085f, (Y0 + Y1) * 0.5f + 0.0004f, -HZ), 0.0014f, 0.0018f, 12), mRosso);

            // screen content (text), container in millimetres: forward into the screen, up towards the thumb
            var schermo = new GameObject("Schermo").transform;
            schermo.SetParent(radice.transform, false);
            schermo.localPosition = new Vector3(0f, Y1 + 0.0026f, 0f);   // above the bezel: the SDF text needs a margin from the screen
            schermo.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.right);
            schermo.localScale = Vector3.one * 0.001f;
            float largo = (HZ - 0.0048f) * 2000f, alto = (HX - 0.0052f) * 2000f;   // mm
            var data = Testo(schermo, "Data", "MON 15 DEC", new Vector2(0f, alto * 0.30f), new Vector2(largo * 0.86f, alto * 0.16f), FontStyles.Bold);
            var ora = Testo(schermo, "Ora", "14:00", new Vector2(0f, -alto * 0.02f), new Vector2(largo * 0.92f, alto * 0.38f), FontStyles.Bold);
            var passi = Testo(schermo, "Passi", "0 steps", new Vector2(0f, -alto * 0.32f), new Vector2(largo * 0.70f, alto * 0.13f), FontStyles.Normal);

            var sw = radice.AddComponent<Smartwatch>();
            var so = new SerializedObject(sw);
            so.FindProperty("schermo").objectReferenceValue = schermo;
            so.FindProperty("display").objectReferenceValue = display.GetComponent<Renderer>();
            so.FindProperty("ora").objectReferenceValue = ora;
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("passi").objectReferenceValue = passi;
            so.ApplyModifiedPropertiesWithoutUndo();

            string percorso = Cartella + "/Smartwatch.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(radice, percorso);
            Object.DestroyImmediate(radice);
            MettiSullaMano(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[Smartwatch] creato " + percorso);
        }

        static void MettiSullaMano(GameObject prefab)
        {
            ManoVR destra = null;
            foreach (var m in Object.FindObjectsByType<ManoVR>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!m.sinistra) destra = m;
            if (destra == null) { Debug.LogWarning("[Smartwatch] mano destra non trovata nella scena"); return; }
            var vecchio = destra.transform.Find("Smartwatch");
            if (vecchio != null) Object.DestroyImmediate(vecchio.gameObject);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, destra.transform);
            inst.name = "Smartwatch";
            // placed on the wrist at play time (Smartwatch.Posiziona); this is only for the editor view
            inst.transform.localPosition = new Vector3(0.03f, -0.046f, -0.135f);
            inst.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.423f, 0.906f), Vector3.right);
            EditorSceneManager.MarkSceneDirty(destra.gameObject.scene);
        }

        // ------------------------------------------------------------------ materials

        static Material Materiale(string nome, Color colore, float lucido, float metallo = 0f)
        {
            string p = $"{Cartella}/{nome}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", colore);
            m.SetFloat("_Smoothness", lucido);
            m.SetFloat("_Metallic", metallo);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material MaterialeDisplay()
        {
            // pastel conic gradient, like the reference smartwatch face
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGB24, false);
            var px = new Color[N * N];
            var centro = new Vector2(0.42f, 0.38f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var d = new Vector2((x + 0.5f) / N, (y + 0.5f) / N) - centro;
                    float h = Mathf.Repeat(Mathf.Atan2(d.y, d.x) / (2f * Mathf.PI) + 0.62f, 1f);
                    var c = Color.HSVToRGB(h, 0.42f, 0.98f);
                    float v = Mathf.Clamp01(d.magnitude * 2.2f);
                    px[y * N + x] = Color.Lerp(new Color(0.97f, 0.95f, 0.93f), c, Mathf.SmoothStep(0.15f, 1f, v));
                }
            tex.SetPixels(px); tex.Apply();
            string pTex = Cartella + "/Smartwatch_Display.png";
            File.WriteAllBytes(pTex, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(pTex);
            var imp = (TextureImporter)AssetImporter.GetAtPath(pTex);
            imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = true; imp.SaveAndReimport();

            string p = Cartella + "/Smartwatch_Display.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, p); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(pTex));
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        static TMP_Text Testo(Transform schermo, string nome, string testo, Vector2 pos, Vector2 dim, FontStyles stile)
        {
            var go = new GameObject(nome, typeof(RectTransform));
            go.transform.SetParent(schermo, false);
            var t = go.AddComponent<TextMeshPro>();
            if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = dim; rt.anchoredPosition = pos; rt.localPosition = new Vector3(pos.x, pos.y, 0f);
            t.text = testo;
            t.fontStyle = stile;
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true; t.fontSizeMin = 1f; t.fontSizeMax = 200f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.margin = Vector4.zero;
            t.color = new Color(0.10f, 0.10f, 0.16f);
            t.characterSpacing = nome == "Ora" ? -4f : 0f;
            return t;
        }

        // ------------------------------------------------------------------ meshes

        static GameObject Parte(GameObject radice, string nome, Mesh mesh, Material mat)
        {
            mesh.name = "Smartwatch_" + nome;
            string p = $"{Cartella}/Mesh_{nome}.asset";
            var vecchia = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (vecchia != null) { EditorUtility.CopySerialized(mesh, vecchia); mesh = vecchia; }
            else AssetDatabase.CreateAsset(mesh, p);
            var go = new GameObject(nome);
            go.transform.SetParent(radice.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        class Costruttore
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();
            public int Punto(Vector3 p, Vector2 u = default) { v.Add(p); uv.Add(u); return v.Count - 1; }
            /// <summary>Triangle wound so that its normal follows <paramref name="verso"/>.</summary>
            public void Tri(int a, int b, int c, Vector3 verso)
            {
                var n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (Vector3.Dot(n, verso) >= 0f) { t.Add(a); t.Add(b); t.Add(c); }
                else { t.Add(a); t.Add(c); t.Add(b); }
            }
            public void Quad(int a, int b, int c, int d, Vector3 verso) { Tri(a, b, c, verso); Tri(a, c, d, verso); }
            public Mesh Mesh()
            {
                var m = new Mesh();
                m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateNormals(); m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>Rounded rectangle in the XZ plane, same point count for any size.</summary>
        static Vector3[] Rettangolo(float hx, float hz, float r, float y, int seg = 7)
        {
            r = Mathf.Clamp(r, 0.0005f, Mathf.Min(hx, hz));
            var p = new List<Vector3>();
            var centri = new[] { new Vector2(hx - r, hz - r), new Vector2(-hx + r, hz - r), new Vector2(-hx + r, -hz + r), new Vector2(hx - r, -hz + r) };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = (c * 90f + 90f * i / seg) * Mathf.Deg2Rad;
                    p.Add(new Vector3(centri[c].x + Mathf.Cos(a) * r, y, centri[c].y + Mathf.Sin(a) * r));
                }
            return p.ToArray();
        }

        /// <summary>Side wall between two rings (smooth around, hard at the ring edges).</summary>
        static void Parete(Costruttore b, Vector3[] giu, Vector3[] su, bool versoFuori)
        {
            int n = giu.Length, i0 = b.v.Count;
            for (int i = 0; i < n; i++) { b.Punto(giu[i]); b.Punto(su[i]); }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                var fuori = new Vector3(giu[i].x + giu[j].x, 0f, giu[i].z + giu[j].z);
                b.Quad(i0 + 2 * i, i0 + 2 * j, i0 + 2 * j + 1, i0 + 2 * i + 1, versoFuori ? fuori : -fuori);
            }
        }

        static void Tappo(Costruttore b, Vector3[] anello, Vector3 verso, bool uvSchermo = false)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var p in anello) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); }
            // screen UVs: u along the text (towards the elbow, -Z), v up the text (towards the thumb, +X)
            Vector2 U(Vector3 p) => uvSchermo ? new Vector2(Mathf.InverseLerp(maxZ, minZ, p.z), Mathf.InverseLerp(minX, maxX, p.x)) : Vector2.zero;
            var cen = Vector3.zero; foreach (var p in anello) cen += p; cen /= anello.Length;
            int c = b.Punto(cen, U(cen)), i0 = b.v.Count;
            foreach (var p in anello) b.Punto(p, U(p));
            for (int i = 0; i < anello.Length; i++) b.Tri(c, i0 + i, i0 + (i + 1) % anello.Length, verso);
        }

        static void Corona(Costruttore b, Vector3[] fuori, Vector3[] dentro, Vector3 verso)
        {
            int n = fuori.Length, i0 = b.v.Count;
            for (int i = 0; i < n; i++) { b.Punto(fuori[i]); b.Punto(dentro[i]); }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                b.Quad(i0 + 2 * i, i0 + 2 * j, i0 + 2 * j + 1, i0 + 2 * i + 1, verso);
            }
        }

        static Mesh Cassa()
        {
            var b = new Costruttore();
            var a0 = Rettangolo(HX - 0.0018f, HZ - 0.0018f, R - 0.0018f, Y0 - 0.0012f);
            var a1 = Rettangolo(HX, HZ, R, Y0 + 0.0012f);
            var a2 = Rettangolo(HX, HZ, R, Y1 - 0.0006f);
            var a3 = Rettangolo(HX - 0.0006f, HZ - 0.0006f, R - 0.0006f, Y1);
            Parete(b, a0, a1, true); Parete(b, a1, a2, true); Parete(b, a2, a3, true);
            Tappo(b, a0, Vector3.down);
            Tappo(b, a3, Vector3.up);
            return b.Mesh();
        }

        static Mesh Lunetta()
        {
            var b = new Costruttore();
            var f0 = Rettangolo(HX - 0.0006f, HZ - 0.0006f, R - 0.0006f, Y1 - 0.0001f);
            var f1 = Rettangolo(HX - 0.0010f, HZ - 0.0010f, R - 0.0010f, Y1 + 0.0013f);
            var d1 = Rettangolo(HX - 0.0034f, HZ - 0.0034f, R - 0.0030f, Y1 + 0.0013f);
            var d0 = Rettangolo(HX - 0.0036f, HZ - 0.0036f, R - 0.0032f, Y1 + 0.0009f);
            Parete(b, f0, f1, true);
            Corona(b, f1, d1, Vector3.up);
            Parete(b, d0, d1, false);
            return b.Mesh();
        }

        static Mesh Piano(float hx, float hz, float r, float y, bool uvSchermo)
        {
            var b = new Costruttore();
            Tappo(b, Rettangolo(hx, hz, r, y), Vector3.up, uvSchermo);
            return b.Mesh();
        }

        static Vector3 Ellisse(float gradi, float allarga)
        {
            float a = gradi * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a), e = 2f / ESP;
            return new Vector3(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e) * (AX + allarga), Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e) * (BY + allarga), 0f);
        }

        /// <summary>A band around the wrist from angle a0 to a1 (degrees, 90 = under the case),
        /// <paramref name="sopra"/> metres outside the strap, between z0 and z1.</summary>
        static Mesh Cinturino(float a0, float a1, float sopra, float z0, float z1)
        {
            var b = new Costruttore();
            int n = Mathf.Max(2, Mathf.CeilToInt((a1 - a0) / 6f));
            bool chiuso = Mathf.Approximately(a1 - a0, 360f);
            int punti = chiuso ? n : n + 1;
            var dentro = new List<Vector3>(); var fuori = new List<Vector3>();
            for (int i = 0; i < punti; i++)
            {
                float g = Mathf.Lerp(a0, a1, (float)i / n);
                dentro.Add(Ellisse(g, sopra)); fuori.Add(Ellisse(g, sopra + SPESS));
            }
            int seg = chiuso ? n : n;
            // four faces, each with its own vertices (hard edges)
            void Faccia(List<Vector3> A, float za, List<Vector3> B, float zb, System.Func<int, Vector3> verso)
            {
                int i0 = b.v.Count;
                for (int i = 0; i < punti; i++) { b.Punto(new Vector3(A[i].x, A[i].y, za)); b.Punto(new Vector3(B[i].x, B[i].y, zb)); }
                for (int i = 0; i < seg; i++)
                {
                    int j = (i + 1) % punti;
                    b.Quad(i0 + 2 * i, i0 + 2 * j, i0 + 2 * j + 1, i0 + 2 * i + 1, verso(i));
                }
            }
            Vector3 Normale(int i) { var p = fuori[i]; return new Vector3(p.x / (AX * AX), p.y / (BY * BY), 0f); }
            Faccia(fuori, z0, fuori, z1, i => Normale(i));
            Faccia(dentro, z0, dentro, z1, i => -Normale(i));
            Faccia(dentro, z1, fuori, z1, i => Vector3.forward);
            Faccia(dentro, z0, fuori, z0, i => Vector3.back);
            if (!chiuso)
            {
                // end caps
                foreach (int k in new[] { 0, punti - 1 })
                {
                    int i0 = b.v.Count;
                    b.Punto(new Vector3(dentro[k].x, dentro[k].y, z0)); b.Punto(new Vector3(fuori[k].x, fuori[k].y, z0));
                    b.Punto(new Vector3(fuori[k].x, fuori[k].y, z1)); b.Punto(new Vector3(dentro[k].x, dentro[k].y, z1));
                    var tang = k == 0 ? dentro[0] - dentro[1] : dentro[k] - dentro[k - 1];
                    b.Quad(i0, i0 + 1, i0 + 2, i0 + 3, tang);
                }
            }
            return b.Mesh();
        }

        /// <summary>White edge stripes of the fabric strap.</summary>
        static Mesh Bordi()
        {
            var a = Cinturino(0f, 360f, 0f, -LARGH, -LARGH + 0.0022f);
            var c = Cinturino(0f, 360f, 0f, LARGH - 0.0022f, LARGH);
            var m = new Mesh();
            m.CombineMeshes(new[] { new CombineInstance { mesh = a, transform = Matrix4x4.identity }, new CombineInstance { mesh = c, transform = Matrix4x4.identity } });
            Object.DestroyImmediate(a); Object.DestroyImmediate(c);
            return m;
        }

        /// <summary>A short cylinder sticking out of the case along -Z (elbow side).</summary>
        static Mesh Cilindro(Vector3 base_, float raggio, float lungo, int seg)
        {
            var b = new Costruttore();
            var giu = new Vector3[seg]; var su = new Vector3[seg];
            for (int i = 0; i < seg; i++)
            {
                float a = 2f * Mathf.PI * i / seg;
                var o = new Vector3(Mathf.Cos(a) * raggio, Mathf.Sin(a) * raggio, 0f);
                giu[i] = base_ + o + new Vector3(0f, 0f, 0.0015f);
                su[i] = base_ + o + new Vector3(0f, 0f, -lungo);
            }
            int i0 = b.v.Count;
            for (int i = 0; i < seg; i++) { b.Punto(giu[i]); b.Punto(su[i]); }
            for (int i = 0; i < seg; i++)
            {
                int j = (i + 1) % seg;
                var fuori = (giu[i] + giu[j]) * 0.5f - base_; fuori.z = 0f;
                b.Quad(i0 + 2 * i, i0 + 2 * j, i0 + 2 * j + 1, i0 + 2 * i + 1, fuori);
            }
            var cen = base_ + new Vector3(0f, 0f, -lungo);
            int c = b.Punto(cen), k0 = b.v.Count;
            foreach (var p in su) b.Punto(p);
            for (int i = 0; i < seg; i++) b.Tri(c, k0 + i, k0 + (i + 1) % seg, Vector3.back);
            return b.Mesh();
        }
    }
}
