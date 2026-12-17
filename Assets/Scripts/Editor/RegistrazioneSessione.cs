using System;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

namespace SustainabilityGame.EditorTools
{
    /// <summary>
    /// Recording of a Play mode session on request, as in the AUI project (AuiRecorderHook).
    /// The normal Play button never records. Menu "Sustainability Game":
    ///   - Play (senza registrazione): starts Play mode without recording.
    ///   - Registra (interattivo): starts Play mode and records it until Play mode is exited:
    ///     main camera 1920x1080, H.264 MP4 at the highest quality, with the game audio, 30 fps.
    ///     Every take gets its own file, named with date and time, in the "Registrazioni" folder next to
    ///     Assets (not imported by Unity). While recording, the Game view (set to 1920x1080 by the
    ///     Recorder) is zoomed to fit its window, so the whole picture stays visible; afterwards it
    ///     gets back its previous resolution.
    ///   - Apri cartella registrazioni.
    /// </summary>
    [InitializeOnLoad]
    public static class RegistrazioneSessione
    {
        const string ChiaveRegistra = "SustainabilityGame.Registra";
        const int Larghezza = 1920, Altezza = 1080;
        const float FrameRate = 30f;
        const float BitrateMbps = 40f;   // well above the "High" preset at 1080p

        /// <summary>Folder of the recordings: Registrazioni, in the project root.</summary>
        public static string Cartella => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Registrazioni"));

        static RecorderController controller;
        static string fileCorrente;

        static RegistrazioneSessione()
        {
            EditorApplication.playModeStateChanged += CambioModo;
        }

        [MenuItem("Sustainability Game/Play (senza registrazione)", false, 0)]
        public static void Gioca() { EditorPrefs.SetBool(ChiaveRegistra, false); EditorApplication.isPlaying = true; }

        /// <summary>Session driven by the player, recorded until Play mode is exited.</summary>
        [MenuItem("Sustainability Game/Registra (interattivo)", false, 1)]
        public static void Registra() { EditorPrefs.SetBool(ChiaveRegistra, true); EditorApplication.isPlaying = true; }

        [MenuItem("Sustainability Game/Apri cartella registrazioni", false, 20)]
        static void ApriCartella()
        {
            Directory.CreateDirectory(Cartella);
            EditorUtility.RevealInFinder(Cartella + Path.DirectorySeparatorChar);
        }

        [MenuItem("Sustainability Game/Play (senza registrazione)", true)]
        [MenuItem("Sustainability Game/Registra (interattivo)", true)]
        static bool FuoriDaPlay() => !EditorApplication.isPlaying;

        static void CambioModo(PlayModeStateChange stato)
        {
            if (stato == PlayModeStateChange.EnteredPlayMode && EditorPrefs.GetBool(ChiaveRegistra, false)) Avvia();
            if (stato == PlayModeStateChange.ExitingPlayMode)
            {
                Ferma();
                // one take per request: the next Play records only if asked again
                EditorPrefs.SetBool(ChiaveRegistra, false);
            }
        }

        static void Avvia()
        {
            try
            {
                Directory.CreateDirectory(Cartella);
                string nome = "Sessione_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");

                var film = ScriptableObject.CreateInstance<MovieRecorderSettings>();
                film.name = "Sessione Sustainability Game";
                film.Enabled = true;
                film.EncoderSettings = new CoreEncoderSettings
                {
                    Codec = CoreEncoderSettings.OutputCodec.MP4,
                    EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.Custom,
                    EncodingProfile = CoreEncoderSettings.H264EncodingProfile.High,
                    TargetBitRate = BitrateMbps
                };
                film.ImageInputSettings = new CameraInputSettings
                {
                    Source = ImageSource.MainCamera,
                    OutputWidth = Larghezza,
                    OutputHeight = Altezza,
                    RecordTransparency = false
                };
                film.CaptureAudio = true;
                film.OutputFile = Path.Combine(Cartella, nome);   // the recorder adds .mp4
                fileCorrente = film.OutputFile + ".mp4";

                var impostazioni = ScriptableObject.CreateInstance<RecorderControllerSettings>();
                impostazioni.AddRecorderSettings(film);
                impostazioni.SetRecordModeToManual();
                impostazioni.FrameRate = FrameRate;

                MemorizzaGameView();
                controller = new RecorderController(impostazioni);
                controller.PrepareRecording();
                if (controller.StartRecording())
                {
                    Debug.Log("[Registrazione] Avviata -> " + fileCorrente);
                    EditorApplication.update -= AdattaZoom;
                    EditorApplication.update += AdattaZoom;
                }
                else
                {
                    Debug.LogWarning("[Registrazione] Impossibile avviare la registrazione (vedi i messaggi del Recorder).");
                    controller = null;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Registrazione] Errore all'avvio: " + e.Message);
                controller = null;
            }
        }

