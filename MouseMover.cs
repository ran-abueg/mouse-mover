using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length > 0 && args[0] == "--smoke-test")
            return SmokeTest.Run(args.Length > 1 ? args[1] : null);
        Application.Run(new MoverForm());
        return 0;
    }
}

internal sealed class MoverForm : Form
{
    private readonly NumericUpDown seconds = new NumericUpDown();
    private readonly Button toggle = new Button();
    private readonly Label status = new Label();
    private readonly Label lastMove = new Label();
    private readonly Timer timer = new Timer();
    private bool running;
    private int direction = 1;

    internal bool IsRunning { get { return running; } }
    internal string StatusText { get { return status.Text; } }
    internal int IntervalMilliseconds { get { return timer.Interval; } }
    internal int MoveCount { get; private set; }

    internal MoverForm()
    {
        Text = "Mouse Mover";
        ClientSize = new Size(390, 290);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(247, 248, 250);
        Font = new Font("Segoe UI", 10);
        Padding = new Padding(24);

        Label heading = new Label();
        heading.Text = "Keep things moving.";
        heading.Font = new Font("Segoe UI", 17, FontStyle.Bold);
        heading.SetBounds(24, 20, 345, 36);
        Controls.Add(heading);

        Label description = new Label();
        description.Text = "Small pointer movements. Your timing.";
        description.ForeColor = Color.FromArgb(85, 94, 108);
        description.SetBounds(25, 60, 340, 24);
        Controls.Add(description);

        Label intervalLabel = new Label();
        intervalLabel.Text = "Move every";
        intervalLabel.SetBounds(25, 108, 100, 28);
        Controls.Add(intervalLabel);

        seconds.Minimum = 1;
        seconds.Maximum = 86400;
        seconds.Value = 30;
        seconds.SetBounds(132, 105, 112, 30);
        seconds.AccessibleName = "Movement interval in seconds";
        seconds.TabIndex = 0;
        seconds.ValueChanged += delegate
        {
            timer.Interval = Decimal.ToInt32(seconds.Value) * 1000;
            if (running)
            {
                timer.Stop();
                timer.Start();
                UpdateStatus();
            }
        };
        Controls.Add(seconds);

        Label unit = new Label();
        unit.Text = "seconds";
        unit.SetBounds(255, 108, 95, 28);
        Controls.Add(unit);

        toggle.Text = "Start";
        toggle.SetBounds(25, 153, 340, 43);
        toggle.FlatStyle = FlatStyle.Flat;
        toggle.FlatAppearance.BorderSize = 0;
        toggle.BackColor = Color.FromArgb(31, 100, 211);
        toggle.ForeColor = Color.White;
        toggle.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        toggle.TabIndex = 1;
        toggle.Click += delegate { if (running) StopMoving(); else StartMoving(); };
        Controls.Add(toggle);
        AcceptButton = toggle;

        status.SetBounds(25, 211, 340, 23);
        Controls.Add(status);
        lastMove.Text = "Keeps Windows awake while running.";
        lastMove.Font = new Font("Segoe UI", 9);
        lastMove.ForeColor = Color.FromArgb(85, 94, 108);
        lastMove.SetBounds(25, 240, 345, 23);
        Controls.Add(lastMove);

        timer.Interval = Decimal.ToInt32(seconds.Value) * 1000;
        timer.Tick += delegate { MovePointer(); };
        UpdateStatus();
    }

    internal void SetInterval(int value) { seconds.Value = value; }

    internal void StartMoving()
    {
        if (running) return;
        // Commit any number still being edited before starting the timer.
        timer.Interval = Decimal.ToInt32(seconds.Value) * 1000;
        if (!NativeMethods.KeepAwake(true))
        {
            status.Text = "Could not keep Windows awake. Try again.";
            return;
        }
        running = true;
        toggle.Text = "Stop";
        UpdateStatus();
        MovePointer();
        if (running) timer.Start();
    }

    internal void StopMoving()
    {
        timer.Stop();
        if (running) NativeMethods.KeepAwake(false);
        running = false;
        toggle.Text = "Start";
        UpdateStatus();
    }

