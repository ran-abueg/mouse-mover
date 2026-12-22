using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        NativeMethods.SetProcessDPIAware();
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
    private readonly TrackBar seconds = new TrackBar();
    private readonly TrackBar speed = new TrackBar();
    private readonly Label intervalValue = new Label();
    private readonly Label speedValue = new Label();
    private readonly Button toggle = new Button();
    private readonly Label status = new Label();
    private readonly Label lastMove = new Label();
    private readonly CheckBox randomScroll = new CheckBox();
    private readonly Timer timer = new Timer();
    private readonly MouseSafetyMonitor safety = new MouseSafetyMonitor();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private bool running;
    private readonly Random random = new Random();
    private Point moveStart;
    private Point moveTarget;
    private double moveLength;
    private double distanceTravelled;
    private long lastFrame;
    private long nextMove;
    private bool moving;
    private bool scrollPending;

    internal bool IsRunning { get { return running; } }
    internal string StatusText { get { return status.Text; } }
    internal int IntervalMilliseconds { get { return seconds.Value * 1000; } }
    internal bool IsGliding { get { return moving; } }
    internal int PixelsPerSecond { get { return speed.Value * 200; } }
    internal int MoveCount { get; private set; }
    internal int ScrollCount { get; private set; }

    internal MoverForm()
    {
        Text = "Mouse Mover";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(430, 465);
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
        heading.SetBounds(24, 20, 385, 36);
        Controls.Add(heading);

        Label description = new Label();
        description.Text = "Random moves, at your pace.";
        description.ForeColor = Color.FromArgb(85, 94, 108);
        description.SetBounds(25, 60, 380, 24);
        Controls.Add(description);

        Label intervalLabel = new Label();
        intervalLabel.Text = "Time between moves";
        intervalLabel.SetBounds(25, 102, 230, 24);
        Controls.Add(intervalLabel);

        intervalValue.TextAlign = ContentAlignment.MiddleRight;
        intervalValue.SetBounds(260, 100, 145, 24);
        Controls.Add(intervalValue);
        seconds.Minimum = 1;
        seconds.Maximum = 300;
        seconds.Value = 30;
        seconds.TickFrequency = 30;
        seconds.SmallChange = 1;
        seconds.LargeChange = 10;
        seconds.SetBounds(19, 130, 392, 45);
        seconds.AccessibleName = "Movement interval in seconds";
        seconds.TabIndex = 0;
        seconds.ValueChanged += delegate
        {
            intervalValue.Text = seconds.Value + (seconds.Value == 1 ? " second" : " seconds");
            if (running && !moving && !scrollPending) nextMove = clock.ElapsedMilliseconds + IntervalMilliseconds;
        };
        Controls.Add(seconds);

        Label speedLabel = new Label();
        speedLabel.Text = "Movement speed";
        speedLabel.SetBounds(25, 188, 230, 24);
        Controls.Add(speedLabel);
        speedValue.TextAlign = ContentAlignment.MiddleRight;
        speedValue.SetBounds(260, 186, 145, 24);
        Controls.Add(speedValue);
        speed.Minimum = 1;
        speed.Maximum = 10;
        speed.Value = 5;
        speed.TickFrequency = 1;
        speed.LargeChange = 1;
        speed.SetBounds(19, 217, 392, 45);
        speed.AccessibleName = "Movement speed from slow to fast";
        speed.TabIndex = 1;
        speed.ValueChanged += delegate { speedValue.Text = "Level " + speed.Value + " / 10"; };
        Controls.Add(speed);
        Label slow = new Label();
        slow.Text = "Slow";
        slow.SetBounds(25, 259, 100, 22);
        slow.ForeColor = Color.FromArgb(85, 94, 108);
        Controls.Add(slow);
        Label fast = new Label();
        fast.Text = "Fast";
        fast.TextAlign = ContentAlignment.TopRight;
        fast.SetBounds(305, 259, 100, 22);
        fast.ForeColor = slow.ForeColor;
        Controls.Add(fast);

        randomScroll.Text = "Also scroll randomly up or down";
        randomScroll.Checked = true;
        randomScroll.SetBounds(25, 292, 380, 28);
        randomScroll.TabIndex = 2;
        Controls.Add(randomScroll);

        toggle.Text = "Start";
        toggle.SetBounds(25, 333, 380, 43);
        toggle.FlatStyle = FlatStyle.Flat;
        toggle.FlatAppearance.BorderSize = 0;
        toggle.BackColor = Color.FromArgb(31, 100, 211);
        toggle.ForeColor = Color.White;
        toggle.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        toggle.TabIndex = 3;
        toggle.Click += delegate { if (running) StopMoving(); else StartMoving(); };
        Controls.Add(toggle);
        AcceptButton = toggle;

        status.SetBounds(25, 390, 380, 23);
        Controls.Add(status);
        lastMove.Text = "Move your mouse to stop. Click Start to resume.";
        lastMove.Font = new Font("Segoe UI", 9);
        lastMove.ForeColor = Color.FromArgb(85, 94, 108);
        lastMove.SetBounds(25, 423, 385, 23);
        Controls.Add(lastMove);

        intervalValue.Text = "30 seconds";
        speedValue.Text = "Level 5 / 10";
        timer.Interval = 16;
        timer.Tick += delegate { TickMovement(); };
        UpdateStatus();
    }

    internal void SetInterval(int value) { seconds.Value = value; }
    internal void SetSpeed(int value) { speed.Value = value; }
    internal void SetScrolling(bool enabled) { randomScroll.Checked = enabled; }

    internal void StartMoving()
    {
        if (running) return;
        if (!safety.Start())
        {
            status.Text = "Safety monitor unavailable. Try again.";
            return;
        }
        if (!NativeMethods.KeepAwake(true))
        {
            safety.Stop();
            status.Text = "Could not keep Windows awake. Try again.";
            return;
        }
        running = true;
        toggle.Text = "Stop";
        UpdateStatus();
        BeginMovement();
        timer.Start();
    }

    internal void StopMoving()
    {
        timer.Stop();
        moving = false;
        scrollPending = false;
        safety.Stop();
        if (running) NativeMethods.KeepAwake(false);
        running = false;
        toggle.Text = "Start";
        UpdateStatus();
    }

    private void BeginMovement()
    {
        moveStart = Cursor.Position;
        Rectangle area = Movement.GetArea(Screen.FromPoint(moveStart).WorkingArea);
        moveTarget = Movement.PickTarget(moveStart, area, random);
        moveLength = Math.Sqrt(Movement.DistanceSquared(moveStart, moveTarget));
        distanceTravelled = 0;
        lastFrame = clock.ElapsedMilliseconds;
        moving = true;
    }

    private void TickMovement()
    {
        if (!running) return;
        if (safety.MovementDetected)
        {
            StopMoving();
            status.Text = "Stopped - you moved the mouse.";
            return;
        }
        long now = clock.ElapsedMilliseconds;
        if (moving)
        {
            // Limit frame gaps to avoid sudden jumps if Windows is busy.
            distanceTravelled += PixelsPerSecond * Math.Min(50, now - lastFrame) / 1000.0;
            lastFrame = now;
            double progress = moveLength == 0 ? 1 : Math.Min(1, distanceTravelled / moveLength);
            Point point = new Point(
                (int)Math.Round(moveStart.X + (moveTarget.X - moveStart.X) * progress),
                (int)Math.Round(moveStart.Y + (moveTarget.Y - moveStart.Y) * progress));
            if (!NativeMethods.MoveMouse(point))
            {
                StopMoving();
                status.Text = "Movement blocked. Stop and try again.";
                return;
            }
            if (progress >= 1)
            {
                moving = false;
                MoveCount++;
                scrollPending = randomScroll.Checked;
                nextMove = now + IntervalMilliseconds;
            }
            return;
        }
        // Wait for another message-loop turn before scrolling so manual input can cancel it.
        if (scrollPending)
        {
            scrollPending = false;
            if (!randomScroll.Checked) return;
            int wheelDelta = random.Next(1, 4) * 120 * (random.Next(2) == 0 ? -1 : 1);
            if (!NativeMethods.ScrollMouse(wheelDelta))
            {
                StopMoving();
                status.Text = "Scrolling blocked. Stop and try again.";
                return;
            }
            ScrollCount++;
            return;
        }
        if (now >= nextMove) BeginMovement();
    }

    private void UpdateStatus()
    {
        status.Text = running
            ? "Running - move your mouse to stop."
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
            safety.Dispose();
            timer.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal sealed class MouseSafetyMonitor : IDisposable
{
    private IntPtr hook;
    private readonly NativeMethods.MouseHook callback;
    internal bool MovementDetected { get; private set; }

    internal MouseSafetyMonitor() { callback = OnMouseInput; }

    internal bool Start()
    {
        Stop();
        MovementDetected = false;
        hook = NativeMethods.SetWindowsHookEx(14, callback, NativeMethods.GetModuleHandle(null), 0);
        return hook != IntPtr.Zero;
    }

    internal void Stop()
    {
        if (hook == IntPtr.Zero) return;
        NativeMethods.UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }

    internal void ObserveMovement(uint flags, UIntPtr extraInfo)
    {
        // Ignore only our own injected input. Physical and other external moves stop the app.
        if ((flags & 1) == 0 || extraInfo != NativeMethods.InputMarker) MovementDetected = true;
    }

    private IntPtr OnMouseInput(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && message.ToInt64() == 0x0200) // WM_MOUSEMOVE
        {
            NativeMethods.MouseHookData input = (NativeMethods.MouseHookData)Marshal.PtrToStructure(data, typeof(NativeMethods.MouseHookData));
            // Keep the hook fast; the UI timer handles stopping and cleanup on its next tick.
            ObserveMovement(input.Flags, input.ExtraInfo);
        }
        return NativeMethods.CallNextHookEx(hook, code, message, data);
    }

    public void Dispose() { Stop(); }
}

