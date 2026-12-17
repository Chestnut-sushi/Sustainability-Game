using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SustainabilityGame.Cibo
{
    /// <summary>
    /// Hands out food: the sandwich kiosk gives a hot dog, any market stall gives an empanada.
    /// It is an interactable you point at (or reach) with the controller: pressing the grip while
    /// close enough puts a fresh item straight into that hand, or, when the dispenser has a
    /// <see cref="menu"/> (the kiosk: hot dog or bottled water), opens that menu to choose from.
    /// Added on import (see ParcoImportPostprocessor).
    /// </summary>
    public class Distributore : XRBaseInteractable
    {
        [Tooltip("\"hotdog\" or \"empanada\"")]
        public string tipo = "hotdog";
        [Tooltip("How close the player has to be (m, horizontal distance from the counter)")]
        public float distanza = 3f;

        [Tooltip("Where the distance is measured from (e.g. one box per market stall). Empty: all the interactable's colliders")]
        public Collider[] zoneDistanza = new Collider[0];

        public string NomeCibo => tipo == "empanada" ? "an empanada" : "a hot dog";

        /// <summary>Horizontal distance from a point to the nearest counter.</summary>
        public float Distanza(Vector3 p)
        {
            float best = float.MaxValue;
            IEnumerable<Collider> elenco = zoneDistanza != null && zoneDistanza.Length > 0 ? zoneDistanza : colliders;
            foreach (var c in elenco)
            {
                if (c == null) continue;
                Vector3 q = c.bounds.ClosestPoint(p);
                q.y = p.y = 0f;
                best = Mathf.Min(best, Vector3.Distance(p, q));
            }
            return best;
        }

        static Unity.XR.CoreUtils.XROrigin origine;

        bool Vicino(IXRInteractor interattore)
        {
            if (origine == null) origine = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            Vector3 p = origine != null && origine.Camera != null ? origine.Camera.transform.position : interattore.transform.position;
            return Distanza(p) <= distanza;
        }

        [Tooltip("The kiosk's menu: grabbing the kiosk opens it instead of handing out food straight away")]
        public MenuChiosco menu;

        // with a menu, the kiosk is pointed at only to open it
        bool Libero => menu == null || menu.Chiuso;

        public override bool IsHoverableBy(IXRHoverInteractor interactor) => base.IsHoverableBy(interactor) && Vicino(interactor) && Libero;
        public override bool IsSelectableBy(IXRSelectInteractor interactor) => base.IsSelectableBy(interactor) && Vicino(interactor) && Libero;

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            if (menu != null) StartCoroutine(ApriMenu(args.interactorObject));
            else
            {
                var prefab = GestoreCibo.Istanza != null ? GestoreCibo.Istanza.Prefab(tipo) : null;
                StartCoroutine(ConsegnaInMano(this, args.interactorObject, prefab, NomeCibo));
            }
        }

        IEnumerator ApriMenu(IXRSelectInteractor mano)
        {
            yield return null;
            if (isSelected && interactionManager != null && mano != null) interactionManager.SelectExit(mano, (IXRSelectInteractable)this);
            menu.Apri();
        }

        /// <summary>Puts a fresh copy of the prefab in the hand that has just selected <paramref name="da"/>
        /// (the kiosk, or an article of its menu): on the next frame that selection is let go and the new
        /// item is taken instead.</summary>
        public static IEnumerator ConsegnaInMano(XRBaseInteractable da, IXRSelectInteractor mano, GameObject prefab, string nome)
        {
            yield return null;
            var gestore = da.interactionManager;
            if (gestore == null || mano == null) yield break;
            if (da.isSelected) gestore.SelectExit(mano, (IXRSelectInteractable)da);
            if (prefab == null) { Debug.LogWarning($"[Cibo] manca il prefab per {nome}"); yield break; }
            var attacco = mano.GetAttachTransform(da);
            var cibo = Instantiate(prefab, attacco.position, attacco.rotation);
            cibo.name = prefab.name;
            var datiCibo = cibo.GetComponent<Cibo>();
            if (datiCibo != null) SustainabilityGame.Punteggio.GestorePunteggio.Acquisto(datiCibo.tipo);
            var presa = cibo.GetComponent<XRGrabInteractable>();
            yield return null;   // let the new interactable register with the interaction manager
            if (presa != null && !mano.hasSelection) gestore.SelectEnter(mano, (IXRSelectInteractable)presa);
            Debug.Log($"[Cibo] preso {nome} da {da.name}");
        }
    }
}
