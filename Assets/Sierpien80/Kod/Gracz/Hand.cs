using UnityEngine;
using UnityEngine.XR;

namespace Sierpien80
{
    public enum Side
    {
        Left,
        Right,
    }

    /// <summary>Drgnięcia kontrolera używane w aplikacji.</summary>
    public enum Haptic
    {
        /// <summary>Dłoń jest w zasięgu przedmiotu, który da się chwycić.</summary>
        Hover,
        /// <summary>Dźwignia wskoczyła na inny bieg.</summary>
        Gear,
        /// <summary>Przycisk albo chwyt zadziałał.</summary>
        Press,
        /// <summary>Zadanie wykonane.</summary>
        Success,
    }

    /// <summary>Kontroler w jednej ręce gracza: gdzie jest, dokąd celuje i co jest wciśnięte. Gracz widzi w tym miejscu dłoń.</summary>
    public sealed class Hand
    {
        private const float PressedFrom = 0.55f;
        private const float ReleasedBelow = 0.35f;

        private static readonly InputFeatureUsage<Vector3> AimPosition = new InputFeatureUsage<Vector3>("PointerPosition");
        private static readonly InputFeatureUsage<Quaternion> AimRotation = new InputFeatureUsage<Quaternion>("PointerRotation");
        private static readonly (float Strength, float Seconds)[] Pulses = { (0.3f, 0.02f), (0.5f, 0.035f), (0.9f, 0.07f), (1, 0.18f) };

        public readonly Side Side;
        private readonly Transform origin;
        private InputDevice device;

        public Hand(Side side, Transform origin)
        {
            Side = side;
            this.origin = origin;
        }

        public bool IsTracked { get; private set; }

        /// <summary>Środek zaciśniętej dłoni w świecie Unity.</summary>
        public Vector3 Position { get; private set; }

        /// <summary>Zwrot dłoni: +Z biegnie przez pięść od małego palca do kciuka.</summary>
        public Quaternion Rotation { get; private set; } = Quaternion.identity;

        public Ray Aim { get; private set; }

        public float Trigger { get; private set; }

        public float Squeeze { get; private set; }

        /// <summary>Spust pod palcem wskazującym.</summary>
        public bool IsTriggerPressed { get; private set; }

        public bool WasTriggerPressed { get; private set; }

        public bool WasTriggerReleased { get; private set; }

        /// <summary>Spust albo przycisk pod środkowym palcem: chwyta to, czego dłoń dosięga.</summary>
        public bool IsGripping { get; private set; }

        public bool WasGripped { get; private set; }

        /// <summary>Położenie dłoni w układzie źródłowym sceny.</summary>
        public Vector3 InScene => Curves.ToUnity(Position);

        public void Pulse(Haptic kind)
        {
            if (device.isValid)
            {
                (float strength, float seconds) = Pulses[(int)kind];
                device.SendHapticImpulse(0, strength, seconds);
            }
        }

        public void Update()
        {
            if (!device.isValid)
            {
                device = InputDevices.GetDeviceAtXRNode(Side == Side.Left ? XRNode.LeftHand : XRNode.RightHand);
            }
            if (!device.isValid)
            {
                IsTracked = false;
                Press(0, 0);
                return;
            }
            bool hasPlace = device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position);
            bool hasTurn = device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion turn);
            IsTracked = hasPlace && hasTurn && (!device.TryGetFeatureValue(CommonUsages.isTracked, out bool isSeen) || isSeen);
            if (hasPlace && hasTurn)
            {
                if (!device.TryGetFeatureValue(AimPosition, out Vector3 from) || !device.TryGetFeatureValue(AimRotation, out Quaternion way))
                {
                    from = position;
                    way = turn;
                }
                Move(origin.TransformPoint(position), origin.rotation * turn, new Ray(origin.TransformPoint(from), origin.rotation * way * Vector3.forward));
            }
            device.TryGetFeatureValue(CommonUsages.trigger, out float trigger);
            device.TryGetFeatureValue(CommonUsages.grip, out float squeeze);
            Press(trigger, squeeze);
        }

        /// <summary>W próbie bez gogli dłoń prowadzi komputer.</summary>
        public void Simulate(Vector3 position, Quaternion rotation, Ray aim, float trigger)
        {
            IsTracked = true;
            Move(position, rotation, aim);
            Press(trigger, 0);
        }

        private void Move(Vector3 position, Quaternion rotation, Ray aim)
        {
            Position = position;
            Rotation = rotation;
            Aim = aim;
        }

        private void Press(float trigger, float squeeze)
        {
            bool wasTrigger = IsTriggerPressed;
            bool wasGripping = IsGripping;
            Trigger = trigger;
            Squeeze = squeeze;
            IsTriggerPressed = trigger > (wasTrigger ? ReleasedBelow : PressedFrom);
            IsGripping = IsTriggerPressed || squeeze > (wasGripping ? ReleasedBelow : PressedFrom);
            WasTriggerPressed = IsTriggerPressed && !wasTrigger;
            WasTriggerReleased = !IsTriggerPressed && wasTrigger;
            WasGripped = IsGripping && !wasGripping;
        }
    }
}
