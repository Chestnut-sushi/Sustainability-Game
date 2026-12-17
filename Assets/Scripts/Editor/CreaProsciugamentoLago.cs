using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SustainabilityGame.Acqua;

namespace SustainabilityGame.EditorTools
{
    /// <summary>
    /// Prepares the half-full lake for <see cref="ProsciugamentoLago"/>:
    ///  - splits the water and the lily pads of Parco_Statico_Stagno_V2 into their own child object
    ///    (Stagno_V2_Acqua), so they can sink, and gives the lake a mesh without them;
    ///  - gives the empty lake (Parco_Statico_Stagno_V3) its collider and hides it;
    ///  - adds the Prosciugamento_Lago object to the scene.
    /// Run it again after re-exporting the park.
    /// </summary>
    public static class CreaProsciugamentoLago
    {
        const string Fbx = "Assets/Models/Parco/Parco_ottimizzato.fbx";
        const string Cartella = "Assets/Models/Parco/Lago";
        static readonly string[] Acqua = { "ST_Acqua", "ST_Ninfea" };
        static readonly string[] NonSolidiV3 = { "ST_Canna_Secca" };

        [MenuItem("Sustainability/Prepara prosciugamento lago")]
        public static void Prepara()
        {
            var radice = GameObject.Find("Parco_ottimizzato");
            if (radice == null) { Debug.LogError("Parco_ottimizzato non trovato nella scena"); return; }
            var v2 = radice.transform.Find("Parco_Statico_Stagno_V2");
            var v3 = radice.transform.Find("Parco_Statico_Stagno_V3");
            if (v2 == null || v3 == null) { Debug.LogError("Stagno_V2 o Stagno_V3 mancante: riesporta il parco con Parco_Lago_Vuoto"); return; }

            var meshFbx = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Mesh>().ToDictionary(m => m.name);
            var src2 = meshFbx["Parco_Statico_Stagno_V2"];
            var src3 = meshFbx["Parco_Statico_Stagno_V3"];
            var mat2 = v2.GetComponent<MeshRenderer>().sharedMaterials;
            var mat3 = v3.GetComponent<MeshRenderer>().sharedMaterials;
            if (!AssetDatabase.IsValidFolder(Cartella)) AssetDatabase.CreateFolder("Assets/Models/Parco", "Lago");

            // water + lily pads, one submesh each
            var iAcqua = Acqua.Select(n => System.Array.FindIndex(mat2, m => m != null && m.name == n)).ToArray();
            var acqua = Estrai(src2, iAcqua, "Stagno_V2_Acqua");
            Salva(acqua, Cartella + "/Stagno_V2_Acqua.asset");

            // the lake without them (same submeshes, so the materials stay in place)
            var asciutto = Object.Instantiate(src2);
            asciutto.name = "Stagno_V2_Senza_Acqua";
            foreach (int i in iAcqua) asciutto.SetTriangles(new int[0], i);
            asciutto.RecalculateBounds();
            Salva(asciutto, Cartella + "/Stagno_V2_Senza_Acqua.asset");

            // collider of the empty lake: everything solid, as one submesh
            var solidi = Enumerable.Range(0, src3.subMeshCount).Where(i => !NonSolidiV3.Contains(mat3[i].name)).ToArray();
            var col3 = Estrai(src3, solidi, "Stagno_V3_Collider", unSolo: true);
            Salva(col3, "Assets/Models/Parco/Collider/Stagno_V3_Collider.asset");

            asciutto = AssetDatabase.LoadAssetAtPath<Mesh>(Cartella + "/Stagno_V2_Senza_Acqua.asset");
            acqua = AssetDatabase.LoadAssetAtPath<Mesh>(Cartella + "/Stagno_V2_Acqua.asset");
            col3 = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Parco/Collider/Stagno_V3_Collider.asset");

            Undo.RecordObject(v2.GetComponent<MeshFilter>(), "Prosciugamento lago");
            v2.GetComponent<MeshFilter>().sharedMesh = asciutto;

            var tAcqua = v2.Find("Stagno_V2_Acqua");
            if (tAcqua == null)
            {
                tAcqua = new GameObject("Stagno_V2_Acqua").transform;
                Undo.RegisterCreatedObjectUndo(tAcqua.gameObject, "Prosciugamento lago");
                tAcqua.SetParent(v2, false);
            }
            tAcqua.localPosition = Vector3.zero; tAcqua.localRotation = Quaternion.identity; tAcqua.localScale = Vector3.one;
            GameObjectUtility.SetStaticEditorFlags(tAcqua.gameObject, 0);   // it moves
            var mf = tAcqua.GetComponent<MeshFilter>(); if (mf == null) mf = tAcqua.gameObject.AddComponent<MeshFilter>();
            var mr = tAcqua.GetComponent<MeshRenderer>(); if (mr == null) mr = tAcqua.gameObject.AddComponent<MeshRenderer>();
            mf.sharedMesh = acqua;
            mr.sharedMaterials = iAcqua.Select(i => mat2[i]).ToArray();

            var mc = v3.GetComponent<MeshCollider>(); if (mc == null) mc = Undo.AddComponent<MeshCollider>(v3.gameObject);
            mc.sharedMesh = col3;
            Undo.RecordObject(v3.gameObject, "Prosciugamento lago");
            v3.gameObject.SetActive(false);

            var go = GameObject.Find("Prosciugamento_Lago");
            if (go == null)
            {
                go = new GameObject("Prosciugamento_Lago");
                Undo.RegisterCreatedObjectUndo(go, "Prosciugamento lago");
            }
            var p = go.GetComponent<ProsciugamentoLago>(); if (p == null) p = go.AddComponent<ProsciugamentoLago>();
            p.lagoSemipieno = v2.gameObject;
            p.acqua = tAcqua;
            p.lagoVuoto = v3.gameObject;
            EditorUtility.SetDirty(p);
            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log($"[Lago] Prosciugamento pronto: acqua {acqua.vertexCount} vertici, collider V3 {col3.vertexCount} vertici");
        }

