using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SustainabilityGame.Acqua
{
    /// <summary>
    /// Figma "flow", Water Waste: a fountain left running for more than <see cref="secondiSoglia"/>
    /// consecutive seconds dries the lake.
    ///  - The water surface (with its lily pads) sinks into the mud basin, so the visible water
    ///    shrinks towards the middle; meanwhile the mud and the reeds fade to the dry colours.
    ///  - At the end the half-full lake is replaced by the empty one (Parco_Lago_Vuoto in Blender).
    /// It happens once: the lake stays dry for the rest of the game.
    /// The scene objects are prepared by Sustainability → Prepara prosciugamento lago.
    /// </summary>
    [DisallowMultipleComponent]
    public class ProsciugamentoLago : MonoBehaviour
    {
        public static ProsciugamentoLago Istanza { get; private set; }

        [Header("Oggetti")]
        [Tooltip("Half-full lake (Parco_Statico_Stagno_V2), without water")]
        public GameObject lagoSemipieno;
        [Tooltip("Water surface and lily pads of the half-full lake")]
        public Transform acqua;
        [Tooltip("Empty lake (Parco_Statico_Stagno_V3), hidden until the lake dries")]
        public GameObject lagoVuoto;

        [Header("Tempi")]
        [Tooltip("Consecutive seconds of running water that dry the lake")]
        public float secondiSoglia = 60f;
        [Tooltip("Length of the drying animation (s)")]
        public float durata = 12f;
        [Tooltip("How far the water sinks (m): from its level down past the bottom of the mud")]
        public float abbassamento = 0.95f;

        [Header("Colori")]
        [Tooltip("Material of the half-full lake that dries up → colour it fades to")]
        public string fango = "ST_Fango";
        public Color coloreFangoSecco = new Color(0.634f, 0.537f, 0.424f);   // ST_Argine
        public string canne = "ST_Canna";
        public Color coloreCanneSecche = new Color(0.809f, 0.748f, 0.584f);  // ST_Canna_Secca

        /// <summary>The drying animation has started (or ended).</summary>
        public bool InCorso { get; private set; }
        public bool Prosciugato { get; private set; }
        /// <summary>Longest current run of open tap among the fountains (s), for debugging.</summary>
        public float SecondiAperta { get; private set; }

        public static event System.Action AlProsciugamento;

        readonly Dictionary<Fontanella, float> aperte = new Dictionary<Fontanella, float>();

        void Awake()
        {
            Istanza = this;
            if (lagoVuoto != null) lagoVuoto.SetActive(false);
        }

        void OnDestroy() { if (Istanza == this) Istanza = null; }

        void Update()
        {
            if (InCorso) return;
            float max = 0f;
            foreach (var f in Fontanella.Tutte)
            {
                if (f == null) continue;
                float t = 0f;
                if (f.RubinettoAperto) { aperte.TryGetValue(f, out t); t += Time.deltaTime; }
                aperte[f] = t;   // closing the tap starts the count again
                if (t > max) max = t;
            }
            SecondiAperta = max;
            if (max > secondiSoglia) Prosciuga();
        }

        /// <summary>Starts the drying animation (once).</summary>
        public void Prosciuga()
        {
            if (InCorso) return;
            InCorso = true;
            Debug.Log("[Lago] Fontana aperta da più di " + secondiSoglia + " s: il lago si prosciuga");
            StartCoroutine(Animazione());
        }

        IEnumerator Animazione()
        {
            var r = lagoSemipieno != null ? lagoSemipieno.GetComponent<Renderer>() : null;
            int iFango = Indice(r, fango), iCanne = Indice(r, canne);
            Color fango0 = Colore(r, iFango), canne0 = Colore(r, iCanne);
            var mpb = new MaterialPropertyBlock();
            Vector3 partenza = acqua != null ? acqua.position : Vector3.zero;

            for (float t = 0f; t < durata; t += Time.deltaTime)
            {
                float k = t / durata;
                // slow start, then the level drops steadily and slows down at the bottom
                float livello = Mathf.SmoothStep(0f, 1f, k);
                if (acqua != null) acqua.position = partenza + Vector3.down * abbassamento * livello;
                // the wet mud and the reeds dry a little behind the water
                float secco = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, k));
                Tinta(r, mpb, iFango, Color.Lerp(fango0, coloreFangoSecco, secco));
                Tinta(r, mpb, iCanne, Color.Lerp(canne0, coloreCanneSecche, secco));
                yield return null;
            }

            if (lagoVuoto != null) lagoVuoto.SetActive(true);
            if (lagoSemipieno != null) lagoSemipieno.SetActive(false);
            Prosciugato = true;
            AlProsciugamento?.Invoke();
            Debug.Log("[Lago] Lago prosciugato");
        }

        static int Indice(Renderer r, string nome)
        {
            if (r == null) return -1;
            var m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++) if (m[i] != null && m[i].name == nome) return i;
            return -1;
        }

        static Color Colore(Renderer r, int i)
        {
            if (r == null || i < 0) return Color.white;
            var m = r.sharedMaterials[i];
            return m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
        }

        static void Tinta(Renderer r, MaterialPropertyBlock mpb, int i, Color c)
        {
            if (r == null || i < 0) return;
            r.GetPropertyBlock(mpb, i);
            mpb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(mpb, i);
        }
    }
}
