// Compile alongside the sources in build.bat with /target:exe /main:PendantForm.
// Put the test executable next to assets/. No tray, pointer movement or settings writes.
using System;
using System.Drawing;

partial class PendantForm
{
    sealed class Replay : PendantForm
    {
        public bool fail, shown = true;
        public int calls, maxPixels;

        protected override bool PresentFrame(Point location, Size size)
        {
            calls++;
            maxPixels = Math.Max(maxPixels, size.Width * size.Height);
            // Exercise the real layered-window API, but keep the test window hidden.
            return !fail && base.PresentFrame(location, size);
        }

        protected override void SetFrameVisible(bool value) { shown = value; }
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    [STAThread]
    public static int Main()
    {
        try
        {
            using (var p = new Replay())
            {
                p.SetForm(3);
                p.SetDisplayHeight(222);
                p.SetRopeLength(459);
                Point cursor = new Point(300, 200);
                int now = 0;
                double bend = 0;
                int collections = GC.CollectionCount(2);
                for (int i = 0; i < 64; i++)
                {
                    cursor.X += 8;
                    p.TickCore(now += 10, cursor);
                    var r = p.rope;
                    int m = r.Points / 2;
                    double line = r.X[0] + (r.X[r.Points - 1] - r.X[0]) * m / (r.Points - 1);
                    bend = Math.Max(bend, Math.Abs(line - r.X[m]));
                }
                Check(bend > 2 && p.calls == 64 && p.shown, "moving rope or native present");
                Console.WriteLine("64 frames: bend={0:F1}px GC2={1}", bend, GC.CollectionCount(2) - collections);
                cursor.Offset(3000, 1700);
                p.TickCore(now += 550, cursor);
                Check(p.maxPixels < 1000000 && p.shown, "oversized jump frame");
                Check(p.surface.GetPixel(0, 0).A == 0, "uncleared background");
                // The allocation may be wider than the visible window after a swing.
                int opaque = 0;
                for (int x = 0; x < p.surface.Width; x += 4)
                    if (p.surface.GetPixel(x, 550).A > 128) opaque++;
                Check(opaque > 20, "empty character");
                p.fail = true;
                p.TickCore(now += 12, cursor);
                Check(!p.shown && p.surface == null, "failed frame left visible");
                p.fail = false;
                p.TickCore(now += 10, cursor);
                Check(!p.shown && p.calls == 66, "rapid retry");
                p.TickCore(now += 90, cursor);
                Check(p.shown && p.calls == 67, "failed to recover");
                p.SetHidden(true);
                p.TickCore(now += 10, cursor);
                Check(!p.shown && p.calls == 67, "hidden pendant");
                p.SetHidden(false);
                p.TickCore(now += 10, cursor);
                Check(p.shown && p.calls == 68, "unhide");
                Console.WriteLine("PASS jump, max {0} pixels, failed present, retry, hide, unhide", p.maxPixels);
                p.SetRopeLength(1000);
                p.SetDisplayHeight(420);
                for (int i = 0; i < 8; ++i)
                {
                    p.SetForm(i);
                    p.TickCore(now += 300, cursor);
                    Check(p.shown && p.calls == 69 + i, "maximum settings, form " + i);
                }
                Console.WriteLine("PASS all forms at maximum size and length");
                p.ReleaseSurface();
            }
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex); return 1; }
    }
}
