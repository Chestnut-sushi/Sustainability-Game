using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace SustainabilityGame.Picnic
{
    /// <summary>
    /// An object that can be put in the picnic basket (checklist, bottle, blanket, food).
    /// Let go above the basket (or dropped into it) it is stored there: it stops being a physics
    /// object and rides along with the basket, next to the other stored objects. Its colliders stay
    /// on (ignoring the basket's), so it can still be pointed at, highlighted and grabbed: grabbing it
    /// takes it out.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Riponibile : MonoBehaviour
    {
        /// <summary>How it is placed in the basket.</summary>
        public enum Posa
        {
            /// <summary>Upright if it is long and not much taller than the basket, flat otherwise.</summary>
            Automatica,
            /// <summary>Longest side up (the rolled blanket, the bottle, the checklist).</summary>
            InPiedi,
            /// <summary>Thinnest side up (food in its tray).</summary>
            Distesa
        }

        [Tooltip("Name used by the hints, with the article: \"la checklist\", \"la borraccia\"...")]
        public string nome = "";
        [Tooltip("How it is placed in the basket")]
        public Posa posaNelCestino = Posa.Automatica;

        public XRGrabInteractable Presa { get; private set; }
        public Rigidbody Corpo { get; private set; }
        /// <summary>The basket it is stored in, or null.</summary>
        public CestinoPicnic Cestino { get; internal set; }
        public bool NelCestino => Cestino != null;
        public bool InMano => Presa != null && Presa.isSelected;
        public Vector3 ScalaOriginale { get; private set; }
        /// <summary>Bounds of the visible meshes in this object's own space (at its original scale).</summary>
        public Bounds BoundsLocali { get; private set; }

        /// <summary>Centre of the visible meshes, in world space.</summary>
        public Vector3 Centro => transform.TransformPoint(BoundsLocali.center);

        bool lancio;
        bool collisioniSpente;
        RigidbodyInterpolation interpolazione;

        void Awake()
        {
            Presa = GetComponent<XRGrabInteractable>();
            Corpo = GetComponent<Rigidbody>();
            ScalaOriginale = transform.localScale;
            BoundsLocali = CalcolaBounds();
            lancio = Presa.throwOnDetach;
            interpolazione = Corpo != null ? Corpo.interpolation : RigidbodyInterpolation.None;
            // thin and light things (the sheet, the blanket) would fall through the ground with
            // discrete collision detection; speculative CCD also works while kinematic
            if (Corpo != null) Corpo.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            // stays where it is put down: it must not jump back into the basket it was taken from
            Presa.retainTransformParent = false;
            Presa.selectEntered.AddListener(_ => Preso());
            Presa.selectExited.AddListener(Rilasciato);
        }

        void Preso()
        {
            if (volo != null) { StopCoroutine(volo); volo = null; }
            if (Cestino != null) Cestino.Estrai(this);
            Presa.throwOnDetach = lancio;
        }

        void Rilasciato(UnityEngine.XR.Interaction.Toolkit.SelectExitEventArgs args)
        {
            if (!isActiveAndEnabled) return;
            var cibo = GetComponent<SustainabilityGame.Cibo.Cibo>();
            if (cibo != null && cibo.StaMangiando) return;   // the food is being eaten, not dropped

            if (Corpo != null) { Corpo.isKinematic = false; Corpo.useGravity = true; }
            // let go above the basket, or while the hand points at it
            var cestino = CestinoPicnic.CheContiene(Centro);
            bool sopra = cestino != null;
            if (!sopra && args.interactorObject != null && !args.isCanceled)
                cestino = CestinoPicnic.Puntato(args.interactorObject.transform, this);
            if (cestino != null)
            {
                Presa.throwOnDetach = false;   // it goes into the basket: no throw, it is about to turn kinematic
                volo = StartCoroutine(Riponi(cestino, !sopra));
            }
            else AccendiCollisioni();
        }

        Coroutine volo;

        /// <summary>One frame later, once the grab has finished letting go (throw included). When the
        /// basket was only pointed at, the object first flies into it.</summary>
        IEnumerator Riponi(CestinoPicnic cestino, bool vola)
        {
            yield return null;
            if (cestino == null || InMano || NelCestino) { volo = null; yield break; }
            if (vola)
            {
                if (Corpo != null)
                {
                    if (!Corpo.isKinematic) { Corpo.linearVelocity = Vector3.zero; Corpo.angularVelocity = Vector3.zero; }
                    Corpo.isKinematic = true;
                    Corpo.detectCollisions = false;
                }
                collisioniSpente = true;
                Vector3 da = transform.position, centroDa = Centro;
                Quaternion rotDa = transform.rotation;
                const float durata = 0.35f;
                for (float t = 0f; t < 1f; t += Time.deltaTime / durata)
                {
                    if (cestino == null) break;
                    float s = Mathf.SmoothStep(0f, 1f, t);
                    Vector3 arrivo = cestino.Bordo + Vector3.up * 0.05f;
                    Vector3 p = Vector3.Lerp(centroDa, arrivo, s) + Vector3.up * (Mathf.Sin(s * Mathf.PI) * 0.25f);
                    transform.position = da + (p - centroDa);
                    transform.rotation = Quaternion.Slerp(rotDa, cestino.transform.rotation, s);
                    yield return null;
                }
            }
            volo = null;
            if (cestino != null && !InMano && !NelCestino) cestino.Inserisci(this);
        }

        /// <summary>Stored: no physics, follows the basket. The colliders stay on, so the hands can
        /// point at it and grab it, but they ignore the basket's own.</summary>
        internal void Congela()
        {
            Presa.throwOnDetach = false;   // a kinematic body cannot be thrown
            if (Corpo != null)
            {
                if (!Corpo.isKinematic) { Corpo.linearVelocity = Vector3.zero; Corpo.angularVelocity = Vector3.zero; }
                Corpo.isKinematic = true;
                Corpo.useGravity = false;
                Corpo.interpolation = RigidbodyInterpolation.None;   // the parent moves it, not physics
                Corpo.detectCollisions = true;
            }
            IgnoraCestino(Cestino);
            collisioniSpente = false;
        }

        CestinoPicnic cestinoIgnorato;

        /// <summary>Stops (or, with null, restores) the collisions with a basket's colliders.</summary>
        void IgnoraCestino(CestinoPicnic cestino)
        {
            if (cestino == cestinoIgnorato) return;
            var miei = GetComponentsInChildren<Collider>(true);
            if (cestinoIgnorato != null)
                foreach (var a in miei) foreach (var b in cestinoIgnorato.Collisori)
                    if (a != null && b != null) Physics.IgnoreCollision(a, b, false);
            cestinoIgnorato = cestino;
            if (cestino != null)
                foreach (var a in miei) foreach (var b in cestino.Collisori)
                    if (a != null && b != null) Physics.IgnoreCollision(a, b, true);
        }

        /// <summary>Taken out: back to its own size. Collisions with the basket come back only when it
        /// is let go away from it, so pulling it out does not shove the basket around.</summary>
        internal void Scongela()
        {
            transform.localScale = ScalaOriginale;
            Presa.SetTargetLocalScale(ScalaOriginale);
            if (Corpo != null) Corpo.interpolation = interpolazione;
        }

        /// <summary>Let go away from the basket: collides with everything again, the basket too.</summary>
        void AccendiCollisioni()
        {
            IgnoraCestino(null);
            if (!collisioniSpente || Corpo == null) return;
            Corpo.detectCollisions = true;
            collisioniSpente = false;
        }

        Bounds CalcolaBounds()
        {
            bool primo = true;
            var b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.gameObject.name.StartsWith("_")) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var angolo = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = transform.InverseTransformPoint(mf.transform.TransformPoint(angolo));
                    if (primo) { b = new Bounds(p, Vector3.zero); primo = false; }
                    else b.Encapsulate(p);
                }
            }
            if (primo) b = new Bounds(Vector3.zero, Vector3.one * 0.1f);
            return b;
        }
    }
}
