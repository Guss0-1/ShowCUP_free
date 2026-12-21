using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;

namespace CupShowLibre
{
    /// <summary>
    /// Codificador QR ISO/IEC 18004 puro en C# (Modo Byte, ECC Nivel M, Versiones 1 a 10).
    /// Sin dependencias externas ni DLLs de terceros.
    /// </summary>
    public static class QrEncoder
    {
        // Capacidades de datos (bytes) para ECC Nivel M, Versiones 1..10
        private static readonly int[] DataCodewordsM = { 0, 16, 28, 44, 64, 86, 108, 124, 154, 182, 216 };
        // Número de bloques RS para ECC Nivel M, Versiones 1..10
        private static readonly int[] NumBlocksM = { 0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5 };
        // Codewords ECC por bloque para ECC Nivel M, Versiones 1..10
        private static readonly int[] EccPerBlockM = { 0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 };

        private static readonly int[][] AlignmentCenters = new int[][]
        {
            new int[0],
            new int[0],
            new int[] { 6, 18 },
            new int[] { 6, 22 },
            new int[] { 6, 26 },
            new int[] { 6, 30 },
            new int[] { 6, 34 },
            new int[] { 6, 22, 38 },
            new int[] { 6, 24, 42 },
            new int[] { 6, 26, 46 },
            new int[] { 6, 28, 50 }
        };

