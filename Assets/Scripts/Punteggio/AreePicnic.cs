using System.Collections.Generic;
using SustainabilityGame.Picnic;
using SustainabilityGame.Rifiuti;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace SustainabilityGame.Punteggio
{
    /// <summary>
    /// Invisible areas around the picnic tables (tables close to each other make one area).
    /// After eating or drinking inside an area, the player is judged when leaving it:
    /// no leftover (napkin, empty bottle) left inside +1, leftovers left inside -1.
    /// Coming back to pick them up cleans the area but does not change that score;
    /// eating there again opens a new evaluation.
    /// </summary>
    [DisallowMultipleComponent]
    public class AreePicnic : MonoBehaviour
    {
        [Tooltip("How far (m, horizontally) the area reaches beyond the tables")]
        public float margine = 4f;

        class Area
        {
            public readonly List<Bounds> tavoli = new List<Bounds>();
            public bool dentro;
            public bool consumato;   // the player ate or drank here since the last evaluation
            public readonly List<GameObject> avanzi = new List<GameObject>();

            public bool Contiene(Vector3 p)
            {
                foreach (var b in tavoli)
                    if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z) return true;
                return false;
            }
        }

        static AreePicnic istanza;
        readonly List<Area> aree = new List<Area>();
        int tavoliNoti = -1;
        Transform testa;

        void Awake() { istanza = this; }
        void OnDestroy() { if (istanza == this) istanza = null; }

        /// <summary>Called when the player finishes eating or drinking at <paramref name="dove"/>;
        /// <paramref name="avanzo"/> is what was left in the hand (may be null).</summary>
        public static void Consumato(Vector3 dove, GameObject avanzo)
        {
            if (istanza == null) return;
            istanza.Costruisci();
            foreach (var a in istanza.aree)
            {
                if (!a.Contiene(dove)) continue;
                a.consumato = true;
                a.dentro = true;
                if (avanzo != null) a.avanzi.Add(avanzo);
                Debug.Log("[Picnic] pasto nell'area picnic: valutato all'uscita");
                return;
            }
        }

        /// <summary>One area per group of tables whose areas touch.</summary>
        void Costruisci()
        {
            if (tavoliNoti == TavoloPicnic.Tutti.Count) return;
            tavoliNoti = TavoloPicnic.Tutti.Count;
            aree.Clear();
            foreach (var t in TavoloPicnic.Tutti)
            {
                if (t == null) continue;
                var b = t.Limiti;
                b.Expand(new Vector3(margine * 2f, 0f, margine * 2f));
                var nuova = new Area();
                nuova.tavoli.Add(b);
                // merge with every area it overlaps
                for (int i = aree.Count - 1; i >= 0; i--)
                {
                    if (!Tocca(aree[i], b)) continue;
                    nuova.tavoli.AddRange(aree[i].tavoli);
                    aree.RemoveAt(i);
                }
                aree.Add(nuova);
            }
        }

        static bool Tocca(Area a, Bounds b)
        {
            foreach (var x in a.tavoli)
                if (x.min.x <= b.max.x && x.max.x >= b.min.x && x.min.z <= b.max.z && x.max.z >= b.min.z) return true;
            return false;
        }

        void Update()
        {
            if (testa == null) testa = Camera.main != null ? Camera.main.transform : null;
            if (testa == null) return;
            Costruisci();
            foreach (var a in aree)
            {
                bool dentro = a.Contiene(testa.position);
                if (a.dentro && !dentro && a.consumato) Valuta(a);
                a.dentro = dentro;
            }
        }

        static void Valuta(Area a)
        {
            int lasciati = 0;
            foreach (var go in a.avanzi)
                if (Lasciato(a, go)) lasciati++;
            if (lasciati > 0) GestorePunteggio.Aggiungi(-1, "Litter left at the picnic");
            else GestorePunteggio.Aggiungi(+1, "Picnic area left clean");
            a.consumato = false;
            a.avanzi.Clear();
        }

        /// <summary>Still lying inside the area: not thrown away, not carried off in a hand.</summary>
        static bool Lasciato(Area a, GameObject go)
        {
            if (go == null || !go.activeInHierarchy) return false;
            var r = go.GetComponent<Rifiuto>();
            if (r != null && r.Smaltito) return false;
            var presa = go.GetComponent<XRGrabInteractable>();
            if (presa != null && presa.isSelected) return false;
            return a.Contiene(go.transform.position);
        }
    }
}
