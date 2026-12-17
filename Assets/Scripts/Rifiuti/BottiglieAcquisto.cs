using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SustainabilityGame.Rifiuti
{
    /// <summary>
    /// Plastic bottles left around the park by bottled-water purchases (Figma flow: "bottled water
    /// -> plastic bottles"). The park model has 5 groups of 6 bottles (Blender collection
    /// Parco_Bottiglie_Rifiuti: empties Bottiglie_Acquisto_01..05 under Bottiglie_rifiuti), each spread
    /// over the whole park. They are hidden when the scene starts; every bottle of water bought shows
    /// the next group, with a short pop-in. After the fifth purchase nothing more appears.
    /// The bottles are ordinary litter (Rifiuto, plastic): they can be picked up and sorted.
    /// Created by itself when the scene starts.
    /// </summary>
    [DisallowMultipleComponent]
    public class BottiglieAcquisto : MonoBehaviour
    {
        const string NomeRadice = "Bottiglie_rifiuti";
        const string PrefissoGruppo = "Bottiglie_Acquisto_";

        readonly List<Transform> gruppi = new List<Transform>();
        int mostrati;

        /// <summary>Groups already shown (one per bottle of water bought).</summary>
        public int GruppiMostrati => mostrati;
        public int GruppiTotali => gruppi.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Crea()
        {
            if (FindAnyObjectByType<BottiglieAcquisto>() != null) return;
            new GameObject("_BottiglieAcquisto").AddComponent<BottiglieAcquisto>();
        }

        void Awake()
        {
            Transform radice = null;
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == NomeRadice) { radice = t; break; }
            if (radice == null) { Debug.LogWarning("[Bottiglie] gruppo " + NomeRadice + " non trovato nel parco"); return; }
            foreach (Transform g in radice) if (g.name.StartsWith(PrefissoGruppo)) gruppi.Add(g);
            gruppi.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (var g in gruppi) g.gameObject.SetActive(false);
        }

        void OnEnable() { SustainabilityGame.Punteggio.GestorePunteggio.Acquistato += SuAcquisto; }
        void OnDisable() { SustainabilityGame.Punteggio.GestorePunteggio.Acquistato -= SuAcquisto; }

        void SuAcquisto(string tipo)
        {
            if (tipo != "acqua" || mostrati >= gruppi.Count) return;
            var g = gruppi[mostrati++];
            Debug.Log($"[Bottiglie] acqua comprata: compaiono le bottiglie del gruppo {mostrati}/{gruppi.Count}");
            StartCoroutine(Comparsa(g));
        }

        /// <summary>The bottles grow from nothing, one after the other.</summary>
        IEnumerator Comparsa(Transform gruppo)
        {
            var bottiglie = new List<Transform>();
            var scale = new List<Vector3>();
            foreach (Transform b in gruppo) { bottiglie.Add(b); scale.Add(b.localScale); b.localScale = Vector3.zero; }
            gruppo.gameObject.SetActive(true);
            const float durata = 0.35f, ritardo = 0.08f;
            for (float t = 0f; t < durata + ritardo * bottiglie.Count; t += Time.deltaTime)
            {
                for (int i = 0; i < bottiglie.Count; i++)
                {
                    if (bottiglie[i] == null) continue;
                    float k = Mathf.Clamp01((t - i * ritardo) / durata);
                    bottiglie[i].localScale = scale[i] * EaseOutBack(k);
                }
                yield return null;
            }
            for (int i = 0; i < bottiglie.Count; i++) if (bottiglie[i] != null) bottiglie[i].localScale = scale[i];
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }
}
