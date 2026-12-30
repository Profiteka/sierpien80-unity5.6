using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Proste bryły liczone w locie: pierścienie, kule, snopy światła i znaki.</summary>
    public static class Shapes
    {
        /// <summary>Płaski pierścień leżący na ziemi.</summary>
        public static Mesh Ring(float innerM, float outerM, int sides)
        {
            var points = new List<Vector3>();
            var corners = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                var way = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                points.Add(way * innerM);
                points.Add(way * outerM);
                if (i < sides)
                {
                    int a = i * 2;
                    corners.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                }
            }
            return Build("Pierscien", points, null, corners);
        }

        /// <summary>Sześcian o boku jednego metra, środek w zerze.</summary>
        public static Mesh Box()
        {
            var points = new List<Vector3>();
            var corners = new List<int>();
            foreach (Vector3 way in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                Vector3 across = Mathf.Abs(way.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 along = Vector3.Cross(way, across);
                int first = points.Count;
                points.AddRange(new[] { way - across - along, way + across - along, way + across + along, way - across + along });
                corners.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            for (int i = 0; i < points.Count; i++)
            {
                points[i] *= 0.5f;
            }
            return Build("Szescian", points, null, corners);
        }

        /// <summary>Szyby: każda to wypukły wielokąt z punktów w układzie treści.</summary>
        public static Mesh Panes(IEnumerable<Vector3[]> panes)
        {
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var corners = new List<int>();
            foreach (Vector3[] pane in panes)
            {
                int first = points.Count;
                for (int i = 0; i < pane.Length; i++)
                {
                    points.Add(Curves.ToUnity(pane[i]));
                    // Na każdej szybie kurz zbiera się w rogach.
                    uv.Add(pane.Length == 4 ? new Vector2(i == 1 || i == 2 ? 1 : 0, i > 1 ? 1 : 0) : Vector2.one * 0.5f);
                    if (i > 1)
                    {
                        corners.AddRange(new[] { first, first + i - 1, first + i });
                    }
                }
            }
            return Build("Szyby", points, uv, corners);
        }

        /// <summary>Płytka z zaokrąglonymi rogami, przodem do −Z. Środek w zerze.</summary>
        public static Mesh Plate(float widthM, float heightM, float cornerM, int steps = 5)
        {
            var points = new List<Vector3> { Vector3.zero };
            var corners = new List<int>();
            for (int corner = 0; corner < 4; corner++)
            {
                float x = (corner == 0 || corner == 3 ? 1 : -1) * (widthM / 2 - cornerM);
                float y = (corner < 2 ? 1 : -1) * (heightM / 2 - cornerM);
                for (int step = 0; step <= steps; step++)
                {
                    float angle = Mathf.PI / 2 * (corner + (float)step / steps);
                    points.Add(new Vector3(x + Mathf.Cos(angle) * cornerM, y + Mathf.Sin(angle) * cornerM, 0));
                }
            }
            for (int i = 1; i < points.Count; i++)
            {
                corners.AddRange(new[] { 0, i == points.Count - 1 ? 1 : i + 1, i });
            }
            return Build("Plytka", points, null, corners);
        }

        /// <summary>Kula. Służy za niebo i za czarną zasłonę wokół oczu.</summary>
        public static Mesh Sphere(float radiusM, int rings, int sides)
        {
            var points = new List<Vector3>();
            var corners = new List<int>();
            for (int ring = 0; ring <= rings; ring++)
            {
                float up = Mathf.PI * ring / rings;
                for (int side = 0; side <= sides; side++)
                {
                    float around = 2 * Mathf.PI * side / sides;
                    points.Add(new Vector3(Mathf.Sin(up) * Mathf.Sin(around), Mathf.Cos(up), Mathf.Sin(up) * Mathf.Cos(around)) * radiusM);
                }
            }
            for (int ring = 0; ring < rings; ring++)
            {
                for (int side = 0; side < sides; side++)
                {
                    int a = ring * (sides + 1) + side;
                    int b = a + sides + 1;
                    corners.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }
            return Build("Kula", points, null, corners);
        }

        /// <summary>Leżący prostokąt w układzie treści: od x0 do x1 i od z0 do z1, na podanej wysokości.</summary>
        public static Mesh Floor(float x0, float x1, float z0, float z1, float y, int cells = 1)
        {
            var points = new List<Vector3>();
            var corners = new List<int>();
            for (int row = 0; row <= cells; row++)
            {
                for (int column = 0; column <= cells; column++)
                {
                    points.Add(new Vector3(Mathf.Lerp(x0, x1, (float)column / cells), y, -Mathf.Lerp(z0, z1, (float)row / cells)));
                }
            }
            for (int row = 0; row < cells; row++)
            {
                for (int column = 0; column < cells; column++)
                {
                    int a = row * (cells + 1) + column;
                    int b = a + cells + 1;
                    corners.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
            }
            return Build("Ziemia", points, null, corners);
        }

        /// <summary>Płaski wielokąt na ziemi z punktów x i z w układzie treści.</summary>
        public static Mesh Land(float[] outline, float y)
        {
            var points = new List<Vector3>();
            var corners = new List<int>();
            for (int i = 0; i < outline.Length; i += 2)
            {
                points.Add(new Vector3(outline[i], y, -outline[i + 1]));
            }
            for (int i = 1; i + 1 < points.Count; i++)
            {
                bool isUp = Vector3.Cross(points[i] - points[0], points[i + 1] - points[0]).y > 0;
                corners.AddRange(isUp ? new[] { 0, i, i + 1 } : new[] { 0, i + 1, i });
            }
            return Build("Lad", points, null, corners);
        }

        /// <summary>Snop światła pod lampą: kilka krzyżujących się trójkątnych płaszczyzn. Wierzchołek jest w zerze.</summary>
        public static Mesh Beam(float heightM, float bottomM, int planes = 3)
        {
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var corners = new List<int>();
            for (int i = 0; i < planes; i++)
            {
                float angle = Mathf.PI * i / planes;
                var way = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                int first = points.Count;
                points.Add(way * -0.12f);
                points.Add(way * 0.12f);
                points.Add(way * bottomM + Vector3.down * heightM);
                points.Add(way * -bottomM + Vector3.down * heightM);
                uv.Add(new Vector2(0, 1));
                uv.Add(new Vector2(1, 1));
                uv.Add(new Vector2(1, 0));
                uv.Add(new Vector2(0, 0));
                corners.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            return Build("Snop", points, uv, corners);
        }

        /// <summary>Walec wzdłuż osi Z od zera, na przykład promień wskazujący. Koniec może być grubszy niż początek.</summary>
        public static Mesh Tube(float lengthM, float startM, float endM, int sides = 8)
        {
            var points = new List<Vector3>();
            var corners = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                var way = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                points.Add(way * startM);
                points.Add(way * endM + Vector3.forward * lengthM);
                if (i < sides)
                {
                    int a = i * 2;
                    corners.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                }
            }
            return Build("Walec", points, null, corners);
        }

        /// <summary>Obręcz z grubego pręta, zwrócona przodem do osi Z.</summary>
        public static Mesh Hoop(float radiusM, float tubeM, int sides = 40, int around = 8)
        {
            var points = new List<Vector3>();
            var corners = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                var way = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                for (int j = 0; j <= around; j++)
                {
                    float turn = 2 * Mathf.PI * j / around;
                    points.Add(way * (radiusM + tubeM * Mathf.Cos(turn)) + Vector3.forward * (tubeM * Mathf.Sin(turn)));
                }
            }
            for (int i = 0; i < sides; i++)
            {
                for (int j = 0; j < around; j++)
                {
                    int a = i * (around + 1) + j;
                    int b = a + around + 1;
                    corners.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
            }
            return Build("Obrecz", points, null, corners);
        }

        /// <summary>Kształt wycięty z płaszczyzny XY, na przykład strzałka. Punkty idą po kolei wokół wypukłych części.</summary>
        public static Mesh Fan(params Vector2[][] parts)
        {
            var points = new List<Vector3>();
            var corners = new List<int>();
            foreach (Vector2[] part in parts)
            {
                int first = points.Count;
                foreach (Vector2 point in part)
                {
                    points.Add(point);
                }
                for (int i = 1; i + 1 < part.Length; i++)
                {
                    corners.AddRange(new[] { first, first + i, first + i + 1 });
                }
            }
            return Build("Znak", points, null, corners);
        }

        /// <summary>Gładka gałka z bakelitu, w układzie wierzchołków brył sceny.</summary>
        public static Mesh Knob(float radiusM, int rings, int sides)
        {
            Mesh ball = Sphere(radiusM, rings, sides);
            int count = ball.vertexCount;
            var colors = new Color32[count];
            var light = new Vector4[count];
            var kinds = new Vector4[count];
            for (int i = 0; i < count; i++)
            {
                colors[i] = new Color32(255, 255, 255, 255);
                // Numer materiału „guma”, bez świecenia i bez zużycia.
                kinds[i] = new Vector4(10 * 8 / 255f, 0, 0, 0);
            }
            Vector3[] points = ball.vertices;
            var normals = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                normals[i] = points[i].normalized;
                // Z góry i od okna pada więcej światła niż od podłogi.
                float bright = 0.4f + 0.17f * normals[i].y + 0.05f * normals[i].z;
                light[i] = new Vector4(bright, bright, bright, 1);
            }
            ball.normals = normals;
            ball.colors32 = colors;
            ball.SetUVs(0, light);
            ball.SetUVs(1, new Vector4[count]);
            // Jedno miejsce na materiale: gałka jest wytarta na gładko od dłoni.
            ball.SetUVs(2, new Vector2[count]);
            ball.SetUVs(3, kinds);
            return ball;
        }

        private static Mesh Build(string name, List<Vector3> points, List<Vector2> uv, List<int> corners)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            if (uv != null)
            {
                mesh.SetUVs(0, uv);
            }
            mesh.SetTriangles(corners, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
