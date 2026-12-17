using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SustainabilityGame.Cibo
{
    /// <summary>One page of the open kiosk menu (made by <see cref="MenuChiosco"/>). Pointed at, its
    /// picture grows and turns slowly and its name turns green; the grip puts a fresh one in the hand
    /// that pressed it. Only while the menu is fully open.</summary>
    public class ArticoloMenu : XRBaseInteractable
    {
        MenuChiosco menu;
        Transform figura;
        TextMeshPro titolo;
        Color coloreTitolo;
        Vector3 scalaFigura;
        Quaternion rotFigura;
        float giro, crescita;

        public string Tipo { get; private set; }
        /// <summary>With the article: "a hot dog".</summary>
        public string Nome { get; private set; }

        internal void Configura(MenuChiosco m, string tipo, string nome, Transform fig, TextMeshPro tit)
        {
            menu = m; Tipo = tipo; Nome = nome; figura = fig; titolo = tit;
            if (figura != null) { scalaFigura = figura.localScale; rotFigura = figura.localRotation; }
            if (titolo != null) coloreTitolo = titolo.color;
        }

        bool Disponibile => menu != null && menu.Aperto;

        public override bool IsHoverableBy(IXRHoverInteractor interactor) => base.IsHoverableBy(interactor) && Disponibile;
        public override bool IsSelectableBy(IXRSelectInteractor interactor) => base.IsSelectableBy(interactor) && Disponibile;

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            var prefab = GestoreCibo.Istanza != null ? GestoreCibo.Istanza.Prefab(Tipo) : null;
            StartCoroutine(Distributore.ConsegnaInMano(this, args.interactorObject, prefab, Nome));
            if (menu != null) menu.Preso(this);
        }

        void Update()
        {
            if (figura == null) return;
            float obiettivo = isHovered ? 1f : 0f;
            crescita = Mathf.MoveTowards(crescita, obiettivo, Time.deltaTime * 5f);
            if (isHovered) giro += Time.deltaTime * 60f;
            else giro = Mathf.MoveTowardsAngle(giro, 0f, Time.deltaTime * 180f);
            float s = Mathf.SmoothStep(0f, 1f, crescita);
            figura.localScale = scalaFigura * (1f + 0.15f * s);
            // turns about the page's normal (the pivot's local axis that points out of the page)
            Vector3 asse = figura.parent != null
                ? figura.parent.InverseTransformDirection(-figura.parent.forward)
                : Vector3.back;
            figura.localRotation = Quaternion.AngleAxis(Mathf.Sin(giro * Mathf.Deg2Rad) * 18f, asse) * rotFigura;
            if (titolo != null) titolo.color = Color.Lerp(coloreTitolo, new Color(0.1f, 0.6f, 0.25f), s);
        }
    }
}
