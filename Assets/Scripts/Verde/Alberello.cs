using System;
using System.Collections;
using UnityEngine;

namespace SustainabilityGame.Verde
{
    /// <summary>A sapling in the park lawn. Watering it for a few seconds turns it into a
    /// full-size park tree. Added automatically on import (Blender property tipo = "alberello").</summary>
    [DisallowMultipleComponent]
    public class Alberello : MonoBehaviour
    {
        [Tooltip("Name of the adult tree model (Blender property albero_adulto)")]
        public string alberoAdulto = "Albero_latifoglia_A";
        public float raggioChiomaAdulta = 2.3f;
        [Tooltip("Where the adult tree grows (empty Slot_Albero_XX)")]
        public Transform puntoCrescita;
        [Tooltip("Seconds of continuous watering needed")]
        public float secondiAnnaffiatura = 3f;

        /// <summary>Raised when a sapling has become a tree: for scores and feedback later.</summary>
        public static event Action<Alberello, GameObject> AlberoCresciuto;

        public float Progresso { get; private set; }            // 0..1
        public bool Cresciuto { get; private set; }
        public bool InCrescita { get; private set; }
        public bool Disponibile => !Cresciuto && !InCrescita && isActiveAndEnabled;
        public GameObject Albero { get; private set; }

        Renderer rend;

        /// <summary>Every sapling in the scene (registered while enabled).</summary>
        public static readonly System.Collections.Generic.List<Alberello> Tutti = new System.Collections.Generic.List<Alberello>();

        void Awake() { rend = GetComponent<Renderer>(); }
        void OnEnable() { if (!Tutti.Contains(this)) Tutti.Add(this); }
        void OnDisable() { Tutti.Remove(this); }

        public Vector3 Centro => rend != null ? rend.bounds.center : transform.position;

        SustainabilityGame.Interazione.ContornoInteragibile contorno;

        /// <summary>Green outline, as for a hovered object: shown while the held watering can
        /// points at it (<see cref="Annaffiatoio"/>). Only while it can still be watered.</summary>
        public bool Evidenziato
        {
            set
            {
                if (contorno == null) contorno = SustainabilityGame.Interazione.ContornoInteragibile.Di(gameObject, true);
                contorno.Forzato = value && Disponibile;
            }
        }

        /// <summary>Sapling the ray along <paramref name="origine"/>'s forward meets first, within
        /// <paramref name="distanzaMassima"/>, if nothing solid is in the way (the held object and the
        /// player are ignored). Saplings have no collider: their bounds are tested instead.</summary>
        public static Alberello Puntato(Transform origine, Transform tenuto, float distanzaMassima)
        {
            if (origine == null) return null;
            var raggio = new Ray(origine.position, origine.forward);
            Alberello migliore = null; float md = distanzaMassima;
            foreach (var a in Tutti)
            {
                if (a == null || !a.Disponibile || a.rend == null) continue;
                var b = a.rend.bounds; b.Expand(0.25f);
                if (b.IntersectRay(raggio, out float d) && d < md) { md = d; migliore = a; }
            }
            if (migliore == null) return null;
            // something solid before the sapling hides it
            int n = Physics.RaycastNonAlloc(raggio, colpi, md, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = colpi[i].collider;
                if (tenuto != null && col.transform.IsChildOf(tenuto)) continue;
                if (col.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;
                return null;
            }
            return migliore;
        }

        static readonly RaycastHit[] colpi = new RaycastHit[16];

        /// <summary>Adds watering time; returns true when the sapling has had enough.</summary>
        public bool Annaffia(float dt)
        {
            if (!Disponibile) return false;
            Progresso = Mathf.Clamp01(Progresso + dt / Mathf.Max(0.01f, secondiAnnaffiatura));
            return Progresso >= 1f;
        }

        /// <summary>Watering stopped before the end: it has to start again.</summary>
        public void Interrompi() { if (Disponibile) Progresso = 0f; }

        /// <summary>Grows the adult tree from the model, with a short animation.</summary>
        public void Cresci(GameObject modello, Material materialeParticelle)
        {
            if (!Disponibile || modello == null) return;
            StartCoroutine(Crescita(modello, materialeParticelle));
        }

        IEnumerator Crescita(GameObject modello, Material materialeParticelle)
        {
            InCrescita = true;
            Vector3 punto = puntoCrescita != null ? puntoCrescita.position : transform.position;
            punto.y = transform.position.y;

            // root aligned with the world (for the collider), the model keeps its import rotation
            var radice = new GameObject("Albero_cresciuto_" + name.Replace("Alberello_", ""));
            radice.transform.SetParent(transform.parent, true);
            radice.transform.SetPositionAndRotation(punto, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            var albero = Instantiate(modello, radice.transform, false);
            albero.name = modello.name;
            albero.transform.localPosition = Vector3.zero;
            albero.transform.localRotation = modello.transform.localRotation;
            var tronco = radice.AddComponent<CapsuleCollider>();
            tronco.center = new Vector3(0f, 1.5f, 0f);
            tronco.height = 3f;
            tronco.radius = 0.3f;
            radice.isStatic = false;
            Albero = radice;

            float scalaFinale = UnityEngine.Random.Range(0.8f, 0.88f);   // same range as the park trees
            Vector3 scalaAlberello = transform.localScale;
            EffettiVerde.Foglie(punto + Vector3.up * 0.6f, materialeParticelle);

            const float durata = 1.6f;
            for (float t = 0f; t < durata; t += Time.deltaTime)
            {
                float k = t / durata;
                radice.transform.localScale = Vector3.one * (scalaFinale * Mathf.LerpUnclamped(0.1f, 1f, EaseOutBack(k)));
                transform.localScale = scalaAlberello * Mathf.Clamp01(1f - k * 3f);   // sapling shrinks away
                yield return null;
            }
            radice.transform.localScale = Vector3.one * scalaFinale;
            if (rend != null) rend.enabled = false;
            transform.localScale = scalaAlberello;

            InCrescita = false;
            Cresciuto = true;
            Progresso = 1f;
            Debug.Log($"[Verde] {name} è diventato {modello.name}");
            AlberoCresciuto?.Invoke(this, radice);
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        // reset the static event between Play sessions when domain reload is disabled
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void AzzeraAllAvvio() { AlberoCresciuto = null; }
    }
}
