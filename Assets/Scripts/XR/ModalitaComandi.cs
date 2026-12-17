using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace SustainabilityGame.XR
{
    /// <summary>
    /// The two ways of playing, switched with the ù key (the only key that works in both):
    ///  - <b>Keyboard and mouse</b>: <see cref="SimulatoreVRDesktop"/> adds a simulated headset and controllers and
    ///    drives them. The real headset and controllers, if connected, are muted, so they cannot move the view.
    ///  - <b>VR</b>: the simulator and its devices are removed; head, hands, grabbing, the trigger, the buttons and
    ///    the thumbsticks come only from the real headset and controllers. The mouse is switched off and no game
    ///    key works (except ù).
    /// At start the game is in VR if a headset is connected and running, otherwise with keyboard and mouse;
    /// a headset that wakes up during the first seconds switches to VR as well, until ù is pressed.
    /// </summary>
    [DefaultExecutionOrder(-30100)]   // before the simulator
    [DisallowMultipleComponent]
    public class ModalitaComandi : MonoBehaviour
    {
        public enum Modalita { TastieraMouse, VR }

        public static Modalita Corrente { get; private set; } = Modalita.TastieraMouse;
        public static bool VR => Corrente == Modalita.VR;
        /// <summary>Raised after every change of mode (and once at start).</summary>
        public static event Action<Modalita> Cambiata;

        [SerializeField] SimulatoreVRDesktop simulatore;
        [Tooltip("Start in VR when a headset is connected")]
        [SerializeField] bool vrSeVisoreCollegato = true;
        [Tooltip("Seconds after start during which a headset that wakes up switches the game to VR")]
        [SerializeField] float attesaVisore = 10f;
        [Tooltip("Character of the key that switches the mode")]
        [SerializeField] string tasto = "ù";

        Unity.XR.CoreUtils.XROrigin origin;
        Unity.XR.CoreUtils.XROrigin.TrackingOriginMode modoOriginale;
        bool sceltaManuale, richiesta, pronto;
        float prossimoCambio, avviso = -10f, inizio;
        Keyboard tastieraAscoltata;

        void Awake()
        {
            if (simulatore == null) simulatore = GetComponent<SimulatoreVRDesktop>();
            if (simulatore != null) simulatore.enabled = false;   // switched on by Applica, once the mode is known
            origin = GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
            if (origin != null) modoOriginale = origin.RequestedTrackingOriginMode;
        }

        void OnEnable() { InputSystem.onDeviceChange += SuDispositivo; }

        void Start()
        {
            Applica(vrSeVisoreCollegato && VisoreReale() ? Modalita.VR : Modalita.TastieraMouse);
            pronto = true;
            inizio = Time.unscaledTime;
        }

        void OnDisable()
        {
            InputSystem.onDeviceChange -= SuDispositivo;
            if (tastieraAscoltata != null) { tastieraAscoltata.onTextInput -= SuTesto; tastieraAscoltata = null; }
            // leave every device on: the editor keeps device states between Play sessions
            AbilitaDispositiviReali(true);
            if (Mouse.current != null && !Mouse.current.enabled) InputSystem.EnableDevice(Mouse.current);
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k != tastieraAscoltata)
            {
                if (tastieraAscoltata != null) tastieraAscoltata.onTextInput -= SuTesto;
                tastieraAscoltata = k;
                if (k != null) k.onTextInput += SuTesto;
            }
            // the key that types "ù" on the current layout (Italian: next to à), or its character
            if (k != null)
            {
                KeyControl kc = string.IsNullOrEmpty(tasto) ? null : k.FindKeyOnCurrentKeyboardLayout(tasto);
                if (kc != null && kc.wasPressedThisFrame) richiesta = true;
            }
            if (richiesta)
            {
                richiesta = false;
                if (Time.unscaledTime >= prossimoCambio)
                {
                    prossimoCambio = Time.unscaledTime + 0.3f;
                    sceltaManuale = true;
                    Applica(VR ? Modalita.TastieraMouse : Modalita.VR);
                }
            }
        }

        void SuTesto(char c)
        {
            if (!string.IsNullOrEmpty(tasto) && char.ToLowerInvariant(c) == char.ToLowerInvariant(tasto[0])) richiesta = true;
        }

        void SuDispositivo(InputDevice d, InputDeviceChange cambio)
        {
            if (cambio != InputDeviceChange.Added || !Reale(d)) return;
            if (!VR)
            {
                // a headset that wakes up shortly after start: play it in VR (until the player chooses)
                if (pronto && vrSeVisoreCollegato && !sceltaManuale && d is XRHMD && Time.unscaledTime - inizio < attesaVisore)
                    Applica(Modalita.VR);
                else if (d.enabled) InputSystem.DisableDevice(d);   // muted while playing with keyboard and mouse
            }
        }

        /// <summary>Switches the controls to the given mode.</summary>
        public void Applica(Modalita m)
        {
            Corrente = m;
            bool vr = m == Modalita.VR;
            if (vr)
            {
                if (simulatore != null) simulatore.enabled = false;   // removes the simulated headset and controllers
                AbilitaDispositiviReali(true);
                if (Mouse.current != null && Mouse.current.enabled) InputSystem.DisableDevice(Mouse.current);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                // real height from the floor
                if (origin != null) origin.RequestedTrackingOriginMode = Unity.XR.CoreUtils.XROrigin.TrackingOriginMode.Floor;
                if (!VisoreReale()) Debug.LogWarning("[VR] modalità VR attiva, ma nessun visore risulta collegato");
            }
            else
            {
                AbilitaDispositiviReali(false);
                if (Mouse.current != null && !Mouse.current.enabled) InputSystem.EnableDevice(Mouse.current);
                if (origin != null) origin.RequestedTrackingOriginMode = modoOriginale;
                if (simulatore != null) simulatore.enabled = true;
            }
            avviso = Time.unscaledTime;
            Debug.Log(vr ? "[VR] comandi: visore e controller VR (ù per tastiera e mouse)"
                         : "[VR] comandi: tastiera e mouse (ù per il visore VR)");
            Cambiata?.Invoke(m);
        }

        /// <summary>A tracked device that is not one of the simulator's (headset, controllers, tracked hands).</summary>
        static bool Reale(InputDevice d) =>
            d is TrackedDevice && !(d is XRSimulatedHMD) && !(d is XRSimulatedController);

        static void AbilitaDispositiviReali(bool abilita)
        {
            foreach (var d in InputSystem.devices)
            {
                if (!Reale(d) || d.enabled == abilita) continue;
                if (abilita) InputSystem.EnableDevice(d); else InputSystem.DisableDevice(d);
            }
        }

        /// <summary>A real headset is connected and the XR display is running.</summary>
        public static bool VisoreReale()
        {
            foreach (var d in InputSystem.devices)
                if (d is XRHMD && !(d is XRSimulatedHMD)) return true;
            var display = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(display);
            foreach (var s in display) if (s.running) return true;
            return false;
        }

        // short notice in the game window after each switch
        GUIStyle stile;
        void OnGUI()
        {
            float t = Time.unscaledTime - avviso;
            if (t > 2.5f) return;
            if (stile == null)
                stile = new GUIStyle(GUI.skin.box) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var c = GUI.color; GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((2.5f - t) * 2f));
            string s = VR ? "Comandi: visore VR   (ù per tastiera e mouse)" : "Comandi: tastiera e mouse   (ù per il visore VR)";
            GUI.Box(new Rect(Screen.width * 0.5f - 300f, 24f, 600f, 46f), s, stile);
            GUI.color = c;
        }
    }
}
