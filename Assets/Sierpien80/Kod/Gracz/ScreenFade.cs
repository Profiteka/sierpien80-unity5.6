using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sierpien80
{
    /// <summary>Wygaszanie i rozjaśnianie obrazu. Czarna kula wokół głowy gracza, bez błysków.</summary>
    public sealed class ScreenFade
    {
        private readonly GameObject ball;
        private readonly Material material;
        private float opacity;
        private float target;
        private float speed;
        private Action onDone;

        public ScreenFade(Transform head)
        {
            material = new Material(Resources.Load<Shader>("Shadery/Plasko")) { name = "Wygaszanie" };
            material.SetColor("_Tint", Color.black);
            material.SetFloat("_Kind", 0);
            material.SetFloat("_From", (float)BlendMode.SrcAlpha);
            material.SetFloat("_To", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_Writes", 0);
            material.SetFloat("_Test", (float)CompareFunction.Always);
            material.renderQueue = 4900;
            ball = Scenery.AddRenderer(head, "Wygaszanie", Shapes.Sphere(0.4f, 10, 16), material);
            Cover();
        }

        public bool IsCovering => opacity >= 1;

        /// <summary>Natychmiast zasłania cały obraz.</summary>
        public void Cover()
        {
            opacity = target = 1;
            onDone = null;
            Apply();
        }

        /// <summary>Od razu kończy trwającą zmianę i wykonuje to, co miało się stać po niej.</summary>
        public void Finish()
        {
            Action done = onDone;
            onDone = null;
            opacity = target;
            Apply();
            done?.Invoke();
        }

        public void FadeIn(float seconds) => MoveTo(0, seconds, null);

        public void FadeOut(float seconds, Action done) => MoveTo(1, seconds, done);

        public void Update(float deltaS)
        {
            if (Mathf.Approximately(opacity, target))
            {
                return;
            }
            opacity = Mathf.MoveTowards(opacity, target, speed * deltaS);
            Apply();
            if (Mathf.Approximately(opacity, target))
            {
                Finish();
            }
        }

        private void MoveTo(float share, float seconds, Action done)
        {
            target = share;
            speed = 1 / seconds;
            onDone = done;
        }

        private void Apply()
        {
            material.SetColor("_Tint", new Color(0, 0, 0, opacity));
            ball.SetActive(opacity > 0);
        }
    }
}
