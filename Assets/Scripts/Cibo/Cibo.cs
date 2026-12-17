using System.Collections;
using SustainabilityGame.Verde;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SustainabilityGame.Cibo
{
    /// <summary>A piece of food handed out by a Distributore (hot dog at the kiosk, empanada at the
    /// market). Held with the grip like everything else; once let go it is a normal physics object.
    /// While held, the trigger eats it: it is brought to the mouth, eaten in a few bites, and a dirty
    /// paper napkin (unsorted litter, see GestoreCibo.fazzoletto) is left in the same hand.</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Cibo : MonoBehaviour
    {
        [Tooltip("\"hotdog\", \"empanada\" or \"acqua\" (bottled water: drunk, not eaten)")]
        public string tipo = "";
        [Tooltip("Bottles: the water inside, lowered sip by sip")]
        public Transform liquido;
        [Tooltip("Number of bites")]
        public int morsi = 3;
        [Tooltip("Colour of the crumbs")]
        public Color coloreBriciole = new Color(0.78f, 0.55f, 0.28f);

        XRGrabInteractable presa;
        Rigidbody corpo;

        public bool InMano => presa != null && presa.isSelected;
        public bool StaMangiando { get; private set; }
        public string NomeCibo => tipo == "empanada" ? "the empanada" : tipo == "acqua" ? "the water" : "the hot dog";
        public bool Bevanda => tipo == "acqua";
        /// <summary>For the hint: "Eat the hot dog", "Drink the water".</summary>
        public string Azione => (Bevanda ? "Drink " : "Eat ") + NomeCibo;

        void Awake()
        {
            presa = GetComponent<XRGrabInteractable>();
            corpo = GetComponent<Rigidbody>();
            // food can be kept in the picnic basket
            var riponibile = GetComponent<SustainabilityGame.Picnic.Riponibile>();
            if (riponibile == null) riponibile = gameObject.AddComponent<SustainabilityGame.Picnic.Riponibile>();
            if (string.IsNullOrEmpty(riponibile.nome)) riponibile.nome = NomeCibo;
            riponibile.posaNelCestino = Bevanda ? SustainabilityGame.Picnic.Riponibile.Posa.InPiedi    // bottles stand
                                                : SustainabilityGame.Picnic.Riponibile.Posa.Distesa;  // food flat, in its tray
            presa.selectExited.AddListener(_ =>
            {
                if (StaMangiando) return;
                if (corpo != null) { corpo.isKinematic = false; corpo.useGravity = true; }
            });
            presa.selectEntered.AddListener(_ =>
            {
                fermo = 0f;
                if (!ATerra) return;
                ATerra = false;
                SustainabilityGame.Punteggio.GestorePunteggio.CiboRaccolto(NomeCibo);
            });
            presa.activated.AddListener(a =>
            {
                if (!StaMangiando && InMano && a.interactorObject is IXRSelectInteractor mano)
                    StartCoroutine(Bevanda ? Bevi(mano) : Mangia(mano));
            });
        }

        // ---- dropped on the ground -----------------------------------------------------------

        /// <summary>Lying on the ground (point lost; picking it up gives it back).</summary>
        public bool ATerra { get; private set; }
        float fermo;          // seconds at rest since it was let go
        bool valutato;        // already judged since it was let go
        static readonly RaycastHit[] colpi = new RaycastHit[8];

        void Update()
        {
            if (InMano || StaMangiando || corpo == null) { valutato = false; return; }
            if (valutato || corpo.isKinematic) return;          // kinematic: in the basket or being stored
            var riponibile = GetComponent<SustainabilityGame.Picnic.Riponibile>();
            if (riponibile != null && riponibile.NelCestino) return;
            fermo = corpo.linearVelocity.sqrMagnitude < 0.01f && corpo.angularVelocity.sqrMagnitude < 0.05f ? fermo + Time.deltaTime : 0f;
            if (fermo < 0.4f) return;
            valutato = true;
            if (SulTerreno())
            {
                ATerra = true;
                SustainabilityGame.Punteggio.GestorePunteggio.CiboATerra(NomeCibo);
            }
        }

        /// <summary>Resting on the ground (lawn, paths), not on a table, a bench or the basket:
        /// what it lies on must be static and have no other surface just below it.</summary>
        bool SulTerreno()
        {
            Vector3 da = transform.position + Vector3.up * 0.3f;
            int n = Physics.RaycastNonAlloc(da, Vector3.down, colpi, 0.8f, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit? appoggio = null;
            for (int i = 0; i < n; i++)
            {
                if (colpi[i].collider.transform.IsChildOf(transform)) continue;
                if (colpi[i].collider.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;
                if (appoggio == null || colpi[i].distance < appoggio.Value.distance) appoggio = colpi[i];
            }
            if (appoggio == null) return false;                        // nothing below (still falling?)
            var a = appoggio.Value;
            if (a.collider.attachedRigidbody != null) return false;    // on a movable object (basket, other food)
            // a table or bench top has the ground well below it; the lawn has nothing (or a path) right under
            var sotto = a.point + Vector3.down * 0.05f;
            n = Physics.RaycastNonAlloc(sotto, Vector3.down, colpi, 3f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (colpi[i].collider != a.collider && colpi[i].distance > 0.2f) return false;
            return true;
        }

        /// <summary>The bottle is lifted to the mouth, tipped up, and emptied in a few sips; the empty
        /// bottle (plastic litter, GestoreCibo.bottigliaVuota) is left in the same hand.</summary>
        IEnumerator Bevi(IXRSelectInteractor mano)
        {
            StaMangiando = true;
            var testa = Camera.main != null ? Camera.main.transform : null;
            var gestore = presa.interactionManager;
            if (gestore != null && presa.isSelected) gestore.SelectExit(mano, (IXRSelectInteractable)presa);
            presa.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (corpo != null) { corpo.isKinematic = true; corpo.useGravity = false; }

            // the bottle's neck (its top, local y) at the mouth, the bottom raised towards the forehead
            const float altezza = 0.2f;   // bottom to mouth of the bottle (local y)
            // the bottle's axis (bottom -> neck) points back at the face and down by this angle
            Quaternion Verso(float giu)
            {
                if (testa == null) return transform.rotation;
                Vector3 asse = -testa.forward * Mathf.Cos(giu * Mathf.Deg2Rad) - testa.up * Mathf.Sin(giu * Mathf.Deg2Rad);
                return Quaternion.LookRotation(testa.right, asse);
            }
            // its neck at the mouth
            Vector3 Posizione(Quaternion rot) => testa != null
                ? testa.position + testa.forward * 0.06f - testa.up * 0.06f - rot * (Vector3.up * altezza)
                : transform.position;

            Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                Quaternion r = Quaternion.Slerp(r0, Verso(10f), s);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, Posizione(r), s), r);
                yield return null;
            }

            int n = Mathf.Max(1, morsi);
            Vector3 livello = liquido != null ? liquido.localScale : Vector3.one;
            // the liquid's own axis that runs up the bottle (the models keep Blender's z-up inside)
            Vector3 suL = liquido != null ? liquido.InverseTransformDirection(transform.up) : Vector3.up;
            int asse = Mathf.Abs(suL.x) > Mathf.Abs(suL.y) ? (Mathf.Abs(suL.x) > Mathf.Abs(suL.z) ? 0 : 2) : (Mathf.Abs(suL.y) > Mathf.Abs(suL.z) ? 1 : 2);
            for (int i = 0; i < n; i++)
            {
                // tip it up a little more at every sip, as the bottle empties
                float da = 10f + 50f * i / n, a = 10f + 50f * (i + 1) / n;
                float l0 = 1f - i / (float)n, l1 = 1f - (i + 1f) / n;
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
                {
                    float s = Mathf.SmoothStep(0f, 1f, t);
                    Quaternion r = Verso(Mathf.Lerp(da, a, s));
                    transform.SetPositionAndRotation(Posizione(r), r);
                    if (liquido != null) { var sc = livello; sc[asse] *= Mathf.Lerp(l0, l1, s); liquido.localScale = sc; }
                    yield return null;
                }
                if (i < n - 1) yield return new WaitForSeconds(0.15f);
            }
            if (liquido != null) liquido.gameObject.SetActive(false);
            Debug.Log($"[Cibo] bevuto {NomeCibo}");
            yield return Avanzo(mano, gestore);
            Destroy(gameObject);
        }

        /// <summary>The napkin (or the empty bottle) left in the hand that ate (or drank).</summary>
        IEnumerator Avanzo(IXRSelectInteractor mano, XRInteractionManager gestore)
        {
            var prefab = GestoreCibo.Istanza != null ? GestoreCibo.Istanza.Avanzo(tipo) : null;
            Vector3 dove = Camera.main != null ? Camera.main.transform.position : transform.position;
            if (prefab != null && mano != null && !mano.hasSelection)
            {
                var attacco = mano.GetAttachTransform(presa);
                var resto = Instantiate(prefab, attacco.position, attacco.rotation);
                resto.name = prefab.name;
                var rifiuto = resto.GetComponent<SustainabilityGame.Rifiuti.Rifiuto>();
                if (rifiuto != null) rifiuto.avanzoCibo = true;
                SustainabilityGame.Punteggio.AreePicnic.Consumato(dove, resto);
                if (!Bevanda) Briciole(attacco.position);
                var presaR = resto.GetComponent<XRGrabInteractable>();
                yield return null;   // let the new interactable register with the interaction manager
                if (presaR != null && gestore != null && !mano.hasSelection)
                    gestore.SelectEnter(mano, (IXRSelectInteractable)presaR);
            }
            else
            {
                SustainabilityGame.Punteggio.AreePicnic.Consumato(dove, null);
                if (prefab == null) Debug.LogWarning($"[Cibo] manca il prefab di cosa resta dopo {NomeCibo} in GestoreCibo");
            }
        }

        IEnumerator Mangia(IXRSelectInteractor mano)
        {
            StaMangiando = true;
            var testa = Camera.main != null ? Camera.main.transform : null;
            var gestore = presa.interactionManager;

            // take the food out of the hand: from here on the animation moves it
            if (gestore != null && presa.isSelected) gestore.SelectExit(mano, (IXRSelectInteractable)presa);
            presa.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (corpo != null) { corpo.isKinematic = true; corpo.useGravity = false; }

            Vector3 scala = transform.localScale;
            Vector3 Bocca() => testa != null ? testa.position + testa.forward * 0.16f - testa.up * 0.07f : transform.position;
            Quaternion Verso() => testa != null ? Quaternion.LookRotation(testa.right, testa.up) : transform.rotation;   // held across, end towards the mouth

            // 1) up to the mouth
            Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, Bocca(), s), Quaternion.Slerp(r0, Verso(), s));
                yield return null;
            }

            // 2) bites: a quick push into the mouth, a chunk gone, crumbs
            int n = Mathf.Max(1, morsi);
            for (int i = 0; i < n; i++)
            {
                Vector3 da = transform.localScale;
                Vector3 a = scala * (1f - (i + 1f) / n);
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.32f)
                {
                    float spinta = Mathf.Sin(t * Mathf.PI);
                    Vector3 verso = testa != null ? -testa.forward : Vector3.zero;
                    transform.SetPositionAndRotation(Bocca() + verso * (0.05f * spinta), Verso());
                    transform.localScale = Vector3.Lerp(da, a, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.45f) / 0.3f)));
                    yield return null;
                }
                transform.localScale = a;
                Briciole(Bocca() + (testa != null ? -testa.up * 0.03f : Vector3.zero));
                if (i < n - 1) yield return new WaitForSeconds(0.25f);   // chewing
            }
            Debug.Log($"[Cibo] mangiato {NomeCibo}");

            // 3) the dirty napkin is left in the same hand
            yield return Avanzo(mano, gestore);
            Destroy(gameObject);
        }

        void Briciole(Vector3 posizione)
        {
            var go = new GameObject("Briciole");
            go.transform.position = posizione;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 0.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
            main.startColor = new ParticleSystem.MinMaxGradient(coloreBriciole, coloreBriciole * 0.75f);
            main.gravityModifier = 1f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.02f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            if (GestoreVerde.Istanza != null && GestoreVerde.Istanza.materialeParticelle != null)
                r.sharedMaterial = GestoreVerde.Istanza.materialeParticelle;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }
    }
}
