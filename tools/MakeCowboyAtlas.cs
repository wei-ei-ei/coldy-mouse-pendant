using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Builds a clean 4-frame (2x2) transparent Cowboy Coldy sprite sheet (456x540 per frame):
//   0 : Normal (deep sapphire-blue eye, tilted hat, cool flat/pouty mouth)
//   1 : Real-fur Blink
//   2 : Idle Revolver Draw (empty left holster, 5 rainbow cables hold revolver)
//   3 : Idle Revolver Draw + Real-fur Blink
// Usage: MakeCowboyAtlas <normal> <blink> <gundraw> <outSheet> <outVerify>
class MakeCowboyAtlas
{
    static Bitmap RemoveWhiteBackground(Bitmap src)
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
            if (mn >= 242 && mx - mn <= 14)
            {
                bg[idx] = true;
                q.Enqueue(idx);
            }
        };
        for (int x = 0; x < w; x++) { trySeed(x, 0); trySeed(x, h - 1); }
        for (int y = 0; y < h; y++) { trySeed(0, y); trySeed(w - 1, y); }

        // Also seed enclosed pure-white background pockets outside Coldy's
        // white plush head/belly (e.g., gaps between the 5 rainbow cables,
        // revolver, coat sleeve, or spoon/hat).
        int furX0 = (int)(w * 0.345), furX1 = (int)(w * 0.615);
        int furY0 = (int)(h * 0.335), furY1 = (int)(h * 0.785);
        // Tighter cable-loop box (below the silver fingers, strictly between the colored cables)
        int cabX0 = (int)(w * 0.635), cabX1 = (int)(w * 0.790);
        int cabY0 = (int)(h * 0.545), cabY1 = (int)(h * 0.665);
        for (int y = 1; y < h - 1; y++)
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

        int[] dx = { 1, -1, 0, 0 };
        int[] dy = { 0, 0, 1, -1 };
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
                bool inCableLoop = (nx >= cabX0 && nx <= cabX1 && ny >= cabY0 && ny <= cabY1);
                if ((mn >= 238 && mx - mn <= 16) || (inCableLoop && mn >= 182 && mx - mn <= 30))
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

    static Bitmap CompositeBlinkEye(Bitmap targetCut, Bitmap blinkCut)
    {
        int w = targetCut.Width, h = targetCut.Height;
        var dst = new Bitmap(targetCut);
        double cx = w * (568.0 / 1024.0);
        double cy = h * (448.0 / 1024.0);
        double rx = w * (56.0 / 1024.0);
        double ry = h * (56.0 / 1024.0);

        int x0 = Math.Max(0, (int)(cx - rx - 8));
        int x1 = Math.Min(w - 1, (int)(cx + rx + 8));
        int y0 = Math.Max(0, (int)(cy - ry - 8));
        int y1 = Math.Min(h - 1, (int)(cy + ry + 8));

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                double dx = (x - cx) / rx;
                double dy = (y - cy) / ry;
                double d = Math.Sqrt(dx * dx + dy * dy);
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

    // Finds the rope anchor directly above the horizontal center of Coldy's
    // body (not the tilted hat peak!), using the lower-body base centroid so
    // the character hangs straight and balanced from dead center.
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

        // Measure the horizontal center of the wide flat snow-mound base
        // (76%..95% of opaque height) where there are no protruding cables/gun/spoon.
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

        // Scan straight down at centerX (+/- 3px) to find the top edge of the hat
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
            Console.WriteLine("Usage: MakeCowboyAtlas <normal> <blink> <gundraw> <outSheet> <outVerify>");
            return 1;
        }
        Bitmap cutNormal, cutBlink, cutGun;
        using (var raw = new Bitmap(args[0])) cutNormal = RemoveWhiteBackground(raw);
        using (var raw = new Bitmap(args[1])) cutBlink = RemoveWhiteBackground(raw);
        using (var raw = new Bitmap(args[2])) cutGun = RemoveWhiteBackground(raw);
        Bitmap cutGunBlink = CompositeBlinkEye(cutGun, cutBlink);

        Bitmap[] srcFrames = { cutNormal, cutBlink, cutGun, cutGunBlink };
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
            "0: 常态（深蓝右眼 + 酷酷小平嘴）",
            "1: 真实绒毛眨眼",
            "2: 待机拔枪（左枪套空 + 彩虹线握枪）",
            "3: 待机拔枪 + 真实绒毛眨眼"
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
                // Draw subtle vertical centerline guide + rope + red anchor dot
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
                vg.DrawString("A3 西部牛仔 v3 · 4帧精简图集 QA（人物正中挂点 / 无斗篷形变）", hf, Brushes.White, 16, 16);
            ver.Save(args[4], ImageFormat.Png);
        }

        for (int i = 0; i < 4; i++) { srcFrames[i].Dispose(); frames[i].Dispose(); }
        Console.WriteLine("Saved 2x2 (4-frame) atlas: " + args[3]);
        return 0;
    }
}
