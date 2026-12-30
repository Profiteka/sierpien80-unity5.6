using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevice = UnityEngine.XR.InputDevice;

namespace Sierpien80
{
    /// <summary>Miejsce gracza w scenie: punkt, kierunek patrzenia i wysokość oczu nad podłogą sceny.</summary>
    public readonly struct PlayerStart
    {
        /// <summary>Punkt na podłodze w układzie źródłowym.</summary>
        public readonly Vector3 Floor;
        /// <summary>Zwrot w stopniach. Zero to strona bramy, plus to lewo.</summary>
        public readonly float TurnDeg;
        public readonly float EyesM;

        public PlayerStart(Vector3 floor, float turnDeg, float eyesM)
        {
            Floor = floor;
            TurnDeg = turnDeg;
            EyesM = eyesM;
        }
    }

    /// <summary>
    /// Głowa i dłonie gracza. Wysokość oczu na początku sceny jest zawsze taka sama, bez względu na to, czy ktoś
    /// naprawdę siedzi, czy stoi. Potem każdy ruch głowy działa tak jak zwykle.
    /// </summary>
    public sealed class PlayerRig
    {
        /// <summary>Poniżej tej długości rzut wzroku na podłogę nie mówi, dokąd zwrócona jest twarz.</summary>
        private const float MinHorizontal = 0.3f;
        /// <summary>Większy i szybszy skok między klatkami to nie ruch głowy, tylko przesunięty układ odniesienia gogli.</summary>
        private const float JumpM = 0.35f;
        private const float JumpMPerS = 8;
        private const float JumpDeg = 45;
        private const float JumpDegPerS = 1500;
        /// <summary>Tyle klatek pod rząd głowa musi być widoczna bez skoków, zanim ustawimy gracza na miejscu startu.</summary>
        private const int SteadyFrames = 12;

        public readonly Transform Origin;
        public readonly Camera Camera;
        public readonly ScreenFade Fade;
        public readonly IReadOnlyList<Hand> Hands;
        private readonly Transform head;
        private readonly List<XRInputSubsystem> trackers = new List<XRInputSubsystem>();
        private bool isListening;
        private int steady;
        /// <summary>Czy ostatnie ustawienie gracza wzięło się z prawdziwego położenia głowy w obecnym układzie odniesienia.</summary>
        private bool isPlacedForReal;
        private Vector3 lastPlace;
        private Quaternion lastTurn = Quaternion.identity;
        private bool hasPresence;
        private bool ignoresPresence;

        public PlayerRig()
        {
            Origin = new GameObject("Gracz").transform;
            var headItem = new GameObject("Glowa") { tag = "MainCamera" };
            head = headItem.transform;
            head.SetParent(Origin, false);
            Camera = headItem.AddComponent<Camera>();
            Camera.nearClipPlane = 0.1f;
            Camera.farClipPlane = 9500;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Color.black;
            Camera.allowHDR = false;
            Camera.fieldOfView = 75;
            UniversalAdditionalCameraData extra = Camera.GetUniversalAdditionalCameraData();
            extra.renderShadows = false;
            extra.renderPostProcessing = false;
            extra.requiresColorOption = CameraOverrideOption.Off;
            extra.requiresDepthOption = CameraOverrideOption.Off;
            headItem.AddComponent<AudioListener>();
            AddTracking(headItem);
            Hands = new[] { new Hand(Side.Left, Origin), new Hand(Side.Right, Origin) };
            Fade = new ScreenFade(head);
        }

        /// <summary>Gracz wyśrodkował widok albo gogle zmieniły układ odniesienia, więc trzeba go ustawić jeszcze raz.</summary>
        public event System.Action Recentered;

        /// <summary>
        /// Czy obraz idzie do gogli. Bez nich widok na monitorze stoi w miejscu startu. Aplikacja zainstalowana w goglach
        /// zaczyna działać, zanim zgłosi się ekran, więc tam gogle są zawsze.
        /// </summary>
        public static bool HasHeadset => Application.platform == RuntimePlatform.Android || XRSettings.isDeviceActive;

        public Vector3 Eyes => head.position;

        public Transform Head => head;

        /// <summary>Oczy gracza w układzie źródłowym sceny.</summary>
        public Vector3 EyesInScene => Curves.ToUnity(head.position);

        /// <summary>Kierunek twarzy w stopniach układu źródłowego: zero to strona bramy, plus to lewo.</summary>
        public float HeadTurnDeg => -FaceDeg(head.rotation);

        /// <summary>Czy gogle podają już prawdziwe i ustalone położenie głowy.</summary>
        public bool IsHeadTracked => !HasHeadset || Rehearsal.IsRunning || steady >= SteadyFrames;

        /// <summary>Czy ktoś ma gogle na głowie. Czujnik mają wszystkie Questy.</summary>
        public bool IsWorn
        {
            get
            {
                InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                if (ignoresPresence || !device.isValid || !device.TryGetFeatureValue(CommonUsages.userPresence, out bool isWorn))
                {
                    return true;
                }
                hasPresence |= isWorn;
                return isWorn;
            }
        }

