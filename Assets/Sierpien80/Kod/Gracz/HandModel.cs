using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sierpien80
{
    /// <summary>Ułożenie palców.</summary>
    public enum HandPose
    {
        /// <summary>Luźna dłoń.</summary>
        Rest,
        /// <summary>Palec wskazujący wyprostowany, reszta zgięta.</summary>
        Point,
        /// <summary>Palce zaciśnięte na gałce dźwigni.</summary>
        Knob,
        /// <summary>Dłoń trzyma paczkę.</summary>
        Parcel,
        /// <summary>Otwarta dłoń, gotowa do chwytu.</summary>
        Open,
    }

    /// <summary>Kształty obu dłoni we wszystkich ułożeniach palców. Zero to środek zaciśniętej dłoni.</summary>
    public sealed class HandShapes
    {
        private static readonly string[] SideNames = { "lewa", "prawa" };
        private static readonly string[] PoseNames = { "luz", "wskazuje", "galka", "paczka", "otwarta" };

        private readonly Shape[] shapes = new Shape[2];

        public HandShapes()
        {
            DataFile data = DataFile.Load("dlonie");
            for (int side = 0; side < 2; side++)
            {
                string name = SideNames[side];
                var shape = new Shape
                {
                    Indices = data.Ints(name + ".i"),
                    Colors = Paint(data.Bytes(name + ".barwa")),
                    Uv = Pairs(data.Floats(name + ".uv")),
                };
                foreach (string pose in PoseNames)
                {
                    shape.Points.Add(Triples(data.Floats($"{name}.{pose}.p")));
                    shape.Normals.Add(Triples(data.Floats($"{name}.{pose}.n")));
                }
                shapes[side] = shape;
            }
        }

        public Shape this[Side side] => shapes[(int)side];

        private static Color32[] Paint(byte[] bytes)
        {
            var colors = new Color32[bytes.Length / 4];
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i] = new Color32(bytes[i * 4], bytes[i * 4 + 1], bytes[i * 4 + 2], bytes[i * 4 + 3]);
            }
            return colors;
        }

        private static Vector2[] Pairs(float[] values)
        {
            var points = new Vector2[values.Length / 2];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector2(values[i * 2], values[i * 2 + 1]);
            }
            return points;
        }

        private static Vector3[] Triples(float[] values)
        {
            var points = new Vector3[values.Length / 3];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector3(values[i * 3], values[i * 3 + 1], values[i * 3 + 2]);
            }
            return points;
        }

        public sealed class Shape
        {
            public int[] Indices;
            public Color32[] Colors;
            public Vector2[] Uv;
            public readonly List<Vector3[]> Points = new List<Vector3[]>();
            public readonly List<Vector3[]> Normals = new List<Vector3[]>();
        }
    }

    /// <summary>
    /// Dłoń gracza w miejscu kontrolera. Palce przechodzą płynnie między ułożeniami i zginają się razem ze spustem,
    /// a gdy dłoń coś trzyma, przylega do trzymanej rzeczy.
    /// </summary>
    public sealed class HandModel
    {
        private const float FingerSpeed = 16;
        private const float SnapS = 0.11f;
        private const float SettledAfterS = 0.6f;

        private readonly GameObject item;
        private readonly Mesh mesh;
        private readonly HandShapes.Shape shape;
        private readonly Vector3[] points;
        private readonly Vector3[] normals;
        private HandPose pose;
        private float curl;
        private float sinceChangeS;
        private float held;
        private Pose anchor;

        public HandModel(Transform parent, HandShapes shapes, Side side, bool isInCab)
        {
            shape = shapes[side];
            points = (Vector3[])shape.Points[0].Clone();
            normals = (Vector3[])shape.Normals[0].Clone();
            mesh = new Mesh { name = "Dlon " + side };
            mesh.MarkDynamic();
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.colors32 = shape.Colors;
            mesh.uv = shape.Uv;
            mesh.SetIndices(shape.Indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 0.7f);
            item = Scenery.AddRenderer(parent, "Dlon " + side, mesh, Materials.Hands(isInCab));
            item.SetActive(false);
        }

        /// <summary>Miejsce i zwrot dłoni, którą widzi gracz.</summary>
        public Pose Seen => new Pose(item.transform.position, item.transform.rotation);

        /// <param name="grip">Rzecz, do której przylega dłoń, albo <c>null</c>, gdy dłoń jest tam, gdzie kontroler.</param>
        public void Update(float deltaS, Hand hand, HandPose wanted, Pose? grip = null)
        {
            bool isVisible = hand.IsTracked;
            if (item.activeSelf != isVisible)
            {
                item.SetActive(isVisible);
            }
            if (!isVisible)
            {
                held = 0;
                return;
            }
            held = Mathf.MoveTowards(held, grip.HasValue ? 1 : 0, deltaS / SnapS);
            if (grip.HasValue)
            {
                anchor = grip.Value;
            }
            float share = Curves.Smooth(0, 1, held);
            item.transform.SetPositionAndRotation(Vector3.Lerp(hand.Position, anchor.position, share), Quaternion.Slerp(hand.Rotation, held > 0 ? anchor.rotation : hand.Rotation, share));

            // Luźna dłoń zgina palce tak, jak gracz ściska kontroler.
            float squeezed = wanted == HandPose.Rest || wanted == HandPose.Open ? Mathf.Max(hand.Trigger, hand.Squeeze) * 0.85f : 0;
            if (wanted != pose || Mathf.Abs(squeezed - curl) > 0.01f)
            {
                pose = wanted;
                curl = squeezed;
                sinceChangeS = 0;
            }
            sinceChangeS += deltaS;
            if (sinceChangeS < SettledAfterS)
            {
                MoveFingers(1 - Mathf.Exp(-FingerSpeed * deltaS));
            }
        }

        private void MoveFingers(float step)
        {
            Vector3[] toPoints = shape.Points[(int)pose];
            Vector3[] toNormals = shape.Normals[(int)pose];
            Vector3[] fistPoints = shape.Points[(int)HandPose.Parcel];
            Vector3[] fistNormals = shape.Normals[(int)HandPose.Parcel];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] += (toPoints[i] + (fistPoints[i] - toPoints[i]) * curl - points[i]) * step;
                normals[i] += (toNormals[i] + (fistNormals[i] - toNormals[i]) * curl - normals[i]) * step;
            }
            mesh.SetVertices(points);
            mesh.SetNormals(normals, 0, normals.Length, MeshUpdateFlags.DontRecalculateBounds);
        }
    }
}
