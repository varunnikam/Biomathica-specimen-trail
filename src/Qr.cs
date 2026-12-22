using System;
using System.Collections.Generic;
using System.Text;

namespace SpecimenTrail
{
    /// <summary>A small QR code writer: byte mode, error correction level M, versions 1 to 6
    /// (up to 106 bytes). That is plenty for a specimen ID. Follows ISO/IEC 18004.</summary>
    public static class Qr
    {
        private static readonly int[] TotalWords = { 26, 44, 70, 100, 134, 172 };
        private static readonly int[] EccPerBlock = { 10, 16, 26, 18, 24, 16 };
        private static readonly int[] Blocks = { 1, 1, 1, 2, 2, 4 };

        /// <summary>Returns the modules as [row, column]; true is black. No quiet zone included.</summary>
        public static bool[,] Encode(string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            int v = 0, capacity = 0;
            for (; v < 6; v++)
            {
                capacity = TotalWords[v] - EccPerBlock[v] * Blocks[v];
                if (data.Length + 2 <= capacity) break;
            }
            if (v == 6) throw new ArgumentException("Too much text for a label code.");

            List<bool> bits = new List<bool>();
            AddBits(bits, 4, 4);
            AddBits(bits, data.Length, 8);
            foreach (byte x in data) AddBits(bits, x, 8);
            AddBits(bits, 0, Math.Min(4, capacity * 8 - bits.Count));
            while (bits.Count % 8 != 0) bits.Add(false);
            for (int pad = 0xEC; bits.Count < capacity * 8; pad ^= 0xEC ^ 0x11) AddBits(bits, pad, 8);

            byte[] words = new byte[capacity];
            for (int i = 0; i < bits.Count; i++) if (bits[i]) words[i / 8] |= (byte)(0x80 >> (i % 8));

            int blocks = Blocks[v], ecc = EccPerBlock[v], perBlock = capacity / blocks;
            byte[] generator = Generator(ecc);
            byte[][] eccWords = new byte[blocks][];
            for (int b = 0; b < blocks; b++)
            {
                byte[] block = new byte[perBlock];
                Array.Copy(words, b * perBlock, block, 0, perBlock);
                eccWords[b] = Remainder(block, generator);
            }
            List<byte> all = new List<byte>();
            for (int i = 0; i < perBlock; i++) for (int b = 0; b < blocks; b++) all.Add(words[b * perBlock + i]);
            for (int i = 0; i < ecc; i++) for (int b = 0; b < blocks; b++) all.Add(eccWords[b][i]);

            int size = 21 + 4 * v;
            bool[,] m = new bool[size, size];
            bool[,] used = new bool[size, size];
            for (int i = 0; i < size; i++)
            {
                Set(m, used, 6, i, i % 2 == 0);
                Set(m, used, i, 6, i % 2 == 0);
            }
            Finder(m, used, 3, 3);
            Finder(m, used, 3, size - 4);
            Finder(m, used, size - 4, 3);
            if (v > 0)
            {
                int at = size - 7;
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                        Set(m, used, at + dy, at + dx, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            }
            Format(m, used, 0); // reserves the cells

            int bit = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < size; vert++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool upward = ((right + 1) & 2) == 0;
                        int y = upward ? size - 1 - vert : vert;
                        if (!used[y, x] && bit < all.Count * 8)
                        {
                            m[y, x] = (all[bit / 8] & (0x80 >> (bit % 8))) != 0;
                            bit++;
                        }
                    }
            }

