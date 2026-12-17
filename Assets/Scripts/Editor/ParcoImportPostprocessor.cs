using SustainabilityGame.Rifiuti;
using SustainabilityGame.Verde;
using UnityEditor;
using UnityEngine;

namespace SustainabilityGame.EditorTools
{
    /// <summary>Turns the Blender custom properties of the park FBX into gameplay components,
    /// so they survive every re-export:
    ///  - "categoria"         -> Rifiuto (+ trigger box collider)
    ///  - "categoria_bidone"  -> Contenitore with that category (+ solid box collider); the Italian
    ///                          label letters are replaced by an English TextMeshPro
    ///  - "trigger_rifiuti"   -> the bin's mouth, linked as Contenitore.bocca
    ///  - name contains "Cestino" -> ordinary bin (Contenitore Generico)
    ///  - tipo "innaffiatoio" -> Annaffiatoio (spout found from the mesh)
    ///  - Alberello_XX        -> Alberello (albero_adulto, Slot_Albero child)
    ///  - collider_centro / collider_dim -> solid box collider (e.g. Chiosco_Panini)
    ///  - testo_unity / dimensione / colore -> editable TextMeshPro child (sign texts)
    ///  - Carretto_HotDog     -> solid box collider (archived in Blender)
    ///  - Fontanella_XX       -> the spout pipe, modelled inside out, is turned the right way out, and the
    ///                           dark disc closing it faces down (in the model both face the wrong way)
    ///  - litter, watering cans and saplings -> smoothed normals baked in UV3 (selection outline, ContornoInteragibile)
    ///  - litter: how it is held (shopping bag by the handles, banana peel by the stem with drooping
    ///    flaps) and its materials drawn on both sides</summary>
    public class ParcoImportPostprocessor : AssetPostprocessor
    {
        const string Cartella = "Assets/Models/Parco/";
        const uint Versione = 22;   // bump to force a re-import when this logic changes

        public override uint GetVersion() => Versione;

        bool DelParco => assetPath.Replace('\\', '/').StartsWith(Cartella);

        void OnPostprocessGameObjectWithUserProperties(GameObject go, string[] nomi, object[] valori)
        {
            if (!DelParco) return;
            for (int i = 0; i < nomi.Length; i++)
            {
                string nome = nomi[i];
                string valore = valori[i] as string ?? valori[i]?.ToString();
                if (nome == "categoria")
                {
                    var r = Prendi<Rifiuto>(go);
                    r.categoria = CategoriaRifiutoUtil.DaTesto(valore);
                }
                else if (nome == "tipo" && go.name.StartsWith("Rifiuto_"))
                {
                    var r = Prendi<Rifiuto>(go);
                    r.tipo = valore;
                }
                else if (nome == "categoria_bidone")
                {
                    var c = Prendi<Contenitore>(go);
                    c.categoria = CategoriaRifiutoUtil.DaTesto(valore);
                }
                else if (nome == "tipo" && valore == "innaffiatoio")
                {
                    Prendi<Annaffiatoio>(go);
                }
                else if ((nome == "collider_centro" || nome == "collider_dim") && TryVettore(valore, out Vector3 v))
                {
                    // explicit solid box from Blender (mesh space; the FBX import flips X)
                    var box = Prendi<BoxCollider>(go);
                    if (nome == "collider_centro") box.center = new Vector3(-v.x, v.y, v.z);
                    else box.size = v;
                }
                else if (nome == "testo_unity" || nome == "dimensione" || nome == "colore" || nome == "allineamento")
                {
                    var tc = Prendi<SustainabilityGame.Interazione.TestoCartello>(go);
                    var ci = System.Globalization.CultureInfo.InvariantCulture;
                    if (nome == "testo_unity") tc.testo = valore;
                    else if (nome == "dimensione" && float.TryParse(valore, System.Globalization.NumberStyles.Float, ci, out float d)) tc.dimensione = d;
                    else if (nome == "colore" && TryVettore(valore, out Vector3 col)) tc.colore = new Color(col.x, col.y, col.z);
                    else if (nome == "allineamento") tc.allineamento = valore;
                }
                else if (go.name.StartsWith("Alberello_") && (nome == "tipo" || nome == "albero_adulto" || nome == "raggio_chioma_adulta"))
                {
                    var a = Prendi<Alberello>(go);
                    if (nome == "albero_adulto") a.alberoAdulto = valore;
                    else if (nome == "raggio_chioma_adulta" &&
                             float.TryParse(valore, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float r))
                        a.raggioChiomaAdulta = r;
                }
            }
        }

