using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit;

namespace SustainabilityGame.Rifiuti
{
    /// <summary>A piece of litter. The import postprocessor adds it together with a Rigidbody and an
    /// XRGrabInteractable: it is picked up with the grip of a controller (in VR or simulated) and
    /// thrown away by letting it go over a bin (see ZonaRaccolta) or while pointing at one.</summary>
    [DisallowMultipleComponent]
    public class Rifiuto : MonoBehaviour
    {
        /// <summary>How the item is held in the hand.</summary>
        public enum ModoInMano
        {
            /// <summary>Keeps the pose it had relative to the hand when picked up, so it is seen
            /// as it was on the ground (the models are made to be seen from above).</summary>
            Normale,
            /// <summary>Hangs from <see cref="puntoPresa"/> (the handles of a shopping bag), upright,
            /// its top side facing the player.</summary>
            Appeso,
            /// <summary>Hangs from <see cref="puntoPresa"/> (the stem of a banana peel) with
            /// <see cref="meshInMano"/> (the flaps bent down) in place of the flat mesh.</summary>
            Floscio
        }

        public CategoriaRifiuto categoria = CategoriaRifiuto.Indifferenziato;
        [Tooltip("Readable type, e.g. \"Bottiglia verde\"")]
        public string tipo = "";

        [Header("In mano (set on import)")]
        public ModoInMano modoInMano = ModoInMano.Normale;
        [Tooltip("Where it is held (handles, stem), in local space. Appeso and Floscio only")]
        public Vector3 puntoPresa;
        [Tooltip("Mesh shown while held (Floscio: the banana peel with its flaps hanging down)")]
        public Mesh meshInMano;

        /// <summary>Left in the hand after eating or drinking (see Cibo): it belongs to the picnic
        /// scoring, not to the sorting counters.</summary>
        [HideInInspector] public bool avanzoCibo;

        public bool Smaltito { get; private set; }
        /// <summary>True while a controller is holding it.</summary>
        public bool InMano => presa != null && presa.isSelected;
        public XRGrabInteractable Presa => presa;

        XRGrabInteractable presa;
        Rigidbody corpo;
        Vector3 posizioneOriginale;
        Quaternion rotazioneOriginale;

        void Awake()
        {
            presa = GetComponent<XRGrabInteractable>();
            corpo = GetComponent<Rigidbody>();
            posizioneOriginale = transform.position;
            rotazioneOriginale = transform.rotation;
            if (presa != null)
            {
                ConfiguraPresa();
                presa.selectEntered.AddListener(_ => Preso());
                presa.selectExited.AddListener(Rilasciato);
            }
        }

        MeshFilter filtro;
        Mesh meshOriginale;

        void ConfiguraPresa()
        {
            if (modoInMano == ModoInMano.Normale)
            {
                // grabbed with the ray from above, it stays as it was seen: top side towards the eyes
                presa.matchAttachRotation = true;
                return;
            }
            // held by a fixed point, hanging: the rotation is set here, not by the hand
            var attacco = new GameObject("_Presa_Rifiuto").transform;
            attacco.SetParent(transform, false);
            attacco.localPosition = puntoPresa;
            presa.attachTransform = attacco;
            presa.useDynamicAttach = false;
            presa.trackRotation = false;
            filtro = GetComponent<MeshFilter>();
            if (filtro != null) meshOriginale = filtro.sharedMesh;
            centroLocale = meshOriginale != null ? meshOriginale.bounds.center : Vector3.zero;
        }

        Vector3 centroLocale;