        private bool IsHeadSeen
        {
            get
            {
                InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                if (!device.isValid || head.localPosition == Vector3.zero)
                {
                    return false;
                }
                const InputTrackingState whole = InputTrackingState.Position | InputTrackingState.Rotation;
                return !device.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState state) || (state & whole) == whole;
            }
        }

        public void Update()
        {
            ListenForRecentering();
            WatchForJumps();
            foreach (Hand hand in Hands)
            {
                if (!Rehearsal.IsRunning)
                {
                    hand.Update();
                    // Spust naciska tylko ktoś w goglach. Jeśli czujnik nigdy nikogo nie zauważył, to nie działa.
                    ignoresPresence |= hand.WasTriggerPressed && !hasPresence;
                }
            }
        }

        /// <summary>
        /// Przesuwa i obraca układ gracza tak, żeby oczy znalazły się dokładnie nad punktem startu, na wysokości
        /// z danych sceny, a twarz patrzyła w kierunku sceny. Gracz może siedzieć albo stać w dowolnym miejscu pokoju.
        /// </summary>
        public void Place(PlayerStart start)
        {
            Quaternion turn = Quaternion.Euler(0, -start.TurnDeg - FaceDeg(head.localRotation), 0);
            Vector3 eyes = Curves.ToUnity(start.Floor) + Vector3.up * start.EyesM;
            Origin.SetPositionAndRotation(eyes - turn * head.localPosition, turn);
            isPlacedForReal = steady >= SteadyFrames;
        }

        /// <summary>W próbie bez gogli położenie głowy w pokoju podaje komputer zamiast czujników.</summary>
        public void SimulateHead(Vector3 placeInRoom, Quaternion turnInRoom)
        {
            head.GetComponent<TrackedPoseDriver>().enabled = false;
            head.SetLocalPositionAndRotation(placeInRoom, turnInRoom);
        }

        /// <summary>Kierunek, w którym zwrócona jest twarz, jako obrót wokół osi pionowej w układzie Unity.</summary>
        private static float FaceDeg(Quaternion orientation)
        {
            Vector3 look = orientation * Vector3.forward;
            if (new Vector2(look.x, look.z).magnitude < MinHorizontal)
            {
                // Gracz patrzy w podłogę albo w sufit. Kierunek twarzy pokazuje wtedy czubek głowy:
                // przy patrzeniu w dół wychyla się do przodu, przy patrzeniu w górę do tyłu.
                look = orientation * Vector3.up * (look.y < 0 ? 1 : -1);
            }
            return Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
        }

        private static void AddTracking(GameObject headItem)
        {
            var position = new InputAction("Polozenie glowy", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlType: "Vector3");
            var rotation = new InputAction("Zwrot glowy", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion");
            var driver = headItem.AddComponent<TrackedPoseDriver>();
            driver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            driver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            driver.ignoreTrackingState = true;
            driver.positionInput = new InputActionProperty(position);
            driver.rotationInput = new InputActionProperty(rotation);
            position.Enable();
            rotation.Enable();
        }

        private void ListenForRecentering()
        {
            if (isListening)
            {
                return;
            }
            SubsystemManager.GetSubsystems(trackers);
            foreach (XRInputSubsystem tracker in trackers)
            {
                if (!tracker.running)
                {
                    continue;
                }
                tracker.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                tracker.trackingOriginUpdated += _ => Lose();
                isListening = true;
            }
        }

        /// <summary>
        /// Gogle mogą przesunąć swój układ odniesienia bez zapowiedzi, na przykład tuż po starcie. Głowa przeskakuje wtedy
        /// o kilkadziesiąt centymetrów w jednej klatce, a wysokość oczu przestaje się zgadzać. Trzeba ustawić gracza od nowa.
        /// </summary>
        private void WatchForJumps()
        {
            if (!HasHeadset || Rehearsal.IsRunning)
            {
                return;
            }
            if (!IsHeadSeen)
            {
                steady = 0;
                return;
            }
            float seconds = Mathf.Max(Time.unscaledDeltaTime, 0.005f);
            float moved = Vector3.Distance(head.localPosition, lastPlace);
            float turned = Quaternion.Angle(head.localRotation, lastTurn);
            lastPlace = head.localPosition;
            lastTurn = head.localRotation;
            bool isJump = (moved > JumpM && moved / seconds > JumpMPerS) || (turned > JumpDeg && turned / seconds > JumpDegPerS);
            if (isJump && steady > 0)
            {
                Lose();
                return;
            }
            steady = Mathf.Min(steady + 1, SteadyFrames);
            if (steady == SteadyFrames && !isPlacedForReal)
            {
                // Scena ruszyła, zanim gogle podały położenie głowy. Dopiero teraz wiadomo, gdzie naprawdę jest gracz.
                Recentered?.Invoke();
            }
        }

        private void Lose()
        {
            steady = 0;
            isPlacedForReal = false;
            Recentered?.Invoke();
        }
    }
}
