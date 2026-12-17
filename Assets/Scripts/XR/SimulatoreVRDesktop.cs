using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace SustainabilityGame.XR
{
    /// <summary>
    /// Plays the VR game with keyboard and mouse (the keyboard-and-mouse mode of <see cref="ModalitaComandi"/>;
    /// ù switches to the real headset, which switches this component off).
    /// It adds a simulated headset and two simulated Quest controllers to the Input System and drives
    /// them, so the XR rig, the interactors and every interaction work exactly as in VR.
    ///
    ///   mouse                      head (look around)
    ///   W A S D                    left thumbstick  (walk)
    ///   Q / E                      right thumbstick (snap turn)
    ///   right mouse button         grip of the active hand    (grab / hold, release to drop or throw)
    ///   left mouse button          trigger of the active hand (use the held object)
    ///   hold Alt                   the mouse controls the left hand instead of the right
    ///   F / R                      A / B   (right controller)
    ///   Z / X                      X / Y   (left controller)
    ///   Esc                        menu button (and frees the cursor; click to capture it again)
    ///   mouse wheel                bring the active hand closer / further
    ///   Ctrl + mouse               move the active hand instead of the head
    ///   P                          raise the right wrist in front of the face to look at the smartwatch (P again: lower it)
    ///   K                          show / hide the score bar (BarraPunteggio)
    ///   ù                          switch to the VR headset and controllers (ModalitaComandi)
    /// </summary>
    [DefaultExecutionOrder(-30000)]
    public class SimulatoreVRDesktop : MonoBehaviour
    {
        [Tooltip("Camera Offset of the XR Origin: the simulated poses are relative to it")]
        [SerializeField] Transform cameraOffset;
        [SerializeField] float altezzaOcchi = 1.65f;
        [SerializeField] float sensibilita = 0.12f;
        [Header("Mano attiva (davanti allo sguardo)")]
        [SerializeField] Vector3 offsetManoAttiva = new Vector3(0.15f, -0.15f, 0.40f);
        [SerializeField] Vector2 limitiProfondita = new Vector2(0.25f, 0.85f);
        [Tooltip("Distance along the gaze where both the hand ray and the gaze meet")]
        [SerializeField] float distanzaConvergenza = 3f;
        [Header("Mano a riposo")]
        [SerializeField] Vector3 offsetManoRiposo = new Vector3(0.22f, -0.55f, 0.18f);
        [Header("Polso alzato (P): dove si vede lo schermo dello smartwatch, rispetto agli occhi")]
        [SerializeField] Vector3 posizioneOrologio = new Vector3(0f, -0.055f, 0.23f);
        [SerializeField] float durataAlzata = 0.45f;

        /// <summary>True while the right wrist is raised (or rising) to look at the watch.</summary>
        public static bool PolsoAlzato { get; private set; }
        float alzata;    // 0 = normal pose, 1 = watch in front of the eyes

        /// <summary>True while keyboard and mouse are standing in for headset and controllers.</summary>
        public static bool Attivo { get; private set; }
        /// <summary>True while Alt is held: the mouse drives the left hand.</summary>
        public static bool ManoSinistraAttiva { get; private set; }
        /// <summary>Test hooks for automated checks: hold grip / trigger of the active hand from code.</summary>
        public static bool ForzaPresa, ForzaGrilletto;

        XRSimulatedHMD hmd;
        XRSimulatedController sinistro, destro;
        float yaw, pitch;
        Vector3 offsetAttiva;            // current offset of the active hand (x mirrored for the left hand)
        bool aggiunti;

        void OnEnable()
        {
            offsetAttiva = offsetManoAttiva;
            if (cameraOffset == null)
            {
                var origin = GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
                if (origin != null && origin.CameraFloorOffsetObject != null) cameraOffset = origin.CameraFloorOffsetObject.transform;
            }
        }

        /// <summary>Adds the simulated devices and takes the mouse (on the first Update after being switched on
        /// by <see cref="ModalitaComandi"/>). The view starts from where the head is looking now.</summary>
        void Attiva()
        {
            AggiungiDispositivi();
            if (raggioSinistro == null && raggioDestro == null) TrovaInteractor();
            var cam = Camera.main;
            if (cam != null && cameraOffset != null)
            {
                var e = (Quaternion.Inverse(cameraOffset.rotation) * cam.transform.rotation).eulerAngles;
                yaw = e.y;
                pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -85f, 85f);
            }
            Attivo = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void OnDisable()
        {
            Attivo = false;
            ManoSinistraAttiva = false;
            PolsoAlzato = false;
            alzata = 0f;
            RimuoviDispositivi();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (raggioSinistro != null) raggioSinistro.gameObject.SetActive(true);
            if (raggioDestro != null) raggioDestro.gameObject.SetActive(true);
        }

        void AggiungiDispositivi()
        {
            if (aggiunti) return;
            hmd = InputSystem.AddDevice(new InputDeviceDescription
            {
                product = nameof(XRSimulatedHMD),
                capabilities = new XRDeviceDescriptor
                {
                    characteristics = UnityEngine.XR.InputDeviceCharacteristics.HeadMounted | UnityEngine.XR.InputDeviceCharacteristics.TrackedDevice,
                }.ToJson(),
            }) as XRSimulatedHMD;
            sinistro = AggiungiController(UnityEngine.XR.InputDeviceCharacteristics.Left, UnityEngine.InputSystem.CommonUsages.LeftHand);
            destro = AggiungiController(UnityEngine.XR.InputDeviceCharacteristics.Right, UnityEngine.InputSystem.CommonUsages.RightHand);
            aggiunti = true;
        }

        static XRSimulatedController AggiungiController(UnityEngine.XR.InputDeviceCharacteristics lato, InternedString uso)
        {
            var c = InputSystem.AddDevice(new InputDeviceDescription
            {
                product = nameof(XRSimulatedController),
                capabilities = new XRDeviceDescriptor
                {
                    deviceName = $"{nameof(XRSimulatedController)} - {uso}",
                    characteristics = lato | UnityEngine.XR.InputDeviceCharacteristics.HeldInHand |
                                      UnityEngine.XR.InputDeviceCharacteristics.Controller | UnityEngine.XR.InputDeviceCharacteristics.TrackedDevice,
                }.ToJson(),
            }) as XRSimulatedController;
            if (c != null) InputSystem.SetDeviceUsage(c, uso);
            return c;
        }

        void RimuoviDispositivi()
        {
            if (!aggiunti) return;
            if (hmd != null && hmd.added) InputSystem.RemoveDevice(hmd);
            if (sinistro != null && sinistro.added) InputSystem.RemoveDevice(sinistro);
            if (destro != null && destro.added) InputSystem.RemoveDevice(destro);
            aggiunti = false;
        }

        void Update()
        {
            if (!aggiunti) Attiva();
            if (!aggiunti) return;
            var k = Keyboard.current;
            var m = Mouse.current;
            if (k == null || m == null) return;

            // cursor capture, like a desktop FPS
            if (k.escapeKey.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            else if (m.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            bool catturato = Cursor.lockState == CursorLockMode.Locked;

            ManoSinistraAttiva = k.leftAltKey.isPressed || k.rightAltKey.isPressed;
            float lato = ManoSinistraAttiva ? -1f : 1f;

            // mouse: head, or the active hand while Ctrl is held
            Vector2 delta = catturato ? m.delta.ReadValue() * sensibilita : Vector2.zero;
            if (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed)
            {
                offsetAttiva.x = Mathf.Clamp(offsetAttiva.x + lato * delta.x * 0.004f, -0.45f, 0.55f);
                offsetAttiva.y = Mathf.Clamp(offsetAttiva.y + delta.y * 0.004f, -0.6f, 0.25f);
            }
            else
            {
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            }
            float ruota = m.scroll.ReadValue().y;
            if (Mathf.Abs(ruota) > 0.01f)
                offsetAttiva.z = Mathf.Clamp(offsetAttiva.z + Mathf.Sign(ruota) * 0.05f, limitiProfondita.x, limitiProfondita.y);

            // ---- headset
            float offsetY = cameraOffset != null ? cameraOffset.localPosition.y : 0f;
            Vector3 posTesta = new Vector3(0f, altezzaOcchi - offsetY, 0f);
            Quaternion rotTesta = Quaternion.Euler(pitch, yaw, 0f);
            var statoHmd = new XRSimulatedHMDState
            {
                centerEyePosition = posTesta, centerEyeRotation = rotTesta,
                devicePosition = posTesta, deviceRotation = rotTesta,
                leftEyePosition = posTesta, leftEyeRotation = rotTesta,
                rightEyePosition = posTesta, rightEyeRotation = rotTesta,
                trackingState = 3, isTracked = true,
            };
            Applica(hmd, statoHmd);

            // ---- controllers: the active one in front of the gaze, the other one resting at the side
            Vector3 mira = posTesta + rotTesta * Vector3.forward * distanzaConvergenza;
            Vector3 offA = new Vector3(offsetAttiva.x * lato, offsetAttiva.y, offsetAttiva.z);
            Vector3 posAttiva = posTesta + rotTesta * offA;
            Quaternion rotAttiva = Quaternion.LookRotation(mira - posAttiva, rotTesta * Vector3.up);

            Quaternion soloYaw = Quaternion.Euler(0f, yaw, 0f);
            Vector3 posRiposo = posTesta + soloYaw * new Vector3(offsetManoRiposo.x * -lato, offsetManoRiposo.y, offsetManoRiposo.z);
            Quaternion rotRiposo = soloYaw * Quaternion.Euler(35f, 0f, 0f);

            // P: the right wrist rises and turns the watch towards the eyes
            if (k.pKey.wasPressedThisFrame) PolsoAlzato = !PolsoAlzato;
            alzata = Mathf.MoveTowards(alzata, PolsoAlzato ? 1f : 0f, Time.deltaTime / Mathf.Max(0.05f, durataAlzata));

            bool presa = (m.rightButton.isPressed && catturato) || ForzaPresa;
            bool grilletto = (m.leftButton.isPressed && catturato) || ForzaGrilletto;

            // thumbsticks: walking on the left, snap turn on the right
            Vector2 cammina = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
            if (cammina.sqrMagnitude > 1f) cammina.Normalize();
            Vector2 gira = new Vector2((k.eKey.isPressed ? 1 : 0) - (k.qKey.isPressed ? 1 : 0), 0f);

            var statoSx = Stato(ManoSinistraAttiva ? posAttiva : posRiposo, ManoSinistraAttiva ? rotAttiva : rotRiposo,
                                ManoSinistraAttiva && presa, ManoSinistraAttiva && grilletto, cammina,
                                k.zKey.isPressed, k.xKey.isPressed, k.escapeKey.isPressed);
            Vector3 posDx = ManoSinistraAttiva ? posRiposo : posAttiva;
            Quaternion rotDx = ManoSinistraAttiva ? rotRiposo : rotAttiva;
            if (alzata > 0f) PosaPolsoAlzato(posTesta, rotTesta, ref posDx, ref rotDx);
            var statoDx = Stato(posDx, rotDx,
                                !ManoSinistraAttiva && presa, !ManoSinistraAttiva && grilletto, gira,
                                k.fKey.isPressed, k.rKey.isPressed, false);
            Applica(sinistro, statoSx);
            Applica(destro, statoDx);

            // the resting hand does not point at things (unless it is still holding something)
            AttivaInteractor(raggioSinistro, ManoSinistraAttiva);
            AttivaInteractor(raggioDestro, !ManoSinistraAttiva && alzata <= 0f);
        }

        /// <summary>Blends the right controller towards the pose that puts the watch screen in front of
        /// the eyes, facing them, with the top of the text up. The path rises in a small arc.</summary>
        void PosaPolsoAlzato(Vector3 posTesta, Quaternion rotTesta, ref Vector3 pos, ref Quaternion rot)
        {
            var orologio = Smartwatch.Istanza;
            if (orologio == null || controllerDestro == null) return;
            orologio.PosaSchermo(controllerDestro, out var pSchermo, out var rSchermo);
            Vector3 pVoluta = posTesta + rotTesta * posizioneOrologio;
            Quaternion rVoluta = Quaternion.LookRotation(pVoluta - posTesta, rotTesta * Vector3.up);
            Quaternion rCtrl = rVoluta * Quaternion.Inverse(rSchermo);
            Vector3 pCtrl = pVoluta - rCtrl * pSchermo;
            float t = Mathf.SmoothStep(0f, 1f, alzata);
            pos = Vector3.Lerp(pos, pCtrl, t) + rotTesta * Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.04f);
            rot = Quaternion.Slerp(rot, rCtrl, t);
        }

        Transform controllerDestro;

        UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor raggioSinistro, raggioDestro;

        void TrovaInteractor()
        {
            foreach (var nf in GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(true))
            {
                for (var t = nf.transform; t != null; t = t.parent)
                {
                    if (t.name == "Left Controller") { raggioSinistro = nf; break; }
                    if (t.name == "Right Controller") { raggioDestro = nf; controllerDestro = t; break; }
                }
            }
        }

        static void AttivaInteractor(UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor nf, bool attiva)
        {
            if (nf == null) return;
            bool vuole = attiva || nf.hasSelection;
            if (nf.gameObject.activeSelf != vuole) nf.gameObject.SetActive(vuole);
        }

        /// <summary>Writes the state now, both in the normal buffers and in the "before render" ones
        /// (the simulated devices update before rendering, which is where the camera pose is read).</summary>
        static void Applica<TState>(InputDevice dispositivo, TState stato) where TState : struct, IInputStateTypeInfo
        {
            if (dispositivo == null || !dispositivo.added) return;
            InputState.Change(dispositivo, stato);
            InputState.Change(dispositivo, stato, InputUpdateType.BeforeRender);
        }

        static XRSimulatedControllerState Stato(Vector3 pos, Quaternion rot, bool presa, bool grilletto, Vector2 levetta,
                                                bool primario, bool secondario, bool menu)
        {
            var s = new XRSimulatedControllerState
            {
                devicePosition = pos, deviceRotation = rot,
                trackingState = 3, isTracked = true, batteryLevel = 1f,
                grip = presa ? 1f : 0f, trigger = grilletto ? 1f : 0f,
                primary2DAxis = levetta,
            };
            if (presa) s = s.WithButton(ControllerButton.GripButton);
            if (grilletto) s = s.WithButton(ControllerButton.TriggerButton);
            if (primario) s = s.WithButton(ControllerButton.PrimaryButton);
            if (secondario) s = s.WithButton(ControllerButton.SecondaryButton);
            if (menu) s = s.WithButton(ControllerButton.MenuButton);
            if (levetta.sqrMagnitude > 0.01f) s = s.WithButton(ControllerButton.Primary2DAxisTouch);
            return s;
        }
    }
}
