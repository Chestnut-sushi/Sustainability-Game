using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using SustainabilityGame.Verde;
using System.Collections.Generic;

namespace SustainabilityGame.Acqua
{
    /// <summary>Water level of the player's bottle, kept between fountains (0 = empty, 1 = full).</summary>
    public static class StatoBorraccia
    {
        public static float Livello;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Livello = 0f; }
    }

    /// <summary>
    /// Drinking fountain.
    ///  - Near the fountain the trigger opens the tap, and the same trigger closes it.
    ///    The tap can be left open: water keeps running after the player has gone.
    ///  - The player's bottle (<see cref="BorracciaGiocatore"/>), held or set down upright under the
    ///    spout, fills while the water runs, up to the brim; its cap comes off while it is there.
    /// The hint and the bar are drawn by <see cref="SustainabilityGame.XR.EtichetteInterazione"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class Fontanella : MonoBehaviour
    {
        public static readonly List<Fontanella> Tutte = new List<Fontanella>();

        [Header("Rubinetto")]
        [Tooltip("Tip of the spout, in the mesh space of this object (Blender axes, from fontanella_build)")]
        public Vector3 beccuccioLocale = new Vector3(0f, 0.256f, 1.035f);
        [Header("Interazione")]
        [Tooltip("Horizontal distance (m) from the spout within which the player uses the fountain")]
        public float distanzaAttivazione = 1.9f;
        [Tooltip("Seconds of running water to fill an empty bottle")]
        public float secondiRiempimento = 4f;
        [Tooltip("Max horizontal distance (m) between the spout and the bottle mouth to catch the water")]
        public float raggioBocca = 0.09f;
        [Tooltip("Max height (m) of the spout above the bottle mouth")]
        public float altezzaMassima = 0.5f;
        [Header("Punteggio")]
        [Tooltip("Radius (m, horizontal, from the spout) of the fountain's invisible area: the use is scored when the player leaves it")]
        public float raggioArea = 3f;
        [Tooltip("Water (fraction of a full bottle) that has to go into the bottle for a refill to count")]
        public float riempimentoMinimo = 0.2f;

        const float VelocitaGetto = 0.3f;        // m/s, start speed of the drops
        const float GravitaGetto = 1.2f;         // gravity modifier of the drops

        public bool Vicino { get; private set; }
        public bool RubinettoAperto { get; private set; }
        /// <summary>The player's bottle is upright under the spout of this fountain.</summary>
        public bool BorracciaSotto { get; private set; }
        public bool StaRiempiendo => RubinettoAperto && BorracciaSotto && !Piena;
        public float Livello => StatoBorraccia.Livello;
        public bool Piena => StatoBorraccia.Livello >= 0.999f;
        /// <summary>The player has a bottle (otherwise the label does not ask for it).</summary>
        public bool HaBorraccia => BorracciaGiocatore.Istanza != null;
        /// <summary>This is the fountain the player is using (the closest one in reach).</summary>
        public bool Attiva => attiva == this;
        public bool MostraEtichetta => Attiva;
        public Vector3 PuntaBeccuccio => transform.TransformPoint(beccuccioLocale);

        ParticleSystem getto;
        float cadutaLibera = -1f;         // spout -> basin, measured once
        float prossimoScatto;             // debounce of the tap toggle
        bool forzaPrima;
        Transform testa;
        readonly List<NearFarInteractor> mani = new List<NearFarInteractor>();

        static Fontanella attiva;
        static int fotogrammaAttiva = -1;
        SustainabilityGame.Interazione.ContornoInteragibile contorno;

        void OnEnable() { Tutte.Add(this); }
        void OnDisable() { Tutte.Remove(this); if (attiva == this) attiva = null; BorracciaSotto = false; }

        void Update()
        {
            if (testa == null) testa = Camera.main != null ? Camera.main.transform : null;
            if (testa == null) return;

            Vector3 punta = PuntaBeccuccio;
            Vector3 d = testa.position - punta; d.y = 0f;
            Vicino = d.magnitude <= distanzaAttivazione && Mathf.Abs(testa.position.y - punta.y) < 2.5f;
            ScegliAttiva();
            BorracciaSotto = ControllaBorraccia(punta);
            // outlined while it is close enough for the trigger to open / close its tap
            if (contorno == null) contorno = SustainabilityGame.Interazione.ContornoInteragibile.Di(gameObject, true);
            contorno.Forzato = Attiva && Vicino;

            // the same trigger opens and closes the tap
            if (Attiva && Vicino && PremutoOra())
            {
                RubinettoAperto = !RubinettoAperto;
                Debug.Log($"[Acqua] {name}: rubinetto {(RubinettoAperto ? "aperto" : "chiuso")}");
                // coming back to close a tap left running stops the water but scores nothing:
                // what was filled during that waste does not count as a good refill
                if (!RubinettoAperto && sprecoPenalizzato) { sprecoPenalizzato = false; riempitoNelUso = 0f; }
            }

            if (StaRiempiendo)
            {
                float prima = StatoBorraccia.Livello;
                StatoBorraccia.Livello = Mathf.Min(1f, prima + Time.deltaTime / Mathf.Max(0.1f, secondiRiempimento));
                riempitoNelUso += StatoBorraccia.Livello - prima;
            }

            ControllaArea(d.magnitude, Mathf.Abs(testa.position.y - punta.y));
            AggiornaGetto(punta);
        }

        // ---- score (Figma "flow": Get Water / Water Waste) ---------------------------------

        bool dentroArea;
        float riempitoNelUso;       // water put into the bottle since the last evaluation
        bool sprecoPenalizzato;     // this running tap has already cost its point

        /// <summary>The use of the fountain is judged when the player leaves its area:
        /// tap left running -1 (once per waste, whatever was used), tap closed after refilling
        /// the reusable bottle +1. Opening and closing without taking water gives nothing.</summary>
        void ControllaArea(float distanza, float dislivello)
        {
            bool dentro = distanza <= raggioArea && dislivello < 2.5f;
            if (dentroArea && !dentro) ValutaUso();
            dentroArea = dentro;
        }

        void ValutaUso()
        {
            if (RubinettoAperto)
            {
                if (!sprecoPenalizzato)
                {
                    sprecoPenalizzato = true;
                    SustainabilityGame.Punteggio.GestorePunteggio.Aggiungi(-1, "Fountain left running");
                }
            }
            else if (riempitoNelUso >= riempimentoMinimo)
                SustainabilityGame.Punteggio.GestorePunteggio.Aggiungi(+1, "Reusable bottle refilled");
            riempitoNelUso = 0f;
        }

        /// <summary>Bottle upright with its mouth under the spout (a bit more room to stay than to enter).</summary>
        bool ControllaBorraccia(Vector3 punta)
        {
            var b = BorracciaGiocatore.Istanza;
            if (b == null || !b.isActiveAndEnabled || !b.Dritta) return false;
            Vector3 v = punta - b.Bocca;
            float raggio = raggioBocca * (BorracciaSotto ? 1.3f : 1f);
            return v.y > 0.005f && v.y < altezzaMassima && new Vector2(v.x, v.z).magnitude < raggio;
        }

        /// <summary>Once per frame: the closest fountain within reach is the one the trigger talks to.</summary>
        static void ScegliAttiva()
        {
            if (fotogrammaAttiva == Time.frameCount) return;
            fotogrammaAttiva = Time.frameCount;
            attiva = null; float md = float.MaxValue;
            var cam = Camera.main != null ? Camera.main.transform : null;
            if (cam == null) return;
            foreach (var f in Tutte)
            {
                if (f == null) continue;
                Vector3 d = cam.position - f.PuntaBeccuccio; d.y = 0f;
                float m = d.magnitude;
                if (m <= f.distanzaAttivazione && Mathf.Abs(cam.position.y - f.PuntaBeccuccio.y) < 2.5f && m < md) { md = m; attiva = f; }
            }
        }

        // ---- input -------------------------------------------------------------------------

        /// <summary>Trigger pressed this frame on a free hand or on the hand holding the bottle
        /// (a hand holding something else does not count).</summary>
        bool PremutoOra()
        {
            bool forza = SustainabilityGame.XR.SimulatoreVRDesktop.ForzaGrilletto;
            bool premuto = forza && !forzaPrima;
            forzaPrima = forza;
            if (mani.Count == 0)
                mani.AddRange(FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            var b = BorracciaGiocatore.Istanza;
            // drinking from the bottle: the trigger of the hand holding it is for the bottle, not the tap
            bool bere = b != null && (b.PuoBere || b.StaBevendo);
            if (bere) premuto = false;
            foreach (var m in mani)
            {
                if (m == null || (b != null && b.StaBevendo)) continue;
                if (m.hasSelection && (b == null || b.Presa == null || !m.IsSelecting(b.Presa))) continue;
                if (bere && m.hasSelection) continue;   // the hand holding the bottle drinks
                if (m.activateInput.ReadWasPerformedThisFrame()) premuto = true;
            }
            // the simulated trigger can reach the hand a frame later: one press, one toggle
            if (!premuto || Time.unscaledTime < prossimoScatto) return false;
            prossimoScatto = Time.unscaledTime + 0.3f;
            return true;
        }

        // ---- water -------------------------------------------------------------------------

        void AggiornaGetto(Vector3 punta)
        {
            if (getto == null)
            {
                if (!RubinettoAperto) return;
                CreaGetto();
            }
            if (RubinettoAperto && !getto.isEmitting) getto.Play();
            else if (!RubinettoAperto && getto.isEmitting) getto.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            if (!RubinettoAperto) return;

            // the drops die at the bottle mouth, or in the basin when there is no bottle
            if (cadutaLibera < 0f) cadutaLibera = MisuraCaduta(punta);
            float caduta = BorracciaSotto ? Mathf.Max(0.01f, punta.y - BorracciaGiocatore.Istanza.Bocca.y) : cadutaLibera;
            var main = getto.main;
            main.startLifetime = TempoCaduta(caduta);
        }

        float MisuraCaduta(Vector3 punta)
        {
            var colpi = Physics.RaycastAll(punta + Vector3.down * 0.01f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore);
            var b = BorracciaGiocatore.Istanza;
            float best = 0.45f;
            bool trovato = false;
            foreach (var c in colpi)
            {
                if (b != null && c.transform.IsChildOf(b.transform)) continue;
                if (!trovato || c.distance < best) { best = c.distance; trovato = true; }
            }
            return Mathf.Clamp(best, 0.05f, 2f);
        }

        static float TempoCaduta(float h)
        {
            float g = 9.81f * GravitaGetto, v = VelocitaGetto;
            return (-v + Mathf.Sqrt(v * v + 2f * g * h)) / g;
        }

        void CreaGetto()
        {
            var punto = new GameObject("Getto_Rubinetto").transform;
            punto.SetParent(transform, true);
            punto.position = PuntaBeccuccio;
            punto.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            getto = CreaGetto(punto, GestoreVerde.Istanza != null ? GestoreVerde.Istanza.materialeParticelle : null);
        }

        /// <summary>Thin stream of drops from the tap; their lifetime is set so they die where they land.</summary>
        static ParticleSystem CreaGetto(Transform punto, Material materiale)
        {
            var go = new GameObject("Getto_Acqua");
            go.transform.SetParent(punto, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.16f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(VelocitaGetto * 0.85f, VelocitaGetto * 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.8f, 1f, 0.9f), new Color(0.85f, 0.95f, 1f, 0.75f));
            main.gravityModifier = GravitaGetto;
            main.maxParticles = 600;

            var emission = ps.emission;
            emission.rateOverTime = 220f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 1.5f;
            shape.radius = 0.006f;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 3.5f;
            if (materiale != null) r.sharedMaterial = materiale;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

    }
}