        void Update()
        {
            if (modoInMano == ModoInMano.Normale || !InMano) return;
            var testa = Camera.main != null ? Camera.main.transform : null;
            if (testa == null) return;
            // top side (local +Z, Blender up) towards the player, the held point up
            Vector3 versoTesta = testa.position - transform.TransformPoint(puntoPresa);
            versoTesta.y = 0f;
            if (versoTesta.sqrMagnitude < 1e-4f) versoTesta = -testa.forward;
            versoTesta.y = 0f;
            if (versoTesta.sqrMagnitude < 1e-4f) return;
            // Appeso: from the middle of the bag towards the handles, in the plane of the bag
            Vector3 suLocale = modoInMano == ModoInMano.Appeso
                ? new Vector3(puntoPresa.x - centroLocale.x, puntoPresa.y - centroLocale.y, 0f)
                : Vector3.forward;
            Vector3 davantiLocale = modoInMano == ModoInMano.Appeso ? Vector3.forward : Vector3.up;
            if (suLocale.sqrMagnitude < 1e-6f) suLocale = Vector3.up;
            Quaternion obiettivo = Quaternion.LookRotation(versoTesta.normalized, Vector3.up)
                                   * Quaternion.Inverse(Quaternion.LookRotation(davantiLocale, suLocale.normalized));
            // a little swing instead of a rigid snap
            transform.rotation = Quaternion.Slerp(transform.rotation, obiettivo, 1f - Mathf.Exp(-12f * Time.deltaTime));
        }

        [Tooltip("Scale while held: litter models are enlarged to be readable on the ground, so they would look huge in the hand")]
        public float scalaInMano = 0.5f;
        Vector3 scalaOriginale;
        bool rimpicciolito;

        void Preso()
        {
            if (filtro != null && meshInMano != null) filtro.sharedMesh = meshInMano;
            if (rimpicciolito) return;
            scalaOriginale = transform.localScale;
            var s = scalaOriginale * scalaInMano;
            transform.localScale = s;
            presa.SetTargetLocalScale(s);
            rimpicciolito = true;
        }

        void OnDestroy()
        {
            if (presa != null) presa.selectExited.RemoveAllListeners();
        }

        /// <summary>Litter lies still where it was placed until someone picks it up; once let go it
        /// is a normal physics object (it falls, rolls, can be thrown).</summary>
        void Rilasciato(SelectExitEventArgs args)
        {
            if (filtro != null && meshOriginale != null) filtro.sharedMesh = meshOriginale;
            if (rimpicciolito) { transform.localScale = scalaOriginale; rimpicciolito = false; }
            if (corpo == null || Smaltito) return;
            corpo.isKinematic = false;
            corpo.useGravity = true;
            // let go away from the bins while the hand points at one: it flies into that bin
            // (let go over a bin, the bin's collection zone takes it, see ZonaRaccolta)
            if (args == null || args.isCanceled || args.interactorObject == null) return;
            if (Contenitore.CheContiene(Centro) != null) return;
            var bidone = Contenitore.Puntato(args.interactorObject.transform, this);
            if (bidone == null) return;
            RegistroRifiuti.Registra(this, bidone);
            Getta(bidone);
        }

        /// <summary>Centre of the visible mesh.</summary>
        public Vector3 Centro
        {
            get
            {
                var r = GetComponent<Renderer>();
                return r != null ? r.bounds.center : transform.position;
            }
        }

        public void SegnaSmaltito()
        {
            Smaltito = true;
            if (presa != null && presa.isSelected && presa.interactionManager != null)
                presa.interactionManager.CancelInteractableSelection((IXRSelectInteractable)presa);
            gameObject.SetActive(false);
        }

        /// <summary>Thrown into a bin: it stops being a physics object, flies up over the bin's mouth
        /// (like an object put into the picnic basket), drops into it shrinking a little, a soft thud,
        /// and only then disappears. So the player sees which bin it ended up in.</summary>
        public void Getta(Contenitore bidone)
        {
            if (Smaltito || bidone == null) return;
            Smaltito = true;
            if (presa != null && presa.isSelected && presa.interactionManager != null)
                presa.interactionManager.CancelInteractableSelection((IXRSelectInteractable)presa);
            StartCoroutine(VoloNelBidone(bidone));
        }

        Vector3 scalaPrimaDelGetto;

