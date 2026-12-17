using System;
using TMPro;
using UnityEngine;

namespace SustainabilityGame.XR
{
    /// <summary>
    /// The smartwatch on the player's right wrist (child of Right Controller / Mano, next to the hand model).
    ///  - At start it is placed on the back of the wrist, using the bones of the hand model as ManoVR aligned it.
    ///    It is not part of the hand model, so it stays visible while the hand is hidden holding something.
    ///  - The screen shows the time, the date and a step counter; it lights up when it faces the player's eyes
    ///    and dims otherwise, like a real smartwatch.
    ///  - With keyboard and mouse, P raises the wrist in front of the face (see SimulatoreVRDesktop); in VR the player raises their real wrist.
    ///  - While the player looks at it, a modal with the same content opens in front of them (ModaleSmartwatch).
    ///
    /// Model frame (built by Editor/CreaSmartwatch): +Y out of the back of the wrist, +Z towards the fingers,
    /// +X towards the thumb; origin on the axis of the wrist. The screen is read with its top towards the thumb.
    /// </summary>
    [DefaultExecutionOrder(50)]   // after ManoVR.Start, which aligns the hand model
    public class Smartwatch : MonoBehaviour
    {
        /// <summary>The watch in the scene (one, on the right wrist).</summary>
        public static Smartwatch Istanza { get; private set; }

        [Tooltip("Distance of the strap behind the wrist joint, along the forearm (m)")]
        [SerializeField] float arretramento = 0.012f;

        [Header("Schermo")]
        [Tooltip("Display container: its forward looks into the screen, its up is the top of the text")]
        [SerializeField] Transform schermo;
        [SerializeField] Renderer display;
        [SerializeField] TMP_Text ora, data, passi;
        [SerializeField] float luminositaSpento = 0.35f;
        [SerializeField] float metriPerPasso = 0.7f;

        Transform testa;
        Vector3 ultimaPosizione;
        float metri, luce = 1f;
        int ultimoSecondo = -1;
        MaterialPropertyBlock blocco;

        [Header("Modale")]
        [Tooltip("Max distance of the screen from the eyes to count as 'looking at the watch' (m)")]
        [SerializeField] float distanzaLettura = 0.5f;
        [Tooltip("Seconds the watch must face the eyes before the modal opens / stop facing them before it closes")]
        [SerializeField] float ritardoApertura = 0.2f, ritardoChiusura = 0.35f;

        float tempoGuardato, tempoNonGuardato;

        public Transform Schermo => schermo;
        /// <summary>True while the player is looking at the watch (wrist raised, screen towards the eyes).</summary>
        public bool InUso { get; private set; }
        public string Ora => ora != null ? ora.text : "";
        public string Data => data != null ? data.text : "";
        public string Passi => passi != null ? passi.text : "";

        void Awake() => Istanza = this;
        void OnDestroy() { if (Istanza == this) Istanza = null; }

        void Start()
        {
            Posiziona();
            var cam = Camera.main;
            testa = cam != null ? cam.transform : null;
            if (testa != null) ultimaPosizione = testa.position;
            blocco = new MaterialPropertyBlock();
            AggiornaTesti(true);
            ModaleSmartwatch.Crea(this);
        }

