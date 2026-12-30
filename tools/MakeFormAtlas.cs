using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Generic 4-frame (2x2) transparent Coldy sprite sheet builder (456x540 per frame):
//   0 : Normal
//   1 : Real-fur Blink
//   2 : Idle Action (e.g., Hat-Tip Salute / Revolver Draw)
//   3 : Idle Action + Real-fur Blink (auto-composited from Frame 1's changed eye region)
// Usage: MakeFormAtlas <normal> <blink> <action> <outSheet> <outVerify> [title] [actionLabel]
class MakeFormAtlas
{
    static Bitmap RemoveWhiteBackground(Bitmap src, bool protectWhiteHair)
    {
        int w = src.Width, h = src.Height;
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
            g.DrawImage(src, 0, 0, w, h);

        var rect = new Rectangle(0, 0, w, h);
        var data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int stride = data.Stride;
        byte[] px = new byte[stride * h];
        Marshal.Copy(data.Scan0, px, 0, px.Length);

        int seedMin = protectWhiteHair ? 250 : 242;
        int seedDiff = protectWhiteHair ? 6 : 14;
        int floodMin = protectWhiteHair ? 246 : 238;
        int floodDiff = protectWhiteHair ? 9 : 16;

        bool[] bg = new bool[w * h];
        var q = new Queue<int>();
        Action<int, int> trySeed = (sx, sy) =>
        {
            int idx = sy * w + sx;
            if (bg[idx]) return;
            int o = sy * stride + sx * 4;
            int b = px[o], g = px[o + 1], r = px[o + 2];
            int mn = Math.Min(r, Math.Min(g, b));
            int mx = Math.Max(r, Math.Max(g, b));
            if (mn >= seedMin && mx - mn <= seedDiff)
            {
                bg[idx] = true;
                q.Enqueue(idx);
            }
        };
        for (int x = 0; x < w; x++) { trySeed(x, 0); trySeed(x, h - 1); }
        for (int y = 0; y < h; y++) { trySeed(0, y); trySeed(w - 1, y); }

        if (!protectWhiteHair)
        {
            // Standard dark/colored headwear forms (A3, A4, etc.)
            int furX0 = (int)(w * 0.340), furX1 = (int)(w * 0.635);
            int furY0 = (int)(h * 0.330), furY1 = (int)(h * 0.790);
            int cabX0 = (int)(w * 0.640), cabX1 = (int)(w * 0.850);
            int cabY0 = (int)(h * 0.355), cabY1 = (int)(h * 0.720);
            int spoonProtectY = (int)(h * 0.350);
            for (int y = spoonProtectY; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    if (x >= furX0 && x <= furX1 && y >= furY0 && y <= furY1) continue;
                    int idx = y * w + x;
                    if (bg[idx]) continue;
                    int o = y * stride + x * 4;
                    int b = px[o], g = px[o + 1], r = px[o + 2];
                    int mn = Math.Min(r, Math.Min(g, b));
                    int mx = Math.Max(r, Math.Max(g, b));
                    bool inCableLoop = (x >= cabX0 && x <= cabX1 && y >= cabY0 && y <= cabY1);
                    if ((mn >= 246 && mx - mn <= 10) || (inCableLoop && mn >= 200 && mx - mn <= 26))
                    {
                        bg[idx] = true;
                        q.Enqueue(idx);
                    }
                }
            }
        }
        else
        {
            // White-hair forms (A5): ONLY seed enclosed white/grey slivers strictly
            // sandwiched between two saturated rainbow cables (above & below within 26px).
            int cabX0 = (int)(w * 0.640), cabX1 = (int)(w * 0.880);
            int cabY0 = (int)(h * 0.560), cabY1 = (int)(h * 0.820);
            for (int y = cabY0; y <= cabY1; y++)
            {
                for (int x = cabX0; x <= cabX1; x++)
                {
                    int idx = y * w + x;
                    if (bg[idx]) continue;
                    int o = y * stride + x * 4;
                    int b = px[o], g = px[o + 1], r = px[o + 2];
                    int mn = Math.Min(r, Math.Min(g, b));
                    int mx = Math.Max(r, Math.Max(g, b));
                    if (mn < 210 || mx - mn > 24) continue;
                    bool satAbove = false, satBelow = false;
                    for (int dyS = 1; dyS <= 28 && !satAbove; dyS++)
                    {
                        int yy = y - dyS;
                        if (yy < 0) break;
                        int oo = yy * stride + x * 4;
                        int smx = Math.Max(px[oo + 2], Math.Max(px[oo + 1], px[oo]));
                        int smn = Math.Min(px[oo + 2], Math.Min(px[oo + 1], px[oo]));
                        if (smx - smn > 58) satAbove = true;
                    }
                    for (int dyS = 1; dyS <= 28 && !satBelow; dyS++)
                    {
                        int yy = y + dyS;
                        if (yy >= h) break;
                        int oo = yy * stride + x * 4;
                        int smx = Math.Max(px[oo + 2], Math.Max(px[oo + 1], px[oo]));
                        int smn = Math.Min(px[oo + 2], Math.Min(px[oo + 1], px[oo]));
                        if (smx - smn > 58) satBelow = true;
                    }
                    if (satAbove && satBelow)
                    {
                        bg[idx] = true;
                        q.Enqueue(idx);
                    }
                }
            }
        }

