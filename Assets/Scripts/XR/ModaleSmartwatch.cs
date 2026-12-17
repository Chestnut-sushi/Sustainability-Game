using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SustainabilityGame.XR
{
    /// <summary>
    /// Modal that shows the smartwatch content large and clear in front of the player while they look at
    /// the watch (wrist raised, screen towards the eyes: Smartwatch.InUso).
    /// It is a world-space panel, so it is seen in the headset too: it opens in front of the eyes, just above
    /// the raised wrist, follows the head softly and closes when the wrist goes down.
    /// It looks like a big watch face: red frame, light-blue bezel, pastel gradient, dark text.
    /// Created at run time by the Smartwatch.
    /// </summary>
    public class ModaleSmartwatch : MonoBehaviour
    {
        [Tooltip("Distance from the eyes (m)")]
        public float distanza = 0.55f;
        [Tooltip("Height above the line of sight (m), so the modal does not cover the raised wrist")]
        public float sopraSguardo = 0.05f;
        [Tooltip("Panel size (m)")]
        public Vector2 dimensione = new Vector2(0.20f, 0.24f);
        public float durataAnimazione = 0.18f;
        public float morbidezzaInseguimento = 6f;

        const float Scala = 0.001f;   // canvas units are millimetres

        Smartwatch orologio;
        Transform testa;
        Canvas canvas;
        CanvasGroup gruppo;
        RectTransform pannello;
        TextMeshProUGUI ora, data, passi;
        float aperta;           // 0 closed .. 1 open
        bool visibile;

        public bool Aperta => visibile;

        public static ModaleSmartwatch Crea(Smartwatch orologio)
        {
            var go = new GameObject("Modale_Smartwatch");
            var m = go.AddComponent<ModaleSmartwatch>();
            m.orologio = orologio;
            return m;
        }

        void Start()
        {
            var cam = Camera.main;
            testa = cam != null ? cam.transform : null;
            Costruisci();
            canvas.gameObject.SetActive(false);
        }

        void Costruisci()
        {
            // the canvas is a child, so switching it off does not stop this component
            var cgo = new GameObject("Canvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 400;
            gruppo = cgo.AddComponent<CanvasGroup>();
            gruppo.interactable = false; gruppo.blocksRaycasts = false;
            var rt = (RectTransform)cgo.transform;
            rt.sizeDelta = dimensione / Scala;
            rt.localScale = Vector3.one * Scala;

            pannello = new GameObject("Pannello", typeof(RectTransform)).GetComponent<RectTransform>();
            pannello.SetParent(cgo.transform, false);
            pannello.anchorMin = Vector2.zero; pannello.anchorMax = Vector2.one;
            pannello.offsetMin = pannello.offsetMax = Vector2.zero;
            var sfondo = pannello.gameObject.AddComponent<RawImage>();
            sfondo.texture = Sfondo(Mathf.RoundToInt(dimensione.x / Scala * 2f), Mathf.RoundToInt(dimensione.y / Scala * 2f));
            sfondo.raycastTarget = false;

            float w = dimensione.x / Scala, h = dimensione.y / Scala;
            data = Testo("Data", new Vector2(0f, h * 0.27f), new Vector2(w * 0.8f, h * 0.12f), 17f, FontStyles.Bold);
            ora = Testo("Ora", new Vector2(0f, h * 0.0f), new Vector2(w * 0.86f, h * 0.32f), 52f, FontStyles.Bold);
            ora.characterSpacing = -3f;
            passi = Testo("Passi", new Vector2(0f, -h * 0.26f), new Vector2(w * 0.8f, h * 0.11f), 16f, FontStyles.Normal);
        }

        TextMeshProUGUI Testo(string nome, Vector2 pos, Vector2 dim, float corpo, FontStyles stile)
        {
            var go = new GameObject(nome, typeof(RectTransform));
            go.transform.SetParent(pannello, false);
            var r = (RectTransform)go.transform;
            r.anchoredPosition = pos; r.sizeDelta = dim;
            var t = go.AddComponent<TextMeshProUGUI>();
            if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
            t.fontSize = corpo; t.fontStyle = stile;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = new Color(0.10f, 0.10f, 0.16f);
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Rounded watch face: red frame, light-blue bezel, black rim, pastel conic gradient.</summary>
        static Texture2D Sfondo(int larg, int alt)
        {
            var tex = new Texture2D(larg, alt, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Modale_Smartwatch" };
            var px = new Color32[larg * alt];
            float raggio = larg * 0.16f;
            var rosso = new Color(0.86f, 0.12f, 0.10f); var azzurro = new Color(0.36f, 0.62f, 0.88f); var nero = new Color(0.04f, 0.04f, 0.05f);
            float bordoRosso = larg * 0.035f, bordoAzzurro = larg * 0.085f, bordoNero = larg * 0.105f;
            var centro = new Vector2(0.42f, 0.38f);
            for (int y = 0; y < alt; y++)
                for (int x = 0; x < larg; x++)
                {
                    // distance inside the rounded rectangle (positive = inside)
                    float qx = Mathf.Abs(x + 0.5f - larg * 0.5f) - (larg * 0.5f - raggio);
                    float qy = Mathf.Abs(y + 0.5f - alt * 0.5f) - (alt * 0.5f - raggio);
                    float fuori = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f);
                    float dentro = raggio - fuori;
                    Color c;
                    if (dentro < bordoRosso) c = rosso;
                    else if (dentro < bordoAzzurro) c = azzurro;
                    else if (dentro < bordoNero) c = nero;
                    else
                    {
                        var d = new Vector2((x + 0.5f) / larg, (y + 0.5f) / alt) - centro;
                        float hue = Mathf.Repeat(Mathf.Atan2(d.y, d.x) / (2f * Mathf.PI) + 0.62f, 1f);
                        c = Color.Lerp(new Color(0.97f, 0.95f, 0.93f), Color.HSVToRGB(hue, 0.42f, 0.98f), Mathf.SmoothStep(0.15f, 1f, Mathf.Clamp01(d.magnitude * 2.2f)));
                    }
                    c.a = Mathf.Clamp01(dentro + 0.5f);   // anti-aliased edge
                    px[y * larg + x] = c;
                }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        Vector3 PosizioneVoluta(out Quaternion rotazione)
        {
            Vector3 occhi = testa.position;
            Vector3 p = occhi + testa.forward * distanza + testa.up * sopraSguardo;
            rotazione = Quaternion.LookRotation(p - occhi, testa.up);
            return p;
        }

        void LateUpdate()
        {
            if (orologio == null || testa == null || canvas == null) return;
            bool vuole = orologio.InUso;
            if (vuole && !visibile)
            {
                // opens right in front of the eyes
                transform.position = PosizioneVoluta(out var r);
                transform.rotation = r;
                canvas.gameObject.SetActive(true);
            }
            visibile = vuole;
            aperta = Mathf.MoveTowards(aperta, visibile ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, durataAnimazione));
            if (aperta <= 0f) { if (canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false); return; }

            // soft follow of the head
            var pos = PosizioneVoluta(out var rot);
            float k = 1f - Mathf.Exp(-morbidezzaInseguimento * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, pos, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, k);

            float t = Mathf.SmoothStep(0f, 1f, aperta);
            gruppo.alpha = t;
            pannello.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, t);

            ora.text = orologio.Ora; data.text = orologio.Data; passi.text = orologio.Passi;
        }
    }
}