        static void Ferma()
        {
            if (controller == null) return;
            try
            {
                if (controller.IsRecording()) controller.StopRecording();
                Debug.Log("[Registrazione] Salvata -> " + fileCorrente);
            }
            catch (Exception e) { Debug.LogWarning("[Registrazione] Errore alla chiusura: " + e.Message); }
            controller = null;
            EditorApplication.update -= AdattaZoom;
            RipristinaGameView();
        }

        // ---- Game view ----------------------------------------------------------------------
        // The Recorder switches the Game view to a fixed 1920x1080 resolution but keeps its zoom, so
        // a window smaller than that shows only the middle of the picture. While recording, the zoom
        // is kept at "fit the window" (the recording itself is unaffected); at the end the Game view
        // gets back the resolution it had before.
        static readonly Type TipoGameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        const System.Reflection.BindingFlags Tutti = System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        static int indiceDimensione = -1;

        static System.Collections.Generic.List<EditorWindow> GameViews()
        {
            var l = new System.Collections.Generic.List<EditorWindow>();
            if (TipoGameView != null)
                foreach (var o in Resources.FindObjectsOfTypeAll(TipoGameView)) if (o is EditorWindow w) l.Add(w);
            return l;
        }

        static void MemorizzaGameView()
        {
            indiceDimensione = -1;
            var g = GameViews();
            if (g.Count == 0) return;
            var p = TipoGameView.GetProperty("selectedSizeIndex", Tutti);
            if (p != null) indiceDimensione = (int)p.GetValue(g[0]);
            // left on the Recorder's own size by an earlier take: go back to Free Aspect instead
            if (DimensioneRecorder(g[0])) indiceDimensione = 0;
        }

        static bool DimensioneRecorder(EditorWindow g)
        {
            var dim = TipoGameView.GetProperty("currentGameViewSize", Tutti)?.GetValue(g);
            var testo = dim?.GetType().GetProperty("baseText", Tutti)?.GetValue(dim) as string;
            return testo != null && testo.StartsWith("Recording Resolution");
        }

        static void RipristinaGameView()
        {
            if (indiceDimensione < 0) return;
            try
            {
                var p = TipoGameView.GetProperty("selectedSizeIndex", Tutti);
                foreach (var g in GameViews()) { p?.SetValue(g, indiceDimensione); g.Repaint(); }
            }
            catch (Exception e) { Debug.LogWarning("[Registrazione] Game view non ripristinata: " + e.Message); }
            indiceDimensione = -1;
        }

        static void AdattaZoom()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= AdattaZoom; return; }
            try
            {
                var minimo = TipoGameView.GetProperty("minScale", Tutti);
                var attuale = TipoGameView.GetProperty("zoomAreaScale", Tutti);
                var snap = TipoGameView.GetMethod("SnapZoom", Tutti);
                if (minimo == null || attuale == null || snap == null) { EditorApplication.update -= AdattaZoom; return; }
                foreach (var g in GameViews())
                {
                    float adatta = (float)minimo.GetValue(g);
                    float zoom = ((Vector2)attuale.GetValue(g)).x;
                    if (Mathf.Abs(zoom - adatta) > 0.001f) { snap.Invoke(g, new object[] { adatta }); g.Repaint(); }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Registrazione] Zoom della Game view non adattato: " + e.Message);
                EditorApplication.update -= AdattaZoom;
            }
        }
    }
}
