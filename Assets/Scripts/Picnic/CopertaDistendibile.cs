using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SustainabilityGame.Picnic
{
    /// <summary>
    /// The rolled picnic blanket. While it is held, a picnic table the hand points at gets the green
    /// outline (<see cref="TavoloPicnic"/>); the trigger then spreads the blanket on that table: it
    /// leaves the hand, flies onto the table top and unrolls into a flat blanket that covers the top
    /// and hangs a little over its edges. Once spread it stays there.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable))]
    public class CopertaDistendibile : MonoBehaviour
    {
        [Tooltip("Material of the spread blanket (the tartan of the rolled one)")]
        public Material materiale;
        [Tooltip("How far the blanket hangs over the edges of the table top (m)")]
        public float caduta = 0.16f;
        [Tooltip("Size of one tartan repeat on the spread blanket (m)")]
        public float misuraMotivo = 0.45f;

        public XRGrabInteractable Presa { get; private set; }
        /// <summary>The table it is spread on, if any.</summary>
        public TavoloPicnic Tavolo { get; private set; }
        public bool StaDistendendo { get; private set; }

        TavoloPicnic puntato;

        void Awake()
        {
            Presa = GetComponent<XRGrabInteractable>();
            Presa.activated.AddListener(a =>
            {
                if (StaDistendendo || Tavolo != null || !Presa.isSelected) return;
                var tavolo = TavoloPicnic.Puntato(a.interactorObject.transform, transform);
                if (tavolo != null && a.interactorObject is IXRSelectInteractor mano) StartCoroutine(Distendi(tavolo, mano));
            });
        }

        void Update()
        {
            TavoloPicnic ora = null;
            if (!StaDistendendo && Tavolo == null && Presa.isSelected)
                ora = TavoloPicnic.Puntato(Presa.firstInteractorSelecting.transform, transform);
            if (ora == puntato) return;
            if (puntato != null) puntato.Evidenziato = false;
            puntato = ora;
            if (puntato != null) puntato.Evidenziato = true;
        }

        void OnDisable()
        {
            if (puntato != null) puntato.Evidenziato = false;
            puntato = null;
        }

        IEnumerator Distendi(TavoloPicnic tavolo, IXRSelectInteractor mano)
        {
            StaDistendendo = true;
            tavolo.Coperta = this;
            if (puntato != null) { puntato.Evidenziato = false; puntato = null; }

            var gestore = Presa.interactionManager;
            var corpo = GetComponent<Rigidbody>();
            Presa.throwOnDetach = false;   // it is laid down, not thrown
            if (gestore != null && Presa.isSelected) gestore.SelectExit(mano, (IXRSelectInteractable)Presa);
            Presa.enabled = false;
            if (corpo != null)
            {
                if (!corpo.isKinematic) { corpo.linearVelocity = Vector3.zero; corpo.angularVelocity = Vector3.zero; }
                corpo.isKinematic = true; corpo.useGravity = false; corpo.detectCollisions = false;
            }
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;

            // 1) the roll flies onto the middle of the table, lying across it
            Transform piano = tavolo.transform;
            Vector3 da = transform.position; Quaternion rotDa = transform.rotation;
            var riponibile = GetComponent<Riponibile>();
            Vector3 centro = riponibile != null ? riponibile.Centro : transform.position;
            Vector3 scarto = transform.position - centro;   // the roll's origin is not at its middle
            Vector3 arrivo = piano.position + Vector3.up * 0.07f;
            // the roll stands along its local Y: lying, that axis goes across the table (local Z)
            Quaternion rotA = piano.rotation * Quaternion.Euler(90f, 0f, 0f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                Vector3 c = Vector3.Lerp(centro, arrivo, s) + Vector3.up * (Mathf.Sin(s * Mathf.PI) * 0.3f);
                Quaternion r = Quaternion.Slerp(rotDa, rotA, s);
                transform.SetPositionAndRotation(c + r * (Quaternion.Inverse(rotDa) * scarto), r);
                yield return null;
            }

            // 2) it unrolls along the table: the flat blanket grows from the middle, the roll vanishes
            var distesa = CreaDistesa(tavolo);
            var nascosti = new List<Renderer>(GetComponentsInChildren<Renderer>());
            Vector3 scalaRotolo = transform.localScale;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                distesa.localScale = new Vector3(Mathf.Lerp(0.06f, 1f, s), 1f, Mathf.Lerp(0.85f, 1f, s));
                transform.localScale = scalaRotolo * Mathf.Lerp(1f, 0.2f, Mathf.Clamp01(s * 1.6f));
                yield return null;
            }
            distesa.localScale = Vector3.one;
            foreach (var r in nascosti) if (r != null) r.enabled = false;
            transform.localScale = scalaRotolo;

            Tavolo = tavolo;
            StaDistendendo = false;
            Debug.Log($"[Picnic] coperta distesa su {tavolo.name}");
            gameObject.SetActive(false);   // the spread blanket (on the table) takes its place
        }

        /// <summary>The spread blanket, a child of the table: a grid over the top, hanging down over
        /// its edges, double sided, tartan in metres.</summary>
        Transform CreaDistesa(TavoloPicnic tavolo)
        {
            var go = new GameObject("Coperta_Distesa");
            go.transform.SetParent(tavolo.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.004f, 0f);   // just above the planks
            go.AddComponent<MeshFilter>().sharedMesh = MeshDistesa(tavolo.misuraPiano, caduta, misuraMotivo);
            var mr = go.AddComponent<MeshRenderer>();
            if (materiale != null)
            {
                var m = new Material(materiale) { name = materiale.name + "_Distesa" };
                if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);   // both faces: it hangs over the edges
                m.doubleSidedGI = true;
                mr.sharedMaterial = m;
            }
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go.transform;
        }

        static Mesh MeshDistesa(Vector2 piano, float caduta, float motivo)
        {
            float hx = piano.x * 0.5f, hz = piano.y * 0.5f;
            float ux = hx + caduta, uz = hz + caduta;   // half size of the blanket laid flat
            const float passo = 0.04f;
            int nx = Mathf.CeilToInt(2f * ux / passo), nz = Mathf.CeilToInt(2f * uz / passo);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = Mathf.Lerp(-ux, ux, i / (float)nx), z = Mathf.Lerp(-uz, uz, j / (float)nz);
                    float cx = Mathf.Clamp(x, -hx, hx), cz = Mathf.Clamp(z, -hz, hz);
                    float ox = Mathf.Abs(x - cx), oz = Mathf.Abs(z - cz);
                    // over the edge the cloth hangs straight down, just off the side of the top
                    float fuoriX = Mathf.Sign(x - cx) * Mathf.Min(ox, 0.015f);
                    float fuoriZ = Mathf.Sign(z - cz) * Mathf.Min(oz, 0.015f);
                    float giu = Mathf.Sqrt(ox * ox + oz * oz);
                    v.Add(new Vector3(cx + fuoriX, -giu, cz + fuoriZ));
                    uv.Add(new Vector2((x + ux) / motivo, (z + uz) / motivo));
                }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                    tri.Add(a); tri.Add(c); tri.Add(b);
                    tri.Add(b); tri.Add(c); tri.Add(d);
                }
            var m = new Mesh { name = "Coperta_Distesa" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
