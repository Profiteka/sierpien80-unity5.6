using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Plik z gotowymi danymi sceny: nazwane bloki liczb i tekstów. Bryły i światło policzono wcześniej, więc gogle tylko je wczytują.
    /// </summary>
    public sealed class DataFile
    {
        private const uint Magic = 0x44303853;

        private readonly byte[] bytes;
        private readonly Dictionary<string, (int start, int length)> blocks = new Dictionary<string, (int, int)>();

        public DataFile(byte[] bytes)
        {
            this.bytes = bytes;
            int at = 0;
            if (ReadUInt(ref at) != Magic)
            {
                throw new FormatException("To nie jest plik danych sceny");
            }
            uint count = ReadUInt(ref at);
            for (uint i = 0; i < count; i++)
            {
                int nameLength = (int)ReadUInt(ref at);
                at += 4; // Rodzaj bloku zna ten, kto go czyta.
                int length = (int)ReadUInt(ref at);
                string name = Encoding.UTF8.GetString(bytes, at, nameLength);
                at += Padded(nameLength);
                blocks[name] = (at, length);
                at += Padded(length);
            }
        }

        public static DataFile Load(string name)
        {
            TextAsset asset = Resources.Load<TextAsset>("Dane/" + name);
            if (asset == null)
            {
                throw new InvalidOperationException("Brak pliku danych " + name);
            }
            var file = new DataFile(asset.bytes);
            Resources.UnloadAsset(asset);
            return file;
        }

        public bool Has(string name) => blocks.ContainsKey(name);

        public byte[] Bytes(string name) => Copy<byte>(name, 1);

        public ushort[] UShorts(string name) => Copy<ushort>(name, 2);

        public float[] Floats(string name) => Copy<float>(name, 4);

        public int[] Ints(string name) => Copy<int>(name, 4);

        public string Text(string name)
        {
            (int start, int length) = Find(name);
            return Encoding.UTF8.GetString(bytes, start, length);
        }

        public Json Json(string name) => Sierpien80.Json.Parse(Text(name));

        private T[] Copy<T>(string name, int size)
        {
            (int start, int length) = Find(name);
            var result = new T[length / size];
            Buffer.BlockCopy(bytes, start, result, 0, length);
            return result;
        }

        private (int start, int length) Find(string name) =>
            blocks.TryGetValue(name, out (int, int) block) ? block : throw new KeyNotFoundException("Brak bloku danych " + name);

        private uint ReadUInt(ref int at)
        {
            uint value = BitConverter.ToUInt32(bytes, at);
            at += 4;
            return value;
        }

        private static int Padded(int length) => (length + 3) & ~3;
    }
}