    private void MovePointer()
    {
        Point position = Cursor.Position;
        Rectangle screen = Screen.FromPoint(position).Bounds;
        if (position.X >= screen.Right - 4) direction = -1;
        else if (position.X <= screen.Left + 3) direction = 1;

        if (!NativeMethods.MoveMouse(direction * 2))
        {
            StopMoving();
            status.Text = "Movement blocked. Stop and try again.";
            return;
        }
        direction = -direction;
        MoveCount++;
        lastMove.Text = "Last moved at " + DateTime.Now.ToString("T", CultureInfo.CurrentCulture);
    }

    private void UpdateStatus()
    {
        status.Text = running
            ? "Running - every " + seconds.Value + (seconds.Value == 1 ? " second" : " seconds")
            : "Stopped - ready when you are.";
        status.ForeColor = running ? Color.FromArgb(22, 120, 71) : Color.FromArgb(85, 94, 108);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            StopMoving();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopMoving();
            timer.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal static class NativeMethods
{
    // INPUT's union must include its largest member on both 32-bit and 64-bit Windows.
    [StructLayout(LayoutKind.Sequential)]
    internal struct Input
    {
        internal uint Type;
        internal InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    internal struct InputUnion
    {
        [FieldOffset(0)] internal MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MouseInput
    {
        internal int X;
        internal int Y;
        internal uint MouseData;
        internal uint Flags;
        internal uint Time;
        internal UIntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    internal static bool MoveMouse(int dx)
    {
        Input input = new Input();
        input.Data.Mouse.X = dx;
        input.Data.Mouse.Flags = 0x0001; // MOUSEEVENTF_MOVE, relative to the current pointer.
        return SendInput(1, new Input[] { input }, Marshal.SizeOf(typeof(Input))) == 1;
    }

    internal static bool KeepAwake(bool enabled)
    {
        // ES_CONTINUOUS, plus ES_SYSTEM_REQUIRED and ES_DISPLAY_REQUIRED while running.
        return SetThreadExecutionState(enabled ? 0x80000003u : 0x80000000u) != 0;
    }
}

internal static class SmokeTest
{
    internal static int Run(string screenshotPath)
    {
        Point originalPosition = Cursor.Position;
        try
        {
            Require(Marshal.SizeOf(typeof(NativeMethods.Input)) == (IntPtr.Size == 8 ? 40 : 28), "Windows INPUT layout");
            using (MoverForm form = new MoverForm())
            {
                form.Show();
                Application.DoEvents();
                Require(!form.IsRunning, "App starts stopped");
                form.SetInterval(86400);
                Require(form.IntervalMilliseconds == 86400000, "Maximum interval");
                form.SetInterval(1);
                form.StartMoving();
                Require(form.IsRunning && form.MoveCount == 1, "Start sends mouse input (" + form.StatusText + ")");
                PumpFor(150);
                Require(Cursor.Position != originalPosition, "Pointer actually moved");
                PumpFor(1100);
                Require(form.MoveCount >= 2, "Timer repeats movement");
                form.SetInterval(2);
                Require(form.IntervalMilliseconds == 2000, "Interval updates while running");
                form.WindowState = FormWindowState.Minimized;
                int beforeMinimize = form.MoveCount;
                PumpFor(2200);
                Require(form.MoveCount > beforeMinimize, "Movement continues while minimized");
                form.WindowState = FormWindowState.Normal;
                form.StopMoving();
                int stoppedCount = form.MoveCount;
                PumpFor(2200);
                Require(!form.IsRunning && form.MoveCount == stoppedCount, "Stop cancels movement");
                form.SetInterval(30);
                if (!String.IsNullOrEmpty(screenshotPath))
                {
                    using (Bitmap bitmap = new Bitmap(form.Width, form.Height))
                    {
                        form.DrawToBitmap(bitmap, new Rectangle(0, 0, form.Width, form.Height));
                        bitmap.Save(screenshotPath, System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                form.StartMoving();
                Require(form.IsRunning, "Restart after stopping");
                form.Close();
                Require(!form.IsRunning, "Closing stops movement");
            }
            Console.WriteLine("PASS: input layout, pointer movement, interval, timer, minimize, stop, restart, close.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.ToString());
            return 1;
        }
        finally
        {
            NativeMethods.KeepAwake(false);
            Cursor.Position = originalPosition;
        }
    }

    private static void PumpFor(int milliseconds)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < milliseconds)
        {
            Application.DoEvents();
            System.Threading.Thread.Sleep(10);
        }
    }

    private static void Require(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("FAIL: " + name);
    }
}
