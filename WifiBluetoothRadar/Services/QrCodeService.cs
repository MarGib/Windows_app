using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace WifiBluetoothRadar.Services;

/// <summary>
/// Compact, zero-dependency QR Code encoder (Byte mode, ECC Level L, Versions 1-6)
/// for sharing Wi-Fi credentials offline.
/// </summary>
public static class QrCodeService
{
    public static string BuildWifiPayload(string ssid, string password, string auth)
    {
        string type = string.IsNullOrEmpty(password) ? "nopass"
            : auth.IndexOf("WEP", StringComparison.OrdinalIgnoreCase) >= 0 ? "WEP"
            : "WPA";
        return $"WIFI:T:{type};S:{Escape(ssid)};P:{Escape(password)};;";
    }

    private static string Escape(string s) =>
        (s ?? "").Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace(":", "\\:");

    public static bool[,]? Encode(string text)
    {
        byte[] data = Encoding.UTF8.GetBytes(text ?? "");
        // Version, TotalDataCodewords, EcCodewordsPerBlock, Size, AlignmentCenter
        var versions = new (int Ver, int DataLen, int EcLen, int Size, int[] Align)[]
        {
            (1, 19, 7, 21, Array.Empty<int>()),
            (2, 34, 10, 25, new[] { 6, 18 }),
            (3, 55, 15, 29, new[] { 6, 22 }),
            (4, 80, 20, 33, new[] { 6, 26 }),
            (5, 108, 26, 37, new[] { 6, 30 }),
            (6, 136, 18, 41, new[] { 6, 34 }) // 2 blocks handled below
        };

        var cfg = versions[0];
        bool found = false;
        foreach (var v in versions)
        {
            if (v.Ver == 6) continue; // keep single-block versions 1-5 (up to 106 UTF-8 bytes)
            if (data.Length + 2 <= v.DataLen) { cfg = v; found = true; break; }
        }
        if (!found) return null;

        // Build bit buffer (byte mode 0100)
        var bits = new List<bool>();
        void AddBits(int val, int count)
        {
            for (int i = count - 1; i >= 0; i--) bits.Add(((val >> i) & 1) != 0);
        }
        AddBits(0b0100, 4);
        AddBits(data.Length, 8);
        foreach (byte b in data) AddBits(b, 8);
        AddBits(0, Math.Min(4, cfg.DataLen * 8 - bits.Count));
        while (bits.Count % 8 != 0) bits.Add(false);

        var codewords = new List<byte>();
        for (int i = 0; i < bits.Count; i += 8)
        {
            int val = 0;
            for (int j = 0; j < 8; j++) val = (val << 1) | (bits[i + j] ? 1 : 0);
            codewords.Add((byte)val);
        }
        byte[] pads = { 0xEC, 0x11 };
        int pIdx = 0;
        while (codewords.Count < cfg.DataLen) codewords.Add(pads[pIdx++ % 2]);

        byte[] ecc = ReedSolomon(codewords.ToArray(), cfg.EcLen);
        var full = new List<byte>(codewords);
        full.AddRange(ecc);

        int size = cfg.Size;
        var modules = new bool[size, size];
        var isFunc = new bool[size, size];

        void SetFunc(int x, int y, bool val)
        {
            if (x >= 0 && y >= 0 && x < size && y < size) { modules[y, x] = val; isFunc[y, x] = true; }
        }

        // Finder patterns
        void Finder(int ox, int oy)
        {
            for (int dy = -1; dy <= 7; dy++)
                for (int dx = -1; dx <= 7; dx++)
                {
                    bool black = dx >= 0 && dx <= 6 && dy >= 0 && dy <= 6 &&
                                 (dx == 0 || dx == 6 || dy == 0 || dy == 6 || (dx >= 2 && dx <= 4 && dy >= 2 && dy <= 4));
                    SetFunc(ox + dx, oy + dy, black);
                }
        }
        Finder(0, 0);
        Finder(size - 7, 0);
        Finder(0, size - 7);

        // Timing patterns
        for (int i = 8; i < size - 8; i++)
        {
            SetFunc(i, 6, i % 2 == 0);
            SetFunc(6, i, i % 2 == 0);
        }

        // Alignment pattern
        if (cfg.Align.Length >= 2)
        {
            int ax = cfg.Align[1], ay = cfg.Align[1];
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    SetFunc(ax + dx, ay + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
        }

        // Reserve format areas + dark module
        for (int i = 0; i <= 8; i++)
        {
            if (!isFunc[8, i]) SetFunc(i, 8, false);
            if (!isFunc[i, 8]) SetFunc(8, i, false);
        }
        for (int i = size - 8; i < size; i++) SetFunc(i, 8, false);
        for (int i = size - 7; i < size; i++) SetFunc(8, i, false);
        SetFunc(8, size - 8, true);

        // Place data bits (zigzag)
        int bitIdx = 0;
        int totalBits = full.Count * 8;
        bool up = true;
        for (int x = size - 1; x >= 1; x -= 2)
        {
            if (x == 6) x = 5;
            for (int rowStep = 0; rowStep < size; rowStep++)
            {
                int y = up ? (size - 1 - rowStep) : rowStep;
                for (int dx = 0; dx < 2; dx++)
                {
                    int cx = x - dx;
                    if (!isFunc[y, cx])
                    {
                        bool bit = false;
                        if (bitIdx < totalBits)
                        {
                            bit = ((full[bitIdx / 8] >> (7 - (bitIdx % 8))) & 1) != 0;
                            bitIdx++;
                        }
                        // Mask pattern 0: (x + y) % 2 == 0
                        if ((cx + y) % 2 == 0) bit = !bit;
                        modules[y, cx] = bit;
                    }
                }
            }
            up = !up;
        }

        // Format info for ECC-L (01) + Mask 0 (000) => BCH encoded = 0x77C4
        int fmt = 0x77C4;
        for (int i = 0; i <= 5; i++) modules[8, i] = ((fmt >> (14 - i)) & 1) != 0;
        modules[8, 7] = ((fmt >> 8) & 1) != 0;
        modules[8, 8] = ((fmt >> 7) & 1) != 0;
        modules[7, 8] = ((fmt >> 6) & 1) != 0;
        for (int i = 9; i < 15; i++) modules[14 - i, 8] = ((fmt >> (14 - i)) & 1) != 0;
        for (int i = 0; i < 8; i++) modules[size - 1 - i, 8] = ((fmt >> (14 - i)) & 1) != 0;
        for (int i = 8; i < 15; i++) modules[8, size - 15 + i] = ((fmt >> (14 - i)) & 1) != 0;

        return modules;
    }

    private static byte[] ReedSolomon(byte[] data, int ecLen)
    {
        byte[] gen = new byte[ecLen + 1];
        gen[ecLen] = 1;
        int root = 1;
        for (int i = 0; i < ecLen; i++)
        {
            for (int j = 0; j < ecLen; j++)
            {
                gen[j] = (byte)(GfMul(gen[j], root) ^ gen[j + 1]);
            }
            gen[ecLen] = (byte)GfMul(gen[ecLen], root);
            root = GfMul(root, 2);
        }

        byte[] res = new byte[ecLen];
        foreach (byte b in data)
        {
            int factor = b ^ res[0];
            Array.Copy(res, 1, res, 0, ecLen - 1);
            res[ecLen - 1] = 0;
            for (int j = 0; j < ecLen; j++)
                res[j] ^= (byte)GfMul(gen[j + 1], factor);
        }
        return res;
    }

    private static int GfMul(int x, int y)
    {
        int z = 0;
        for (int i = 7; i >= 0; i--)
        {
            z = (z << 1) ^ ((z >> 7) * 0x11D);
            z ^= ((y >> i) & 1) * x;
        }
        return z;
    }

    public static UIElement BuildQrVisual(string payload, double moduleSize = 6)
    {
        var matrix = Encode(payload);
        if (matrix == null)
        {
            return new TextBlock { Text = "Payload too long for compact QR.", Foreground = Brushes.Red };
        }
        int n = matrix.GetLength(0);
        int quiet = 2;
        var canvas = new Canvas
        {
            Width = (n + quiet * 2) * moduleSize,
            Height = (n + quiet * 2) * moduleSize,
            Background = Brushes.White
        };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                if (matrix[y, x])
                {
                    var r = new Rectangle { Width = moduleSize, Height = moduleSize, Fill = Brushes.Black };
                    Canvas.SetLeft(r, (x + quiet) * moduleSize);
                    Canvas.SetTop(r, (y + quiet) * moduleSize);
                    canvas.Children.Add(r);
                }
        return new Border
        {
            Background = Brushes.White,
            Padding = new Thickness(8),
            CornerRadius = new CornerRadius(8),
            Child = canvas
        };
    }
}