        public static Bitmap GenerateBitmap(string text, int pixelSize)
        {
            bool[,] modules = Encode(text);
            int size = modules.GetLength(0);
            int quiet = 4;
            int totalModules = size + quiet * 2;
            int scale = Math.Max(2, pixelSize / totalModules);
            int imgSize = totalModules * scale;

            Bitmap bmp = new Bitmap(imgSize, imgSize);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                using (SolidBrush black = new SolidBrush(Color.Black))
                {
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            if (modules[y, x])
                            {
                                g.FillRectangle(black, (x + quiet) * scale, (y + quiet) * scale, scale, scale);
                            }
                        }
                    }
                }
            }
            return bmp;
        }

        private static bool[,] Encode(string text)
        {
            byte[] payload = Encoding.UTF8.GetBytes(text ?? "");
            int version = 1;
            while (version <= 10)
            {
                int ccBits = (version <= 9) ? 8 : 16;
                int availBits = DataCodewordsM[version] * 8;
                int neededBits = 4 + ccBits + payload.Length * 8;
                if (neededBits <= availBits) break;
                version++;
            }
            if (version > 10)
            {
                version = 10;
                int maxBytes = DataCodewordsM[10] - 3;
                Array.Resize(ref payload, Math.Min(payload.Length, maxBytes));
            }

            // 1. Construir flujo de bits de datos
            List<bool> bits = new List<bool>();
            AppendBits(bits, 0x4, 4); // Modo Byte
            AppendBits(bits, payload.Length, (version <= 9) ? 8 : 16);
            for (int i = 0; i < payload.Length; i++) AppendBits(bits, payload[i], 8);

            int dataCapBits = DataCodewordsM[version] * 8;
            int termLen = Math.Min(4, dataCapBits - bits.Count);
            AppendBits(bits, 0, termLen);
            while (bits.Count % 8 != 0) bits.Add(false);

            byte[] padBytes = new byte[] { 0xEC, 0x11 };
            int padIdx = 0;
            while (bits.Count < dataCapBits)
            {
                AppendBits(bits, padBytes[padIdx % 2], 8);
                padIdx++;
            }

            byte[] dataCw = new byte[DataCodewordsM[version]];
            for (int i = 0; i < dataCw.Length; i++)
            {
                int val = 0;
                for (int b = 0; b < 8; b++)
                    val = (val << 1) | (bits[i * 8 + b] ? 1 : 0);
                dataCw[i] = (byte)val;
            }

            // 2. Bloques Reed-Solomon e intercalado
            byte[] allCodewords = BuildInterleavedCodewords(version, dataCw);

            // 3. Crear matriz y dibujar patrones fijos
            int size = version * 4 + 17;
            bool[,] modules = new bool[size, size];
            bool[,] isFunc = new bool[size, size];

            DrawFunctionPatterns(version, size, modules, isFunc);
            DrawCodewords(size, modules, isFunc, allCodewords);

            // 4. Evaluar las 8 máscaras y elegir la de menor penalización
            int bestMask = 0;
            int bestPenalty = int.MaxValue;
            bool[,] bestModules = null;

            for (int mask = 0; mask < 8; mask++)
            {
                bool[,] trial = (bool[,])modules.Clone();
                ApplyMask(size, trial, isFunc, mask);
                DrawFormatBits(size, trial, 0, mask); // Nivel M = formato 00
                int pen = ComputePenalty(size, trial);
                if (pen < bestPenalty)
                {
                    bestPenalty = pen;
                    bestMask = mask;
                    bestModules = trial;
                }
            }

            return bestModules;
        }

        private static void AppendBits(List<bool> bits, int val, int len)
        {
            for (int i = len - 1; i >= 0; i--)
                bits.Add(((val >> i) & 1) != 0);
        }

        private static byte[] BuildInterleavedCodewords(int version, byte[] data)
        {
            int numBlocks = NumBlocksM[version];
            int eccLen = EccPerBlockM[version];
            int totalData = data.Length;
            int shortBlockLen = totalData / numBlocks;
            int numLongBlocks = totalData % numBlocks;
            int numShortBlocks = numBlocks - numLongBlocks;

            byte[][] dataBlocks = new byte[numBlocks][];
            byte[][] eccBlocks = new byte[numBlocks][];
            byte[] gen = ComputeRsGenerator(eccLen);

            int offset = 0;
            for (int i = 0; i < numBlocks; i++)
            {
                int len = shortBlockLen + (i >= numShortBlocks ? 1 : 0);
                dataBlocks[i] = new byte[len];
                Array.Copy(data, offset, dataBlocks[i], 0, len);
                offset += len;
                eccBlocks[i] = ComputeRsRemainder(dataBlocks[i], gen);
            }

            List<byte> result = new List<byte>();
            int maxDataLen = shortBlockLen + (numLongBlocks > 0 ? 1 : 0);
            for (int col = 0; col < maxDataLen; col++)
            {
                for (int b = 0; b < numBlocks; b++)
                {
                    if (col < dataBlocks[b].Length) result.Add(dataBlocks[b][col]);
                }
            }
            for (int col = 0; col < eccLen; col++)
            {
                for (int b = 0; b < numBlocks; b++)
                {
                    result.Add(eccBlocks[b][col]);
                }
            }
            return result.ToArray();
        }

        private static byte GfMultiply(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        private static byte[] ComputeRsGenerator(int degree)
        {
            byte[] result = new byte[degree];
            result[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = GfMultiply(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = GfMultiply(root, 0x02);
            }
            return result;
        }

        private static byte[] ComputeRsRemainder(byte[] data, byte[] gen)
        {
            byte[] rem = new byte[gen.Length];
            for (int i = 0; i < data.Length; i++)
            {
                byte factor = (byte)(data[i] ^ rem[0]);
                Array.Copy(rem, 1, rem, 0, rem.Length - 1);
                rem[rem.Length - 1] = 0;
                for (int j = 0; j < gen.Length; j++)
                {
                    rem[j] ^= GfMultiply(gen[j], factor);
                }
            }
            return rem;
        }

        private static void SetFunc(bool[,] modules, bool[,] isFunc, int x, int y, bool dark)
        {
            modules[y, x] = dark;
            isFunc[y, x] = true;
        }

        private static void DrawFinder(int size, bool[,] modules, bool[,] isFunc, int cx, int cy)
        {
            for (int dy = -4; dy <= 4; dy++)
            {
                for (int dx = -4; dx <= 4; dx++)
                {
                    int x = cx + dx;
                    int y = cy + dy;
                    if (x < 0 || x >= size || y < 0 || y >= size) continue;
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    bool dark = (dist != 2 && dist != 4);
                    SetFunc(modules, isFunc, x, y, dark);
                }
            }
        }

        private static void DrawAlignment(bool[,] modules, bool[,] isFunc, int cx, int cy)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    SetFunc(modules, isFunc, cx + dx, cy + dy, dist != 1);
                }
            }
        }

        private static void DrawFunctionPatterns(int version, int size, bool[,] modules, bool[,] isFunc)
        {
            // Timing patterns
            for (int i = 0; i < size; i++)
            {
                SetFunc(modules, isFunc, 6, i, i % 2 == 0);
                SetFunc(modules, isFunc, i, 6, i % 2 == 0);
            }

            // 3 Finder patterns
            DrawFinder(size, modules, isFunc, 3, 3);
            DrawFinder(size, modules, isFunc, size - 4, 3);
            DrawFinder(size, modules, isFunc, 3, size - 4);

            // Alignment patterns
            int[] centers = AlignmentCenters[version];
            for (int i = 0; i < centers.Length; i++)
            {
                for (int j = 0; j < centers.Length; j++)
                {
                    bool corner = (i == 0 && j == 0) ||
                                  (i == 0 && j == centers.Length - 1) ||
                                  (i == centers.Length - 1 && j == 0);
                    if (!corner) DrawAlignment(modules, isFunc, centers[i], centers[j]);
                }
            }

            // Reserve format info areas
            for (int i = 0; i <= 5; i++) SetFunc(modules, isFunc, 8, i, false);
            SetFunc(modules, isFunc, 8, 7, false);
            SetFunc(modules, isFunc, 8, 8, false);
            SetFunc(modules, isFunc, 7, 8, false);
            for (int i = 9; i < 15; i++) SetFunc(modules, isFunc, 14 - i, 8, false);
            for (int i = 0; i < 8; i++) SetFunc(modules, isFunc, size - 1 - i, 8, false);
            for (int i = 8; i < 15; i++) SetFunc(modules, isFunc, 8, size - 15 + i, false);
            SetFunc(modules, isFunc, 8, size - 8, true); // Dark module

            // Version info (version >= 7)
            if (version >= 7)
            {
                int rem = version;
                for (int i = 0; i < 12; i++)
                    rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
                int bits = (version << 12) | rem;
                for (int i = 0; i < 18; i++)
                {
                    bool bit = ((bits >> i) & 1) != 0;
                    int a = size - 11 + i % 3;
                    int b = i / 3;
                    SetFunc(modules, isFunc, a, b, bit);
                    SetFunc(modules, isFunc, b, a, bit);
                }
            }
        }

        private static void DrawFormatBits(int size, bool[,] modules, int eclFormatBits, int mask)
        {
            int data = (eclFormatBits << 3) | mask;
            int rem = data;
            for (int i = 0; i < 10; i++)
                rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            int bits = ((data << 10) | rem) ^ 0x5412;

            for (int i = 0; i <= 5; i++) modules[i, 8] = ((bits >> i) & 1) != 0;
            modules[7, 8] = ((bits >> 6) & 1) != 0;
            modules[8, 8] = ((bits >> 7) & 1) != 0;
            modules[8, 7] = ((bits >> 8) & 1) != 0;
            for (int i = 9; i < 15; i++) modules[8, 14 - i] = ((bits >> i) & 1) != 0;

            for (int i = 0; i < 8; i++) modules[8, size - 1 - i] = ((bits >> i) & 1) != 0;
            for (int i = 8; i < 15; i++) modules[size - 15 + i, 8] = ((bits >> i) & 1) != 0;
            modules[size - 8, 8] = true;
        }

        private static void DrawCodewords(int size, bool[,] modules, bool[,] isFunc, byte[] data)
        {
            int bitIdx = 0;
            int totalBits = data.Length * 8;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < size; vert++)
                {
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool upward = ((right + 1) & 2) == 0;
                        int y = upward ? (size - 1 - vert) : vert;
                        if (!isFunc[y, x] && bitIdx < totalBits)
                        {
                            bool dark = ((data[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) != 0;
                            modules[y, x] = dark;
                            bitIdx++;
                        }
                    }
                }
            }
        }

        private static void ApplyMask(int size, bool[,] modules, bool[,] isFunc, int mask)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (isFunc[y, x]) continue;
                    bool inv = false;
                    switch (mask)
                    {
                        case 0: inv = (x + y) % 2 == 0; break;
                        case 1: inv = y % 2 == 0; break;
                        case 2: inv = x % 3 == 0; break;
                        case 3: inv = (x + y) % 3 == 0; break;
                        case 4: inv = (x / 3 + y / 2) % 2 == 0; break;
                        case 5: inv = (x * y) % 2 + (x * y) % 3 == 0; break;
                        case 6: inv = ((x * y) % 2 + (x * y) % 3) % 2 == 0; break;
                        case 7: inv = ((x + y) % 2 + (x * y) % 3) % 2 == 0; break;
                    }
                    if (inv) modules[y, x] = !modules[y, x];
                }
            }
        }

        private static int ComputePenalty(int size, bool[,] m)
        {
            int penalty = 0;
            // Filas y columnas consecutivas
            for (int y = 0; y < size; y++)
            {
                int runX = 1, runY = 1;
                for (int x = 1; x < size; x++)
                {
                    if (m[y, x] == m[y, x - 1]) { runX++; if (runX == 5) penalty += 3; else if (runX > 5) penalty += 1; }
                    else runX = 1;

                    if (m[x, y] == m[x - 1, y]) { runY++; if (runY == 5) penalty += 3; else if (runY > 5) penalty += 1; }
                    else runY = 1;
                }
            }
            // Bloques 2x2
            for (int y = 0; y < size - 1; y++)
            {
                for (int x = 0; x < size - 1; x++)
                {
                    bool c = m[y, x];
                    if (c == m[y, x + 1] && c == m[y + 1, x] && c == m[y + 1, x + 1]) penalty += 3;
                }
            }
            return penalty;
        }
    }
}
