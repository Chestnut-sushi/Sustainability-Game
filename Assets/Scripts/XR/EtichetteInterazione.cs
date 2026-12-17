using System.Collections.Generic;
using SustainabilityGame.Acqua;
using SustainabilityGame.Verde;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace SustainabilityGame.XR
{
    /// <summary>
    /// Progress of the actions that take time, floating next to them and facing the player: a bar and
    /// its percentage, nothing else. There are no hints about what to do or which button to press: the
    /// only other visual cue is the green outline of what can be used (ContornoInteragibile).
    ///   - filling the water bottle under a drinking fountain: how full it is
    ///   - watering a sapling: how far it has grown
    /// </summary>
    public class EtichetteInterazione : MonoBehaviour
    {
        [SerializeField] NearFarInteractor manoSinistra;
        [SerializeField] NearFarInteractor manoDestra;
        [SerializeField] Transform testa;

        class Indicatore
        {
            public GameObject go; public TextMeshProUGUI testo; public RectTransform riempimento;
        }
        readonly List<Indicatore> pool = new List<Indicatore>();
        int usate;

        void Awake()
        {
            if (testa == null && Camera.main != null) testa = Camera.main.transform;
        }

        void LateUpdate()
        {
            usate = 0;
            if (testa == null) testa = Camera.main != null ? Camera.main.transform : null;
            if (testa == null) { Nascondi(); return; }
            Fontane();
            Annaffiatura(manoSinistra);
            Annaffiatura(manoDestra);
            Nascondi();
        }

        /// <summary>The bottle under a running fountain: how full it is.</summary>
        void Fontane()
        {
            foreach (var f in Fontanella.Tutte)
            {
                if (f == null || !f.MostraEtichetta || !f.BorracciaSotto) continue;
                // above the spout, so the tap and the bottle stay visible, and at least 1 m from the eyes
                Vector3 p = f.PuntaBeccuccio + Vector3.up * 0.6f;
                Vector3 v = p - testa.position;
                if (v.magnitude < 1f) p = testa.position + v.normalized * 1f;
                Mostra(p, f.Livello);
            }
        }

        /// <summary>A hand watering a sapling: how far it has grown.</summary>
        void Annaffiatura(NearFarInteractor mano)
        {
            if (mano == null || !mano.hasSelection) return;
            var can = (mano.interactablesSelected[0] as Component)?.GetComponent<Annaffiatoio>();
            if (can == null || can.Bersaglio == null || !can.StaVersando) return;
            Mostra(Davanti(can.Bersaglio), can.Bersaglio.Progresso);
        }

        /// <summary>In front of the sapling, on the player's side, a little below eye level, so it
        /// stays in view even standing close.</summary>
        Vector3 Davanti(Component c)
        {
            var r = c.GetComponent<Renderer>();
            Bounds b = r != null ? r.bounds : new Bounds(c.transform.position, Vector3.one);
            Vector3 verso = testa.position - b.center; verso.y = 0f;
            verso = verso.sqrMagnitude > 1e-4f ? verso.normalized : Vector3.forward;
            float raggio = Mathf.Max(b.extents.x, b.extents.z);
            Vector3 p = b.center + verso * (raggio + 0.12f);
            p.y = Mathf.Min(b.max.y + 0.25f, testa.position.y - 0.25f);
            return p;
        }

        void Mostra(Vector3 pos, float progresso)
        {
            var e = Prendi();
            e.go.SetActive(true);
            e.go.transform.position = pos;
            Vector3 verso = pos - testa.position;
            verso.y = 0f;
            if (verso.sqrMagnitude > 1e-4f) e.go.transform.rotation = Quaternion.LookRotation(verso.normalized, Vector3.up);
            progresso = Mathf.Clamp01(progresso);
            string testo = Mathf.RoundToInt(progresso * 100f) + "%";
            if (e.testo.text != testo) e.testo.text = testo;
            e.riempimento.anchorMax = new Vector2(progresso, 1f);
        }

        Indicatore Prendi()
        {
            if (usate < pool.Count) return pool[usate++];
            var e = Crea();
            pool.Add(e); usate++;
            return e;
        }

        void Nascondi()
        {
            for (int i = usate; i < pool.Count; i++) if (pool[i].go.activeSelf) pool[i].go.SetActive(false);
        }

        Indicatore Crea()
        {
            var go = new GameObject("Indicatore_Progresso", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(220, 70);
            rt.localScale = Vector3.one * 0.0018f;

            var sfondo = new GameObject("Sfondo", typeof(Image));
            sfondo.transform.SetParent(go.transform, false);
            var srt = (RectTransform)sfondo.transform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
            sfondo.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.07f, 0.78f);

            var t = new GameObject("Percentuale", typeof(TextMeshProUGUI));
            t.transform.SetParent(go.transform, false);
            var trt = (RectTransform)t.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(10, 22); trt.offsetMax = new Vector2(-10, -6);
            var tmp = t.GetComponent<TextMeshProUGUI>();
            tmp.fontSize = 34; tmp.fontStyle = FontStyles.Bold; tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;

            var barra = new GameObject("Barra", typeof(Image));
            barra.transform.SetParent(go.transform, false);
            var brt = (RectTransform)barra.transform;
            brt.anchorMin = new Vector2(0.08f, 0f); brt.anchorMax = new Vector2(0.92f, 0f);
            brt.pivot = new Vector2(0.5f, 0f); brt.anchoredPosition = new Vector2(0, 10); brt.sizeDelta = new Vector2(0, 10);
            barra.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.2f);
            var fill = new GameObject("Riempimento", typeof(Image));
            fill.transform.SetParent(barra.transform, false);
            var frt = (RectTransform)fill.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = new Vector2(0f, 1f); frt.offsetMin = frt.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().color = new Color(0.35f, 0.75f, 1f, 1f);

            return new Indicatore { go = go, testo = tmp, riempimento = frt };
        }
    }
}
