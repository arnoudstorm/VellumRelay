// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed class Fixture : Form {
    const int WidthPixels = 160, HeightPixels = 90;
    readonly Bitmap image = new Bitmap(WidthPixels, HeightPixels);
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly Timer timer = new Timer { Interval = 16 };
    readonly List<double> frames = new List<double>();
    readonly string output;
    readonly int seconds;
    int step, checks, mismatches;
    double previous;
    bool complete;

    Fixture(string output, int seconds) {
        this.output = output;
        this.seconds = seconds;
        Text = "VellumRelay · original graphics fixture";
        ClientSize = new Size(640, 360);
        DoubleBuffered = true;
        StartPosition = FormStartPosition.CenterScreen;
        timer.Tick += delegate { Invalidate(); };
        Shown += delegate { clock.Restart(); Log("fixture_started"); timer.Start(); };
    }

    protected override void OnPaint(PaintEventArgs paint) {
        if (complete) return;
        int x = step % 112 + 8;
        using (var graphics = Graphics.FromImage(image)) {
            graphics.Clear(Color.FromArgb(17, 26, 42));
            graphics.FillRectangle(Brushes.MediumTurquoise, 8, 8, 144, 30);
            graphics.FillRectangle(Brushes.SteelBlue, 8, 40, 144, 42);
            graphics.FillRectangle(Brushes.Orange, x, 48, 16, 26);
        }
        paint.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        paint.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        paint.Graphics.DrawImage(image, ClientRectangle);
        double now = clock.Elapsed.TotalMilliseconds;
        if (step > 5 && previous > 0) frames.Add(now - previous);
        previous = now;
        if (step == 0 || step % 120 == 0 || now >= seconds * 1000) CheckImage(x);
        step++;
        if (now >= seconds * 1000) {
            complete = true;
            timer.Stop();
            frames.Sort();
            File.WriteAllText(output, new JavaScriptSerializer().Serialize(new {
                FrameP50Ms = Percentile(0.50), FrameP95Ms = Percentile(0.95), FrameP99Ms = Percentile(0.99),
                SustainedFps = frames.Count == 0 ? 0 : frames.Count * 1000.0 / frames.Sum(),
                CheckedFrames = checks, MismatchedPixels = mismatches
            }));
            Log("fixture_completed");
            Environment.ExitCode = mismatches == 0 ? 0 : 1;
            BeginInvoke(new Action(Close));
        }
    }
    void CheckImage(int offset) {
        checks++;
        for (int y = 0; y < HeightPixels; y++) for (int x = 0; x < WidthPixels; x++) {
            Color expected = Color.FromArgb(17, 26, 42);
            if (x >= 8 && x < 152 && y >= 8 && y < 38) expected = Color.MediumTurquoise;
            if (x >= 8 && x < 152 && y >= 40 && y < 82) expected = Color.SteelBlue;
            if (x >= offset && x < offset + 16 && y >= 48 && y < 74) expected = Color.Orange;
            if (image.GetPixel(x, y).ToArgb() != expected.ToArgb()) mismatches++;
        }
    }
    double Percentile(double p) {
        return frames.Count == 0 ? 0 : frames[Math.Max(0, (int)Math.Ceiling(p * frames.Count) - 1)];
    }
    static void Log(string message) {
        var path = Environment.GetEnvironmentVariable("VELLUMRELAY_LOG");
        if (!String.IsNullOrEmpty(path)) File.AppendAllText(path, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + " " + message + Environment.NewLine);
    }
    protected override void Dispose(bool disposing) {
        if (disposing) { timer.Dispose(); image.Dispose(); }
        base.Dispose(disposing);
    }
    [STAThread] static int Main(string[] args) {
        int seconds;
        if (args.Length != 2 || !Int32.TryParse(args[1], out seconds) || seconds < 5 || seconds > 120) return 2;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Fixture(args[0], seconds));
        return Environment.ExitCode;
    }
}
