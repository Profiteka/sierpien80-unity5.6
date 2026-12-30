using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sierpien80
{
    /// <summary>Bryły części postaci: ubrania, włosy, narzędzia. Każda część jest jedna, a noszą ją setki osób.</summary>
    public sealed class PieceLibrary
    {
        public readonly DataFile Data;
        private readonly Piece[] pieces;

        public PieceLibrary(DataFile data)
        {
            Data = data;
            pieces = new Piece[data.Json("czesci.spis").Count];
        }

        /// <summary>Numer uproszczonej sylwetki, która rzuca cień. Jest zawsze ostatnia.</summary>
        public int Shadow => pieces.Length - 1;

        public Piece this[int index] => pieces[index] ??= new Piece(Data, index);

        public sealed class Piece
        {
            public readonly float[] Positions;
            public readonly byte[] Normals;
            public readonly byte[] Colors;
            public readonly byte[] Skin;
            public readonly float[] Cloth;
            public readonly ushort[] Indices;

            public Piece(DataFile data, int index)
            {
                string name = "k" + index;
                Positions = data.Floats(name + ".p");
                Normals = data.Bytes(name + ".n");
                Colors = data.Bytes(name + ".c");
                Skin = data.Bytes(name + ".s");
                Cloth = data.Floats(name + ".t");
                Indices = data.UShorts(name + ".i");
            }

            public int VertexCount => Positions.Length / 3;
        }
    }

    /// <summary>Jak wygląda jeden tłum i jakie zostawia cienie.</summary>
    public sealed class CrowdOptions
    {
        public Material Material;

        /// <summary>Cień z rzutowanej sylwetki albo, gdy <see cref="HasContactShade"/>, miękka plama pod stopami.</summary>
        public Material ShadowMaterial;
        public bool HasContactShade;
        public Func<int, bool> Casts = _ => true;

        /// <summary>Osoby, których pozę liczy procesor.</summary>
        public IReadOnlyList<int> Actors = Array.Empty<int>();

        /// <summary>Miejsce osoby, która się nie przemieszcza. Dzięki niemu karta pomija ludzi za plecami gracza.</summary>
        public Func<int, Vector2?> StandsAt = _ => null;
    }

    /// <summary>
    /// Wielu ludzi w kilku bryłach. Każdy wierzchołek wie, do której osoby należy, a jej miejsce, ruch i strój
    /// karta graficzna czyta z małych tekstur, więc setki postaci prawie nic nie kosztują procesora.
    /// </summary>
    public sealed class Crowd
    {
        /// <summary>Tyle osób mieści się w jednym wierszu tekstur ze stanem ludzi i ze strojami.</summary>
        private const int PeoplePerRow = 64;

        /// <summary>Pól tekstury na osobę: miejsce i zwrot, ruch, podświetlenie.</summary>
        private const int TexelsPerPerson = 3;
        private const int DyesPerPerson = 18;

        /// <summary>Ludzi stojących w miejscu dzielimy na kwadraty o takim boku.</summary>
        private const float ChunkM = 9;

        private static readonly int PeopleId = Shader.PropertyToID("_People");
        private static readonly int MovesId = Shader.PropertyToID("_Moves");
        private static readonly int ActorsId = Shader.PropertyToID("_Actors");
        private static readonly int DyesId = Shader.PropertyToID("_Dyes");
        private static readonly int MoveRowsId = Shader.PropertyToID("_MoveRows");

        public readonly GameObject Root;
        public readonly int Count;

        private readonly float[] state;
        private readonly Texture2D people;
        private readonly Texture2D dyes;
        private readonly Texture2D poses;
        private readonly float[] poseData;
        private readonly Dictionary<int, int> actorRows = new Dictionary<int, int>();
        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private bool hasChanged = true;
        private bool havePosesChanged = true;

        public Crowd(Transform parent, string name, PieceLibrary pieces, MoveLibrary moves, CrowdOptions options)
        {
            DataFile data = pieces.Data;
            Json figures = data.Json(name + ".czesci");
            Json dressed = figures["ubrani"];
            Count = figures["osoby"].Count;
            int rows = (Count + PeoplePerRow - 1) / PeoplePerRow;
            Root = new GameObject("Ludzie_" + name);
            Root.transform.SetParent(parent, false);
            state = new float[rows * PeoplePerRow * TexelsPerPerson * 4];
            people = NewTexture(name + "_stan", PeoplePerRow * TexelsPerPerson, rows, TextureFormat.RGBAFloat, true);
            dyes = NewTexture(name + "_stroje", PeoplePerRow * DyesPerPerson, rows, TextureFormat.RGBA32, false);
            FillDyes(data.Bytes(name + ".stroje"), rows);
            for (int row = 0; row < options.Actors.Count; row++)
            {
                actorRows[options.Actors[row]] = row;
            }
            // Bez aktorów zostaje jeden pusty wiersz, bo program cieniujący zawsze dostaje tę teksturę.
            int poseRows = Mathf.Max(1, options.Actors.Count);
            poseData = new float[poseRows * Skeleton.FloatsPerPose];
            poses = NewTexture(name + "_pozy", Skeleton.BoneCount * 3, poseRows, TextureFormat.RGBAFloat, true);
            var chunks = new Dictionary<(int, int), List<int>>();
            for (int person = 0; person < Count; person++)
            {
                Vector2? place = options.StandsAt(person);
                (int, int) key = place.HasValue ? (Mathf.FloorToInt(place.Value.x / ChunkM), Mathf.FloorToInt(place.Value.y / ChunkM)) : (int.MinValue, 0);
                if (!chunks.TryGetValue(key, out List<int> members))
                {
                    chunks[key] = members = new List<int>();
                }
                members.Add(person);
            }
            Material material = Prepare(options.Material, moves);
            Material shadow = options.ShadowMaterial ? Prepare(options.ShadowMaterial, moves) : null;
            foreach (KeyValuePair<(int, int), List<int>> chunk in chunks)
            {
                Bounds bounds = chunk.Key.Item1 == int.MinValue ? new Bounds(Vector3.zero, Vector3.one * 2000) : BoundsOf(chunk.Value, options.StandsAt);
                var worn = new List<(int Person, int Piece)>();
                var casting = new List<(int Person, int Piece)>();
                foreach (int person in chunk.Value)
                {
                    foreach (Json piece in figures["osoby"][person])
                    {
                        worn.Add((person, (int)piece.Number));
                    }
                    // Odłożone narzędzia nie mają ubrania i nie rzucają cienia.
                    if (dressed[person].Number > 0 && options.Casts(person))
                    {
                        casting.Add((person, options.HasContactShade ? -1 : pieces.Shadow));
                    }
                }
                AddMesh(pieces, worn, material, bounds, "Postacie");
                if (shadow && casting.Count > 0)
                {
                    AddMesh(pieces, casting, shadow, bounds, "Cienie");
                }
            }
        }

        /// <summary>Ustawia osobę. Zwrot w radianach, zero to strona +Z. Wielkość zero ją chowa.</summary>
        public void Place(int person, float x, float floorM, float z, float facing, float scale = 1)
        {
            int at = Offset(person);
            state[at] = x;
            state[at + 1] = floorM;
            state[at + 2] = z;
            state[at + 3] = facing;
            state[at + 7] = scale;
            hasChanged = true;
        }

        /// <summary>
        /// Wybiera ruch, zapisany tak, jak podaje go <see cref="MoveLibrary.At(Sierpien80.Move, float)"/>.
        /// <paramref name="share"/> od 0 do 1 to udział ruchu następnego, dzięki czemu przejście między nimi jest płynne.
        /// </summary>
        public void Move(int person, float current, float next, float share)
        {
            int at = Offset(person) + 4;
            state[at] = current;
            state[at + 1] = next;
            state[at + 2] = share;
            hasChanged = true;
        }

        /// <summary>Pokazuje aktora w policzonej pozie i prowadzi go z powrotem do ruchu z biblioteki.</summary>
        public void Act(int person, float[] pose, float next, float share)
        {
            int row = actorRows[person];
            Array.Copy(pose, 0, poseData, row * Skeleton.FloatsPerPose, Skeleton.FloatsPerPose);
            havePosesChanged = true;
            Move(person, -1 - row, next, share);
        }

        /// <summary>Prowadzi osobę od obecnego ruchu do następnego, bez zmiany miejsca.</summary>
        public void BlendTo(int person, float next, float share)
        {
            int at = Offset(person) + 5;
            state[at] = next;
            state[at + 1] = share;
            hasChanged = true;
        }

        /// <summary>Daje jednej postaci miejsce i ruch drugiej, na przykład narzędziu te, które ma jego właściciel.</summary>
        public void Copy(int source, int target)
        {
            Array.Copy(state, Offset(source), state, Offset(target), 8);
            hasChanged = true;
        }

        /// <summary>Rozjaśnia osobę, na przykład wskazaną przez gracza: 0 to zwykły wygląd.</summary>
        public void Highlight(int person, float strength)
        {
            int at = Offset(person) + 8;
            if (state[at] != strength)
            {
                state[at] = strength;
                hasChanged = true;
            }
        }

        /// <summary>Wysyła zmiany do karty graficznej. Wywołuj raz na klatkę.</summary>
        public void Commit()
        {
            if (hasChanged)
            {
                people.SetPixelData(state, 0);
                people.Apply(false);
                hasChanged = false;
            }
            if (havePosesChanged)
            {
                poses.SetPixelData(poseData, 0);
                poses.Apply(false);
                havePosesChanged = false;
            }
        }

        public void Dispose()
        {
            owned.ForEach(UnityEngine.Object.Destroy);
            UnityEngine.Object.Destroy(Root);
        }

        private static int Offset(int person) => person * TexelsPerPerson * 4;

        private static Bounds BoundsOf(List<int> members, Func<int, Vector2?> standsAt)
        {
            var bounds = new Bounds();
            for (int i = 0; i < members.Count; i++)
            {
                Vector2 place = standsAt(members[i]).Value;
                var around = new Bounds(Curves.ToUnity(new Vector3(place.x, 1.1f, place.y)), new Vector3(2, 2.6f, 2));
                if (i == 0)
                {
                    bounds = around;
                }
                else
                {
                    bounds.Encapsulate(around);
                }
            }
            return bounds;
        }

        private Texture2D NewTexture(string name, int width, int height, TextureFormat format, bool isLinear)
        {
            var texture = new Texture2D(width, height, format, false, isLinear) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            owned.Add(texture);
            return texture;
        }

        private void FillDyes(byte[] outfits, int rows)
        {
            var bytes = new byte[rows * PeoplePerRow * DyesPerPerson * 4];
            Buffer.BlockCopy(outfits, 0, bytes, 0, outfits.Length);
            dyes.SetPixelData(bytes, 0);
            dyes.Apply(false, true);
        }

        private Material Prepare(Material source, MoveLibrary moves)
        {
            var material = new Material(source);
            material.SetTexture(PeopleId, people);
            material.SetTexture(MovesId, moves.Texture);
            material.SetTexture(ActorsId, poses);
            material.SetTexture(DyesId, dyes);
            material.SetFloat(MoveRowsId, moves.Texture.height);
            owned.Add(material);
            return material;
        }

        private void AddMesh(PieceLibrary pieces, List<(int Person, int Piece)> parts, Material material, Bounds bounds, string name)
        {
            int vertexCount = 0;
            int indexCount = 0;
            foreach ((int _, int piece) in parts)
            {
                vertexCount += piece < 0 ? 4 : pieces[piece].VertexCount;
                indexCount += piece < 0 ? 6 : pieces[piece].Indices.Length;
            }
            var vertices = new PersonVertex[vertexCount];
            var indices = new int[indexCount];
            int vertex = 0;
            int index = 0;
            foreach ((int person, int piece) in parts)
            {
                if (piece < 0)
                {
                    AddSquare(person, vertices, indices, ref vertex, ref index);
                }
                else
                {
                    AddPiece(person, pieces[piece], vertices, indices, ref vertex, ref index);
                }
            }
            var mesh = new Mesh { name = Root.name + name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertexBufferParams(vertexCount, PersonVertex.Layout);
            mesh.SetVertexBufferData(vertices, 0, 0, vertexCount, 0, MeshRules);
            mesh.SetIndexBufferParams(indexCount, IndexFormat.UInt32);
            mesh.SetIndexBufferData(indices, 0, 0, indexCount, MeshRules);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indexCount), MeshRules);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            owned.Add(mesh);
            Scenery.AddRenderer(Root.transform, name, mesh, material);
        }

        private const MeshUpdateFlags MeshRules = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

        private static void AddPiece(int person, PieceLibrary.Piece piece, PersonVertex[] vertices, int[] indices, ref int vertex, ref int index)
        {
            foreach (ushort corner in piece.Indices)
            {
                indices[index++] = vertex + corner;
            }
            for (int i = 0; i < piece.VertexCount; i++)
            {
                vertices[vertex++] = new PersonVertex
                {
                    Position = new Vector3(piece.Positions[i * 3], piece.Positions[i * 3 + 1], piece.Positions[i * 3 + 2]),
                    Normal = Word(piece.Normals, i),
                    Paint = Word(piece.Colors, i),
                    Cloth = new Vector3(piece.Cloth[i * 2], piece.Cloth[i * 2 + 1], person),
                    Skin = Word(piece.Skin, i),
                };
            }
        }

        /// <summary>Leżący kwadrat o boku 2: miękka plama pod stopami.</summary>
        private static void AddSquare(int person, PersonVertex[] vertices, int[] indices, ref int vertex, ref int index)
        {
            foreach (int corner in new[] { 0, 1, 2, 0, 2, 3 })
            {
                indices[index++] = vertex + corner;
            }
            for (int i = 0; i < 4; i++)
            {
                vertices[vertex++] = new PersonVertex { Position = new Vector3(i == 0 || i == 1 ? -1 : 1, 0, i == 1 || i == 2 ? 1 : -1), Cloth = new Vector3(0, 0, person) };
            }
        }

        private static uint Word(byte[] bytes, int index) => BitConverter.ToUInt32(bytes, index * 4);

        [StructLayout(LayoutKind.Sequential)]
        private struct PersonVertex
        {
            public Vector3 Position;
            public uint Normal;
            public uint Paint;
            public Vector3 Cloth;
            public uint Skin;

            public static readonly VertexAttributeDescriptor[] Layout =
            {
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4),
            };
        }
    }
}