        /// <summary>Copies the given submeshes into a compact mesh (only the vertices they use).</summary>
        static Mesh Estrai(Mesh src, int[] submesh, string nome, bool unSolo = false)
        {
            var v = src.vertices; var n = src.normals; var uv = src.uv; var c = src.colors;
            var mappa = new Dictionary<int, int>();
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>(); var nc = new List<Color>();
            var tris = new List<List<int>>();
            foreach (int s in submesh)
            {
                var lista = new List<int>();
                foreach (int i in src.GetTriangles(s))
                {
                    if (!mappa.TryGetValue(i, out int j))
                    {
                        j = nv.Count; mappa[i] = j; nv.Add(v[i]);
                        if (n.Length > 0) nn.Add(n[i]);
                        if (uv.Length > 0) nuv.Add(uv[i]);
                        if (c.Length > 0) nc.Add(c[i]);
                    }
                    lista.Add(j);
                }
                tris.Add(lista);
            }
            var m = new Mesh { name = nome };
            if (nv.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(nv);
            if (nn.Count > 0) m.SetNormals(nn);
            if (nuv.Count > 0) m.SetUVs(0, nuv);
            if (nc.Count > 0) m.SetColors(nc);
            if (unSolo) m.SetTriangles(tris.SelectMany(t => t).ToList(), 0);
            else { m.subMeshCount = tris.Count; for (int s = 0; s < tris.Count; s++) m.SetTriangles(tris[s], s); }
            m.RecalculateBounds();
            return m;
        }

        static void Salva(Mesh m, string percorso)
        {
            var vecchio = AssetDatabase.LoadAssetAtPath<Mesh>(percorso);
            if (vecchio != null) { EditorUtility.CopySerialized(m, vecchio); EditorUtility.SetDirty(vecchio); }
            else AssetDatabase.CreateAsset(m, percorso);
            AssetDatabase.SaveAssets();
        }
    }
}
