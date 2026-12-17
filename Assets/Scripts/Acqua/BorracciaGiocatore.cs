using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SustainabilityGame.Acqua
{
    /// <summary>
    /// The player's water bottle: a normal grabbable object (it starts on the picnic table).
    /// Held or set down under the spout of a drinking fountain, it fills while the tap runs
    /// (see <see cref="Fontanella"/>); the cap comes off while it is under the spout.
    /// While held with some water in it (and not under a spout), the trigger drinks it, as with the
    /// kiosk's bottled water: it is lifted to the mouth with the cap off and tipped up sip by sip
    /// until empty, then it goes back into the same hand, ready to be filled again.
    /// Origin at the base of the bottle, standing along +Y, cap as a child named *Tappo*.
    /// </summary>
    [DisallowMultipleComponent]
    public class BorracciaGiocatore : MonoBehaviour
    {
        public static BorracciaGiocatore Istanza { get; private set; }

        [Tooltip("Height of the bottle mouth above the origin (m)")]
        public float altezzaBocca = 0.205f;
        [Tooltip("Sips to empty a full bottle")]
        public int sorsiPiena = 3;

        public XRGrabInteractable Presa { get; private set; }
        /// <summary>Centre of the bottle mouth, in world space.</summary>
        public Vector3 Bocca => transform.TransformPoint(new Vector3(0f, altezzaBocca, 0f));
        /// <summary>The bottle stands more or less upright (water would not go in otherwise).</summary>
        public bool Dritta => Vector3.Dot(transform.up, Vector3.up) > 0.6f;

        /// <summary>The bottle is being drunk from.</summary>
        public bool StaBevendo { get; private set; }
        /// <summary>The trigger of the hand holding it drinks: held, not empty, not under a spout
        /// (there the trigger is the tap's).</summary>
        public bool PuoBere
        {
            get
            {
                if (StaBevendo || Presa == null || !Presa.isSelected || StatoBorraccia.Livello <= 0.001f) return false;
                foreach (var f in Fontanella.Tutte) if (f != null && f.BorracciaSotto) return false;
                return true;
            }
        }

        Transform tappo;
        Vector3 tappoPos, tappoScala; Quaternion tappoRot;
        float apertura;   // 0 = cap on, 1 = cap off

        void Awake()
        {
            Istanza = this;
            Presa = GetComponent<XRGrabInteractable>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t != transform && t.name.Contains("Tappo")) { tappo = t; break; }
            if (tappo != null) { tappoPos = tappo.localPosition; tappoRot = tappo.localRotation; tappoScala = tappo.localScale; }
            if (Presa != null)
                Presa.activated.AddListener(a =>
                {
                    if (PuoBere && a.interactorObject is IXRSelectInteractor mano) StartCoroutine(Bevi(mano));
                });
        }

        void OnDestroy() { if (Istanza == this) Istanza = null; }

        void Update()
        {
            bool sotto = false;
            foreach (var f in Fontanella.Tutte) if (f != null && f.BorracciaSotto) { sotto = true; break; }
            apertura = Mathf.MoveTowards(apertura, sotto || StaBevendo ? 1f : 0f, Time.deltaTime / (StaBevendo ? 0.4f : 0.5f));
            if (tappo == null) return;
            // the cap unscrews (turns and rises) and vanishes; walking away it screws back on
            float via = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.7f, apertura));
            float svanisce = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, apertura));
            tappo.localPosition = tappoPos + Vector3.up * (0.05f * via);
            tappo.localRotation = tappoRot * Quaternion.Euler(0f, 540f * via, 0f);
            tappo.localScale = tappoScala * (1f - svanisce);
            bool vis = svanisce < 0.99f;
            if (tappo.gameObject.activeSelf != vis) tappo.gameObject.SetActive(vis);
        }

        // ---- drinking ----------------------------------------------------------------------

        /// <summary>Same movement as the kiosk bottle (Cibo.Bevi): mouth of the bottle at the mouth,
        /// bottom raised, tipped up more at every sip while the water goes down; then back into the
        /// hand that held it.</summary>
        IEnumerator Bevi(IXRSelectInteractor mano)
        {
            StaBevendo = true;
            var testa = Camera.main != null ? Camera.main.transform : null;
            var gestore = Presa.interactionManager;
            var corpo = GetComponent<Rigidbody>();
            if (gestore != null && Presa.isSelected) gestore.SelectExit(mano, (IXRSelectInteractable)Presa);
            Presa.enabled = false;
            var colliders = GetComponentsInChildren<Collider>();
            foreach (var c in colliders) c.enabled = false;
            if (corpo != null) { corpo.isKinematic = true; corpo.useGravity = false; }

            // the bottle's axis (bottom -> mouth) points back at the face and down by this angle
            Quaternion Verso(float giu)
            {
                if (testa == null) return transform.rotation;
                Vector3 asse = -testa.forward * Mathf.Cos(giu * Mathf.Deg2Rad) - testa.up * Mathf.Sin(giu * Mathf.Deg2Rad);
                return Quaternion.LookRotation(testa.right, asse);
            }
            Vector3 Posizione(Quaternion rot) => testa != null
                ? testa.position + testa.forward * 0.06f - testa.up * 0.06f - rot * (Vector3.up * altezzaBocca)
                : transform.position;

            // up to the mouth while the cap comes off
            Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                Quaternion r = Quaternion.Slerp(r0, Verso(10f), s);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, Posizione(r), s), r);
                yield return null;
            }

            // sips: a full bottle in sorsiPiena, less water in fewer
            float livello0 = StatoBorraccia.Livello;
            int n = Mathf.Max(1, Mathf.CeilToInt(livello0 * Mathf.Max(1, sorsiPiena) - 0.01f));
            for (int i = 0; i < n; i++)
            {
                float da = 10f + 50f * i / n, a = 10f + 50f * (i + 1) / n;
                float l0 = livello0 * (1f - i / (float)n), l1 = livello0 * (1f - (i + 1f) / n);
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
                {
                    float s = Mathf.SmoothStep(0f, 1f, t);
                    Quaternion r = Verso(Mathf.Lerp(da, a, s));
                    transform.SetPositionAndRotation(Posizione(r), r);
                    StatoBorraccia.Livello = Mathf.Lerp(l0, l1, s);
                    yield return null;
                }
                if (i < n - 1) yield return new WaitForSeconds(0.15f);
            }
            StatoBorraccia.Livello = 0f;
            Debug.Log("[Acqua] bevuto dalla borraccia");

            // back down to the hand, upright, while the cap goes back on
            StaBevendo = false;
            var attacco = mano != null ? mano.GetAttachTransform(Presa) : null;
            Vector3 p1 = transform.position; Quaternion r1 = transform.rotation;
            float yaw = testa != null ? testa.eulerAngles.y : transform.eulerAngles.y;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                Vector3 dove = attacco != null ? attacco.position : p0;
                transform.SetPositionAndRotation(Vector3.Lerp(p1, dove, s), Quaternion.Slerp(r1, Quaternion.Euler(0f, yaw, 0f), s));
                yield return null;
            }
            foreach (var c in colliders) if (c != null) c.enabled = true;
            Presa.enabled = true;
            yield return null;   // let it register again with the interaction manager
            if (gestore != null && mano != null && !mano.hasSelection)
                gestore.SelectEnter(mano, (IXRSelectInteractable)Presa);
            else if (corpo != null) { corpo.isKinematic = false; corpo.useGravity = true; }
        }
    }
}
