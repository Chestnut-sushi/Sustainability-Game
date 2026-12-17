using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SustainabilityGame.Punteggio
{
    /// <summary>
    /// Score bar in the top-right corner of the game view, shown and hidden with K.
    /// Zero is in the middle: below zero the bar grows to the left in red, above zero to the right
    /// in green, one notch per point (12 on each side). Every change pops up its points ("+1", "-1")
    /// like a fighting-game combo counter: changes that follow each other quickly add up, then after
    /// a second the number fades and only the updated bar is left.
    /// It is a screen-space overlay: it appears in the game window (desktop simulator, recordings),
    /// not inside a VR headset.
    /// </summary>
    [DisallowMultipleComponent]
    public class BarraPunteggio : MonoBehaviour
    {
        [Tooltip("Visible when the game starts (K toggles it)")]
        public bool visibileAllAvvio = false;
        [Tooltip("Seconds the points stay on screen before fading")]
        public float durataNumero = 1f;

        static readonly Color Verde = new Color(0.30f, 0.85f, 0.38f);
        static readonly Color Rosso = new Color(0.93f, 0.27f, 0.25f);

        const float Larghezza = 380f, Altezza = 22f;

        GameObject radice;
        RectTransform riempimento;
        Image immagineRiempimento;
        RectTransform numeroRect;
        TextMeshProUGUI numero, motivo;
        CanvasGroup gruppoNumero;

        float valoreMostrato;       // animated towards the score
        int combo;                  // points shown in the popup
        float tempoNumero = -1f;    // seconds since the popup (re)appeared, -1 = hidden

        void Awake() { Costruisci(); radice.SetActive(visibileAllAvvio); }
        void OnEnable() { GestorePunteggio.PuntiCambiati += SuPunti; }
        void OnDisable() { GestorePunteggio.PuntiCambiati -= SuPunti; }

        void SuPunti(int delta, string perche)
        {
            if (!radice.activeSelf) return;
            // a new change while the number is still up adds to it, as long as it goes the same way
            bool continua = tempoNumero >= 0f && tempoNumero < durataNumero && Mathf.Sign(combo) == Mathf.Sign(delta);
            combo = continua ? combo + delta : delta;
            tempoNumero = 0f;
            numero.text = (combo > 0 ? "+" : "") + combo;
            numero.color = combo > 0 ? Verde : Rosso;
            motivo.text = perche;
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.kKey.wasPressedThisFrame)
            {
                radice.SetActive(!radice.activeSelf);
                valoreMostrato = GestorePunteggio.Punti;   // shown at once, not animated from the old value
                tempoNumero = -1f;
                gruppoNumero.alpha = 0f;
            }
            if (!radice.activeSelf) return;

            valoreMostrato = Mathf.MoveTowards(valoreMostrato, GestorePunteggio.Punti, Time.unscaledDeltaTime * 6f);
            AggiornaBarra(valoreMostrato);
            AggiornaNumero();
        }

        void AggiornaBarra(float v)
        {
            float f = Mathf.Clamp(v / GestorePunteggio.Massimo, -1f, 1f) * 0.5f;
            riempimento.anchorMin = new Vector2(f < 0f ? 0.5f + f : 0.5f, 0f);
            riempimento.anchorMax = new Vector2(f < 0f ? 0.5f : 0.5f + f, 1f);
            immagineRiempimento.color = f < 0f ? Rosso : Verde;
        }

        void AggiornaNumero()
        {
            if (tempoNumero < 0f) { gruppoNumero.alpha = 0f; return; }
            tempoNumero += Time.unscaledDeltaTime;
            const float Dissolvenza = 0.3f;
            if (tempoNumero > durataNumero + Dissolvenza) { tempoNumero = -1f; combo = 0; gruppoNumero.alpha = 0f; return; }
            gruppoNumero.alpha = tempoNumero <= durataNumero ? 1f : 1f - (tempoNumero - durataNumero) / Dissolvenza;
            // punch: big, then snaps back with a little wobble; drifts up while it fades
            float t = tempoNumero;
            float scala = 1f + 0.8f * Mathf.Exp(-t * 14f) * Mathf.Cos(t * 30f);
            numeroRect.localScale = Vector3.one * scala;
            numeroRect.localRotation = Quaternion.Euler(0f, 0f, 8f * Mathf.Exp(-t * 10f) * Mathf.Sin(t * 40f));
            float salita = tempoNumero > durataNumero ? (tempoNumero - durataNumero) * 60f : 0f;
            numeroRect.anchoredPosition = new Vector2(0f, salita);
        }

        // ---- UI built in code ----------------------------------------------------------------

        void Costruisci()
        {
            radice = new GameObject("HUD_Punteggio", typeof(Canvas), typeof(CanvasScaler));
            radice.transform.SetParent(transform, false);
            var canvas = radice.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = radice.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // the bar, top right
            var barra = Rect("Barra", radice.transform, new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(Larghezza, Altezza));
            var sfondo = barra.gameObject.AddComponent<Image>();
            sfondo.color = new Color(0.05f, 0.07f, 0.09f, 0.7f);
            var bordo = barra.gameObject.AddComponent<Outline>();
            bordo.effectColor = new Color(1f, 1f, 1f, 0.55f);
            bordo.effectDistance = new Vector2(2f, -2f);

            riempimento = Rect("Riempimento", barra, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            riempimento.offsetMin = new Vector2(0f, 3f);
            riempimento.offsetMax = new Vector2(0f, -3f);
            immagineRiempimento = riempimento.gameObject.AddComponent<Image>();
            immagineRiempimento.raycastTarget = false;

            // one notch per point, a stronger line at zero
            int n = GestorePunteggio.Massimo;
            for (int i = -n + 1; i < n; i++)
            {
                bool zero = i == 0;
                var tacca = Rect(zero ? "Zero" : "Tacca", barra, new Vector2(0.5f + 0.5f * i / n, 0.5f), Vector2.zero,
                                 new Vector2(zero ? 3f : 1f, zero ? Altezza + 10f : Altezza * 0.45f));
                tacca.pivot = new Vector2(0.5f, 0.5f);
                var img = tacca.gameObject.AddComponent<Image>();
                img.color = zero ? Color.white : new Color(1f, 1f, 1f, 0.3f);
                img.raycastTarget = false;
            }
            Etichetta(barra, "-", new Vector2(0f, 0.5f), new Vector2(-14f, 0f), Rosso);
            Etichetta(barra, "+", new Vector2(1f, 0.5f), new Vector2(14f, 0f), Verde);

            // the combo number, under the bar
            var gruppo = Rect("Combo", radice.transform, new Vector2(1f, 1f), new Vector2(-40f, -40f - Altezza - 12f), new Vector2(Larghezza, 110f));
            gruppo.pivot = new Vector2(1f, 1f);
            gruppoNumero = gruppo.gameObject.AddComponent<CanvasGroup>();
            gruppoNumero.alpha = 0f;
            gruppoNumero.blocksRaycasts = false;

            numeroRect = Rect("Numero", gruppo, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(Larghezza, 80f));
            numeroRect.pivot = new Vector2(0.5f, 0.6f);
            numero = numeroRect.gameObject.AddComponent<TextMeshProUGUI>();
            numero.fontSize = 72f;
            numero.fontStyle = FontStyles.Bold | FontStyles.Italic;
            numero.alignment = TextAlignmentOptions.Center;
            numero.outlineWidth = 0.25f;
            numero.outlineColor = new Color32(10, 12, 16, 255);
            numero.raycastTarget = false;

            var motivoRect = Rect("Motivo", gruppo, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(Larghezza, 28f));
            motivo = motivoRect.gameObject.AddComponent<TextMeshProUGUI>();
            motivo.fontSize = 22f;
            motivo.fontStyle = FontStyles.Bold;
            motivo.alignment = TextAlignmentOptions.Center;
            motivo.color = Color.white;
            motivo.outlineWidth = 0.2f;
            motivo.outlineColor = new Color32(10, 12, 16, 255);
            motivo.raycastTarget = false;

            AggiornaBarra(0f);
        }

        static void Etichetta(RectTransform padre, string testo, Vector2 ancora, Vector2 pos, Color colore)
        {
            var r = Rect("Segno", padre, ancora, pos, new Vector2(24f, 30f));
            r.pivot = new Vector2(0.5f, 0.5f);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = testo; t.fontSize = 26f; t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Center; t.color = colore; t.raycastTarget = false;
        }

        /// <summary>A RectTransform anchored at one point of its parent (pivot on the same point).</summary>
        static RectTransform Rect(string nome, Transform padre, Vector2 ancora, Vector2 posizione, Vector2 misura)
        {
            var r = new GameObject(nome, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(padre, false);
            r.anchorMin = r.anchorMax = r.pivot = ancora;
            r.anchoredPosition = posizione;
            r.sizeDelta = misura;
            return r;
        }
    }
}
