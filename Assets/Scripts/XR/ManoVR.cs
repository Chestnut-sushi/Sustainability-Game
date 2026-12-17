using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SustainabilityGame.XR
{
    /// <summary>
    /// The player's low-poly hand, shown in place of the controller model (child of Left/Right Controller).
    ///  - The model (ManoSinistra / ManoDestra, rigged with the XR Hands joint names) is aligned at start:
    ///    fingers along the controller's forward axis, palm towards the handle.
    ///  - Grip closes middle, ring and little finger, the trigger bends the index, the thumb follows both.
    ///  - While the hand holds something it is hidden: only the held object is seen in its place.
    /// Works with real controllers and with the desktop simulator (it reads the same XRController devices).
    /// </summary>
    public class ManoVR : MonoBehaviour
    {
        public bool sinistra = true;
        [Tooltip("The hand model (instance of ManoSinistra/ManoDestra.fbx), child of this object")]
        public Transform modello;

        [Header("Posizione sul controller")]
        [Tooltip("Where the wrist sits, in controller space (m). Left hand: x < 0 (the controller is in the palm); the right hand mirrors it")]
        public Vector3 posizionePolso = new Vector3(-0.03f, -0.035f, -0.11f);
        [Tooltip("Extra rotation after the automatic alignment (degrees, controller space)")]
        public Vector3 rotazioneExtra = new Vector3(-25f, 0f, 0f);

        [Header("Chiusura delle dita (gradi a fondo corsa)")]
        public Vector3 piegaDita = new Vector3(70f, 85f, 55f);      // proximal, intermediate, distal
        public Vector2 piegaPollice = new Vector2(30f, 40f);        // proximal, distal
        [Range(0f, 1f)] public float pollicePosaRiposo = 0.25f;     // the thumb rests on the stick
        public float velocita = 14f;

        class Dito
        {
            public Transform[] ossa; public Quaternion[] riposo; public Vector3 asse; public float[] gradi;
        }
        Dito indice, pollice; Dito[] altre;
        float presa, grilletto;
        NearFarInteractor interattore;
        Renderer[] renderers = new Renderer[0];
        bool pronta, nascosta;

        void Start()
        {
            if (modello == null && transform.childCount > 0) modello = transform.GetChild(0);
            if (modello == null) { enabled = false; return; }
            interattore = transform.parent != null ? transform.parent.GetComponentInChildren<NearFarInteractor>() : null;
            renderers = modello.GetComponentsInChildren<Renderer>(true);
            string p = sinistra ? "L_" : "R_";
            Transform T(string n) => Trova(modello, p + n);

            // measure the rest pose in model space
            modello.localPosition = Vector3.zero; modello.localRotation = Quaternion.identity;
            var polso = T("Wrist"); var medioProx = T("MiddleProximal"); var medioPunta = T("MiddleTip");
            if (polso == null || medioProx == null || medioPunta == null) { Debug.LogWarning($"[Mano] {name}: ossa non trovate"); enabled = false; return; }
            Vector3 L(Transform t) => modello.InverseTransformPoint(t.position);
            Vector3 dirDita = (L(medioProx) - L(polso)).normalized;
            Vector3 laterale = (L(T("IndexProximal")) - L(T("LittleProximal"))).normalized;
            Vector3 palmo = Vector3.Cross(laterale, dirDita).normalized;
            Vector3 piega = L(medioPunta) - L(medioProx); piega -= Vector3.Dot(piega, dirDita) * dirDita;
            if (Vector3.Dot(piega, palmo) < 0f) palmo = -palmo;     // the palm is the side the fingers already bend to

            // align: fingers forward (+Z), palm towards the handle (left hand: +X, right hand: -X)
            Quaternion q = Quaternion.LookRotation(Vector3.forward, sinistra ? Vector3.right : Vector3.left)
                         * Quaternion.Inverse(Quaternion.LookRotation(dirDita, palmo));
            q = Quaternion.Euler(rotazioneExtra) * q;
            modello.localRotation = q;
            modello.localPosition = posizionePolso - q * L(polso);

            Dito Crea(string nome, string[] parti, float[] gradi)
            {
                var d = new Dito { ossa = new Transform[parti.Length], riposo = new Quaternion[parti.Length], gradi = gradi };
                for (int i = 0; i < parti.Length; i++) { d.ossa[i] = T(nome + parti[i]); if (d.ossa[i] == null) return null; d.riposo[i] = d.ossa[i].localRotation; }
                var radice = d.ossa[0]; var punta = T(nome + "Tip") ?? d.ossa[parti.Length - 1];
                Vector3 dir = (modello.InverseTransformPoint(punta.position) - modello.InverseTransformPoint(radice.position)).normalized;
                Vector3 n = palmo - Vector3.Dot(palmo, dir) * dir;
                d.asse = Vector3.Cross(dir, n.normalized).normalized;   // rotating about it moves the finger towards the palm (model space)
                return d;
            }
            var tre = new[] { "Proximal", "Intermediate", "Distal" };
            float[] g = { piegaDita.x, piegaDita.y, piegaDita.z };
            indice = Crea("Index", tre, g);
            altre = new[] { Crea("Middle", tre, g), Crea("Ring", tre, g), Crea("Little", tre, g) };
            pollice = Crea("Thumb", new[] { "Proximal", "Distal" }, new[] { piegaPollice.x, piegaPollice.y });
            pronta = true;
        }

        static Transform Trova(Transform t, string nome)
        {
            if (t.name == nome) return t;
            foreach (Transform c in t) { var r = Trova(c, nome); if (r != null) return r; }
            return null;
        }

        void LateUpdate()
        {
            if (!pronta) return;
            float g = 0f, t = 0f;
            var dev = sinistra ? XRController.leftHand : XRController.rightHand;
            if (dev != null)
            {
                var cg = dev.TryGetChildControl<AxisControl>("grip"); if (cg != null) g = cg.ReadValue();
                var ct = dev.TryGetChildControl<AxisControl>("trigger"); if (ct != null) t = ct.ReadValue();
            }
            // holding something: the object takes the place of the hand, which disappears
            bool tiene = interattore != null && interattore.hasSelection;
            if (tiene != nascosta)
            {
                nascosta = tiene;
                foreach (var r in renderers) if (r != null) r.forceRenderingOff = tiene;
            }
            if (tiene) g = Mathf.Max(g, 0.85f);   // closed, so it reappears as a fist and opens smoothly
            float k = 1f - Mathf.Exp(-velocita * Time.deltaTime);
            presa = Mathf.Lerp(presa, g, k);
            grilletto = Mathf.Lerp(grilletto, Mathf.Max(t, presa * 0.7f), k);

            Piega(indice, grilletto);
            foreach (var d in altre) Piega(d, presa);
            Piega(pollice, Mathf.Max(pollicePosaRiposo, Mathf.Max(presa, grilletto) * 0.8f));
        }

        void Piega(Dito d, float quanto)
        {
            if (d == null) return;
            Vector3 asse = modello.TransformDirection(d.asse);
            for (int i = 0; i < d.ossa.Length; i++)
            {
                d.ossa[i].localRotation = d.riposo[i];
            }
            for (int i = 0; i < d.ossa.Length; i++)   // proximal first: each joint adds to the ones before
                d.ossa[i].rotation = Quaternion.AngleAxis(d.gradi[i] * quanto, asse) * d.ossa[i].rotation;
        }
    }
}