        /// <summary>Puts the watch on the back of the right wrist of the hand model.</summary>
        void Posiziona()
        {
            var mano = GetComponentInParent<ManoVR>();
            if (mano == null || mano.modello == null) return;
            string p = mano.sinistra ? "L_" : "R_";
            Transform T(string n) => Trova(mano.modello, p + n);
            var polso = T("Wrist"); var medio = T("MiddleProximal"); var punta = T("MiddleTip");
            var indice = T("IndexProximal"); var mignolo = T("LittleProximal");
            if (polso == null || medio == null || punta == null || indice == null || mignolo == null)
            {
                Debug.LogWarning("[Smartwatch] ossa della mano non trovate");
                return;
            }
            Vector3 dita = (medio.position - polso.position).normalized;
            Vector3 laterale = (indice.position - mignolo.position).normalized;
            Vector3 palmo = Vector3.Cross(laterale, dita).normalized;
            Vector3 piega = punta.position - medio.position;
            if (Vector3.Dot(piega, palmo) < 0f) palmo = -palmo;        // the fingers bend towards the palm
            Vector3 dorso = Vector3.ProjectOnPlane(-palmo, dita).normalized;

            transform.SetPositionAndRotation(polso.position - dita * arretramento, Quaternion.LookRotation(dita, dorso));
            // +X of the watch must point to the thumb side: true for a right hand by construction
            if (Vector3.Dot(transform.right, laterale) < 0f)
                Debug.LogWarning("[Smartwatch] il pollice non è dal lato +X: lo schermo risulterebbe capovolto");
        }

        static Transform Trova(Transform t, string nome)
        {
            if (t.name == nome) return t;
            foreach (Transform c in t) { var r = Trova(c, nome); if (r != null) return r; }
            return null;
        }

        /// <summary>Pose of the screen (forward into the screen, up = top of the text) in the space of
        /// <paramref name="riferimento"/> (the controller), for the wrist-raise animation.</summary>
        public void PosaSchermo(Transform riferimento, out Vector3 posizione, out Quaternion rotazione)
        {
            var s = schermo != null ? schermo : transform;
            posizione = riferimento.InverseTransformPoint(s.position);
            rotazione = Quaternion.Inverse(riferimento.rotation) * s.rotation;
        }

        void Update()
        {
            // steps: horizontal distance walked by the head (small jitter ignored)
            if (testa != null)
            {
                Vector3 d = testa.position - ultimaPosizione; d.y = 0f;
                if (d.magnitude > 0.004f) { metri += Mathf.Min(d.magnitude, 1f); ultimaPosizione = testa.position; }
            }
            AggiornaTesti(false);

            // the screen wakes up when it faces the eyes
            float voluta = luminositaSpento;
            bool guardato = false;
            if (testa != null && schermo != null)
            {
                Vector3 versoOcchi = testa.position - schermo.position;
                bool rivolto = Vector3.Dot(-schermo.forward, versoOcchi.normalized) > 0.55f;
                if (rivolto) voluta = 1f;
                // in use: facing the eyes, close to them, and inside the view
                guardato = rivolto && versoOcchi.magnitude < distanzaLettura
                           && Vector3.Dot(testa.forward, -versoOcchi.normalized) > 0.6f;
            }
            tempoGuardato = guardato ? tempoGuardato + Time.deltaTime : 0f;
            tempoNonGuardato = guardato ? 0f : tempoNonGuardato + Time.deltaTime;
            if (!InUso && tempoGuardato >= ritardoApertura) InUso = true;
            else if (InUso && tempoNonGuardato >= ritardoChiusura) InUso = false;
            float prima = luce;
            luce = Mathf.MoveTowards(luce, voluta, Time.deltaTime * 4f);
            if (!Mathf.Approximately(prima, luce) || Time.frameCount < 3) ApplicaLuce();
        }

        void ApplicaLuce()
        {
            if (display != null)
            {
                display.GetPropertyBlock(blocco);
                blocco.SetColor("_BaseColor", new Color(luce, luce, luce, 1f));
                display.SetPropertyBlock(blocco);
            }
        }

        void AggiornaTesti(bool forza)
        {
            var adesso = DateTime.Now;
            if (!forza && adesso.Second == ultimoSecondo) return;
            ultimoSecondo = adesso.Second;
            if (ora != null) ora.text = adesso.ToString("HH:mm");
            if (data != null) data.text = adesso.ToString("ddd dd MMM", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            if (passi != null) passi.text = $"{Mathf.FloorToInt(metri / metriPerPasso)} steps";
        }
    }
}
