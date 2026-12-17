using UnityEngine;

namespace SustainabilityGame.Interazione
{
    /// <summary>Text settings carried by an empty in the park FBX (Blender property "testo_unity").
    /// The import postprocessor reads it, builds a TextMeshPro child and removes this component,
    /// so in the scene the sign text is an ordinary, editable TextMeshPro.</summary>
    public class TestoCartello : MonoBehaviour
    {
        public string testo = "";
        [Tooltip("Font size in Blender (metres per em)")]
        public float dimensione = 0.1f;
        public Color colore = Color.white;
        public string allineamento = "center";
    }
}