internal static class Movement
{
    internal static Rectangle GetArea(Rectangle workingArea)
    {
        // Leave space around screen edges and keep clear of the taskbar.
        workingArea.Inflate(-Math.Min(16, workingArea.Width / 4), -Math.Min(16, workingArea.Height / 4));
        return workingArea;
    }

    internal static double DistanceSquared(Point a, Point b)
    {
        double dx = (double)a.X - b.X;
        double dy = (double)a.Y - b.Y;
        return dx * dx + dy * dy;
    }

    internal static double MinimumDistanceSquared(Rectangle area)
    {
        double width = area.Width - 1;
        double height = area.Height - 1;
        return 0.16 * (width * width + height * height);
    }

    internal static Point PickTarget(Point current, Rectangle area, Random random)
    {
        double minimum = MinimumDistanceSquared(area);
        for (int attempt = 0; attempt < 100; attempt++)
        {
            Point target = new Point(random.Next(area.Left, area.Right), random.Next(area.Top, area.Bottom));
            if (DistanceSquared(current, target) >= minimum) return target;
        }

        // Bound the search even if random samples repeatedly land too close.
        int farX = Math.Abs((double)current.X - area.Left) > Math.Abs((double)current.X - (area.Right - 1))
            ? area.Left : area.Right - 1;
        int farY = Math.Abs((double)current.Y - area.Top) > Math.Abs((double)current.Y - (area.Bottom - 1))
            ? area.Top : area.Bottom - 1;
        return new Point(farX, farY);
    }
}

