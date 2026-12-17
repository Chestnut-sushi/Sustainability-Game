using System.Collections.Generic;
using UnityEngine;

namespace SustainabilityGame.Picnic
{
    /// <summary>
    /// One of the picnic tables, where the blanket can be spread (<see cref="CopertaDistendibile"/>).
    /// The tables are part of the park's merged static mesh (Parco_Statico_Picnic), so each one has an
    /// invisible copy of its own pieces (MeshRenderer disabled), used only to draw its green outline
    /// while a hand holding the blanket points at it. The object sits at the middle of the table top,
    /// on its surface, with local X along the planks.
    /// Created in the editor from the static mesh (the setup is kept in the scene).
    /// </summary>
    [DisallowMultipleComponent]
    public class TavoloPicnic : MonoBehaviour
    {
        public static readonly List<TavoloPicnic> Tutti = new List<TavoloPicnic>();

        [Tooltip("Size of the table top (m): x along the planks, y across them")]
        public Vector2 misuraPiano = new Vector2(1.8f, 0.75f);
        [Tooltip("How far the table can be pointed at to spread the blanket on it (m)")]
        public float distanzaPuntamento = 6f;

        /// <summary>The blanket spread on it, if any.</summary>
        public CopertaDistendibile Coperta { get; internal set; }
        public bool Libero => Coperta == null;

        SustainabilityGame.Interazione.ContornoInteragibile contorno;
        Bounds limiti;
        bool limitiPronti;

        void OnEnable() { Tutti.Add(this); }
        void OnDisable() { Tutti.Remove(this); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Azzera() { Tutti.Clear(); }

        void Start()
        {
            contorno = SustainabilityGame.Interazione.ContornoInteragibile.Di(gameObject);
        }

        /// <summary>Green outline, as for a hovered object.</summary>
        public bool Evidenziato
        {
            set
            {
                if (contorno == null) contorno = SustainabilityGame.Interazione.ContornoInteragibile.Di(gameObject);
                contorno.Forzato = value;
            }
        }

        /// <summary>World bounds of the table (top, benches, legs).</summary>
        public Bounds Limiti
        {
            get
            {
                if (!limitiPronti)
                {
                    var mf = GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var mb = mf.sharedMesh.bounds;
                        limiti = new Bounds(transform.TransformPoint(mb.center), Vector3.zero);
                        for (int i = 0; i < 8; i++)
                            limiti.Encapsulate(transform.TransformPoint(mb.center + Vector3.Scale(mb.extents,
                                new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                    }
                    else limiti = new Bounds(transform.position, new Vector3(2f, 1.6f, 2f));
                    limitiPronti = true;
                }
                return limiti;
            }
        }

        static readonly RaycastHit[] colpi = new RaycastHit[32];

        /// <summary>Free table the hand points at (its ray along <paramref name="origine"/>'s forward),
        /// ignoring the object it is holding and the player. Null if the ray meets something else first.</summary>
        public static TavoloPicnic Puntato(Transform origine, Transform tenuto)
        {
            if (origine == null || Tutti.Count == 0) return null;
            float massimo = 0f;
            foreach (var t in Tutti) if (t != null) massimo = Mathf.Max(massimo, t.distanzaPuntamento);
            int n = Physics.RaycastNonAlloc(origine.position, origine.forward, colpi, massimo, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(colpi, 0, n, OrdinePerDistanza.Istanza);
            for (int i = 0; i < n; i++)
            {
                var col = colpi[i].collider;
                if (tenuto != null && col.transform.IsChildOf(tenuto)) continue;
                if (col.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;
                // the tables are in the static picnic mesh: the hit point says which one
                foreach (var t in Tutti)
                {
                    if (t == null || !t.Libero) continue;
                    var b = t.Limiti; b.Expand(0.1f);
                    if (b.Contains(colpi[i].point) && colpi[i].distance <= t.distanzaPuntamento) return t;
                }
                return null;
            }
            return null;
        }

        class OrdinePerDistanza : IComparer<RaycastHit>
        {
            public static readonly OrdinePerDistanza Istanza = new OrdinePerDistanza();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
