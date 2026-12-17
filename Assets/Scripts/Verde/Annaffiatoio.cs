using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace SustainabilityGame.Verde
{
    /// <summary>
    /// Watering can. Picked up with the grip (XRGrabInteractable added on import); while held, the
    /// trigger tips it forward and pours water. Pouring on a sapling for <see cref="Alberello.secondiAnnaffiatura"/>
    /// seconds in a row grows it into a tree; letting go of the trigger earlier starts the count again.
    /// While held, the sapling the hand points at gets the green outline.
    /// </summary>
    [DisallowMultipleComponent]
    public class Annaffiatoio : MonoBehaviour
    {
        [Tooltip("Tip of the spout, in mesh space (computed on import)")]
        public Vector3 beccuccioLocale;
        [Tooltip("Centre of the mesh bounds, in mesh space (computed on import)")]
        public Vector3 centroLocale;
        [Header("Versare")]
        [SerializeField] float inclinazione = 50f;
        [SerializeField] float distanzaAlberello = 1.4f;
        [Tooltip("How far a sapling can be pointed at to outline it (m)")]
        [SerializeField] float distanzaPuntamento = 8f;

        public bool InMano => presa != null && presa.isSelected;
        public bool StaVersando { get; private set; }
        /// <summary>Sapling currently being watered (or about to be), if any.</summary>
        public Alberello Bersaglio { get; private set; }
        /// <summary>Sapling the hand holding the can points at (outlined in green), if any.</summary>
        public Alberello Puntato { get; private set; }

        public Vector3 Centro => transform.TransformPoint(centroLocale);
        public Vector3 PuntaBeccuccio => transform.TransformPoint(beccuccioLocale);

        XRGrabInteractable presa;
        Rigidbody corpo;
        Transform attacco;
        Quaternion rotazioneAttacco;
        ParticleSystem getto;
        bool grilletto;
        float inclinazioneAttuale;

        void Awake()
        {
            presa = GetComponent<XRGrabInteractable>();
            corpo = GetComponent<Rigidbody>();
            if (corpo != null) corpo.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;   // does not fall through the ground

            // grab point: behind the body, oriented so that the spout points along the controller
            Vector3 su = transform.TransformDirection(Vector3.forward).normalized;   // mesh +Z is up (Blender)
            if (Vector3.Dot(su, Vector3.up) < 0.5f) su = Vector3.up;
            Vector3 avanti = Vector3.ProjectOnPlane(PuntaBeccuccio - Centro, su).normalized;
            attacco = new GameObject("Presa_Annaffiatoio").transform;
            attacco.SetParent(transform, false);
            attacco.position = Centro - avanti * 0.12f + su * 0.08f;
            attacco.rotation = Quaternion.LookRotation(avanti, su);
            rotazioneAttacco = attacco.localRotation;

            var punta = new GameObject("Punta_Beccuccio").transform;
            punta.SetParent(transform, false);
            punta.localPosition = beccuccioLocale;
            punta.rotation = Quaternion.LookRotation((PuntaBeccuccio - Centro).normalized, su);
            getto = EffettiVerde.Acqua(punta, GestoreVerde.Istanza != null ? GestoreVerde.Istanza.materialeParticelle : null);

            if (presa != null)
            {
                presa.attachTransform = attacco;
                presa.useDynamicAttach = false;
                presa.activated.AddListener(_ => grilletto = true);
                presa.deactivated.AddListener(_ => grilletto = false);
                presa.selectExited.AddListener(_ => Rilasciato());
            }
        }

        void Rilasciato()
        {
            grilletto = false;
            if (Puntato != null) { Puntato.Evidenziato = false; Puntato = null; }
            if (corpo != null) { corpo.isKinematic = false; corpo.useGravity = true; }
        }

        void Update()
        {
            bool versa = InMano && grilletto;
            inclinazioneAttuale = Mathf.MoveTowards(inclinazioneAttuale, versa ? 1f : 0f, Time.deltaTime * 4f);
            // tipping the grab point backwards tips the can forward in the hand
            attacco.localRotation = rotazioneAttacco * Quaternion.Euler(-inclinazioneAttuale * inclinazione, 0f, 0f);
            StaVersando = versa && inclinazioneAttuale > 0.6f;

            if (getto != null)
            {
                if (StaVersando && !getto.isEmitting) getto.Play();
                else if (!StaVersando && getto.isEmitting) getto.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }

            var ora = InMano ? Alberello.Puntato(presa.firstInteractorSelecting.transform, transform, distanzaPuntamento) : null;
            if (ora != Puntato)
            {
                if (Puntato != null) Puntato.Evidenziato = false;
                Puntato = ora;
            }
            if (Puntato != null) Puntato.Evidenziato = true;   // again each frame: it may stop being available

            var vicino = InMano ? AlberelloVicino() : null;
            if (vicino != Bersaglio)
            {
                if (Bersaglio != null) Bersaglio.Interrompi();
                Bersaglio = vicino;
            }
            if (Bersaglio == null) return;
            if (StaVersando)
            {
                if (Bersaglio.Annaffia(Time.deltaTime) && GestoreVerde.Istanza != null)
                {
                    GestoreVerde.Istanza.FaiCrescere(Bersaglio);
                    Bersaglio = null;
                }
            }
            else if (!versa) Bersaglio.Interrompi();
        }

        Alberello AlberelloVicino()
        {
            Vector3 p = PuntaBeccuccio;
            Alberello migliore = null; float md = distanzaAlberello;
            foreach (var a in Alberello.Tutti)
            {
                if (a == null || !a.Disponibile) continue;
                Vector3 d = a.Centro - p; d.y = 0f;
                if (d.magnitude < md) { md = d.magnitude; migliore = a; }
            }
            return migliore;
        }
    }
}
