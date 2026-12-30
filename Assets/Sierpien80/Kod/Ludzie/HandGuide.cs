using UnityEngine;

namespace Sierpien80
{
    /// <summary>Prowadzi jedną dłoń aktora do miejsca w scenie, na przykład do kartek w cudzej ręce, a potem oddaje ją ruchowi.</summary>
    public sealed class HandGuide
    {
        /// <summary>Jak szybko dłoń dogania cel, który się przesunął.</summary>
        private const float FollowsPerS = 7;

        private Vector3? goal;
        private float from;
        private float to;
        private float lastsS = 1;
        private float passedS;

        /// <summary>Czy dłonią rządzi tylko ruch.</summary>
        public bool IsFree => goal == null;

        /// <summary>Miejsce w scenie, do którego dłoń teraz zmierza.</summary>
        public Vector3 Target { get; private set; }

        /// <summary>Od 0 do 1: jak bardzo dłoń jest już u celu.</summary>
        public float Strength => Curves.Mix(from, to, Curves.Smooth(0, lastsS, passedS));

        /// <summary>Dłoń dochodzi do celu w podanym czasie. Cel może się ruszać: wtedy wystarczy podawać go w każdej klatce.</summary>
        public void Reach(Vector3 place, float seconds)
        {
            if (goal == null)
            {
                Target = place;
            }
            goal = place;
            if (to == 0)
            {
                StartPath(1, seconds);
            }
        }

        public void Release(float seconds)
        {
            if (to == 1)
            {
                StartPath(0, seconds);
            }
        }

        public void Update(float deltaS)
        {
            passedS += deltaS;
            if (goal.HasValue)
            {
                Target = Vector3.LerpUnclamped(Target, goal.Value, 1 - Mathf.Exp(-FollowsPerS * deltaS));
                if (to == 0 && passedS >= lastsS)
                {
                    goal = null;
                }
            }
        }

        private void StartPath(float end, float seconds)
        {
            from = Strength;
            to = end;
            lastsS = seconds;
            passedS = 0;
        }
    }
}