        int[] dx = { 1, -1, 0, 0 };
        int[] dy = { 0, 0, 1, -1 };
        int floodCabX0 = (int)(w * 0.640), floodCabX1 = (int)(w * 0.850);
        int floodCabY0 = (int)(h * 0.355), floodCabY1 = (int)(h * 0.720);
        while (q.Count > 0)
        {
            int cur = q.Dequeue();
            int cx = cur % w, cy = cur / w;
            for (int k = 0; k < 4; k++)
            {
                int nx = cx + dx[k], ny = cy + dy[k];
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                int ni = ny * w + nx;
                if (bg[ni]) continue;
                int o = ny * stride + nx * 4;
                int b = px[o], g = px[o + 1], r = px[o + 2];
                int mn = Math.Min(r, Math.Min(g, b));
                int mx = Math.Max(r, Math.Max(g, b));
                bool inCableLoop = !protectWhiteHair && (nx >= floodCabX0 && nx <= floodCabX1 && ny >= floodCabY0 && ny <= floodCabY1);
                if ((mn >= floodMin && mx - mn <= floodDiff) || (inCableLoop && mn >= 182 && mx - mn <= 30))
                {
                    bg[ni] = true;
                    q.Enqueue(ni);
                }
            }
        }

        byte[] dist = new byte[w * h];
        for (int i = 0; i < w * h; i++) dist[i] = bg[i] ? (byte)0 : (byte)255;
        for (int pass = 1; pass <= 2; pass++)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    if (dist[idx] != 255) continue;
                    bool near = false;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = x + dx[k], ny = y + dy[k];
                        if (nx >= 0 && ny >= 0 && nx < w && ny < h && dist[ny * w + nx] == pass - 1)
                        {
                            near = true; break;
                        }
                    }
                    if (near) dist[idx] = (byte)pass;
                }
            }
        }

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int idx = y * w + x;
                int o = y * stride + x * 4;
                if (bg[idx])
                {
                    px[o] = px[o + 1] = px[o + 2] = px[o + 3] = 0;
                    continue;
                }
                if (dist[idx] <= 2)
                {
                    int b = px[o], g = px[o + 1], r = px[o + 2];
                    int mn = Math.Min(r, Math.Min(g, b));
                    int mx = Math.Max(r, Math.Max(g, b));
                    int lum = (r + g + b) / 3;
                    if (lum > 205 && mx - mn < 28)
                    {
                        double a = (242.0 - lum) / (242.0 - 185.0);
                        if (dist[idx] == 2) a = Math.Max(a, 0.72);
                        a = Math.Max(0.0, Math.Min(1.0, a));
                        if (a <= 0.02)
                        {
                            px[o] = px[o + 1] = px[o + 2] = px[o + 3] = 0;
                        }
                        else
                        {
                            double nr = Math.Max(0, Math.Min(255, (r - (1.0 - a) * 255.0) / a));
                            double ng = Math.Max(0, Math.Min(255, (g - (1.0 - a) * 255.0) / a));
                            double nb = Math.Max(0, Math.Min(255, (b - (1.0 - a) * 255.0) / a));
                            px[o] = (byte)nb;
                            px[o + 1] = (byte)ng;
                            px[o + 2] = (byte)nr;
                            px[o + 3] = (byte)Math.Round(a * 255.0);
                        }
                    }
                    else if (dist[idx] == 1 && lum > 170)
                    {
                        double a = Math.Max(0.25, Math.Min(1.0, (248.0 - lum) / 55.0));
                        double nr = Math.Max(0, Math.Min(255, (r - (1.0 - a) * 255.0) / a));
                        double ng = Math.Max(0, Math.Min(255, (g - (1.0 - a) * 255.0) / a));
                        double nb = Math.Max(0, Math.Min(255, (b - (1.0 - a) * 255.0) / a));
                        px[o] = (byte)nb;
                        px[o + 1] = (byte)ng;
                        px[o + 2] = (byte)nr;
                        px[o + 3] = (byte)Math.Round(a * 255.0);
                    }
                    else if (dist[idx] == 1 && lum > 65 && mx - mn < 26)
                    {
                        // Dark garment (e.g., black fedora / black wool coat) anti-aliased against white:
                        // check if an interior neighbor is dark (lum < 70), then recover true alpha & color.
                        int darkSum = 0, darkCnt = 0;
                        for (int k = 0; k < 4; k++)
                        {
                            int nx = x + dx[k], ny = y + dy[k];
                            if (nx >= 0 && ny >= 0 && nx < w && ny < h && dist[ny * w + nx] >= 2)
                            {
                                int no = ny * stride + nx * 4;
                                int nl = (px[no] + px[no + 1] + px[no + 2]) / 3;
                                if (nl < 75) { darkSum += nl; darkCnt++; }
                            }
                        }
                        if (darkCnt > 0)
                        {
                            double fgLum = darkSum / (double)darkCnt;
                            double a = Math.Max(0.15, Math.Min(1.0, (255.0 - lum) / Math.Max(40.0, 255.0 - fgLum)));
                            double nr = Math.Max(0, Math.Min(255, (r - (1.0 - a) * 255.0) / a));
                            double ng = Math.Max(0, Math.Min(255, (g - (1.0 - a) * 255.0) / a));
                            double nb = Math.Max(0, Math.Min(255, (b - (1.0 - a) * 255.0) / a));
                            px[o] = (byte)nb;
                            px[o + 1] = (byte)ng;
                            px[o + 2] = (byte)nr;
                            px[o + 3] = (byte)Math.Round(a * 255.0);
                        }
                    }
                }
            }
        }

        Marshal.Copy(px, 0, data.Scan0, px.Length);
        bmp.UnlockBits(data);
        return bmp;
    }

    static double SmoothStep(double e0, double e1, double x)
    {
        double t = (x - e0) / (e1 - e0);
        if (t < 0) t = 0;
        if (t > 1) t = 1;
        return t * t * (3.0 - 2.0 * t);
    }

    // Auto-detects the right-eye blink region by diffing normalCut vs blinkCut
    // in the upper-right face zone, then feathers blinkCut onto targetCut.
    static Bitmap CompositeBlinkEye(Bitmap targetCut, Bitmap normalCut, Bitmap blinkCut)
    {
        int w = targetCut.Width, h = targetCut.Height;
        int sx0 = (int)(w * 0.48), sx1 = (int)(w * 0.65);
        int sy0 = (int)(h * 0.34), sy1 = (int)(h * 0.54);
        int bx0 = w, by0 = h, bx1 = -1, by1 = -1;
        for (int y = sy0; y <= sy1; y++)
        {
            for (int x = sx0; x <= sx1; x++)
            {
                Color nc = normalCut.GetPixel(x, y);
                Color bc = blinkCut.GetPixel(x, y);
                int diff = Math.Abs(nc.R - bc.R) + Math.Abs(nc.G - bc.G) + Math.Abs(nc.B - bc.B);
                if (diff > 90)
                {
                    if (x < bx0) bx0 = x;
                    if (y < by0) by0 = y;
                    if (x > bx1) bx1 = x;
                    if (y > by1) by1 = y;
                }
            }
        }
        double cx = (bx1 > bx0) ? (bx0 + bx1) * 0.5 : w * (568.0 / 1024.0);
        double cy = (by1 > by0) ? (by0 + by1) * 0.5 : h * (448.0 / 1024.0);
        double rx = (bx1 > bx0) ? Math.Max(42.0, (bx1 - bx0) * 0.62) : w * (56.0 / 1024.0);
        double ry = (by1 > by0) ? Math.Max(42.0, (by1 - by0) * 0.62) : h * (56.0 / 1024.0);
        Console.WriteLine("Auto blink eye ellipse: center=({0:F1},{1:F1}), r=({2:F1},{3:F1})", cx, cy, rx, ry);

        var dst = new Bitmap(targetCut);
        int x0 = Math.Max(0, (int)(cx - rx - 8));
        int x1 = Math.Min(w - 1, (int)(cx + rx + 8));
        int y0 = Math.Max(0, (int)(cy - ry - 8));
        int y1 = Math.Min(h - 1, (int)(cy + ry + 8));

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                double ddx = (x - cx) / rx;
                double ddy = (y - cy) / ry;
                double d = Math.Sqrt(ddx * ddx + ddy * ddy);
                if (d >= 1.0) continue;
                double t = 1.0 - SmoothStep(0.76, 1.0, d);
                Color bc = blinkCut.GetPixel(x, y);
                Color tc = dst.GetPixel(x, y);
                int r = (int)Math.Round(tc.R * (1 - t) + bc.R * t);
                int g = (int)Math.Round(tc.G * (1 - t) + bc.G * t);
                int b = (int)Math.Round(tc.B * (1 - t) + bc.B * t);
                int a = (int)Math.Round(tc.A * (1 - t) + bc.A * t);
                dst.SetPixel(x, y, Color.FromArgb(a, r, g, b));
            }
        }
        return dst;
    }

    static PointF FindBodyCenterAnchor(Bitmap b)
    {
        int topY = b.Height, botY = -1;
        for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
                if (b.GetPixel(x, y).A > 128)
                {
                    if (y < topY) topY = y;
                    if (y > botY) botY = y;
                }
        if (botY <= topY) return new PointF(b.Width / 2f, 8f);
        int bh = botY - topY + 1;

        int yStart = topY + (int)(bh * 0.76);
        int yEnd = topY + (int)(bh * 0.95);
        long sx = 0, n = 0;
        for (int y = yStart; y <= yEnd; y++)
        {
            int lx = b.Width, rx = -1;
            for (int x = 0; x < b.Width; x++)
                if (b.GetPixel(x, y).A > 128)
                {
                    if (x < lx) lx = x;
                    if (x > rx) rx = x;
                }
            if (rx >= lx) { sx += (lx + rx); n += 2; }
        }
        float centerX = n > 0 ? sx / (float)n : b.Width / 2f;

        int cx = Math.Max(3, Math.Min(b.Width - 4, (int)Math.Round(centerX)));
        int hitY = topY;
        for (int y = topY; y <= botY; y++)
        {
            int opaque = 0;
            for (int ox = -3; ox <= 3; ox++)
                if (b.GetPixel(cx + ox, y).A > 128) opaque++;
            if (opaque >= 4) { hitY = y; break; }
        }
        return new PointF(centerX, hitY + 6f);
    }

    static int Main(string[] args)
    {
        if (args.Length < 5)
        {
            Console.WriteLine("Usage: MakeFormAtlas <normal> <blink> <action> <outSheet> <outVerify> [title] [actionLabel]");
            return 1;
        }
        string title = args.Length >= 6 ? args[5] : "Coldy 动态图集 QA";
        string actLabel = args.Length >= 7 ? args[6] : "待机专属动作";
        bool protectWhiteHair = args.Length >= 8 && args[7] == "--white-hair";

        Bitmap cutNormal, rawBlink, cutAction;
        using (var raw = new Bitmap(args[0])) cutNormal = RemoveWhiteBackground(raw, protectWhiteHair);
        using (var raw = new Bitmap(args[1])) rawBlink = RemoveWhiteBackground(raw, protectWhiteHair);
        using (var raw = new Bitmap(args[2])) cutAction = RemoveWhiteBackground(raw, protectWhiteHair);
        // Lock Frame 1 (Blink) 100% pixel-identical to Frame 0 everywhere except the right eye,
        // eliminating any AI micro-jitter or cable flicker during blinking!
        Bitmap cutBlink = CompositeBlinkEye(cutNormal, cutNormal, rawBlink);
        Bitmap cutActionBlink = CompositeBlinkEye(cutAction, cutNormal, rawBlink);
        rawBlink.Dispose();

        Bitmap[] srcFrames = { cutNormal, cutBlink, cutAction, cutActionBlink };
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        foreach (var c in srcFrames)
        {
            for (int y = 0; y < c.Height; y++)
                for (int x = 0; x < c.Width; x++)
                    if (c.GetPixel(x, y).A > 16)
                    {
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
        }
        int bw = maxX - minX + 1, bh = maxY - minY + 1;
        Console.WriteLine("Union bbox: x={0}..{1} ({2}), y={3}..{4} ({5})", minX, maxX, bw, minY, maxY, bh);

        const int fw = 456, fh = 540, cols = 2, rows = 2;
        double scale = Math.Min((fw - 16.0) / bw, (fh - 12.0) / bh);
        int dw = (int)Math.Round(bw * scale);
        int dh = (int)Math.Round(bh * scale);
        int ox = (fw - dw) / 2;
        int oy = (fh - dh) / 2;

        var frames = new Bitmap[4];
        using (var sheet = new Bitmap(fw * cols, fh * rows, PixelFormat.Format32bppArgb))
        using (var page = Graphics.FromImage(sheet))
        {
            page.Clear(Color.Transparent);
            page.InterpolationMode = InterpolationMode.HighQualityBicubic;
            page.PixelOffsetMode = PixelOffsetMode.Half;
            for (int i = 0; i < 4; i++)
            {
                var cell = new Bitmap(fw, fh, PixelFormat.Format32bppArgb);
                using (var cg = Graphics.FromImage(cell))
                {
                    cg.Clear(Color.Transparent);
                    cg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    cg.PixelOffsetMode = PixelOffsetMode.Half;
                    cg.DrawImage(srcFrames[i], new Rectangle(ox, oy, dw, dh),
                        minX, minY, bw, bh, GraphicsUnit.Pixel);
                }
                frames[i] = cell;
                page.DrawImage(cell, (i % cols) * fw, (i / cols) * fh);
            }
            sheet.Save(args[3], ImageFormat.Png);
        }

        PointF anchor = FindBodyCenterAnchor(frames[0]);
        Console.WriteLine("Body-Center Rope Anchor (from Frame 0): ({0:F1}, {1:F1})", anchor.X, anchor.Y);

        string[] labels = {
            "0: 常态",
            "1: 真实绒毛眨眼",
            "2: " + actLabel,
            "3: " + actLabel + " + 真实绒毛眨眼"
        };
        using (var ver = new Bitmap(fw * 2, fh * 2 + 60))
        using (var vg = Graphics.FromImage(ver))
        {
            vg.SmoothingMode = SmoothingMode.AntiAlias;
            vg.Clear(Color.FromArgb(24, 33, 46));
            for (int i = 0; i < 4; i++)
            {
                int cx = (i % 2) * fw, cy = (i / 2) * fh + 60;
                bool dark = (i % 2 == 0);
                using (var bgBrush = new SolidBrush(dark ? Color.FromArgb(30, 41, 56) : Color.FromArgb(231, 243, 248)))
                    vg.FillRectangle(bgBrush, cx + 4, cy + 4, fw - 8, fh - 8);
                vg.DrawImage(frames[i], cx, cy);
                using (var gp = new Pen(Color.FromArgb(90, 255, 80, 80), 1f) { DashStyle = DashStyle.Dash })
                    vg.DrawLine(gp, cx + anchor.X, cy + anchor.Y, cx + anchor.X, cy + fh - 20);
                using (var rp = new Pen(Color.FromArgb(220, 170, 110, 60), 2.5f))
                    vg.DrawLine(rp, cx + anchor.X, cy + 6, cx + anchor.X, cy + anchor.Y);
                vg.FillEllipse(Brushes.Crimson, cx + anchor.X - 4, cy + anchor.Y - 4, 8, 8);
                using (var fnt = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold))
                using (var tb = new SolidBrush(dark ? Color.White : Color.FromArgb(40, 52, 64)))
                    vg.DrawString(labels[i], fnt, tb, cx + 14, cy + 12);
            }
            using (var hf = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold))
                vg.DrawString(title, hf, Brushes.White, 16, 16);
            ver.Save(args[4], ImageFormat.Png);
        }

        for (int i = 0; i < 4; i++) { srcFrames[i].Dispose(); frames[i].Dispose(); }
        Console.WriteLine("Saved 2x2 (4-frame) atlas: " + args[3]);
        return 0;
    }
}
