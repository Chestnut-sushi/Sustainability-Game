using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace SustainabilityGame.Cibo
{
    /// <summary>
    /// The folded menu lying on the counter of the sandwich kiosk. Grabbing the kiosk (see
    /// <see cref="Distributore.menu"/>) opens it: it rises from the counter, flies in front of the
    /// player, grows and unfolds, and stays there in the world (the player can move). Each page shows
    /// one article (<see cref="ArticoloMenu"/>): pointing at it and pressing the grip puts that article
    /// in the hand that pressed. Walking away from the open menu folds it back onto the counter.
    /// The geometry (back panel, front cover hinged on its own origin, title) comes from
    /// Assets/Models/Chiosco/MenuChiosco.fbx; every direction is read from it at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    public class MenuChiosco : MonoBehaviour
    {
        [System.Serializable]
        public class Voce
        {
            [Tooltip("Food type handed out (GestoreCibo.Prefab): \"hotdog\", \"acqua\"...")]
            public string tipo = "hotdog";
            [Tooltip("Name printed on the page")]
            public string titolo = "Hot dog";
            [Tooltip("Small line under the picture")]
            public string descrizione = "";
            [Tooltip("Name used by the hint, with the article: \"a hot dog\"")]
            public string nome = "a hot dog";
            [Tooltip("The picture lies with its longest side across the page (food) or up the page (bottles)")]
            public bool verticale;
        }

        [Tooltip("One article per page: the first on the left page, the second on the right one")]
        public Voce[] voci =
        {
            new Voce { tipo = "hotdog", titolo = "Hot dog", descrizione = "Ketchup & mustard", nome = "a hot dog" },
            new Voce { tipo = "acqua", titolo = "Still water", descrizione = "Plastic bottle 0.5 L", nome = "a bottle of water", verticale = true },
        };

        [Header("Parts (found by name when empty)")]
        public Transform retro;
        public Transform copertina;
        public Transform titolo;

        [Header("Open view")]
        [Tooltip("Distance of the open menu from the eyes (m)")]
        public float distanza = 0.62f;
        [Tooltip("How far below the eyes the open menu sits (m)")]
        public float abbassamento = 0.12f;
        [Tooltip("Size of the open menu compared with the one on the counter")]
        public float ingrandimento = 1.7f;
        [Tooltip("Walking further than this from the open menu (m, horizontal) folds it back on the counter")]
        public float distanzaChiusura = 1.8f;
        public float durataApertura = 0.8f;
        public float durataChiusura = 0.6f;

        public enum Stato { Chiuso, Apertura, Aperto, Chiusura }
        public Stato StatoAttuale { get; private set; } = Stato.Chiuso;
        public bool Chiuso => StatoAttuale == Stato.Chiuso;
        public bool Aperto => StatoAttuale == Stato.Aperto;

        /// <summary>Every menu in the scene.</summary>
        public static readonly List<MenuChiosco> Tutti = new List<MenuChiosco>();

        Vector3 posBancone, scalaBancone;
        Quaternion rotBancone;
        Quaternion rotCopertinaChiusa;
        // in the root's own space, read from the closed menu
        Vector3 cernieraLocale, asseCernieraLocale, normaleLocale, suLocale;
        Vector3 posAperta; Quaternion rotAperta;
        readonly List<ArticoloMenu> articoli = new List<ArticoloMenu>();
        Coroutine animazione;
        Transform testa;

        Transform Testa
        {
            get
            {
                if (testa == null && Camera.main != null) testa = Camera.main.transform;
                return testa;
            }
        }

        void Awake()
        {
            if (retro == null) retro = Trova("Menu_Retro");
            if (copertina == null) copertina = Trova("Menu_Copertina");
            if (titolo == null) titolo = Trova("Menu_Titolo");
            posBancone = transform.position;
            rotBancone = transform.rotation;
            scalaBancone = transform.localScale;
            rotCopertinaChiusa = copertina.localRotation;
            contorno = SustainabilityGame.Interazione.ContornoInteragibile.Di(gameObject);

            // directions of the closed menu, in the root's space
            Vector3 centroRetro = transform.InverseTransformPoint(Centro(retro));
            Vector3 centroCopertina = transform.InverseTransformPoint(Centro(copertina));
            cernieraLocale = transform.InverseTransformPoint(copertina.position);
            normaleLocale = (centroCopertina - centroRetro).normalized;                    // out of the cover
            Vector3 versoCentro = centroCopertina - cernieraLocale;                         // hinge -> middle of the cover
            versoCentro -= Vector3.Project(versoCentro, normaleLocale);
            // turning about this axis lifts the cover's free edge up first
            asseCernieraLocale = Vector3.Cross(versoCentro, normaleLocale).normalized;
            Vector3 versoTitolo = titolo != null ? transform.InverseTransformPoint(Centro(titolo)) - centroCopertina : Vector3.zero;
            versoTitolo -= Vector3.Project(versoTitolo, normaleLocale);
            suLocale = versoTitolo.sqrMagnitude > 1e-8f ? versoTitolo.normalized : Vector3.Cross(normaleLocale, asseCernieraLocale);
        }

        void OnEnable() { if (!Tutti.Contains(this)) Tutti.Add(this); }
        void OnDisable() { Tutti.Remove(this); }

        SustainabilityGame.Interazione.ContornoInteragibile contorno;
        Distributore chiosco;

        /// <summary>The kiosk is not outlined: the closed menu lying on its counter is, in green, while
        /// the kiosk is pointed at (clicking it opens this menu). Made before the articles exist, so
        /// only the menu itself is outlined.</summary>
        void AggiornaContorno()
        {
            if (contorno == null) contorno = SustainabilityGame.Interazione.ContornoInteragibile.Di(gameObject);
            if (chiosco == null)
                foreach (var d in FindObjectsByType<Distributore>(FindObjectsSortMode.None))
                    if (d.menu == this) { chiosco = d; break; }
            contorno.Forzato = Chiuso && chiosco != null && chiosco.isHovered;
        }

        Transform Trova(string nome)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == nome) return t;
            return null;
        }

        static Vector3 Centro(Transform t)
        {
            var r = t != null ? t.GetComponent<Renderer>() : null;
            return r != null ? r.bounds.center : t != null ? t.position : Vector3.zero;
        }

        /// <summary>Unfolds the menu in front of the player.</summary>
        public void Apri()
        {
            if (StatoAttuale != Stato.Chiuso || Testa == null) return;
            if (animazione != null) StopCoroutine(animazione);
            animazione = StartCoroutine(AnimaApertura());
        }

        /// <summary>Folds it back on the counter.</summary>
        public void Chiudi()
        {
            if (StatoAttuale != Stato.Aperto && StatoAttuale != Stato.Apertura) return;
            if (animazione != null) StopCoroutine(animazione);
            animazione = StartCoroutine(AnimaChiusura());
        }

        void Update()
        {
            AggiornaContorno();
            if (StatoAttuale != Stato.Aperto || Testa == null) return;
            Vector3 d = Testa.position - posAperta; d.y = 0f;
            if (d.magnitude > distanzaChiusura) Chiudi();
        }

        /// <summary>Pose of the open menu: the spine in front of the eyes, the pages facing them,
        /// the text upright.</summary>
        void CalcolaPosaAperta()
        {
            Vector3 avanti = Testa.forward; avanti.y = 0f;
            if (avanti.sqrMagnitude < 1e-4f) avanti = Vector3.forward;
            avanti.Normalize();
            Vector3 centro = Testa.position + avanti * distanza - Vector3.up * abbassamento;
            Vector3 versoOcchi = Testa.position - centro;                 // pages tilted towards the eyes
            Vector3 su = Vector3.ProjectOnPlane(Vector3.up, versoOcchi.normalized).normalized;
            rotAperta = Quaternion.LookRotation(versoOcchi.normalized, su) * Quaternion.Inverse(Quaternion.LookRotation(normaleLocale, suLocale));
            Vector3 scala = scalaBancone * ingrandimento;
            posAperta = centro - rotAperta * Vector3.Scale(cernieraLocale, scala);
        }

        IEnumerator AnimaApertura()
        {
            StatoAttuale = Stato.Apertura;
            MostraArticoli(false);
            CalcolaPosaAperta();
            Vector3 p0 = transform.position; Quaternion r0 = transform.rotation; Vector3 s0 = transform.localScale;
            Vector3 s1 = scalaBancone * ingrandimento;
            float a0 = AngoloCopertina;
            for (float t = 0f; t < 1f; t += Time.deltaTime / durataApertura)
            {
                float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.75f));
                Posa(Vector3.Lerp(p0, posAperta, s) + Vector3.up * (Mathf.Sin(s * Mathf.PI) * 0.12f),
                     Quaternion.Slerp(r0, rotAperta, s), Vector3.Lerp(s0, s1, s));
                AngoloCopertina = Mathf.Lerp(a0, 180f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.3f) / 0.7f)));
                yield return null;
            }
            Posa(posAperta, rotAperta, s1);
            AngoloCopertina = 180f;
            StatoAttuale = Stato.Aperto;
            animazione = null;
            if (articoli.Count == 0) CreaArticoli();
            MostraArticoli(true);
            Debug.Log("[Menu] aperto");
        }

        IEnumerator AnimaChiusura()
        {
            StatoAttuale = Stato.Chiusura;
            MostraArticoli(false);
            Vector3 p0 = transform.position; Quaternion r0 = transform.rotation; Vector3 s0 = transform.localScale;
            float a0 = AngoloCopertina;
            for (float t = 0f; t < 1f; t += Time.deltaTime / durataChiusura)
            {
                AngoloCopertina = Mathf.Lerp(a0, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.55f)));
                float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.2f) / 0.8f));
                Posa(Vector3.Lerp(p0, posBancone, s) + Vector3.up * (Mathf.Sin(s * Mathf.PI) * 0.1f),
                     Quaternion.Slerp(r0, rotBancone, s), Vector3.Lerp(s0, scalaBancone, s));
                yield return null;
            }
            Posa(posBancone, rotBancone, scalaBancone);
            AngoloCopertina = 0f;
            StatoAttuale = Stato.Chiuso;
            animazione = null;
            Debug.Log("[Menu] chiuso sul bancone");
        }

        void Posa(Vector3 p, Quaternion r, Vector3 s)
        {
            transform.SetPositionAndRotation(p, r);
            transform.localScale = s;
        }

        float angolo;
        /// <summary>0 closed, 180 lying open next to the back panel.</summary>
        float AngoloCopertina
        {
            get => angolo;
            set
            {
                angolo = value;
                copertina.localRotation = Quaternion.AngleAxis(value, asseCernieraLocale) * rotCopertinaChiusa;
            }
        }

        // ---- articles ----------------------------------------------------------------------

        void MostraArticoli(bool si)
        {
            foreach (var a in articoli) if (a != null) a.gameObject.SetActive(si);
        }

        /// <summary>One article per page, made the first time the menu is open: the picture of the
        /// product, its name and a line of description, and the box the hands point at.</summary>
        void CreaArticoli()
        {
            var pagine = new List<Transform> { retro, copertina };
            // left page first, as the player sees them
            Vector3 destra = Vector3.Cross(transform.rotation * suLocale, -(transform.rotation * normaleLocale));
            pagine.Sort((a, b) => Vector3.Dot(Centro(a), destra).CompareTo(Vector3.Dot(Centro(b), destra)));
            for (int i = 0; i < voci.Length && i < pagine.Count; i++)
                articoli.Add(CreaArticolo(voci[i], pagine[i]));
        }

        ArticoloMenu CreaArticolo(Voce voce, Transform pagina)
        {
            Vector3 n = transform.rotation * normaleLocale;      // out of the pages, towards the player
            Vector3 su = transform.rotation * suLocale;
            Vector3 destra = Vector3.Cross(su, -n);
            float k = transform.lossyScale.x;
            // the middle of the page's inner face (world bounds would be those of the tilted page)
            Vector3 centro = CentroMesh(pagina);
            centro += n * (Estensione(pagina, n).y - Vector3.Dot(centro, n) + 0.002f);
            float larg = 0.20f * k, alt = 0.28f * k;

            var go = new GameObject("_Articolo_" + voce.tipo);
            go.transform.SetPositionAndRotation(centro + n * 0.01f, Quaternion.LookRotation(-n, su));
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(larg * 0.92f, alt * 0.92f, 0.03f);

            // picture: the product's own model
            Transform figura = null;
            var prefab = GestoreCibo.Istanza != null ? GestoreCibo.Istanza.Prefab(voce.tipo) : null;
            if (prefab != null)
            {
                Transform modello = null;
                foreach (var mr in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    if (!mr.name.StartsWith("_")) { modello = mr.transform; break; }
                if (modello != null)
                {
                    // the model, posed as in the prefab, inside a pivot that stands for the prefab's root
                    figura = new GameObject("_Figura").transform;
                    // food lies with its long side (the prefab's x) across the page and its top out of it;
                    // bottles lie with their neck (the prefab's y) up the page
                    figura.rotation = voce.verticale
                        ? Quaternion.LookRotation(n, su)
                        : Quaternion.LookRotation(Vector3.Cross(destra, n), n);
                    var copia = Instantiate(modello.gameObject, figura, false);
                    copia.name = "Modello";   // outlined when pointed at (names starting with _ are not)
                    foreach (var c in copia.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    copia.transform.localPosition = prefab.transform.InverseTransformPoint(modello.position);
                    copia.transform.localRotation = Quaternion.Inverse(prefab.transform.rotation) * modello.rotation;
                    copia.transform.localScale = modello.lossyScale;
                    // as big as the page allows: across it (food) or up it (bottles)
                    Vector2 lungo = Estensione(figura, voce.verticale ? su : destra);
                    Vector2 corto = Estensione(figura, voce.verticale ? destra : su);
                    float fattore = Mathf.Min((voce.verticale ? alt * 0.44f : larg * 0.8f) / Mathf.Max(1e-4f, lungo.y - lungo.x),
                                              (voce.verticale ? larg * 0.6f : alt * 0.45f) / Mathf.Max(1e-4f, corto.y - corto.x));
                    figura.localScale = Vector3.one * fattore;
                    // centred on the page, a little above the middle, resting on it
                    Vector2 ex = Estensione(figura, destra), ey = Estensione(figura, su), ez = Estensione(figura, n);
                    Vector3 attuale = destra * ((ex.x + ex.y) * 0.5f) + su * ((ey.x + ey.y) * 0.5f) + n * ez.x;
                    Vector3 obiettivo = destra * Vector3.Dot(centro, destra) + su * (Vector3.Dot(centro, su) + (voce.verticale ? -alt * 0.02f : alt * 0.02f))
                                      + n * (Vector3.Dot(centro, n) + 0.002f);
                    figura.position += obiettivo - attuale;
                    figura.SetParent(go.transform, true);
                }
            }

            var nomeT = Testo(go.transform, "_Titolo", voce.titolo, centro + su * (alt * 0.36f) + n * 0.001f, n, su, larg * 0.8f, alt * 0.11f,
                              new Color(0.05f, 0.25f, 0.17f), FontStyles.Bold);
            Testo(go.transform, "_Descrizione", voce.descrizione, centro - su * (alt * 0.36f) + n * 0.001f, n, su, larg * 0.8f, alt * 0.07f,
                  new Color(0.25f, 0.22f, 0.18f), FontStyles.Italic);

            go.transform.SetParent(pagina, true);
            var art = go.AddComponent<ArticoloMenu>();
            art.Configura(this, voce.tipo, voce.nome, figura, nomeT);
            return art;
        }

        /// <summary>Centre of a part's own mesh, in world space.</summary>
        static Vector3 CentroMesh(Transform t)
        {
            var mf = t.GetComponent<MeshFilter>();
            return mf != null && mf.sharedMesh != null ? t.TransformPoint(mf.sharedMesh.bounds.center) : t.position;
        }

        /// <summary>Smallest and largest position along a world direction of the meshes under a
        /// transform (corners of each mesh's own bounds).</summary>
        static Vector2 Estensione(Transform radice, Vector3 dir)
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (var mf in radice.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    float d = Vector3.Dot(mf.transform.TransformPoint(p), dir);
                    min = Mathf.Min(min, d); max = Mathf.Max(max, d);
                }
            }
            return min <= max ? new Vector2(min, max) : Vector2.zero;
        }

        static TextMeshPro Testo(Transform padre, string nome, string testo, Vector3 pos, Vector3 n, Vector3 su, float larg, float alt, Color colore, FontStyles stile)
        {
            var go = new GameObject(nome);
            go.transform.SetParent(padre, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-n, su));
            var t = go.AddComponent<TextMeshPro>();
            t.text = testo;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.01f;
            t.fontSizeMax = 20f;
            t.fontStyle = stile;
            t.color = colore;
            t.rectTransform.sizeDelta = new Vector2(larg, alt);
            return t;
        }

        /// <summary>The player has just pointed and pressed on an article.</summary>
        internal void Preso(ArticoloMenu articolo) => Debug.Log($"[Menu] preso {articolo.Nome}");
    }
}
