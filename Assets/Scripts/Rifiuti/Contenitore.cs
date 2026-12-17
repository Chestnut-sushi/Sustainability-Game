using UnityEngine;

namespace SustainabilityGame.Rifiuti
{
    /// <summary>A bin. Recycling bins have a category; ordinary bins are "Generico".
    /// For now every bin accepts every item: the category is only recorded.</summary>
    [DisallowMultipleComponent]
    public class Contenitore : MonoBehaviour
    {
        public CategoriaRifiuto categoria = CategoriaRifiuto.Generico;
        [Tooltip("Where thrown items fly to (the open mouth). Falls back to the top of the bin.")]
        public Transform bocca;

        public Vector3 PuntoGetto
        {
            get
            {
                if (bocca != null) return bocca.position;
                var r = GetComponent<Renderer>();
                if (r != null) return new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z);
                return transform.position + Vector3.up;
            }
        }

        public Vector3 Centro
        {
            get
            {
                var r = GetComponent<Renderer>();
                return r != null ? r.bounds.center : transform.position;
            }
        }

        public bool Differenziata => categoria != CategoriaRifiuto.Generico;

        /// <summary>Top of the visible bin, in world space.</summary>
        public float Sommita
        {
            get
            {
                var r = GetComponent<Renderer>();
                return r != null ? r.bounds.max.y : transform.position.y + 1f;
            }
        }

        /// <summary>Every bin in the scene (registered while enabled).</summary>
        public static readonly System.Collections.Generic.List<Contenitore> Tutti = new System.Collections.Generic.List<Contenitore>();
        [Tooltip("How far around the bin an item let go still counts as thrown in (m)")]
        public float margineZona = 0.35f;

        void OnEnable() { if (!Tutti.Contains(this)) Tutti.Add(this); }
        void OnDisable() { Tutti.Remove(this); }

        void Start()
        {
            // collection zone: a world-aligned trigger just over the bin; litter that falls or is let go
            // inside it ends up in this bin
            var r = GetComponent<Renderer>();
            if (r == null) return;
            var b = r.bounds;
            // from a little under the mouth (or the rim) to a little above the top of the bin
            // (recycling bins have their lids open above the mouth), and wide enough to count an item
            // let go while leaning over the bin
            float basso = (bocca != null ? bocca.position.y : b.max.y) - 0.3f;
            float alto = b.max.y + 0.4f;
            var zona = new GameObject(name + "_Zona_Raccolta");
            zona.transform.position = new Vector3(b.center.x, (basso + alto) * 0.5f, b.center.z);
            var box = zona.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(b.size.x + margineZona * 2f, alto - basso, b.size.z + margineZona * 2f);
            zona.AddComponent<ZonaRaccolta>().contenitore = this;
            this.zona = box;
            contorno = SustainabilityGame.Interazione.ContornoInteragibile.Di(gameObject, true);
        }

        SustainabilityGame.Interazione.ContornoInteragibile contorno;

        void Update()
        {
            // outlined while it is where a held piece of litter would go if let go now
            if (contorno != null) contorno.Forzato = Bersagli().Contains(this);
        }

        static readonly System.Collections.Generic.List<Contenitore> bersagli = new System.Collections.Generic.List<Contenitore>();
        static int fotogramma = -1;
        static UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor[] mani;

        /// <summary>The bins the hands holding litter target this frame: the one the litter is over, or
        /// else the one the hand points at.</summary>
        static System.Collections.Generic.List<Contenitore> Bersagli()
        {
            if (fotogramma == Time.frameCount) return bersagli;
            fotogramma = Time.frameCount;
            bersagli.Clear();
            if (mani == null || mani.Length == 0 || System.Array.Exists(mani, m => m == null))
                mani = FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(FindObjectsSortMode.None);
            foreach (var mano in mani)
            {
                if (mano == null || !mano.isActiveAndEnabled || !mano.hasSelection) continue;
                var r = (mano.interactablesSelected[0] as Component)?.GetComponent<Rifiuto>();
                if (r == null || r.Smaltito) continue;
                var b = CheContiene(r.Centro);
                if (b == null) b = Puntato(mano.transform, r);
                if (b != null) bersagli.Add(b);
            }
            return bersagli;
        }

        BoxCollider zona;

        [Tooltip("How far a bin can be pointed at with litter in hand to throw it in (m)")]
        public float distanzaPuntamento = 6f;

        /// <summary>The point is inside this bin's collection zone.</summary>
        public bool Contiene(Vector3 p) => zona != null && zona.bounds.Contains(p);

        /// <summary>The bin whose collection zone holds the point (the closest one when zones of
        /// bins standing side by side overlap), or null.</summary>
        public static Contenitore CheContiene(Vector3 p)
        {
            Contenitore migliore = null; float md = float.MaxValue;
            foreach (var c in Tutti)
            {
                if (c == null || !c.Contiene(p)) continue;
                Vector3 d = c.Centro - p; d.y = 0f;
                if (d.magnitude < md) { md = d.magnitude; migliore = c; }
            }
            return migliore;
        }

        static readonly RaycastHit[] colpi = new RaycastHit[16];

        /// <summary>The bin the hand ray points at (the first solid thing it hits), or null. The held
        /// item and the player's own rig are skipped.</summary>
        public static Contenitore Puntato(Transform origine, Component tenuto)
        {
            if (origine == null || Tutti.Count == 0) return null;
            float massimo = 0f;
            foreach (var c in Tutti) if (c != null) massimo = Mathf.Max(massimo, c.distanzaPuntamento);
            int n = Physics.RaycastNonAlloc(origine.position, origine.forward, colpi, massimo, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(colpi, 0, n, Comparer.Istanza);
            for (int i = 0; i < n; i++)
            {
                var col = colpi[i].collider;
                if (tenuto != null && col.transform.IsChildOf(tenuto.transform)) continue;
                if (col.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;
                var bidone = col.GetComponentInParent<Contenitore>();
                if (bidone == null || colpi[i].distance > bidone.distanzaPuntamento) return null;
                return bidone;
            }
            return null;
        }

        class Comparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly Comparer Istanza = new Comparer();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }

}
