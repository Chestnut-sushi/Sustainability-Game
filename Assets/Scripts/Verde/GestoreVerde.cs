using UnityEngine;

namespace SustainabilityGame.Verde
{
    /// <summary>Scene-wide resources for the green interactions: the adult tree models and the
    /// particle material. One per scene.</summary>
    [DefaultExecutionOrder(-100)]
    public class GestoreVerde : MonoBehaviour
    {
        public static GestoreVerde Istanza { get; private set; }

        [Tooltip("FBX with the adult trees (children named <albero_adulto>_adulto)")]
        public GameObject catalogoAlberi;
        public Material materialeParticelle;

        void Awake() { Istanza = this; }
        void OnDestroy() { if (Istanza == this) Istanza = null; }

        public void FaiCrescere(Alberello a)
        {
            var modello = TrovaModello(a.alberoAdulto);
            if (modello == null) { Debug.LogWarning($"[Verde] manca il modello {a.alberoAdulto}_adulto"); return; }
            a.Cresci(modello, materialeParticelle);
        }

        GameObject TrovaModello(string nome)
        {
            if (catalogoAlberi == null || string.IsNullOrEmpty(nome)) return null;
            foreach (Transform figlio in catalogoAlberi.transform)
                if (figlio.name == nome + "_adulto" || figlio.name == nome) return figlio.gameObject;
            return null;
        }
    }
}
