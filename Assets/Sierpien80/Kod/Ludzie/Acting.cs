using UnityEngine;

namespace Sierpien80
{
    /// <summary>Co robi aktor: obecny ruch, przejście do niego z poprzedniego i osobny gest prawej ręki.</summary>
    public sealed class Acting
    {
        /// <summary>Im dalej mają dłonie, tym dłużej trwa u żywego człowieka zmiana pozy.</summary>
        private const float LeastChangeS = 0.4f;
        private const float ChangePerMeterS = 0.6f;

        /// <summary>Tyle trwa podniesienie ręki do gestu i opuszczenie jej.</summary>
        private const float GestureS = 0.6f;

        /// <summary>Przy zwalnianiu krok skraca się do tej części pełnego.</summary>
        private const float ShortestStep = 0.5f;

        private readonly MoveLibrary moves;
        private readonly Gaze gaze;
        private readonly Stance frozen = new Stance();
        private readonly Stance other = new Stance();
        private readonly Stance arm = new Stance();
        private readonly Stance armBefore = new Stance();
        private readonly Stance armShown = new Stance();
        private readonly Stance scratch = new Stance();
        private float clockS;
        private Source now;
        private Source before;
        private float changePassedS;
        private float changeLastsS = 1;

        // Osobny ruch prawej ręki.
        private Move gesture;
        private float gestureStartS;
        private float gestureShare;
        private float gesturePassedS;
        private bool isGestureEnding;
        private bool hasArmBefore;

        private float stepPhase;
        private float stepGoneM;
        private Gait stepGait = Gait.Stroll;

        /// <param name="offset">od 0 do 1, żeby osoby o tym samym ruchu nie poruszały się równo</param>
        /// <param name="gaze">
        /// Dodaje do pozy spojrzenie, jeszcze przed łączeniem póz: dłonie oparte o kratę zostają na miejscu,
        /// gdy tułów obraca się za wzrokiem, a pozostałe idą za nim.
        /// </param>
        public Acting(MoveLibrary moves, Move move, float offset, Gaze gaze)
        {
            this.moves = moves;
            this.gaze = gaze;
            now = new Source { Kind = SourceKind.Move, Move = move, StartS = -offset * move.LoopS };
        }

        private enum SourceKind
        {
            None,
            Move,
            Walk,
            Frozen,
        }

        /// <summary>Skąd bierze się poza: z ruchu, z chodu albo z chwili, w której przerwano inne przejście.</summary>
        private struct Source
        {
            public SourceKind Kind;
            public Move Move;
            public float StartS;
        }

        /// <summary>Ruch, do którego zmierza. Brak oznacza chód.</summary>
        public Move Move => now.Move;

        /// <summary>Część pętli obecnego ruchu.</summary>
        public float Phase => now.Move != null ? now.Move.PhaseAt(clockS - now.StartS, 0) : 0;

        /// <summary>Czy cały jest już w swoim ruchu.</summary>
        public bool IsSteady => now.Move != null && before.Kind == SourceKind.None && gesture == null;

        /// <summary>Wpisuje do <paramref name="target"/> obecną pozę.</summary>
        public void Write(Stance target)
        {
            Read(now, target);
            if (before.Kind != SourceKind.None)
            {
                Read(before, other);
                float share = changePassedS / changeLastsS;
                scratch.Set(target);
                // Zmianę zaczyna wzrok, potem rusza tułów, a dłonie kończą ostatnie.
                StanceMix.Mix(other, scratch, Curves.Smooth(0, 0.7f, share), Curves.Smooth(0.03f, 0.9f, share), Curves.Smooth(0.08f, 1, share), Curves.Smooth(0, 0.6f, share), target);
            }
            if (gesture == null)
            {
                return;
            }
            Read(new Source { Kind = SourceKind.Move, Move = gesture, StartS = gestureStartS }, arm);
            if (hasArmBefore)
            {
                armShown.Set(armBefore);
                StanceMix.AddRightArm(armShown, arm, Curves.Smooth(0, GestureS, gesturePassedS));
                StanceMix.AddRightArm(target, armShown, Curves.Smooth(0, 1, gestureShare));
            }
            else
            {
                StanceMix.AddRightArm(target, arm, Curves.Smooth(0, 1, gestureShare));
            }
        }

        /// <summary>Przechodzi do ruchu i zaczyna go od początku.</summary>
        public void Perform(Move move)
        {
            if (move == now.Move)
            {
                return;
            }
            var from = new Stance();
            Write(from);
            if (before.Kind != SourceKind.None)
            {
                frozen.Set(from);
                before = new Source { Kind = SourceKind.Frozen };
            }
            else
            {
                before = now;
            }
            now = new Source { Kind = SourceKind.Move, Move = move, StartS = clockS };
            var to = new Stance();
            Read(now, to);
            changePassedS = 0;
            float leftM = Vector3.Distance(from[Stance.HandL], to[Stance.HandL]);
            float rightM = Vector3.Distance(from[Stance.HandR], to[Stance.HandR]);
            changeLastsS = LeastChangeS + ChangePerMeterS * Mathf.Max(leftM, rightM);
        }

        /// <summary>Prawa ręka wykonuje osobny ruch, na przykład macha w trakcie chodu. Brak ruchu kończy gest.</summary>
        public void GestureWith(Move move)
        {
            if (move == null)
            {
                isGestureEnding = true;
                return;
            }
            hasArmBefore = gesture != null;
            if (hasArmBefore)
            {
                var from = new Stance();
                Write(from);
                armBefore.Set(from);
            }
            gesture = move;
            gestureStartS = clockS;
            gestureShare = hasArmBefore ? 1 : 0;
            gesturePassedS = 0;
            isGestureEnding = false;
        }

        /// <summary>Idzie. Gdy zwalnia i staje, kroki są krótsze, więc stopy się nie ślizgają.</summary>
        public void StepAlong(in Stride stride, in Gait gait)
        {
            float strideM = gait.StrideM * Curves.Mix(ShortestStep, 1, stride.Pace);
            stepPhase = Curves.Fraction(stepPhase + (stride.GoneM - stepGoneM) / strideM);
            stepGoneM = stride.GoneM;
            stepGait = new Gait(strideM, gait.Arms * stride.Pace, gait.LeanDeg * stride.Pace, gait.Sway * Curves.Mix(0.6f, 1, stride.Pace));
            now = new Source { Kind = SourceKind.Walk };
            before = default;
        }

        public void Update(float deltaS)
        {
            clockS += deltaS;
            changePassedS += deltaS;
            if (changePassedS >= changeLastsS)
            {
                before = default;
            }
            if (gesture != null)
            {
                gesturePassedS += deltaS;
                gestureShare = Mathf.Min(1, gestureShare + (isGestureEnding ? -1 : 1) * deltaS / GestureS);
                if (gestureShare <= 0)
                {
                    gesture = null;
                }
            }
        }

        private void Read(in Source source, Stance target)
        {
            switch (source.Kind)
            {
                case SourceKind.Move:
                    moves.Pose(source.Move, source.Move.PhaseAt(clockS - source.StartS, 0), target);
                    gaze.ApplyTo(target);
                    break;
                case SourceKind.Walk:
                    stepGait.Walk(stepPhase, target);
                    gaze.ApplyTo(target);
                    break;
                default:
                    target.Set(frozen);
                    break;
            }
        }
    }
}
