using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SustainabilityGame.Picnic
{
    /// <summary>
    /// The paper checklist. While it is held, the primary button of that hand (A on the right
    /// controller, X on the left; F and Z with keyboard and mouse) brings the sheet up in front of
    /// the eyes, large enough to read. The same button puts it back in the hand. Letting go of the
    /// sheet also closes the reading view.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Checklist : MonoBehaviour
    {
        [Tooltip("The printed sheet (its first material is the side with the list)")]
        [SerializeField] MeshRenderer foglio;
        [Tooltip("Distance of the sheet from the eyes while reading (m)")]
        [SerializeField] float distanzaLettura = 0.32f;
        [Tooltip("How far below the line of sight the sheet sits while reading (m)")]
        [SerializeField] float abbassamento = 0.03f;
        [Tooltip("Mesh space: normal of the printed side and up of the text. Zero: read from the mesh at runtime")]
        [SerializeField] Vector3 normaleStampa;
        [SerializeField] Vector3 suStampa;

        public bool InLettura { get; private set; }
        public bool InMano => presa != null && presa.isSelected;
        /// <summary>The hand holding it is the left one.</summary>
        public bool ManoSinistra =>
            InMano && presa.interactorsSelecting[0] is XRBaseInteractor m && m.handedness == InteractorHandedness.Left;

        /// <summary>Just under the sheet while reading (for the hint).</summary>
        public Vector3 SottoIlFoglio
        {
            get
            {
                var t = Testa;
                // further away than the sheet, so the hint is small and stays under it
                return t != null ? t.TransformPoint(new Vector3(0f, -0.5f, 1.1f)) : transform.position;
            }
        }

        XRGrabInteractable presa;
        InputAction tastoSinistro, tastoDestro;
        GameObject vista;
        Transform testa;

        Transform Testa
        {
            get
            {
                if (testa == null && Camera.main != null) testa = Camera.main.transform;
                return testa;
            }
        }

        void Awake()
        {
            presa = GetComponent<XRGrabInteractable>();
            if (foglio == null)
                foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                    if (!r.name.StartsWith("_")) { foglio = r; break; }
            presa.selectExited.AddListener(_ => Chiudi());
        }

        void OnEnable()
        {
            tastoSinistro ??= new InputAction("Checklist sinistra", InputActionType.Button, "<XRController>{LeftHand}/primaryButton");
            tastoDestro ??= new InputAction("Checklist destra", InputActionType.Button, "<XRController>{RightHand}/primaryButton");
            tastoSinistro.Enable();
            tastoDestro.Enable();
        }

        void OnDisable()
        {
            tastoSinistro?.Disable();
            tastoDestro?.Disable();
            Chiudi();
        }

        void OnDestroy()
        {
            tastoSinistro?.Dispose();
            tastoDestro?.Dispose();
            if (vista != null) Destroy(vista);
        }

        void Update()
        {
            if (!InMano) { if (InLettura) Chiudi(); return; }
            var tasto = ManoSinistra ? tastoSinistro : tastoDestro;
            if (tasto.WasPressedThisFrame())
            {
                if (InLettura) Chiudi();
                else Apri();
            }
        }

        void Apri()
        {
            if (foglio == null || Testa == null) return;
            if (vista == null) vista = CreaVista();
            vista.SetActive(true);
            foglio.enabled = false;
            InLettura = true;
            Debug.Log("[Checklist] lettura");
        }

        void Chiudi()
        {
            if (vista != null) vista.SetActive(false);
            if (foglio != null) foglio.enabled = true;
            if (InLettura) Debug.Log("[Checklist] di nuovo in mano");
            InLettura = false;
        }

        /// <summary>A copy of the sheet fixed in front of the eyes, printed side towards them and the
        /// top of the text up.</summary>
        GameObject CreaVista()
        {
            var mf = foglio.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            var go = new GameObject("_Checklist_Lettura");
            go.transform.SetParent(Testa, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = foglio.sharedMaterials;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            Vector3 scala = foglio.transform.lossyScale;
            go.transform.localScale = scala;
            Quaternion rot = Quaternion.identity;
            Vector3 normale = normaleStampa, su = suStampa;
            bool noto = normale.sqrMagnitude > 0.5f && su.sqrMagnitude > 0.5f
                        || (mesh != null && OrientamentoStampa(mesh, out normale, out su));
            if (noto)
                rot = Quaternion.LookRotation(Vector3.back, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(normale, su));
            go.transform.localRotation = rot;
            Vector3 centro = mesh != null ? Vector3.Scale(mesh.bounds.center, scala) : Vector3.zero;
            go.transform.localPosition = new Vector3(0f, -abbassamento, distanzaLettura) - rot * centro;
            return go;
        }

        /// <summary>Normal of the printed side and "up" of the printed text (direction of increasing
        /// texture V), in mesh space, averaged over the triangles of the first submesh.</summary>
        public static bool OrientamentoStampa(Mesh mesh, out Vector3 normale, out Vector3 su)
        {
            normale = Vector3.forward; su = Vector3.up;
            if (!mesh.isReadable) return false;
            var tri = mesh.GetTriangles(0);
            var v = mesh.vertices; var uv = mesh.uv; var n = mesh.normals;
            if (tri.Length < 3 || uv.Length != v.Length) return false;
            Vector3 somN = Vector3.zero, somB = Vector3.zero, somVN = Vector3.zero;
            for (int t = 0; t + 2 < tri.Length; t += 3)
            {
                int i0 = tri[t], i1 = tri[t + 1], i2 = tri[t + 2];
                Vector3 e1 = v[i1] - v[i0], e2 = v[i2] - v[i0];
                Vector2 d1 = uv[i1] - uv[i0], d2 = uv[i2] - uv[i0];
                Vector3 faccia = Vector3.Cross(e1, e2);           // length = twice the area
                somN += faccia;
                float det = d1.x * d2.y - d2.x * d1.y;
                if (Mathf.Abs(det) > 1e-10f) somB += (-d2.x * e1 + d1.x * e2).normalized * faccia.magnitude * Mathf.Sign(det);
                if (n.Length == v.Length) somVN += n[i0] + n[i1] + n[i2];
            }
            if (somN.sqrMagnitude < 1e-12f || somB.sqrMagnitude < 1e-12f) return false;
            normale = somN.normalized;
            if (somVN.sqrMagnitude > 1e-8f && Vector3.Dot(normale, somVN) < 0f) normale = -normale;
            su = (somB - Vector3.Dot(somB, normale) * normale).normalized;
            return su.sqrMagnitude > 0.5f;
        }
    }
}
