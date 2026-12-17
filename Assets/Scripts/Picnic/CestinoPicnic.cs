using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace SustainabilityGame.Picnic
{
    /// <summary>
    /// The picnic basket, used as the player's inventory.
    ///  - Objects with <see cref="Riponibile"/> let go above it, or dropped into it, are stored inside:
    ///    a short sound, then they stand side by side on the bottom, never one on top of the other
    ///    (long ones upright, flat ones lying down), so each one can be pointed at and grabbed back.
    ///  - Grabbing a stored object takes it out.
    ///  - The basket itself is grabbed only by the handle (the XRGrabInteractable's colliders are the
    ///    *_Collider_Manico* boxes along the arch) and carried around with everything inside;
    ///    it hangs upright from the hand.
    /// The inside is measured from the bottom collider (child named *_Collider_Fondo*).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable))]
    public class CestinoPicnic : MonoBehaviour
    {
        public static readonly List<CestinoPicnic> Tutti = new List<CestinoPicnic>();

        [Tooltip("Bottom of the basket: its top face is the floor of the inside")]
        [SerializeField] BoxCollider fondo;
        [Tooltip("Height of the walls above the floor (m)")]
        [SerializeField] float altezzaPareti = 0.2f;
        [Tooltip("How far above the rim an object let go still falls in (m)")]
        [SerializeField] float margineSopra = 0.25f;
        [Tooltip("Extra room around the rim, horizontally (m)")]
        [SerializeField] float margineLati = 0.04f;

        readonly List<Riponibile> contenuto = new List<Riponibile>();
        public IReadOnlyList<Riponibile> Contenuto => contenuto;
        public XRGrabInteractable Presa { get; private set; }

        Vector3 centroFondo;     // local: centre of the inside floor
        Vector2 dimFondo;        // local: inside floor size (x, z)
        AudioSource sorgente;

        /// <summary>The basket's own colliders (walls, bottom, handle), not those of what it holds.</summary>
        public Collider[] Collisori { get; private set; } = new Collider[0];

        void Awake()
        {
            Presa = GetComponent<XRGrabInteractable>();
            Collisori = GetComponentsInChildren<Collider>(true);
            if (fondo == null)
                foreach (var c in GetComponentsInChildren<BoxCollider>(true))
                    if (c.name.Contains("Fondo")) { fondo = c; break; }
            if (fondo != null)
            {
                Vector3 c = transform.InverseTransformPoint(fondo.transform.TransformPoint(fondo.center));
                Vector3 s = Vector3.Scale(fondo.size, fondo.transform.lossyScale);
                centroFondo = c + Vector3.up * (s.y * 0.5f);
                dimFondo = new Vector2(s.x, s.z);
            }
            else { centroFondo = Vector3.zero; dimFondo = new Vector2(0.3f, 0.2f); }

            // grabbed by the top of the handle; it hangs from the hand and stays upright
            if (Presa.attachTransform == null)
            {
                Renderer manico = null;
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    if (r.name.Contains("Manico")) { manico = r; break; }
                Vector3 cima = manico != null
                    ? transform.InverseTransformPoint(new Vector3(manico.bounds.center.x, manico.bounds.max.y - 0.02f, manico.bounds.center.z))
                    : centroFondo + Vector3.up * (altezzaPareti + 0.15f);
                var attacco = new GameObject("_Presa_Cestino").transform;
                attacco.SetParent(transform, false);
                attacco.localPosition = cima;
                attacco.localRotation = Quaternion.identity;
                Presa.attachTransform = attacco;
            }
            Presa.useDynamicAttach = false;
            Presa.trackRotation = false;
            Presa.retainTransformParent = false;

            sorgente = gameObject.AddComponent<AudioSource>();
            sorgente.playOnAwake = false;
            sorgente.spatialBlend = 1f;
            sorgente.minDistance = 0.5f;
            sorgente.volume = 0.8f;
        }

        void OnEnable() { if (!Tutti.Contains(this)) Tutti.Add(this); }
        void OnDisable() { Tutti.Remove(this); }

        /// <summary>The point is over the inside of the basket (up to a little above the rim).</summary>
        public bool Contiene(Vector3 mondo)
        {
            Vector3 p = transform.InverseTransformPoint(mondo) - centroFondo;
            return Mathf.Abs(p.x) <= dimFondo.x * 0.5f + margineLati
                && Mathf.Abs(p.z) <= dimFondo.y * 0.5f + margineLati
                && p.y >= -0.02f && p.y <= altezzaPareti + margineSopra;
        }

        /// <summary>Basket whose inside contains the point, if any.</summary>
        public static CestinoPicnic CheContiene(Vector3 mondo)
        {
            foreach (var c in Tutti) if (c != null && c.Contiene(mondo)) return c;
            return null;
        }

        [Tooltip("How far the basket can be pointed at to put something in it (m)")]
        public float distanzaPuntamento = 5f;

        static readonly RaycastHit[] colpi = new RaycastHit[32];

        /// <summary>Basket the hand points at (its ray along <paramref name="origine"/>'s forward),
        /// ignoring the object it is holding and the player. Null if the ray meets something else first.</summary>
        public static CestinoPicnic Puntato(Transform origine, Riponibile tenuto)
        {
            if (origine == null || Tutti.Count == 0) return null;
            float massimo = 0f;
            foreach (var c in Tutti) if (c != null) massimo = Mathf.Max(massimo, c.distanzaPuntamento);
            int n = Physics.RaycastNonAlloc(origine.position, origine.forward, colpi, massimo, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(colpi, 0, n, OrdinePerDistanza.Istanza);
            for (int i = 0; i < n; i++)
            {
                var col = colpi[i].collider;
                if (tenuto != null && col.transform.IsChildOf(tenuto.transform)) continue;
                if (col.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;
                var cestino = col.GetComponentInParent<CestinoPicnic>();
                if (cestino == null || colpi[i].distance > cestino.distanzaPuntamento) return null;
                return cestino;
            }
            return null;
        }

        class OrdinePerDistanza : IComparer<RaycastHit>
        {
            public static readonly OrdinePerDistanza Istanza = new OrdinePerDistanza();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }

        /// <summary>True this frame while a hand holding a storable object points at this basket.</summary>
        public bool PuntatoConOggetto { get; private set; }

        void Update()
        {
            // outline on the basket while it is the target of a held object, like a hovered object
            bool puntato = false;
            foreach (var mano in Mani)
            {
                if (mano == null || !mano.isActiveAndEnabled || !mano.hasSelection) continue;
                var tenuto = (mano.interactablesSelected[0] as Component)?.GetComponent<Riponibile>();
                if (tenuto == null || tenuto.NelCestino) continue;
                if (Contiene(tenuto.Centro) || Puntato(mano.transform, tenuto) == this) { puntato = true; break; }
            }
            PuntatoConOggetto = puntato;
            if (contorno == null) contorno = GetComponent<SustainabilityGame.Interazione.ContornoInteragibile>();
            if (contorno != null) contorno.Forzato = puntato;
        }

        SustainabilityGame.Interazione.ContornoInteragibile contorno;
        static UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor[] mani;
        static UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor[] Mani
        {
            get
            {
                if (mani == null || mani.Length == 0)
                    mani = FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                return mani;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void AzzeraAllAvvio() { mani = null; Tutti.Clear(); }

        /// <summary>Top of the basket, centre (for the hints).</summary>
        public Vector3 Bordo => transform.TransformPoint(centroFondo + Vector3.up * altezzaPareti);

        void FixedUpdate()
        {
            // objects dropped or thrown into it (not only let go above it)
            foreach (var r in Riponibili)
                if (r != null && !r.NelCestino && !r.InMano && r.isActiveAndEnabled && Contiene(r.Centro)
                    && r.Corpo != null && !r.Corpo.isKinematic && r.Corpo.linearVelocity.y <= 0.05f)
                {
                    var cibo = r.GetComponent<SustainabilityGame.Cibo.Cibo>();
                    if (cibo == null || !cibo.StaMangiando) { Inserisci(r); break; }
                }
        }

        static readonly List<Riponibile> riponibili = new List<Riponibile>();
        static int fotogrammaElenco = -1;
        static List<Riponibile> Riponibili
        {
            get
            {
                if (fotogrammaElenco != Time.frameCount)
                {
                    fotogrammaElenco = Time.frameCount;
                    riponibili.Clear();
                    riponibili.AddRange(FindObjectsByType<Riponibile>(FindObjectsSortMode.None));
                }
                return riponibili;
            }
        }

        public void Inserisci(Riponibile r)
        {
            if (r == null || contenuto.Contains(r) || r.InMano) return;
            if (r.Cestino != null) r.Cestino.Estrai(r);
            r.Cestino = this;
            contenuto.Add(r);
            r.Congela();
            r.transform.SetParent(transform, true);
            Disponi();
            sorgente.pitch = Random.Range(0.95f, 1.08f);
            sorgente.PlayOneShot(Suono());
            Debug.Log($"[Cestino] dentro {r.name} ({contenuto.Count} oggetti)");
        }

        public void Estrai(Riponibile r)
        {
            if (r == null || !contenuto.Remove(r)) return;
            r.Cestino = null;
            if (r.transform.parent == transform) r.transform.SetParent(null, true);
            r.Scongela();
            Disponi();
            Debug.Log($"[Cestino] fuori {r.name} ({contenuto.Count} oggetti)");
        }

        [Tooltip("Space left between two stored objects (m)")]
        public float spazioTraOggetti = 0.012f;

        /// <summary>Puts every stored object on the floor of the basket, side by side and never on
        /// top of each other, so each one stays in sight and can be pointed at:
        /// rows along the basket (local x), a new row across it (local z) when one is full.
        /// Upright objects stand on their longest side, the others lie on their thinnest side.
        /// If they do not all fit, they are all shrunk a little until they do.</summary>
        void Disponi()
        {
            int n = contenuto.Count;
            if (n == 0) return;
            var rot = new Quaternion[n];
            var dim = new Vector3[n];      // size in the basket's axes (x along a row, y up, z across)
            var proprio = new float[n];    // own shrink, for something bigger than the whole floor
            for (int i = 0; i < n; i++)
            {
                var r = contenuto[i];
                Vector3 s = r.BoundsLocali.size * r.ScalaOriginale.x;
                int lungo = 0, corto = 0;
                for (int a = 1; a < 3; a++) { if (s[a] > s[lungo]) lungo = a; if (s[a] < s[corto]) corto = a; }
                if (lungo == corto) corto = (lungo + 1) % 3;
                int medio = 3 - lungo - corto;

                bool inPiedi = r.posaNelCestino == Riponibile.Posa.InPiedi
                    || (r.posaNelCestino == Riponibile.Posa.Automatica
                        && s[lungo] <= altezzaPareti + 0.06f && s[lungo] > 1.5f * s[medio]);
                int su, traverso, fila;
                if (inPiedi) { su = lungo; traverso = medio; fila = corto; }
                else
                {
                    su = corto; traverso = lungo; fila = medio;
                    // too long to lie across the basket: along it
                    if (s[lungo] > dimFondo.y - 0.01f) { traverso = medio; fila = lungo; }
                }
                Vector3 aSu = Vector3.zero, aTraverso = Vector3.zero;
                aSu[su] = 1f; aTraverso[traverso] = 1f;
                // the object's "su" axis goes up, its "traverso" axis across the basket
                rot[i] = Quaternion.Inverse(Quaternion.LookRotation(aTraverso, aSu));
                dim[i] = new Vector3(s[fila], s[su], s[traverso]);
                proprio[i] = Mathf.Min(1f, (dimFondo.x - 0.01f) / Mathf.Max(0.001f, dim[i].x),
                                           (dimFondo.y - 0.01f) / Mathf.Max(0.001f, dim[i].z));
            }

            var pos = new Vector2[n];
            float f = 1f;
            for (int prova = 0; prova < 20 && !Impacchetta(dim, proprio, f, pos); prova++) f *= 0.92f;

            for (int i = 0; i < n; i++)
            {
                var r = contenuto[i];
                float k = r.ScalaOriginale.x, fi = proprio[i] * f;
                Vector3 centro = centroFondo + new Vector3(pos[i].x, dim[i].y * fi * 0.5f + 0.003f, pos[i].y);
                r.transform.localScale = r.ScalaOriginale * fi;
                r.transform.localRotation = rot[i];
                r.transform.localPosition = centro - rot[i] * (r.BoundsLocali.center * k * fi);
            }
        }

        /// <summary>Rows of objects along x, stacked across z. False if they do not fit at scale
        /// <paramref name="f"/>; otherwise the centre (x, z) of each one, relative to the floor centre.</summary>
        bool Impacchetta(Vector3[] dim, float[] proprio, float f, Vector2[] pos)
        {
            float lungX = dimFondo.x - 0.01f, lungZ = dimFondo.y - 0.01f, g = spazioTraOggetti;
            var file = new List<(int da, int a, float lunghezza, float profondita)>();
            int inizio = 0;
            float x = 0f, prof = 0f;
            for (int i = 0; i < dim.Length; i++)
            {
                float w = dim[i].x * proprio[i] * f, d = dim[i].z * proprio[i] * f;
                if (i > inizio && x + g + w > lungX)
                {
                    file.Add((inizio, i, x, prof));
                    inizio = i; x = 0f; prof = 0f;
                }
                x += (i > inizio ? g : 0f) + w;
                prof = Mathf.Max(prof, d);
            }
            file.Add((inizio, dim.Length, x, prof));

            float totaleZ = -g;
            foreach (var fl in file) totaleZ += fl.profondita + g;
            if (totaleZ > lungZ) return false;

            // rows spread across the basket, objects spread along each row with equal gaps,
            // so there is room around each one to point at it
            float liberoZ = (lungZ - totaleZ) / (file.Count + 1);
            float z = -lungZ * 0.5f + liberoZ;
            foreach (var fl in file)
            {
                int quanti = fl.a - fl.da;
                float pieno = fl.lunghezza - g * (quanti - 1);
                float spazio = (lungX - pieno) / (quanti + 1);
                float cx = -lungX * 0.5f + spazio;
                float cz = z + fl.profondita * 0.5f;
                for (int i = fl.da; i < fl.a; i++)
                {
                    float w = dim[i].x * proprio[i] * f, d = dim[i].z * proprio[i] * f;
                    // a single row zigzags across the basket: seen from one end the objects do not
                    // hide behind each other
                    float zz = cz;
                    if (file.Count == 1 && quanti > 1)
                        zz += ((i - fl.da) % 2 == 0 ? -1f : 1f) * Mathf.Max(0f, (lungZ - d) * 0.5f - 0.01f) * 0.8f;
                    pos[i] = new Vector2(cx + w * 0.5f, zz);
                    cx += w + spazio;
                }
                z += fl.profondita + g + liberoZ;
            }
            return true;
        }

        // ---- sound -------------------------------------------------------------------------

        static AudioClip suono;

        /// <summary>Short soft "plop", made in code.</summary>
        static AudioClip Suono()
        {
            if (suono != null) return suono;
            const int frequenza = 44100;
            const float durata = 0.16f;
            int n = (int)(frequenza * durata);
            var dati = new float[n];
            float fase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)frequenza;
                float hz = Mathf.Lerp(820f, 380f, t / durata);
                fase += 2f * Mathf.PI * hz / frequenza;
                float inviluppo = Mathf.Min(1f, t * 300f) * Mathf.Exp(-t * 26f);
                dati[i] = (Mathf.Sin(fase) * 0.8f + Mathf.Sin(fase * 2f) * 0.2f) * inviluppo * 0.6f;
            }
            suono = AudioClip.Create("Plop_Cestino", n, 1, frequenza, false);
            suono.SetData(dati, 0);
            return suono;
        }
    }
}
