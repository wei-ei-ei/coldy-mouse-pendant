using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Builds a 100% pixel-locked, zero-flicker 3x2 (6-frame) Pet Doctor Coldy sprite sheet
// (456x540 per frame) matching DoctorMotion in src/Program.cs, using ONLY the approved
// master frame + real-fur blink frame:
//   0: Sleepy (real-fur upper eyelid from blink frame over lower blue eye + frown)
//   1: Frown Real-Fur Blink (real-fur closed eye + frown)
//   2: Startled Big-O (crisp vertical oval O mouth)
//   3: Small-O (crisp tiny round o mouth)
//   4: Awake / Normal Smile (master)
//   5: Smiling Real-Fur Blink (master + real-fur closed eye)
// Usage: MakeDoctorAtlas <master> <blink> <outSheet> <outVerify>
class MakeDoctorAtlas
{
    static Bitmap RemoveWhiteBackgroundWhiteHair(Bitmap src)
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
            if (mn >= 250 && mx - mn <= 6)
            {
                bg[idx] = true;
                q.Enqueue(idx);
            }
        };
        for (int x = 0; x < w; x++) { trySeed(x, 0); trySeed(x, h - 1); }
        for (int y = 0; y < h; y++) { trySeed(0, y); trySeed(w - 1, y); }

        // Only seed enclosed white/grey slivers strictly sandwiched between two
        // saturated rainbow cables (above & below within 28px).
        int cabX0 = (int)(w * 0.640), cabX1 = (int)(w * 0.880);
        int cabY0 = (int)(h * 0.520), cabY1 = (int)(h * 0.820);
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
                if (mn >= 246 && mx - mn <= 9)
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
                    int mx = Math.Max(r, Math.Max(g, b));
                    int mn = Math.Min(r, Math.Min(g, b));
                    int lum = (r + g + b) / 3;
                    if (lum > 212 && mx - mn < 24)
                    {
                        double a = (248.0 - lum) / (248.0 - 195.0);
                        if (dist[idx] == 2) a = Math.Max(a, 0.78);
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

    static void CompositeEllipse(Bitmap dst, Bitmap src, double cx, double cy, double rx, double ry)
    {
        int w = dst.Width, h = dst.Height;
        int x0 = Math.Max(0, (int)(cx - rx - 6));
        int x1 = Math.Min(w - 1, (int)(cx + rx + 6));
        int y0 = Math.Max(0, (int)(cy - ry - 6));
        int y1 = Math.Min(h - 1, (int)(cy + ry + 6));
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                double ddx = (x - cx) / rx;
                double ddy = (y - cy) / ry;
                double d = Math.Sqrt(ddx * ddx + ddy * ddy);
                if (d >= 1.0) continue;
                double t = 1.0 - SmoothStep(0.75, 1.0, d);
                Color sc = src.GetPixel(x, y);
                Color tc = dst.GetPixel(x, y);
                int r = (int)Math.Round(tc.R * (1 - t) + sc.R * t);
                int g = (int)Math.Round(tc.G * (1 - t) + sc.G * t);
                int b = (int)Math.Round(tc.B * (1 - t) + sc.B * t);
                int a = (int)Math.Round(tc.A * (1 - t) + sc.A * t);
                dst.SetPixel(x, y, Color.FromArgb(a, r, g, b));
            }
        }
    }

    // Covers the existing smile with crisp, real plush fur cloned cleanly from
    // the adjacent chin fur right below it (zero blur!).
    static void ClearSmileWithRealFur(Bitmap bmp, Bitmap src, double mcx, double mcy, double mrx, double mry)
    {
        int w = bmp.Width, h = bmp.Height;
        int x0 = Math.Max(0, (int)(mcx - mrx - 4));
        int x1 = Math.Min(w - 1, (int)(mcx + mrx + 4));
        int y0 = Math.Max(0, (int)(mcy - mry - 4));
        int y1 = Math.Min(h - 1, (int)(mcy + mry + 4));
        int shiftY = (int)Math.Round(mry * 1.45); // clean fur directly below mouth
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                double ddx = (x - mcx) / mrx;
                double ddy = (y - mcy) / mry;
                double d = Math.Sqrt(ddx * ddx + ddy * ddy);
                if (d >= 1.0) continue;
                double t = 1.0 - SmoothStep(0.68, 1.0, d);
                int sy = Math.Min(h - 1, y + shiftY);
                Color fc = src.GetPixel(x, sy);
                Color tc = bmp.GetPixel(x, y);
                // Match slight vertical brightness gradient so fur patch is invisible
                int r = (int)Math.Min(255, Math.Round(tc.R * (1 - t) + Math.Min(255, fc.R + 5) * t));
                int g = (int)Math.Min(255, Math.Round(tc.G * (1 - t) + Math.Min(255, fc.G + 5) * t));
                int b = (int)Math.Min(255, Math.Round(tc.B * (1 - t) + Math.Min(255, fc.B + 5) * t));
                bmp.SetPixel(x, y, Color.FromArgb(tc.A, r, g, b));
            }
        }
    }

    // Draws a crisp, softly-shaded mouth onto the cleared real-fur area
    static void DrawFrown(Bitmap bmp, float mcx, float mcy)
    {
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Color.FromArgb(238, 36, 34, 34), 6.2f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawArc(pen, mcx - 19f, mcy - 5f, 38f, 24f, 208f, 124f);
            }
        }
    }

    static void DrawOvalMouth(Bitmap bmp, float mcx, float mcy, float rx, float ry)
    {
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // Subtle warm fur rim shadow
            using (var rim = new SolidBrush(Color.FromArgb(45, 70, 62, 56)))
                g.FillEllipse(rim, mcx - rx - 1.5f, mcy - ry - 1.5f, (rx + 1.5f) * 2f, (ry + 1.5f) * 2f);
            using (var br = new SolidBrush(Color.FromArgb(245, 24, 24, 26)))
                g.FillEllipse(br, mcx - rx, mcy - ry, rx * 2f, ry * 2f);
        }
    }

    // Builds Sleepy Half-Lid on right eye using the REAL plush fur from blinkRaw
    // above the drooping eyelid line, leaving the glowing blue lower crescent visible!
    static void ApplyRealFurHalfLid(Bitmap dst, Bitmap blinkRaw, double ecx, double ecy, double erx, double ery)
    {
        int w = dst.Width, h = dst.Height;
        double lidY = ecy + 3.0; // slightly below eye center for cozy sleepy look
        int x0 = Math.Max(0, (int)(ecx - erx - 6));
        int x1 = Math.Min(w - 1, (int)(ecx + erx + 6));
        int y0 = Math.Max(0, (int)(ecy - ery - 6));
        int y1 = Math.Min(h - 1, (int)(lidY + 8));

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                double ddx = (x - ecx) / erx;
                double ddy = (y - ecy) / ery;
                double d = Math.Sqrt(ddx * ddx + ddy * ddy);
                if (d >= 1.0) continue;
                // Gentle downward curve of sleepy upper eyelid
                double curveY = lidY - 4.0 * ddx * ddx;
                if (y > curveY + 2.0) continue;

                double tEdge = 1.0 - SmoothStep(0.76, 1.0, d);
                double tLid = 1.0 - SmoothStep(curveY - 2.0, curveY + 2.0, y);
                double t = tEdge * tLid;
                if (t <= 0.001) continue;

                // Sample crisp real fur from blinkRaw shifted slightly upward (above the blink crease line!)
                int sy = Math.Max(0, y - 16);
                Color fc = blinkRaw.GetPixel(x, sy);
                Color tc = dst.GetPixel(x, y);
                int r = (int)Math.Round(tc.R * (1 - t) + fc.R * t);
                int g = (int)Math.Round(tc.G * (1 - t) + fc.G * t);
                int b = (int)Math.Round(tc.B * (1 - t) + fc.B * t);
                dst.SetPixel(x, y, Color.FromArgb(tc.A, r, g, b));
            }
        }
        // Crisp dark charcoal upper eyelid crease right along the drooping edge
        using (var g = Graphics.FromImage(dst))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var pts = new PointF[17];
            double span = erx * 0.66;
            for (int i = 0; i < 17; i++)
            {
                double u = -1.0 + 2.0 * i / 16.0;
                float px = (float)(ecx + u * span);
                float py = (float)(lidY - 4.0 * (u * 0.66) * (u * 0.66));
                pts[i] = new PointF(px, py);
            }
            using (var pen = new Pen(Color.FromArgb(235, 34, 34, 38), 5.2f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawCurve(pen, pts, 0.3f);
            }
        }
    }

    static PointF FindDoctorAnchor(Bitmap b)
    {
        // Body-center anchor (matches PendantForm.FindCrownAnchor)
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
                if (b.GetPixel(x, y).A > 128) { if (x < lx) lx = x; if (x > rx) rx = x; }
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
        if (args.Length < 4)
        {
            Console.WriteLine("Usage: MakeDoctorAtlas <master> <blink> <outSheet> <outVerify>");
            return 1;
        }
        Bitmap cutMaster, cutBlinkRaw;
        using (var raw = new Bitmap(args[0])) cutMaster = RemoveWhiteBackgroundWhiteHair(raw);
        using (var raw = new Bitmap(args[1])) cutBlinkRaw = RemoveWhiteBackgroundWhiteHair(raw);

        int w = cutMaster.Width, h = cutMaster.Height;

        // Auto-detect right-eye ellipse from master vs blink
        int bx0 = w, by0 = h, bx1 = -1, by1 = -1;
        for (int y = (int)(h * 0.32); y <= (int)(h * 0.50); y++)
            for (int x = (int)(w * 0.48); x <= (int)(w * 0.66); x++)
            {
                Color c1 = cutMaster.GetPixel(x, y);
                Color c2 = cutBlinkRaw.GetPixel(x, y);
                if (Math.Abs(c1.R - c2.R) + Math.Abs(c1.G - c2.G) + Math.Abs(c1.B - c2.B) > 85)
                {
                    if (x < bx0) bx0 = x; if (y < by0) by0 = y;
                    if (x > bx1) bx1 = x; if (y > by1) by1 = y;
                }
            }
        double ecx = (bx0 + bx1) * 0.5;
        double ecy = (by0 + by1) * 0.5;
        double erx = Math.Max(50.0, (bx1 - bx0) * 0.66);
        double ery = Math.Max(50.0, (by1 - by0) * 0.66);
        Console.WriteLine("Right eye ellipse: ({0:F1},{1:F1}) r=({2:F1},{3:F1})", ecx, ecy, erx, ery);

        // Auto-detect dark smile mouth center in lower-center face
        long msx = 0, msy = 0, mcn = 0;
        for (int y = (int)(h * 0.42); y <= (int)(h * 0.50); y++)
            for (int x = (int)(w * 0.45); x <= (int)(w * 0.54); x++)
            {
                Color c = cutMaster.GetPixel(x, y);
                if (c.R < 70 && c.G < 70 && c.B < 70) { msx += x; msy += y; mcn++; }
            }
        double mcx = mcn > 0 ? msx / (double)mcn : w * 0.492;
        double mcy = mcn > 0 ? msy / (double)mcn : h * 0.450;
        Console.WriteLine("Mouth center: ({0:F1},{1:F1}) pixels={2}", mcx, mcy, mcn);

        // Build all 6 pixel-locked zero-flicker frames strictly from cutMaster + cutBlinkRaw!
        var f4 = new Bitmap(cutMaster); // 4: Awake / Normal Smile

        var f5 = new Bitmap(cutMaster); // 5: Smiling Real-Fur Blink
        CompositeEllipse(f5, cutBlinkRaw, ecx, ecy, erx, ery);

        var f0 = new Bitmap(cutMaster); // 0: Sleepy (real-fur half-lid + small frown)
        ApplyRealFurHalfLid(f0, cutBlinkRaw, ecx, ecy, erx, ery);
        ClearSmileWithRealFur(f0, cutMaster, mcx, mcy, 34, 24);
        DrawFrown(f0, (float)mcx, (float)mcy);

        var f1 = new Bitmap(cutMaster); // 1: Frown Real-Fur Blink
        CompositeEllipse(f1, cutBlinkRaw, ecx, ecy, erx, ery);
        ClearSmileWithRealFur(f1, cutMaster, mcx, mcy, 34, 24);
        DrawFrown(f1, (float)mcx, (float)mcy);

        var f2 = new Bitmap(cutMaster); // 2: Startled Big-O
        ClearSmileWithRealFur(f2, cutMaster, mcx, mcy, 34, 24);
        DrawOvalMouth(f2, (float)mcx, (float)mcy + 2f, 13f, 19f);

        var f3 = new Bitmap(cutMaster); // 3: Small-O
        ClearSmileWithRealFur(f3, cutMaster, mcx, mcy, 34, 24);
        DrawOvalMouth(f3, (float)mcx, (float)mcy + 2f, 8.5f, 10f);

        Bitmap[] srcFrames = { f0, f1, f2, f3, f4, f5 };

        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (cutMaster.GetPixel(x, y).A > 16)
                {
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }
        int bw = maxX - minX + 1, bh = maxY - minY + 1;
        Console.WriteLine("Bbox: x={0}..{1} ({2}), y={3}..{4} ({5})", minX, maxX, bw, minY, maxY, bh);

        const int fw = 456, fh = 540, cols = 3, rows = 2;
        double scale = Math.Min((fw - 16.0) / bw, (fh - 12.0) / bh);
        int dw = (int)Math.Round(bw * scale);
        int dh = (int)Math.Round(bh * scale);
        int ox = (fw - dw) / 2;
        int oy = (fh - dh) / 2;

        var frames = new Bitmap[6];
        using (var sheet = new Bitmap(fw * cols, fh * rows, PixelFormat.Format32bppArgb))
        using (var page = Graphics.FromImage(sheet))
        {
            page.Clear(Color.Transparent);
            page.InterpolationMode = InterpolationMode.HighQualityBicubic;
            page.PixelOffsetMode = PixelOffsetMode.Half;
            for (int i = 0; i < 6; i++)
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
            sheet.Save(args[2], ImageFormat.Png);
        }

        PointF anchor = FindDoctorAnchor(frames[0]);
        Console.WriteLine("Doctor Anchor: ({0:F1}, {1:F1})", anchor.X, anchor.Y);

        string[] labels = {
            "0: 打盹半眯眼（真实绒毛眼皮）",
            "1: 甩动过渡闭眼",
            "2: 受惊大 O 嘴",
            "3: 缓和小 o 嘴",
            "4: 常态微笑",
            "5: 真实绒毛微笑眨眼"
        };
        using (var ver = new Bitmap(fw * cols, fh * rows + 60))
        using (var vg = Graphics.FromImage(ver))
        {
            vg.SmoothingMode = SmoothingMode.AntiAlias;
            vg.Clear(Color.FromArgb(24, 33, 46));
            for (int i = 0; i < 6; i++)
            {
                int cx = (i % cols) * fw, cy = (i / cols) * fh + 60;
                bool dark = (i % 2 == 0);
                using (var bgBrush = new SolidBrush(dark ? Color.FromArgb(30, 41, 56) : Color.FromArgb(231, 243, 248)))
                    vg.FillRectangle(bgBrush, cx + 4, cy + 4, fw - 8, fh - 8);
                vg.DrawImage(frames[i], cx, cy);
                using (var rp = new Pen(Color.FromArgb(220, 170, 110, 60), 2.5f))
                    vg.DrawLine(rp, cx + anchor.X, cy + 6, cx + anchor.X, cy + anchor.Y);
                vg.FillEllipse(Brushes.Crimson, cx + anchor.X - 4, cy + anchor.Y - 4, 8, 8);
                using (var fnt = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold))
                using (var tb = new SolidBrush(dark ? Color.White : Color.FromArgb(40, 52, 64)))
                    vg.DrawString(labels[i], fnt, tb, cx + 14, cy + 12);
            }
            using (var hf = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold))
                vg.DrawString("宠物医生（Dr. Coldy）重构 6 帧动态图集 QA（圆润收底身材 / 暖奶油色调 / 真实绒毛眼皮 / 零闪帧）", hf, Brushes.White, 16, 16);
            ver.Save(args[3], ImageFormat.Png);
        }

        cutMaster.Dispose(); cutBlinkRaw.Dispose();
        for (int i = 0; i < 6; i++) { srcFrames[i].Dispose(); frames[i].Dispose(); }
        Console.WriteLine("Saved 3x2 (6-frame) doctor atlas: " + args[2]);
        return 0;
    }
}