        void OnPostprocessModel(GameObject radice)
        {
            if (!DelParco) return;
            foreach (var t in radice.GetComponentsInChildren<Transform>(true))
            {
                var go = t.gameObject;

                var rifiuto = go.GetComponent<Rifiuto>();
                if (rifiuto != null)
                {
                    AggiungiBox(go, 0.06f);          // solid: it is a physics object once picked up
                    RendiAfferrabile(go);
                    var mfR = go.GetComponent<MeshFilter>();
                    if (mfR != null && mfR.sharedMesh != null)
                    {
                        CuociNormaliLisce(mfR.sharedMesh);   // for the outline
                        ConfiguraInMano(rifiuto, mfR.sharedMesh);
                    }
                    DueFacce(go.GetComponent<Renderer>());
                    continue;
                }

                if (go.name.Contains("Cestino") && !go.name.StartsWith("Base_") && go.GetComponent<MeshFilter>() != null && go.GetComponent<Contenitore>() == null)
                {
                    var c = go.AddComponent<Contenitore>();
                    c.categoria = CategoriaRifiuto.Generico;
                }

                var contenitore = go.GetComponent<Contenitore>();
                if (contenitore != null)
                {
                    AggiungiBox(go, 0.1f);
                    foreach (Transform figlio in t)
                        if (figlio.name.EndsWith("_Bocca")) contenitore.bocca = figlio;
                    EtichettaInglese(go, contenitore.categoria);
                    continue;
                }

                var annaffiatoio = go.GetComponent<Annaffiatoio>();
                if (annaffiatoio != null)
                {
                    TrovaBeccuccio(go, annaffiatoio);
                    AggiungiBox(go, 0.1f);
                    RendiAfferrabile(go);
                    var mfA = go.GetComponent<MeshFilter>();
                    if (mfA != null && mfA.sharedMesh != null) CuociNormaliLisce(mfA.sharedMesh);   // for the outline
                    continue;
                }

                var alberello = go.GetComponent<Alberello>();
                if (alberello != null)
                {
                    foreach (Transform figlio in t)
                        if (figlio.name.StartsWith("Slot_Albero")) alberello.puntoCrescita = figlio;
                    var mfS = go.GetComponent<MeshFilter>();
                    if (mfS != null && mfS.sharedMesh != null) CuociNormaliLisce(mfS.sharedMesh);   // for the outline
                    continue;
                }

                if (go.name == "Carretto_HotDog" && go.GetComponent<BoxCollider>() == null) AggiungiBox(go, 0.1f);

                if (go.name.StartsWith("Fontanella")) GiraAperturaBeccuccio(go);
            }

            // sign texts: replace the data component with an editable TextMeshPro
            foreach (var tc in radice.GetComponentsInChildren<SustainabilityGame.Interazione.TestoCartello>(true))
            {
                var testoGo = new GameObject("Testo");
                testoGo.transform.SetParent(tc.transform, false);
                // Blender text faces its local +Z; TextMeshPro faces -Z, so turn it round
                testoGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var tmp = testoGo.AddComponent<TMPro.TextMeshPro>();
                tmp.text = tc.testo;
                tmp.fontSize = tc.dimensione * ScalaTesto;
                tmp.color = tc.colore;
                tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                tmp.alignment = tc.allineamento == "left" ? TMPro.TextAlignmentOptions.MidlineLeft
                              : tc.allineamento == "right" ? TMPro.TextAlignmentOptions.MidlineRight
                              : TMPro.TextAlignmentOptions.Midline;
                var rt = testoGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(0.8f, 0.25f);
                if (TMPro.TMP_Settings.defaultFontAsset != null) tmp.font = TMPro.TMP_Settings.defaultFontAsset;
                Object.DestroyImmediate(tc);
            }

            GruppiLod(radice);
        }

