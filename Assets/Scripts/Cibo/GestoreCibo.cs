using UnityEngine;

namespace SustainabilityGame.Cibo
{
    /// <summary>Scene-wide food prefabs used by the dispensers. One per scene.</summary>
    [DefaultExecutionOrder(-100)]
    public class GestoreCibo : MonoBehaviour
    {
        public static GestoreCibo Istanza { get; private set; }

        public GameObject hotDog;
        public GameObject empanada;
        [Tooltip("Bottle of water sold at the kiosk")]
        public GameObject acqua;
        [Tooltip("Dirty paper napkin left in the hand after eating (unsorted litter)")]
        public GameObject fazzoletto;
        [Tooltip("Empty plastic bottle left in the hand after drinking the bottled water (plastic litter)")]
        public GameObject bottigliaVuota;

        void Awake() { Istanza = this; }
        void OnDestroy() { if (Istanza == this) Istanza = null; }

        public GameObject Prefab(string tipo) =>
            tipo == "hotdog" ? hotDog : tipo == "empanada" ? empanada : tipo == "acqua" ? acqua : null;

        /// <summary>What is left in the hand once it is eaten or drunk.</summary>
        public GameObject Avanzo(string tipo) => tipo == "acqua" ? bottigliaVuota : fazzoletto;
    }
}