internal static class NativeMethods
{
    internal static readonly UIntPtr InputMarker = new UIntPtr(0x4D4D4F56u);

    internal delegate IntPtr MouseHook(int code, IntPtr message, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    internal struct MouseHookData
    {
        internal Point Position;
        internal uint MouseData;
        internal uint Flags;
        internal uint Time;
        internal UIntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr SetWindowsHookEx(int id, MouseHook callback, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    internal static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
    internal static extern IntPtr GetModuleHandle(string moduleName);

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

    [DllImport("user32.dll")]
    internal static extern bool SetProcessDPIAware();

    internal static bool MoveMouse(Point target, bool ownInput = true)
    {
        Rectangle desktop = SystemInformation.VirtualScreen;
        Input input = new Input();
        // Aim at the center of the target pixel in the virtual desktop's 0..65535 range.
        // Absolute input also avoids Windows pointer acceleration changing the destination.
        input.Data.Mouse.X = (int)Math.Min(65535L, (((long)target.X - desktop.Left) * 65536L + 32768L) / desktop.Width);
        input.Data.Mouse.Y = (int)Math.Min(65535L, (((long)target.Y - desktop.Top) * 65536L + 32768L) / desktop.Height);
        input.Data.Mouse.Flags = 0xC001; // MOVE | ABSOLUTE | VIRTUALDESK.
        input.Data.Mouse.ExtraInfo = ownInput ? InputMarker : UIntPtr.Zero;
        return SendInput(1, new Input[] { input }, Marshal.SizeOf(typeof(Input))) == 1;
    }

    internal static bool KeepAwake(bool enabled)
    {
        // ES_CONTINUOUS, plus ES_SYSTEM_REQUIRED and ES_DISPLAY_REQUIRED while running.
        return SetThreadExecutionState(enabled ? 0x80000003u : 0x80000000u) != 0;
    }

    internal static bool ScrollMouse(int delta)
    {
        Input input = new Input();
        input.Data.Mouse.MouseData = unchecked((uint)delta);
        input.Data.Mouse.Flags = 0x0800; // MOUSEEVENTF_WHEEL; positive is up, negative is down.
        input.Data.Mouse.ExtraInfo = InputMarker;
        return SendInput(1, new Input[] { input }, Marshal.SizeOf(typeof(Input))) == 1;
    }
}

internal static class SmokeTest
{
    internal static int Run(string screenshotPath)
    {
        Point originalPosition = Cursor.Position;
        try
        {
            CheckRandomMovement();
            CheckSafetyClassification();
            Require(Marshal.SizeOf(typeof(NativeMethods.Input)) == (IntPtr.Size == 8 ? 40 : 28), "Windows INPUT layout");
            using (MoverForm form = new MoverForm())
            {
                form.Show();
                Application.DoEvents();
                Require(!form.IsRunning, "App starts stopped");
                form.SetInterval(300);
                Require(form.IntervalMilliseconds == 300000, "Maximum interval slider value");
                form.SetInterval(1);
                Require(form.IntervalMilliseconds == 1000, "Minimum interval slider value");
                form.SetSpeed(1);
                form.SetScrolling(false);
                Point beforeMove = Cursor.Position;
                Rectangle movementArea = Movement.GetArea(Screen.FromPoint(beforeMove).WorkingArea);
                form.StartMoving();
                Require(form.IsRunning && form.IsGliding, "Start begins a glide (" + form.StatusText + ")");
                PumpFor(200);
                double slowDistance = Math.Sqrt(Movement.DistanceSquared(beforeMove, Cursor.Position));
                Require(form.IsRunning && form.IsGliding && slowDistance >= 5 && slowDistance <= 70, "Slow speed glides without jumping");
                Point beforeSpeedChange = Cursor.Position;
                form.SetSpeed(10);
                PumpFor(200);
                double fastDistance = Math.Sqrt(Movement.DistanceSquared(beforeSpeedChange, Cursor.Position));
                Require(fastDistance > slowDistance * 2, "Speed slider makes actual movement faster");
                WaitUntil(delegate { return form.MoveCount >= 1; }, 8000, "First glide completes");
                Point afterMove = Cursor.Position;
                Require(movementArea.Contains(afterMove), "Pointer lands inside the screen");
                Require(Movement.DistanceSquared(beforeMove, afterMove) >= Movement.MinimumDistanceSquared(movementArea) - 4,
                    "Pointer actually moves a long distance");
                Require(form.IsRunning, "Own generated movements do not trigger safety stop");
                WaitUntil(delegate { return form.MoveCount >= 2; }, 10000, "Timer repeats movement");
                Require(form.ScrollCount == 0, "Scrolling can be disabled");
                form.SetScrolling(true);
                form.SetInterval(2);
                Require(form.IntervalMilliseconds == 2000, "Interval updates while running");
                form.WindowState = FormWindowState.Minimized;
                int beforeMinimize = form.MoveCount;
                WaitUntil(delegate { return form.MoveCount > beforeMinimize && form.ScrollCount > 0; }, 10000, "Movement and scrolling continue while minimized");
                Require(form.ScrollCount > 0, "Random scrolling runs with movement");
                form.WindowState = FormWindowState.Normal;
                form.StopMoving();
                int stoppedCount = form.MoveCount;
                int stoppedScrollCount = form.ScrollCount;
                PumpFor(2200);
                Require(!form.IsRunning && form.MoveCount == stoppedCount, "Stop cancels movement");
                Require(form.ScrollCount == stoppedScrollCount, "Stop cancels scrolling");
                form.SetSpeed(1);
                form.StartMoving();
                PumpFor(100);
                Require(form.IsGliding, "Slow glide is in progress before safety stop");
                int beforeSafetyMoveCount = form.MoveCount;
                int beforeSafetyScrollCount = form.ScrollCount;
                SendExternalMovement();
                WaitUntil(delegate { return !form.IsRunning; }, 500, "External mouse movement stops a glide");
                Point safetyStopPosition = Cursor.Position;
                PumpFor(2200);
                Require(Cursor.Position == safetyStopPosition && form.MoveCount == beforeSafetyMoveCount && form.ScrollCount == beforeSafetyScrollCount,
                    "Safety stop cancels both motion and scrolling without restarting");
                Require(form.StatusText.Contains("you moved"), "Safety stop explains why it stopped");
                form.SetSpeed(10);
                form.SetInterval(30);
                form.StartMoving();
                Require(form.IsRunning, "Explicit restart after safety stop");
                WaitUntil(delegate { return !form.IsGliding; }, 8000, "Restarted glide completes");
                PumpFor(100);
                Require(form.IsRunning, "App waits between moves");
                form.WindowState = FormWindowState.Minimized;
                SendExternalMovement();
                WaitUntil(delegate { return !form.IsRunning; }, 500, "Safety stop works between moves while minimized");
                form.WindowState = FormWindowState.Normal;
                form.StopMoving();
                form.SetInterval(30);
                form.SetSpeed(5);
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
            CheckScrollDelivery();
            Console.WriteLine("PASS: random destinations, screen bounds, smooth motion, actual speed change, time slider, safety input classification, live hook auto-stop during glide and minimized wait, no automatic restart, scroll toggle, vertical scrolling both ways, stop, restart, close.");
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

    private static void SendExternalMovement()
    {
        Point position = Cursor.Position;
        Rectangle area = Screen.FromPoint(position).Bounds;
        Point target = new Point(position.X + (position.X < area.Right - 20 ? 10 : -10), position.Y);
        // Untagged input exercises the real hook without requiring a person to move the mouse.
        Require(NativeMethods.MoveMouse(target, false), "Send external movement through Windows");
    }

    private static void CheckSafetyClassification()
    {
        using (MouseSafetyMonitor monitor = new MouseSafetyMonitor())
        {
            monitor.ObserveMovement(1, NativeMethods.InputMarker);
            Require(!monitor.MovementDetected, "Own injected input is ignored");
            monitor.ObserveMovement(0, UIntPtr.Zero);
            Require(monitor.MovementDetected, "Physical input is detected");
        }
        using (MouseSafetyMonitor monitor = new MouseSafetyMonitor())
        {
            monitor.ObserveMovement(1, UIntPtr.Zero);
            Require(monitor.MovementDetected, "Other injected movement is also detected");
        }
    }

    private static void WaitUntil(Func<bool> condition, int timeout, string name)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (!condition() && watch.ElapsedMilliseconds < timeout) PumpFor(10);
        Require(condition(), name);
    }

    private static void CheckScrollDelivery()
    {
        using (Form window = new Form())
        using (Panel page = new Panel())
        {
            window.Text = "Mouse Mover scroll check";
            window.ClientSize = new Size(500, 350);
            window.StartPosition = FormStartPosition.CenterScreen;
            page.Dock = DockStyle.Fill;
            page.AutoScroll = true;
            page.AutoScrollMinSize = new Size(0, 4000);
            window.Controls.Add(page);
            window.Show();
            window.Activate();
            page.Focus();
            page.AutoScrollPosition = new Point(0, 1000);
            Require(NativeMethods.MoveMouse(page.PointToScreen(new Point(200, 150))), "Move into scroll test page");
            PumpFor(150);
            int initial = page.VerticalScroll.Value;
            Require(NativeMethods.ScrollMouse(120), "Send upward scroll");
            PumpFor(150);
            int afterUp = page.VerticalScroll.Value;
            Require(afterUp < initial, "Page actually scrolls upward");
            Require(NativeMethods.ScrollMouse(-120), "Send downward scroll");
            PumpFor(150);
            Require(page.VerticalScroll.Value > afterUp, "Page actually scrolls downward");
            window.Close();
        }
    }

    private static void CheckRandomMovement()
    {
        Random random = new Random(12345);
        Rectangle[] screens = new Rectangle[]
        {
            new Rectangle(0, 0, 1920, 1040),
            new Rectangle(-1920, 0, 1920, 1080),
            new Rectangle(0, -2160, 3840, 2160),
            new Rectangle(0, 0, 768, 1024)
        };
        foreach (Rectangle screen in screens)
        {
            Rectangle area = Movement.GetArea(screen);
            Point position = new Point(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2);
            System.Collections.Generic.HashSet<Point> destinations = new System.Collections.Generic.HashSet<Point>();
            for (int i = 0; i < 1000; i++)
            {
                Point target = Movement.PickTarget(position, area, random);
                Require(area.Contains(target), "Random destination stays on screen");
                Require(Movement.DistanceSquared(position, target) >= Movement.MinimumDistanceSquared(area), "Random destination is far away");
                destinations.Add(target);
                position = target;
            }
            Require(destinations.Count > 900, "Random destinations vary");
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