        /// <summary>The flower meadow comes in 12 m blocks, each an empty with "_LOD0" / "_LOD1" children.
        /// Unity's own LOD detection makes a single LODGroup on the model root out of all of them, so the
        /// whole meadow would switch at once: one LODGroup per block instead.</summary>
        static void GruppiLod(GameObject radice)
        {
            var radiceLod = radice.GetComponent<LODGroup>();
            if (radiceLod != null) Object.DestroyImmediate(radiceLod);
            foreach (var t in radice.GetComponentsInChildren<Transform>(true))
            {
                var lod0 = t.Find(t.name + "_LOD0");
                var lod1 = t.Find(t.name + "_LOD1");
                if (lod0 == null || lod1 == null) continue;
                var r0 = lod0.GetComponent<Renderer>();
                var r1 = lod1.GetComponent<Renderer>();
                if (r0 == null || r1 == null) continue;
                var g = t.GetComponent<LODGroup>();
                if (g == null) g = t.gameObject.AddComponent<LODGroup>();
                g.SetLODs(new[]
                {
                    new LOD(0.12f, new[] { r0 }),    // full flowers up close
                    new LOD(0.015f, new[] { r1 }),   // light version further away, then culled
                });
                g.RecalculateBounds();
            }
        }

        /// <summary>Litter materials are drawn on both sides: the models are made to be seen from above,
        /// lying on the ground, and in the hand their underside would be missing (a shopping bag reduced
        /// to its handles, a crisp packet to its logo).</summary>
        static void DueFacce(Renderer r)
        {
            if (r == null) return;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || !m.HasProperty("_Cull")) continue;
                m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                m.doubleSidedGI = true;
            }
        }

        /// <summary>How a piece of litter is held (see Rifiuto.ModoInMano), from its type:
        ///  - shopping bag ("Sacchetto"): hangs from its handles;
        ///  - banana peel: hangs from its stem, with a copy of the mesh whose flaps bend down;
        ///  - anything else: held as it was picked up.</summary>
        void ConfiguraInMano(Rifiuto r, Mesh mesh)
        {
            var v = mesh.vertices;
            if (v.Length == 0) return;
            if (r.tipo == "Sacchetto")
            {
                r.modoInMano = Rifiuto.ModoInMano.Appeso;
                r.puntoPresa = PuntoManici(v, mesh.bounds);
            }
            else if (r.tipo == "Buccia di banana")
            {
                r.modoInMano = Rifiuto.ModoInMano.Floscio;
                var floscia = BucciaFloscia(mesh, v, out Vector3 gambo);
                r.puntoPresa = gambo;
                if (floscia != null)
                {
                    context.AddObjectToAsset(floscia.name, floscia);
                    r.meshInMano = floscia;
                }
            }
            else r.modoInMano = Rifiuto.ModoInMano.Normale;
        }

        /// <summary>The handles are at one end of the bag along its longest side (mesh X or Y): the end
        /// whose last 3 cm are narrowest. Returns the tip of the handles, a little inside.</summary>
        static Vector3 PuntoManici(Vector3[] v, Bounds b)
        {
            int asse = b.size.x >= b.size.y ? 0 : 1, altro = 1 - asse;
            float Larghezza(bool alto)
            {
                float lim = alto ? b.max[asse] - 0.03f : b.min[asse] + 0.03f;
                float mn = float.MaxValue, mx = float.MinValue;
                foreach (var p in v)
                    if (alto ? p[asse] >= lim : p[asse] <= lim) { mn = Mathf.Min(mn, p[altro]); mx = Mathf.Max(mx, p[altro]); }
                return mx > mn ? mx - mn : 0f;
            }
            bool alto = Larghezza(true) <= Larghezza(false);
            float estremo = alto ? b.max[asse] - 0.01f : b.min[asse] + 0.01f;
            // centre of the handles near their tip
            Vector3 somma = Vector3.zero; int n = 0;
            foreach (var p in v)
                if (alto ? p[asse] >= estremo - 0.03f : p[asse] <= estremo + 0.03f) { somma += p; n++; }
            Vector3 punto = n > 0 ? somma / n : b.center;
            punto[asse] = estremo;
            return punto;
        }

        /// <summary>A copy of the banana peel with its flaps bent down around the stem, as when it is
        /// held up by the stem. The stem is where the mesh is highest (mesh Z is up); each vertex
        /// beyond the stem is moved along an arc that bends it down by up to about 95 degrees.</summary>
        static Mesh BucciaFloscia(Mesh mesh, Vector3[] v, out Vector3 gambo)
        {
            float zMax = float.MinValue;
            foreach (var p in v) zMax = Mathf.Max(zMax, p.z);
            Vector2 centro = Vector2.zero; int n = 0;
            foreach (var p in v) if (p.z >= zMax - 0.015f) { centro += new Vector2(p.x, p.y); n++; }
            centro /= Mathf.Max(1, n);
            gambo = new Vector3(centro.x, centro.y, zMax);

            float rMax = 0f;
            foreach (var p in v) rMax = Mathf.Max(rMax, Vector2.Distance(centro, new Vector2(p.x, p.y)));
            float r0 = rMax * 0.18f;                         // the stem and the base of the flaps stay put
            const float angoloMassimo = 1.65f;               // ~95 degrees at the tips
            float raggioCurva = Mathf.Max(0.001f, (rMax - r0) / angoloMassimo);

            var nuovi = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = v[i];
                Vector2 d = new Vector2(p.x, p.y) - centro;
                float r = d.magnitude;
                if (r <= r0 || r < 1e-5f) { nuovi[i] = p; continue; }
                float a = (r - r0) / raggioCurva;
                float rh = r0 + raggioCurva * Mathf.Sin(a);
                float dz = raggioCurva * (1f - Mathf.Cos(a));
                Vector2 dir = d / r;
                nuovi[i] = new Vector3(centro.x + dir.x * rh, centro.y + dir.y * rh, p.z - dz);
            }
            var copia = Object.Instantiate(mesh);
            copia.name = mesh.name + "_InMano";
            copia.vertices = nuovi;
            copia.RecalculateNormals();
            copia.RecalculateBounds();
            return copia;
        }

        /// <summary>The drinking fountain's spout ends in a dark disc that closes the pipe. In the model the
        /// disc faces up, so from above it shows through the pipe wherever the player stands and the spout
        /// seems to turn towards them. Here the disc is turned to face down, like the opening of a real tap.
        /// The disc is found as the up-facing triangles (not brass) just under the lowest brass ring.</summary>
        static void GiraAperturaBeccuccio(GameObject go)
        {
            var mf = go.GetComponent<MeshFilter>();
            var mr = go.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return;
            var mesh = mf.sharedMesh;
            var materiali = mr.sharedMaterials;
            int ottone = -1;
            for (int i = 0; i < materiali.Length && i < mesh.subMeshCount; i++)
                if (materiali[i] != null && materiali[i].name.Contains("Ottone")) ottone = i;
            if (ottone < 0) { Debug.LogWarning($"[Import] {go.name}: ottone del rubinetto non trovato"); return; }

            var v = mesh.vertices;
            var triOttone = mesh.GetTriangles(ottone);
            int tubo = GiraTuboRovesciato(mesh, v, triOttone, ottone);
            float minimo = float.MaxValue;
            foreach (int i in triOttone) minimo = Mathf.Min(minimo, v[i].z);   // mesh +Z is up (Blender)
            Vector2 centro = Vector2.zero; int n = 0;
            foreach (int i in triOttone) if (v[i].z <= minimo + 0.01f) { centro += new Vector2(v[i].x, v[i].y); n++; }
            if (n == 0) return;
            centro /= n;
            float raggio = 0.01f;
            foreach (int i in triOttone)
                if (v[i].z <= minimo + 0.01f) raggio = Mathf.Max(raggio, Vector2.Distance(centro, new Vector2(v[i].x, v[i].y)));

            var normali = mesh.normals;
            var girati = new System.Collections.Generic.HashSet<int>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (s == ottone) continue;
                var tri = mesh.GetTriangles(s);
                bool cambiato = false;
                for (int t = 0; t + 2 < tri.Length; t += 3)
                {
                    Vector3 a = v[tri[t]], b = v[tri[t + 1]], c = v[tri[t + 2]];
                    Vector3 ce = (a + b + c) / 3f;
                    if (Vector3.Cross(b - a, c - a).normalized.z < 0.9f) continue;          // only up-facing
                    if (Vector2.Distance(new Vector2(ce.x, ce.y), centro) > raggio * 1.5f) continue;
                    if (ce.z < minimo - 0.04f || ce.z > minimo + 0.01f) continue;
                    (tri[t + 1], tri[t + 2]) = (tri[t + 2], tri[t + 1]);
                    girati.Add(tri[t]); girati.Add(tri[t + 1]); girati.Add(tri[t + 2]);
                    cambiato = true;
                }
                if (cambiato) mesh.SetTriangles(tri, s);
            }
            if (girati.Count > 0 && normali.Length == v.Length)
            {
                foreach (int i in girati) if (normali[i].z > 0f) normali[i] = -normali[i];
                mesh.normals = normali;
            }
            Debug.Log($"[Import] {go.name}: tubo del rubinetto {(tubo > 0 ? $"rigirato verso l'esterno ({tubo} triangoli)" : "già corretto")}, " +
                      $"apertura verso il basso ({girati.Count} vertici)");
        }

        /// <summary>The brass pipe of the spout (the brass piece that reaches lowest) is modelled inside out:
        /// its faces point into the pipe, so from outside one sees its inside, always open towards the eye.
        /// If its lowest faces (the rim at the end, which must face down) face up, the whole piece is turned
        /// the right way out: winding and normals. Returns the number of triangles turned (0 if it was fine).</summary>
        static int GiraTuboRovesciato(Mesh mesh, Vector3[] v, int[] tri, int sottomesh)
        {
            int nt = tri.Length / 3;
            if (nt == 0) return 0;
            // the mesh is flat shaded (vertices split per face): connect triangles by shared positions
            var perPosizione = new System.Collections.Generic.Dictionary<Vector3Int, System.Collections.Generic.List<int>>();
            Vector3Int Chiave(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 10000f), Mathf.RoundToInt(p.y * 10000f), Mathf.RoundToInt(p.z * 10000f));
            for (int t = 0; t < nt; t++)
                for (int j = 0; j < 3; j++)
                {
                    var k = Chiave(v[tri[t * 3 + j]]);
                    if (!perPosizione.TryGetValue(k, out var l)) perPosizione[k] = l = new System.Collections.Generic.List<int>();
                    l.Add(t);
                }
            int partenza = 0; float zMin = float.MaxValue;
            for (int t = 0; t < nt; t++)
            {
                float z = (v[tri[t * 3]].z + v[tri[t * 3 + 1]].z + v[tri[t * 3 + 2]].z) / 3f;
                if (z < zMin) { zMin = z; partenza = t; }
            }
            var pezzo = new System.Collections.Generic.List<int>();
            var visto = new bool[nt];
            var coda = new System.Collections.Generic.Queue<int>();
            coda.Enqueue(partenza); visto[partenza] = true;
            while (coda.Count > 0)
            {
                int t = coda.Dequeue();
                pezzo.Add(t);
                for (int j = 0; j < 3; j++)
                    foreach (int o in perPosizione[Chiave(v[tri[t * 3 + j]])])
                        if (!visto[o]) { visto[o] = true; coda.Enqueue(o); }
            }
            if (pezzo.Count == nt) return 0;   // not a separate piece: leave it alone

            // the rim at the bottom of the pipe: horizontal faces within 1 cm of the lowest point
            int suFondo = 0, giuFondo = 0;
            foreach (int t in pezzo)
            {
                Vector3 a = v[tri[t * 3]], b = v[tri[t * 3 + 1]], c = v[tri[t * 3 + 2]];
                if ((a.z + b.z + c.z) / 3f > zMin + 0.01f) continue;
                float nz = Vector3.Cross(b - a, c - a).normalized.z;
                if (nz > 0.5f) suFondo++; else if (nz < -0.5f) giuFondo++;
            }
            if (suFondo <= giuFondo) return 0;

            var normali = mesh.normals;
            var verticiGirati = new System.Collections.Generic.HashSet<int>();
            foreach (int t in pezzo)
            {
                (tri[t * 3 + 1], tri[t * 3 + 2]) = (tri[t * 3 + 2], tri[t * 3 + 1]);
                verticiGirati.Add(tri[t * 3]); verticiGirati.Add(tri[t * 3 + 1]); verticiGirati.Add(tri[t * 3 + 2]);
            }
            mesh.SetTriangles(tri, sottomesh);
            if (normali.Length == v.Length)
            {
                foreach (int i in verticiGirati) normali[i] = -normali[i];
                mesh.normals = normali;
            }
            return pezzo.Count;
        }

        /// <summary>English name printed on the label of a recycling bin.</summary>
        static string NomeInglese(CategoriaRifiuto c)
        {
            switch (c)
            {
                case CategoriaRifiuto.Carta: return "PAPER";
                case CategoriaRifiuto.Plastica: return "PLASTIC";
                case CategoriaRifiuto.Vetro: return "GLASS";
                case CategoriaRifiuto.Organico: return "ORGANIC";
                case CategoriaRifiuto.Indifferenziato: return "GENERAL WASTE";
                default: return null;
            }
        }

        /// <summary>The recycling bins have their category written in Italian on a label (material
        /// PK_Etichetta), as raised letters in the dark material (PAL_Scuro). The letters are taken out
        /// of the mesh (the dark triangles lying on the label) and an English TextMeshPro is put on the
        /// label in their place, in the same colour.</summary>
        static void EtichettaInglese(GameObject go, CategoriaRifiuto categoria)
        {
            string testo = NomeInglese(categoria);
            var mf = go.GetComponent<MeshFilter>();
            var r = go.GetComponent<MeshRenderer>();
            if (testo == null || mf == null || r == null || mf.sharedMesh == null) return;
            var mats = r.sharedMaterials;
            int iEt = System.Array.FindIndex(mats, m => m != null && m.name.StartsWith("PK_Etichetta"));
            int iSc = System.Array.FindIndex(mats, m => m != null && m.name.StartsWith("PAL_Scuro"));
            var mesh = mf.sharedMesh;
            if (iEt < 0 || iSc < 0 || iEt >= mesh.subMeshCount || iSc >= mesh.subMeshCount) return;

            var v = mesh.vertices;
            var et = mesh.GetIndices(iEt);
            if (et.Length == 0) return;
            var targa = new Bounds(v[et[0]], Vector3.zero);
            foreach (int k in et) targa.Encapsulate(v[k]);
            // the label is a thin slab: its thinnest axis is its normal
            Vector3 dim = targa.size;
            int sottile = dim.x < dim.y ? (dim.x < dim.z ? 0 : 2) : (dim.y < dim.z ? 1 : 2);

            // letters: dark triangles inside the label's box, grown a little along its normal
            var zona = targa;
            Vector3 z = zona.size; z[sottile] += 0.03f; z[(sottile + 1) % 3] += 0.04f; z[(sottile + 2) % 3] += 0.04f;   // long words run past the label
            zona.size = z;
            var scuro = mesh.GetIndices(iSc);
            var resto = new System.Collections.Generic.List<int>(scuro.Length);
            Bounds lettere = default; bool trovate = false;
            for (int t = 0; t < scuro.Length; t += 3)
            {
                Vector3 a = v[scuro[t]], b = v[scuro[t + 1]], c = v[scuro[t + 2]];
                if (zona.Contains(a) && zona.Contains(b) && zona.Contains(c))
                {
                    if (!trovate) { lettere = new Bounds(a, Vector3.zero); trovate = true; }
                    lettere.Encapsulate(a); lettere.Encapsulate(b); lettere.Encapsulate(c);
                    continue;
                }
                resto.Add(scuro[t]); resto.Add(scuro[t + 1]); resto.Add(scuro[t + 2]);
            }
            if (!trovate) return;
            mesh.SetTriangles(resto, iSc);

            // the letters stood on the outer face of the label
            Vector3 normale = Vector3.zero;
            normale[sottile] = lettere.center[sottile] < targa.center[sottile] ? -1f : 1f;
            Vector3 su = Vector3.zero;
            su[sottile == 2 ? 1 : 2] = 1f;   // Blender z is up on the label (y when the label lies flat)
            Vector3 lato = Vector3.Cross(su, normale);
            float larghezza = Mathf.Abs(Vector3.Dot(targa.size, lato));
            float altezza = Mathf.Abs(Vector3.Dot(targa.size, su));

            var testoGo = new GameObject("Etichetta_Testo");
            testoGo.transform.SetParent(go.transform, false);
            Vector3 centro = targa.center;
            centro[sottile] = normale[sottile] < 0f ? targa.min[sottile] - 0.002f : targa.max[sottile] + 0.002f;
            testoGo.transform.localPosition = centro;
            // TextMeshPro is read from its -Z side: -Z points out of the label
            testoGo.transform.localRotation = Quaternion.LookRotation(-normale, su);
            var tmp = testoGo.AddComponent<TMPro.TextMeshPro>();
            if (TMPro.TMP_Settings.defaultFontAsset != null) tmp.font = TMPro.TMP_Settings.defaultFontAsset;
            tmp.text = testo;
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            var col = mats[iSc].HasProperty("_BaseColor") ? mats[iSc].GetColor("_BaseColor") : mats[iSc].color;
            // the text is unlit: darker than the base colour, like the shaded raised letters were
            tmp.color = new Color(col.r * 0.45f, col.g * 0.45f, col.b * 0.45f, 1f);
            var rt = testoGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(larghezza * 0.86f, altezza * 0.62f);
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.05f;
            tmp.fontSizeMax = lettere.size[(sottile == 2 ? 1 : 2)] * ScalaTesto * 1.45f;   // as tall as the old letters
            tmp.margin = Vector4.zero;
        }

        /// <summary>TextMeshPro (3D) font size per metre of Blender text size.</summary>
        const float ScalaTesto = 10f;

        /// <summary>Grabbable with the controller grip (XR Interaction Toolkit). It stays still where it
        /// was placed (kinematic) until picked up; the item's own script makes it a physics object when released.</summary>
        static void RendiAfferrabile(GameObject go)
        {
            var corpo = Prendi<Rigidbody>(go);
            corpo.isKinematic = true;
            corpo.useGravity = true;
            corpo.interpolation = RigidbodyInterpolation.Interpolate;
            corpo.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var presa = Prendi<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(go);
            presa.movementType = UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.Instantaneous;
            presa.throwOnDetach = true;
            presa.useDynamicAttach = true;
            presa.matchAttachPosition = true;
            presa.matchAttachRotation = false;
            presa.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractableFarAttachMode.Near;   // grabbed with the ray, it comes into the hand
        }

        /// <summary>Smoothed normals (averaged over vertices in the same place, area-weighted) into UV3:
        /// the outline shader pushes the mesh out along them; the park meshes are flat-shaded, so with their
        /// own normals the outline would split open at every hard edge.</summary>
        public static void CuociNormaliLisce(Mesh mesh)
        {
            var vertici = mesh.vertices;
            var somme = new System.Collections.Generic.Dictionary<Vector3Int, Vector3>();
            Vector3Int Chiave(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tri = mesh.GetTriangles(s);
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    Vector3 a = vertici[tri[i]], b = vertici[tri[i + 1]], c = vertici[tri[i + 2]];
                    Vector3 n = Vector3.Cross(b - a, c - a);   // length = 2 * area: bigger faces weigh more
                    foreach (int k in new[] { tri[i], tri[i + 1], tri[i + 2] })
                    {
                        var key = Chiave(vertici[k]);
                        somme[key] = somme.TryGetValue(key, out var t) ? t + n : n;
                    }
                }
            }
            var lisce = new System.Collections.Generic.List<Vector3>(vertici.Length);
            var normali = mesh.normals;
            foreach (var v in vertici)
            {
                var n = somme.TryGetValue(Chiave(v), out var t) && t.sqrMagnitude > 1e-12f ? t.normalized : Vector3.zero;
                lisce.Add(n);
            }
            for (int i = 0; i < lisce.Count; i++) if (lisce[i] == Vector3.zero && normali.Length == lisce.Count) lisce[i] = normali[i];
            mesh.SetUVs(3, lisce);
        }

        static T Prendi<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        /// <summary>The spout tip is the vertex farthest from the body on the horizontal plane
        /// (mesh +Z is up, as in Blender), slightly favouring higher vertices.</summary>
        static void TrovaBeccuccio(GameObject go, Annaffiatoio a)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var mesh = mf.sharedMesh;
            Vector3 c = mesh.bounds.center;
            a.centroLocale = c;
            float migliore = float.MinValue;
            foreach (var v in mesh.vertices)
            {
                float orizzontale = new Vector2(v.x - c.x, v.y - c.y).magnitude;
                float punteggio = orizzontale + 0.3f * (v.z - c.z);
                if (punteggio > migliore) { migliore = punteggio; a.beccuccioLocale = v; }
            }
        }

        static bool TryVettore(string testo, out Vector3 v)
        {
            v = Vector3.zero;
            if (string.IsNullOrEmpty(testo)) return false;
            var p = testo.Split(',');
            if (p.Length != 3) return false;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var st = System.Globalization.NumberStyles.Float;
            if (!float.TryParse(p[0], st, ci, out v.x) || !float.TryParse(p[1], st, ci, out v.y) || !float.TryParse(p[2], st, ci, out v.z)) return false;
            return true;
        }

        static BoxCollider AggiungiBox(GameObject go, float minimo)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return null;
            var box = Prendi<BoxCollider>(go);
            var b = mf.sharedMesh.bounds;
            box.center = b.center;
            box.size = Vector3.Max(b.size, Vector3.one * minimo);
            return box;
        }
    }
}
