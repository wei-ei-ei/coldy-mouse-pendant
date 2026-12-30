// Compile with the sources and references from build.bat and /main:TestDoctor /target:exe.
using System;
using System.Drawing;
using System.Reflection;

class TestDoctor
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static void Main()
    {
        var motion = new DoctorMotion();
        motion.Reset(0);
        for (int t = 0; t < 60000; ++t)
        {
            int frame = motion.Frame(t, Point.Empty);
            Check(frame == 4 || frame == 5, "only a smile or brief blink before a minute");
        }
        Check(motion.Frame(60000, Point.Empty) == 0, "one minute");
        Check(motion.Frame(85000, Point.Empty) == 0, "still sleepy");
        Point one = new Point(0, 1);
        Check(motion.Frame(85001, one) == 4, "wake after one pixel");
        Check(motion.Frame(85011, Point.Empty) == 4, "return within a sample");
        Check(motion.Frame(145010, Point.Empty) == 4, "no early half lid");
        Check(motion.Frame(145011, Point.Empty) == 0, "timer restarted");
        motion.Reset(150000);
        Check(motion.Frame(150000, Point.Empty) == 4, "reselect");
        Check(Math.Abs(motion.Sway(151150) - 0.024f) < 0.0001, "sway");
        Check(motion.Frame(150060, new Point(200, 0)) == 1, "flick");
        Check(motion.Frame(150180, new Point(400, 0)) == 2, "cooldown");
        Check(motion.Frame(152000, new Point(400, 0)) == 4, "back to open eyes");
        for (int t = 153000; t < 300000; t += 500)
            Check(motion.Frame(t, new Point(t / 500, 0)) != 0, "movement keeps doctor awake");
        motion.Reset(300000);
        Check(motion.Frame(300000, one, false) == 4, "static smile");
        Check(motion.Frame(360000, one, false) == 0, "static idle");
        Check(motion.Frame(360001, Point.Empty, false) == 4, "static wake");

        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        Type type = typeof(PendantForm);
        var sheet = (Bitmap[])type.GetMethod("LoadSheet", flags).Invoke(null,
            new object[] { "assets/coldy-form5-sheet.png", 3, 6 });
        Check(sheet != null && sheet.Length == 6, "atlas");
        PointF anchor = PointF.Empty;
        foreach (Bitmap frame in sheet)
        {
            PointF p = (PointF)type.GetMethod("FindCrownAnchor", flags).Invoke(null, new object[] { frame });
            if (anchor.IsEmpty) anchor = p;
            Check(p == anchor && p.X > 175 && p.X < 235 && p.Y > 30 && p.Y < 95, "hair anchor " + p);
            Check(frame.GetPixel(0, 0).A == 0 && frame.GetPixel(200, 260).A > 240, "alpha");
            frame.Dispose();
        }
        for (int i = 0; i < 5; i++)
            Check((string)typeof(SettingsForm).GetMethod("FormKey", flags).Invoke(null, new object[] { i })
                == (i + 1).ToString(), "form key");
        Console.WriteLine("Doctor OK. Anchor " + anchor);
    }
}
