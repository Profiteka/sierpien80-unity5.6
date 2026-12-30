using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sierpien80
{
    /// <summary>Wczytuje bryły sceny z pliku danych i stawia je w Unity.</summary>
    public static class Scenery
    {
        private const MeshUpdateFlags Rules = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            // Barwa i zacienienie zakamarków.
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            // Policzone światło i widoczność słońca.
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4),
            // Strona, z której pada większość światła.
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.SNorm8, 4),
            // Położenie na materiale w metrach.
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 2),
            // Numer materiału, świecenie, zużycie i przepuszczanie światła.
            new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.UNorm8, 4),
        };

        /// <summary>Bryły z pliku, których nazwa zaczyna się podanym początkiem.</summary>
        public static List<string> Names(DataFile data, string start)
        {
            var names = new List<string>();
            foreach (Json item in data.Json("spis"))
            {
                if (item["name"].Text.StartsWith(start, StringComparison.Ordinal))
                {
                    names.Add(item["name"].Text);
                }
            }
            return names;
        }

        public static Mesh LoadMesh(DataFile data, string name)
        {
            byte[] vertices = data.Bytes(name + ".v");
            int[] indices = data.Ints(name + ".i");
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertexBufferParams(vertices.Length / 40, Layout);
            mesh.SetVertexBufferData(vertices, 0, 0, vertices.Length, 0, Rules);
            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length, Rules);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length), Rules);
            mesh.bounds = BoundsOf(vertices);
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>Bryła z położeń w układzie Unity, na przykład tafla wody.</summary>
        public static Mesh PlainMesh(string name, float[] positions, int[] indices)
        {
            var points = new Vector3[positions.Length / 3];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector3(positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2]);
            }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, vertices = points };
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, true);
            return mesh;
        }

        /// <summary>Prostokąt stojący przodem do −Z, czyli czytelny dla kogoś, kto patrzy w stronę +Z. Środek w zerze.</summary>
        public static Mesh Quad(float widthM, float heightM)
        {
            float x = widthM / 2;
            float y = heightM / 2;
            var mesh = new Mesh
            {
                name = "Prostokat",
                vertices = new[] { new Vector3(-x, -y, 0), new Vector3(-x, y, 0), new Vector3(x, y, 0), new Vector3(x, -y, 0) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            return mesh;
        }

        public static GameObject AddRenderer(Transform parent, string name, Mesh mesh, Material material)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return item;
        }

        /// <summary>Usuwa obiekt razem z jego własnymi bryłami i materiałami.</summary>
        public static void Destroy(GameObject root)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                UnityEngine.Object.Destroy(filter.sharedMesh);
            }
            UnityEngine.Object.Destroy(root);
        }

        private static Bounds BoundsOf(byte[] vertices)
        {
            Vector3 min = Vector3.positiveInfinity;
            Vector3 max = Vector3.negativeInfinity;
            for (int at = 0; at < vertices.Length; at += 40)
            {
                var point = new Vector3(BitConverter.ToSingle(vertices, at), BitConverter.ToSingle(vertices, at + 4), BitConverter.ToSingle(vertices, at + 8));
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            var bounds = new Bounds();
            bounds.SetMinMax(min, max);
            return bounds;
        }
    }
}