            int best = 0, bestScore = int.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                Mask(m, used, mask);
                Format(m, used, mask);
                int score = Penalty(m);
                if (score < bestScore) { bestScore = score; best = mask; }
                Mask(m, used, mask);
            }
            Mask(m, used, best);
            Format(m, used, best);
            return m;
        }

        private static void AddBits(List<bool> bits, int value, int count)
        {
            for (int i = count - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0);
        }

        private static byte Multiply(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        private static byte[] Generator(int degree)
        {
            byte[] result = new byte[degree];
            result[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = Multiply(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = Multiply(root, 2);
            }
            return result;
        }

        private static byte[] Remainder(byte[] data, byte[] generator)
        {
            byte[] result = new byte[generator.Length];
            foreach (byte b in data)
            {
                int factor = b ^ result[0];
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[result.Length - 1] = 0;
                for (int i = 0; i < result.Length; i++) result[i] ^= Multiply(generator[i], factor);
            }
            return result;
        }

        private static void Set(bool[,] m, bool[,] used, int y, int x, bool dark)
        {
            m[y, x] = dark;
            used[y, x] = true;
        }

        private static void Finder(bool[,] m, bool[,] used, int cy, int cx)
        {
            int size = m.GetLength(0);
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int y = cy + dy, x = cx + dx, d = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    if (y >= 0 && y < size && x >= 0 && x < size) Set(m, used, y, x, d != 2 && d != 4);
                }
        }

        private static void Format(bool[,] m, bool[,] used, int mask)
        {
            int size = m.GetLength(0);
            int data = mask; // level M is 00
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            int bits = ((data << 10) | rem) ^ 0x5412;
            Func<int, bool> get = delegate(int i) { return ((bits >> i) & 1) != 0; };
            for (int i = 0; i <= 5; i++) Set(m, used, i, 8, get(i));
            Set(m, used, 7, 8, get(6));
            Set(m, used, 8, 8, get(7));
            Set(m, used, 8, 7, get(8));
            for (int i = 9; i < 15; i++) Set(m, used, 8, 14 - i, get(i));
            for (int i = 0; i < 8; i++) Set(m, used, 8, size - 1 - i, get(i));
            for (int i = 8; i < 15; i++) Set(m, used, size - 15 + i, 8, get(i));
            Set(m, used, size - 8, 8, true);
        }

        private static void Mask(bool[,] m, bool[,] used, int mask)
        {
            int size = m.GetLength(0);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool flip;
                    switch (mask)
                    {
                        case 0: flip = (x + y) % 2 == 0; break;
                        case 1: flip = y % 2 == 0; break;
                        case 2: flip = x % 3 == 0; break;
                        case 3: flip = (x + y) % 3 == 0; break;
                        case 4: flip = (x / 3 + y / 2) % 2 == 0; break;
                        case 5: flip = x * y % 2 + x * y % 3 == 0; break;
                        case 6: flip = (x * y % 2 + x * y % 3) % 2 == 0; break;
                        default: flip = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
                    }
                    if (flip && !used[y, x]) m[y, x] = !m[y, x];
                }
        }

        private static int Penalty(bool[,] m)
        {
            int size = m.GetLength(0), score = 0, dark = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int a = 0; a < size; a++)
                {
                    StringBuilder line = new StringBuilder("0000");
                    int run = 0;
                    bool last = false;
                    for (int b = 0; b < size; b++)
                    {
                        bool c = pass == 0 ? m[a, b] : m[b, a];
                        line.Append(c ? '1' : '0');
                        if (b > 0 && c == last) run++; else run = 1;
                        last = c;
                        if (run == 5) score += 3; else if (run > 5) score++;
                    }
                    line.Append("0000");
                    string s = line.ToString();
                    for (int i = 0; i + 11 <= s.Length; i++)
                    {
                        string part = s.Substring(i, 11);
                        if (part == "10111010000" || part == "00001011101") score += 40;
                    }
                }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (m[y, x]) dark++;
                    if (x + 1 < size && y + 1 < size && m[y, x] == m[y, x + 1] && m[y, x] == m[y + 1, x] && m[y, x] == m[y + 1, x + 1])
                        score += 3;
                }
            score += Math.Abs(dark * 20 - size * size * 10) / (size * size) * 10;
            return score;
        }
    }
}