        System.Collections.IEnumerator VoloNelBidone(Contenitore bidone)
        {
            yield return null;   // let the grab finish letting go (scale and mesh back to normal)
            if (presa != null) presa.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (corpo != null)
            {
                if (!corpo.isKinematic) { corpo.linearVelocity = Vector3.zero; corpo.angularVelocity = Vector3.zero; }
                corpo.isKinematic = true;
                corpo.useGravity = false;
            }
            scalaPrimaDelGetto = transform.localScale;

            Vector3 bocca = bidone.PuntoGetto;
            Vector3 sopra = bocca + Vector3.up * 0.15f;
            Vector3 da = Centro;
            Quaternion rotDa = transform.rotation;
            // a little tumble on the way, around a random horizontal axis
            Vector3 asse = Vector3.Cross(Vector3.up, Random.onUnitSphere).normalized;
            if (asse.sqrMagnitude < 0.01f) asse = Vector3.right;
            float giri = Random.Range(120f, 220f);
            Vector3 orizzontale = sopra - da; orizzontale.y = 0f;
            float arco = Mathf.Clamp(orizzontale.magnitude * 0.5f, 0.08f, 0.7f);

            // 1) up and over the mouth (longer when thrown from afar)
            float durataVolo = Mathf.Clamp(0.3f + orizzontale.magnitude * 0.1f, 0.4f, 0.8f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / durataVolo)
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                Vector3 p = Vector3.Lerp(da, sopra, s) + Vector3.up * (Mathf.Sin(s * Mathf.PI) * arco);
                transform.rotation = Quaternion.AngleAxis(giri * s, asse) * rotDa;
                SpostaCentro(p);
                yield return null;
            }
            Quaternion rotSopra = transform.rotation;

            // 2) drops in, speeding up and shrinking, until it is under the rim
            Vector3 fondo = bocca - Vector3.up * 0.3f;
            const float durataCaduta = 0.28f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / durataCaduta)
            {
                float s = t * t;
                transform.rotation = Quaternion.AngleAxis(60f * s, asse) * rotSopra;
                transform.localScale = scalaPrimaDelGetto * Mathf.Lerp(1f, 0.45f, s);
                SpostaCentro(Vector3.Lerp(sopra, fondo, s));
                yield return null;
            }
            AudioSource.PlayClipAtPoint(Tonfo(), bocca, 0.8f);
            SegnaSmaltito();
        }

        void SpostaCentro(Vector3 centro) => transform.position += centro - Centro;

        static AudioClip tonfo;

        /// <summary>Short muffled thud of something landing in a bin, made in code.</summary>
        static AudioClip Tonfo()
        {
            if (tonfo != null) return tonfo;
            const int frequenza = 44100;
            const float durata = 0.22f;
            int n = (int)(frequenza * durata);
            var dati = new float[n];
            var caso = new System.Random(7);
            float fase = 0f, rumore = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)frequenza;
                fase += 2f * Mathf.PI * Mathf.Lerp(150f, 70f, t / durata) / frequenza;
                rumore = Mathf.Lerp(rumore, (float)caso.NextDouble() * 2f - 1f, 0.25f);   // low-passed noise: rustle
                float inviluppo = Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * 22f);
                dati[i] = (Mathf.Sin(fase) * 0.7f + rumore * 0.5f) * inviluppo * 0.8f;
            }
            tonfo = AudioClip.Create("Tonfo_Bidone", n, 1, frequenza, false);
            tonfo.SetData(dati, 0);
            return tonfo;
        }

        /// <summary>Back where it was at the start (useful for tests).</summary>
        public void Ripristina()
        {
            StopAllCoroutines();
            if (Smaltito && scalaPrimaDelGetto != Vector3.zero) transform.localScale = scalaPrimaDelGetto;
            Smaltito = false;
            gameObject.SetActive(true);
            if (presa != null) presa.enabled = true;
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = true;
            if (corpo != null)
            {
                if (!corpo.isKinematic) { corpo.linearVelocity = Vector3.zero; corpo.angularVelocity = Vector3.zero; }
                corpo.isKinematic = true;
            }
            transform.SetPositionAndRotation(posizioneOriginale, rotazioneOriginale);
        }
    }
}
