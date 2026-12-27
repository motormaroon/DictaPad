using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// The floating keypad. It never takes the focus (WS_EX_NOACTIVATE, and MA_NOACTIVATE on clicks),
// so every key lands in the window you were typing in. Everything is drawn here, not built from
// controls: a WinForms Button would grab the focus when clicked.
internal sealed class Keypad : Form
{
    internal static readonly int[] KeyHeights = { 32, 44, 56 };   // logical pixels, per size
    internal static readonly string[] SizeNames = { "Small", "Medium", "Large" };

    internal event EventHandler Used;           // pointer activity, for "tuck away when unused"
    internal event EventHandler Blocked;        // keys can't reach an administrator window
    internal event EventHandler HideRequested;  // the × button
    internal event EventHandler PlaceChanged;   // moved, collapsed, expanded, fold-out opened or closed

    private sealed class Cell
    {
        internal KeyDef Key;
        internal Rectangle Bounds;
    }

    private enum StripButton { None, Size, Layout, Collapse, Close }

    private Theme theme = Theme.Dark;
    private int sizeIndex = 1;
    private KeyLayout layout = KeyLayout.TwoRows;
    private bool foldOpen, collapsed, anchorRight;
    private Point expandedLocation;
    private int dpi = 96;

    // Layout, in this monitor's pixels.
    private int unit, pad, gap, stripHeight, radius;
    private Size expandedSize, collapsedSize;
    private readonly List<Cell> cells = new List<Cell>();
    private Rectangle gripRect, sizeRect, layoutRect, collapseRect, closeRect;
    private Font wordFont, bigFont, punctuationFont, tallPunctuationFont;

    // Pointer state.
    private Cell hover, pressed;
    private bool pressedInside;
    private StripButton stripHover, stripPressed;
    private bool dragging, dragMoved;
    private Point dragStartCursor, dragStartLocation;
    private DateTime lastUsed = DateTime.MinValue;
    private readonly AwakeMode awake = new AwakeMode();
    private readonly Timer powerTimer = new Timer { Interval = 2000 };
    private readonly Timer repeatTimer = new Timer();
    private readonly ScreenshotHelper screenshot;

    internal bool HideForScreenshots = true;

    internal Keypad(AppSettings settings)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Text = DictaPad.Name;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

        sizeIndex = settings.Size;
        layout = KeyLayout.All[settings.Layout];
        foldOpen = settings.FoldOpen;
        HideForScreenshots = settings.HideForScreenshots;
        powerTimer.Tick += delegate { UpdateAwake(awake.Enabled); };
        repeatTimer.Tick += OnRepeat;
        screenshot = new ScreenshotHelper(this);

        CreateHandle();
        dpi = Native.WindowDpi(Handle);
        Relayout(false);
        expandedLocation = settings.HasPosition ? new Point(settings.X, settings.Y) : DefaultLocation();
        ApplyBounds();
    }

    internal bool IsCollapsed { get { return collapsed; } }
    internal bool FoldOpen { get { return foldOpen; } }
    internal int LayoutIndex { get { return Array.IndexOf(KeyLayout.All, layout); } }
    internal int SizeIndex { get { return sizeIndex; } }
    internal Point ExpandedLocation { get { return expandedLocation; } }

    // ---- Window behaviour ----

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams p = base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW (no Alt+Tab entry)
            return p;
        }
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_MOUSEACTIVATE = 0x0021, MA_NOACTIVATE = 3, WM_DPICHANGED = 0x02E0;
        const int WM_POWERBROADCAST = 0x0218;
        if (m.Msg == WM_POWERBROADCAST && awake != null && awake.Enabled)
            UpdateAwake(true);
        if (m.Msg == WM_MOUSEACTIVATE)
        {
            m.Result = new IntPtr(MA_NOACTIVATE);
            return;
        }
        if (m.Msg == WM_DPICHANGED)
        {
            // Moved onto a monitor with different scaling: redo the layout at the new size,
            // keeping the top-left corner where Windows suggests.
            dpi = (int)((m.WParam.ToInt64() >> 16) & 0xFFFF);
            var suggested = (NativeRect)System.Runtime.InteropServices.Marshal.PtrToStructure(m.LParam, typeof(NativeRect));
            Location = new Point(suggested.Left, suggested.Top);
            RememberExpandedLocation();
            Relayout(false);
            if (dragging)
                Size = collapsed ? collapsedSize : expandedSize; // no keeping on screen mid-drag
            else
                ApplyBounds();
            return;
        }
        base.WndProc(ref m);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible)
            LetGo();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            LetGo();
            powerTimer.Dispose();
            if (awake.Active) awake.Refresh(false);
            repeatTimer.Dispose();
            screenshot.Dispose();
            DisposeFonts();
        }
        base.Dispose(disposing);
    }

    // Releases anything held and forgets the pointer state. Safe to call any time.
    internal void LetGo()
    {
        repeatTimer.Stop();
        KeySender.ReleaseAll();
        pressed = null;
        stripPressed = StripButton.None;
        if (dragging)
        {
            dragging = false;
            if (dragMoved)
                FinishMove();
        }
        Invalidate();
    }

    // ---- Showing, hiding, collapsing ----

    internal void ShowExpanded()
    {
        collapsed = false;
        ApplyBounds();
        ShowOnTop();
    }

    internal void ShowCollapsed()
    {
        Collapse(false);
        ShowOnTop();
    }

    private void ShowOnTop()
    {
        if (!Visible)
            Show();
        int now = Native.WindowDpi(Handle);
        if (now != dpi)
        {
            dpi = now;
            Relayout(true);
        }
        TopMost = false; // re-asserting TopMost puts it back above windows that were made topmost later
        TopMost = true;
    }

    // For screenshots: hidden without changing anything else, then back as it was.
    internal void HideForCapture()
    {
        Hide();
    }

    internal void ShowAfterCapture()
    {
        ShowOnTop();
    }

    internal void Collapse(bool raise)
    {
        if (collapsed)
            return;
        Rectangle area = Screen.FromRectangle(new Rectangle(expandedLocation, expandedSize)).WorkingArea;
        anchorRight = expandedLocation.X + expandedSize.Width / 2 > area.Left + area.Width / 2;
        collapsed = true;
        hover = null;
        ApplyBounds();
        if (raise)
            Raise(PlaceChanged);
    }

    internal void Expand()
    {
        if (!collapsed)
            return;
        collapsed = false;
        ApplyBounds();
        Raise(PlaceChanged);
    }

    internal void SetTheme(Theme value)
    {
        theme = value;
        Invalidate();
    }

    internal void SetSize(int index)
    {
        sizeIndex = Math.Max(0, Math.Min(KeyHeights.Length - 1, index));
        Relayout(true);
    }

    // ---- Layout ----

    private int Scale(double logical)
    {
        return (int)Math.Round(logical * dpi / 96.0);
    }

    private void Relayout(bool apply)
    {
        int keyHeight = KeyHeights[sizeIndex];
        unit = Scale(keyHeight / 2.0);
        pad = Scale(6);
        gap = Math.Max(1, Scale(4));
        radius = Scale(7);
        // The strip's buttons are real targets: at least 26 pixels tall at 100% scaling, growing with the keys.
        stripHeight = Scale(Math.Max(26, keyHeight * 0.62));

        int rows = layout.MainRows + (foldOpen ? 1 : 0);
        expandedSize = new Size(2 * pad + layout.Columns * unit, 2 * pad + stripHeight + rows * 2 * unit);
        collapsedSize = new Size(Scale(keyHeight), Scale(keyHeight));

        cells.Clear();
        foreach (KeyDef key in layout.VisibleKeys(foldOpen))
            cells.Add(MakeCell(key, key.Row));

        int button = (int)(stripHeight * 1.3), spacing = Math.Max(1, Scale(2));
        closeRect = new Rectangle(expandedSize.Width - pad - button, pad, button, stripHeight - gap);
        collapseRect = new Rectangle(closeRect.Left - spacing - button, pad, button, closeRect.Height);
        layoutRect = new Rectangle(collapseRect.Left - spacing - button, pad, button, closeRect.Height);
        int wide = (int)(stripHeight * 1.7); // three squares side by side need more room
        sizeRect = new Rectangle(layoutRect.Left - spacing - wide, pad, wide, closeRect.Height);
        gripRect = new Rectangle(pad, pad, button, closeRect.Height);

        DisposeFonts();
        wordFont = new Font("Segoe UI Semibold", Scale(keyHeight * 0.30), FontStyle.Regular, GraphicsUnit.Pixel);
        bigFont = new Font("Segoe UI Semibold", Scale(keyHeight * 0.46), FontStyle.Regular, GraphicsUnit.Pixel);
        punctuationFont = new Font("Segoe UI", Scale(keyHeight * 0.66), FontStyle.Bold, GraphicsUnit.Pixel);
        tallPunctuationFont = new Font("Segoe UI", Scale(keyHeight * 0.5), FontStyle.Bold, GraphicsUnit.Pixel);

        hover = null;
        if (apply)
            ApplyBounds();
        Invalidate();
    }

    private Cell MakeCell(KeyDef key, int row)
    {
        int x = pad + key.Column * unit;
        int y = pad + stripHeight + row * 2 * unit;
        return new Cell
        {
            Key = key,
            Bounds = new Rectangle(x + gap / 2, y + gap / 2, key.ColumnSpan * unit - gap, key.RowSpan * 2 * unit - gap)
        };
    }

    private void DisposeFonts()
    {
        if (wordFont != null) wordFont.Dispose();
        if (bigFont != null) bigFont.Dispose();
        if (punctuationFont != null) punctuationFont.Dispose();
        if (tallPunctuationFont != null) tallPunctuationFont.Dispose();
        wordFont = bigFont = punctuationFont = tallPunctuationFont = null;
    }

    private Point DefaultLocation()
    {
        Rectangle area = Screen.PrimaryScreen.WorkingArea;
        int margin = Scale(24);
        return new Point(area.Right - expandedSize.Width - margin, area.Bottom - expandedSize.Height - margin);
    }

    // Keeps the full keypad inside the working area of the screen it is mostly on (so opening the
    // fold-out row near the bottom of the screen moves it up), then sizes and places the window.
    private void ApplyBounds()
    {
        var full = new Rectangle(expandedLocation, expandedSize);
        Rectangle area = Screen.FromRectangle(full).WorkingArea;
        if (!area.IntersectsWith(full) && Screen.AllScreens.Length > 0)
            area = Screen.PrimaryScreen.WorkingArea;
        int x = Math.Max(area.Left, Math.Min(full.X, area.Right - full.Width));
        int y = Math.Max(area.Top, Math.Min(full.Y, area.Bottom - full.Height));
        expandedLocation = new Point(x, y);

        if (collapsed)
        {
            int left = anchorRight ? expandedLocation.X + expandedSize.Width - collapsedSize.Width : expandedLocation.X;
            Bounds = new Rectangle(new Point(left, expandedLocation.Y), collapsedSize);
        }
        else
        {
            Bounds = new Rectangle(expandedLocation, expandedSize);
        }
        Invalidate();
    }

    // Works out the full keypad's position from where the window is now (expanded or collapsed).
    private void RememberExpandedLocation()
    {
        if (collapsed && anchorRight)
            expandedLocation = new Point(Left + collapsedSize.Width - expandedSize.Width, Top);
        else
            expandedLocation = Location;
    }

    internal void KeepOnScreen()
    {
        ApplyBounds();
    }

    // ---- Painting ----

    protected override void OnPaint(PaintEventArgs e)
    {
        PaintKeypad(e.Graphics);
    }

    // Also used for the README screenshots.
    internal void PaintKeypad(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(theme.Back);

        if (collapsed)
        {
            int inset = Scale(3);
            using (Bitmap icon = IconArt.Draw(collapsedSize.Width - 2 * inset))
                g.DrawImage(icon, inset, inset);
            DrawOutline(g, new Rectangle(Point.Empty, collapsedSize));
            return;
        }

        PaintStrip(g);
        foreach (Cell cell in cells)
            PaintKey(g, cell);
        DrawOutline(g, new Rectangle(Point.Empty, expandedSize));
    }

    private void DrawOutline(Graphics g, Rectangle r)
    {
        g.SmoothingMode = SmoothingMode.None;
        using (var pen = new Pen(theme.Line))
            g.DrawRectangle(pen, 0, 0, r.Width - 1, r.Height - 1);
        g.SmoothingMode = SmoothingMode.AntiAlias;
    }

    private void PaintStrip(Graphics g)
    {
        // Grip: two rows of three dots.
        using (var brush = new SolidBrush(theme.StripText))
        {
            float dot = Math.Max(2f, gripRect.Height * 0.13f);
            float step = dot * 2f;
            float left = gripRect.Left + (gripRect.Width - 3 * step + dot) / 2f;
            float top = gripRect.Top + (gripRect.Height - step - dot) / 2f;
            for (int row = 0; row < 2; row++)
                for (int column = 0; column < 3; column++)
                    g.FillEllipse(brush, left + column * step, top + row * step, dot, dot);
        }

        PaintStripButton(g, sizeRect, StripButton.Size);
        PaintStripButton(g, layoutRect, StripButton.Layout);
        PaintStripButton(g, collapseRect, StripButton.Collapse);
        PaintStripButton(g, closeRect, StripButton.Close);
    }

    // Which side the keypad would collapse towards: the nearer side of the screen.
    private bool CollapsesRight()
    {
        Rectangle area = Screen.FromRectangle(new Rectangle(expandedLocation, expandedSize)).WorkingArea;
        return expandedLocation.X + expandedSize.Width / 2 > area.Left + area.Width / 2;
    }

    // Drawn as shapes rather than font glyphs, so they look the same at every size.
    private void PaintStripButton(Graphics g, Rectangle r, StripButton which)
    {
        Color fore = theme.StripText;
        if (stripPressed == which || stripHover == which)
        {
            Color back = stripPressed == which ? theme.Pressed : theme.Hover;
            fore = stripPressed == which ? theme.PressedText : theme.HoverText;
            using (var brush = new SolidBrush(back))
                FillRounded(g, brush, r, radius);
        }
        float cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f;
        float half = r.Height * 0.21f;
        if (which == StripButton.Size)
        {
            // Small, medium and large squares standing on one line; the current size is filled.
            float unitSide = r.Height * 0.21f, line = Math.Max(1f, r.Height / 16f), gapX = unitSide * 0.55f;
            float[] sides = { unitSide * 1.1f, unitSide * 1.7f, unitSide * 2.4f };
            float width = sides[0] + sides[1] + sides[2] + 2 * gapX;
            float x = cx - width / 2f, bottom = cy + sides[2] / 2f;
            using (var brush = new SolidBrush(fore))
            using (var pen = new Pen(fore, line))
                for (int i = 0; i < sides.Length; i++)
                {
                    var square = new RectangleF(x, bottom - sides[i], sides[i], sides[i]);
                    if (i == sizeIndex)
                        g.FillRectangle(brush, square);
                    else
                        g.DrawRectangle(pen, square.X + line / 2f, square.Y + line / 2f, square.Width - line, square.Height - line);
                    x += sides[i] + gapX;
                }
        }
        else if (which == StripButton.Layout)
        {
            // The layout it switches to, as a little grid of keys: three rows by two (taller and
            // narrower), or two rows by three (wider and lower).
            bool toThree = layout == KeyLayout.TwoRows;
            int rows = toThree ? 3 : 2, columns = toThree ? 2 : 3;
            float cell = r.Height * 0.19f, step = cell * 1.4f;
            float left = cx - (columns * step - (step - cell)) / 2f, top = cy - (rows * step - (step - cell)) / 2f;
            using (var brush = new SolidBrush(fore))
                for (int row = 0; row < rows; row++)
                    for (int column = 0; column < columns; column++)
                        g.FillRectangle(brush, left + column * step, top + row * step, cell, cell);
        }
        else if (which == StripButton.Close)
        {
            using (var pen = new Pen(fore, Math.Max(1.5f, r.Height / 11f)))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx - half, cy - half, cx + half, cy + half);
                g.DrawLine(pen, cx - half, cy + half, cx + half, cy - half);
            }
        }
        else
        {
            // A triangle pointing to the side the keypad collapses towards.
            float direction = CollapsesRight() ? 1 : -1;
            using (var brush = new SolidBrush(fore))
                g.FillPolygon(brush, new[]
                {
                    new PointF(cx + direction * half, cy),
                    new PointF(cx - direction * half * 0.7f, cy - half),
                    new PointF(cx - direction * half * 0.7f, cy + half),
                });
        }
    }

    private void PaintKey(Graphics g, Cell cell)
    {
        KeyDef key = cell.Key;
        bool held = key.IsMic && KeySender.IsHolding;
        bool accent = (key.Kind == KeyKind.Awake && awake.Active) || (key.Kind == KeyKind.Fold && foldOpen);
        bool accentFace = key.IsMic && !theme.IsHighContrast;
        bool down = pressed == cell && (pressedInside || key.Kind == KeyKind.Repeat);

        Color back, fore;
        if (held) { back = theme.Pressed; fore = theme.PressedText; }
        else if (accent) { back = theme.Accent; fore = theme.AccentText; }
        else if (down) { back = theme.Pressed; fore = theme.PressedText; }
        else if (hover == cell) { back = theme.Hover; fore = theme.HoverText; }
        else if (accentFace) { back = theme.Accent; fore = theme.AccentText; }
        else
        {
            back = theme.Key;
            fore = key.HasAccentLabel && !theme.IsHighContrast
                ? theme.Link
                : theme.Text;
        }

        using (var brush = new SolidBrush(back))
            FillRounded(g, brush, cell.Bounds, radius);
        if (!held && !accent && !down && !accentFace)
            using (var pen = new Pen(theme.Line))
                DrawRounded(g, pen, cell.Bounds, radius);

        if (key.IsMic)
            DrawMic(g, cell.Bounds, fore);
        else if (key.Kind == KeyKind.Awake)
        {
            Rectangle line = cell.Bounds;
            line.Height /= 2;
            line.Y += line.Height / 10;
            DrawLabel(g, key.Label, wordFont, line, fore);
            line.Y += line.Height - 2 * (line.Height / 10);
            string status = awake.Failed ? "Error" : awake.Active ? "AC on" : awake.Enabled ? "No AC" : "AC off";
            DrawLabel(g, status, wordFont, line, fore);
        }
        else if (key.IsPunctuation)
            DrawPunctuation(g, key.Label, key.IsTallPunctuation ? tallPunctuationFont : punctuationFont, cell.Bounds, fore);
        else
            DrawLabel(g, key.Label, key.BigLabel ? bigFont : wordFont, cell.Bounds, fore, key.HasAccentLabel);
    }

    // Centre the ink itself, so quotes and commas sit on the same visual axis.
    private static void DrawPunctuation(Graphics g, string label, Font font, Rectangle r, Color colour)
    {
        using (var path = new GraphicsPath())
        using (var transform = new Matrix())
        using (var brush = new SolidBrush(colour))
        using (var format = StringFormat.GenericTypographic)
        {
            path.AddString(label, font.FontFamily, (int)font.Style, font.Size, Point.Empty, format);
            RectangleF ink = path.GetBounds();
            transform.Translate(r.Left + (r.Width - ink.Width) / 2f - ink.Left,
                                r.Top + (r.Height - ink.Height) / 2f - ink.Top);
            path.Transform(transform);
            g.FillPath(brush, path);
        }
    }

    private const TextFormatFlags LabelFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

    // A label is words and symbols separated by spaces, centred as a line. ⏎ and ⇧ are drawn as
    // shapes, because Windows' fonts turn them into coloured emoji; everything else is text.
    private void DrawLabel(Graphics g, string label, Font font, Rectangle r, Color colour, bool fillArrows = false)
    {
        string[] parts = label == " " ? new[] { label } : label.Split(' ');
        float em = font.Size; // pixels
        float space = em * 0.3f;
        var widths = new float[parts.Length];
        float total = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            float glyph = GlyphWidth(parts[i], em);
            widths[i] = glyph > 0 ? glyph : TextRenderer.MeasureText(g, parts[i], font, Size.Empty, LabelFlags).Width;
            total += widths[i] + (i > 0 ? space : 0);
        }

        float x = r.Left + (r.Width - total) / 2f;
        float cy = r.Top + r.Height / 2f;
        for (int i = 0; i < parts.Length; i++)
        {
            var box = new RectangleF(x, cy - em / 2f, widths[i], em);
            if (parts[i] == "⌫")
                DrawBackspace(g, box, colour, em);
            else if (parts[i] == "⋯")
            {
                using (var brush = new SolidBrush(colour))
                    for (int j = 0; j < 3; j++)
                        g.FillEllipse(brush, x + j * em * 0.32f, cy - em * 0.08f, em * 0.16f, em * 0.16f);
            }
            else if (parts[i] == "⏎")
                DrawEnter(g, box, colour, em, fillArrows);
            else if (parts[i] == "⇧")
                DrawShift(g, box, colour, em);
            else if (parts[i] == "↶" || parts[i] == "↷")
                DrawTurn(g, box, colour, em, parts[i] == "↷");
            else if (parts[i] == "␣")
                DrawSpaceBar(g, box, colour, em);
            else if (parts[i] == "⎙")
                DrawCamera(g, box, colour, em);
            else if (parts[i] == "⊖" || parts[i] == "⊕")
                DrawMagnifier(g, box, colour, em, parts[i] == "⊕");
            else
                TextRenderer.DrawText(g, parts[i], font, new Rectangle((int)Math.Round(x), r.Top, (int)Math.Ceiling(widths[i]) + 1, r.Height), colour,
                    LabelFlags | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            x += widths[i] + space;
        }
    }

    // The width of a glyph drawn as a shape, or 0 for text.
    private static float GlyphWidth(string part, float em)
    {
        switch (part)
        {
            case "⌫": return em * 1.08f;
            case "⋯": return em * 0.8f;
            case "⏎": return em * 0.85f;
            case "⇧": return em * 0.7f;
            case "↶":
            case "↷": return em * 0.95f;
            case "␣": return em * 1.5f;
            case "⎙": return em * 1.2f;
            case "⊖":
            case "⊕": return em * 0.95f;
            default: return 0;
        }
    }

    private static void DrawBackspace(Graphics g, RectangleF box, Color colour, float em)
    {
        float x = box.Left, y = box.Top + em / 2, h = em * 0.32f;
        using (var pen = new Pen(colour, Math.Max(1.4f, em * 0.085f)))
        {
            pen.LineJoin = LineJoin.Round;
            pen.StartCap = pen.EndCap = LineCap.Round;
            g.DrawPolygon(pen, new[] { new PointF(x, y), new PointF(x + h, y - h),
                new PointF(box.Right, y - h), new PointF(box.Right, y + h), new PointF(x + h, y + h) });
            float cx = (x + h + box.Right) / 2, d = h * 0.38f;
            g.DrawLine(pen, cx - d, y - d, cx + d, y + d);
            g.DrawLine(pen, cx - d, y + d, cx + d, y - d);
        }
    }

    // ␣: the bracket of a space bar.
    private static void DrawSpaceBar(Graphics g, RectangleF box, Color colour, float em)
    {
        using (var pen = new Pen(colour, Math.Max(1.4f, em * 0.1f)))
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            float left = box.Left + em * 0.05f, right = box.Right - em * 0.05f;
            float top = box.Top + em * 0.45f, bottom = box.Top + em * 0.78f;
            g.DrawLines(pen, new[] { new PointF(left, top), new PointF(left, bottom), new PointF(right, bottom), new PointF(right, top) });
        }
    }

    // ⎙ (Print Screen): a camera.
    private void DrawCamera(Graphics g, RectangleF box, Color colour, float em)
    {
        using (var pen = new Pen(colour, Math.Max(1.4f, em * 0.09f)))
        {
            pen.LineJoin = LineJoin.Round;
            var body = new RectangleF(box.Left + em * 0.05f, box.Top + em * 0.28f, box.Width - em * 0.1f, em * 0.62f);
            using (GraphicsPath path = Rounded(body, em * 0.12f))
                g.DrawPath(pen, path);
            // The viewfinder bump on top.
            float bumpW = body.Width * 0.36f, bumpLeft = body.Left + body.Width * 0.18f;
            g.DrawLines(pen, new[]
            {
                new PointF(bumpLeft, body.Top), new PointF(bumpLeft + bumpW * 0.18f, body.Top - em * 0.14f),
                new PointF(bumpLeft + bumpW * 0.82f, body.Top - em * 0.14f), new PointF(bumpLeft + bumpW, body.Top),
            });
            float lens = em * 0.34f;
            g.DrawEllipse(pen, body.Left + body.Width / 2f - lens / 2f, body.Top + body.Height / 2f - lens / 2f, lens, lens);
        }
    }

    // ⊖ / ⊕ (zoom out / in): a magnifying glass with − or + inside.
    private static void DrawMagnifier(Graphics g, RectangleF box, Color colour, float em, bool plus)
    {
        using (var pen = new Pen(colour, Math.Max(1.4f, em * 0.09f)))
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            float d = em * 0.66f;
            float left = box.Left + em * 0.04f, top = box.Top + em * 0.08f;
            g.DrawEllipse(pen, left, top, d, d);
            float cx = left + d / 2f, cy = top + d / 2f, arm = d * 0.24f;
            g.DrawLine(pen, cx - arm, cy, cx + arm, cy);
            if (plus)
                g.DrawLine(pen, cx, cy - arm, cx, cy + arm);
            using (var handle = new Pen(colour, Math.Max(2f, em * 0.14f)))
            {
                handle.StartCap = handle.EndCap = LineCap.Round;
                float start = d * 0.5f * 0.7071f;
                g.DrawLine(handle, cx + start + em * 0.04f, cy + start + em * 0.04f, box.Right - em * 0.06f, box.Top + em * 0.94f);
            }
        }
    }

    // ↵: down from the top right, then left, ending in an arrowhead.
    private static void DrawEnter(Graphics g, RectangleF box, Color colour, float em, bool fillArrow)
    {
        using (var pen = new Pen(colour, Math.Max(1.4f, em * 0.09f)))
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            float right = box.Right - em * 0.08f, left = box.Left + em * 0.08f;
            float top = box.Top + em * 0.22f, mid = box.Top + em * 0.66f, head = em * 0.2f;
            var arrow = new[] { new PointF(left + head, mid - head), new PointF(left, mid), new PointF(left + head, mid + head) };
            g.DrawLines(pen, new[] { new PointF(right, top), new PointF(right, mid), new PointF(fillArrow ? left + head : left, mid) });
            if (fillArrow)
                using (var brush = new SolidBrush(colour))
                    g.FillPolygon(brush, arrow);
            else
                g.DrawLines(pen, arrow);
        }
    }

    // ↶ (undo) and ↷ (redo): an arc over the top, ending in an arrowhead pointing down.
    private static void DrawTurn(Graphics g, RectangleF box, Color colour, float em, bool redo)
    {
        using (var pen = new Pen(colour, Math.Max(1.4f, em * 0.1f)))
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            var arc = new RectangleF(box.Left + em * 0.15f, box.Top + em * 0.25f, box.Width - em * 0.3f, em * 0.7f);
            g.DrawArc(pen, arc, 180, 180);
            float end = redo ? arc.Right : arc.Left;
            float mid = arc.Top + arc.Height / 2f, head = em * 0.2f;
            float tip = mid + em * 0.1f;
            g.DrawLines(pen, new[] { new PointF(end - head, tip - head), new PointF(end, tip), new PointF(end + head, tip - head) });
        }
    }

    // ⇧: a solid arrow pointing up.
    private static void DrawShift(Graphics g, RectangleF box, Color colour, float em)
    {
        float cx = box.Left + box.Width / 2f;
        float top = box.Top + em * 0.15f, mid = box.Top + em * 0.52f, bottom = box.Top + em * 0.85f;
        float half = box.Width / 2f - em * 0.04f, stem = em * 0.13f;
        using (var brush = new SolidBrush(colour))
        {
            g.FillPolygon(brush, new[]
            {
                new PointF(cx, top), new PointF(cx + half, mid), new PointF(cx + stem, mid), new PointF(cx + stem, bottom),
                new PointF(cx - stem, bottom), new PointF(cx - stem, mid), new PointF(cx - half, mid),
            });
        }
    }

    // A microphone: rounded capsule, a cradle arc under it, a stem and a foot.
    private void DrawMic(Graphics g, Rectangle r, Color colour)
    {
        float size = Math.Min(r.Width, r.Height) * 0.5f;
        float cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f - size * 0.08f;
        float bodyW = size * 0.36f, bodyH = size * 0.62f;
        var body = new RectangleF(cx - bodyW / 2, cy - size * 0.5f, bodyW, bodyH);
        using (var brush = new SolidBrush(colour))
        using (var path = Rounded(body, bodyW / 2))
            g.FillPath(brush, path);
        using (var pen = new Pen(colour, Math.Max(1.5f, size * 0.08f)))
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            float cradleW = size * 0.66f;
            g.DrawArc(pen, cx - cradleW / 2, body.Top + bodyH * 0.25f, cradleW, bodyH * 0.95f, 0, 180);
            float stemTop = body.Top + bodyH * 0.25f + bodyH * 0.95f;
            float footY = stemTop + size * 0.2f;
            g.DrawLine(pen, cx, stemTop, cx, footY);
            g.DrawLine(pen, cx - size * 0.22f, footY, cx + size * 0.22f, footY);
        }
    }

    private static GraphicsPath Rounded(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void FillRounded(Graphics g, Brush brush, Rectangle r, int radius)
    {
        using (GraphicsPath path = Rounded(r, radius))
            g.FillPath(brush, path);
    }

    private static void DrawRounded(Graphics g, Pen pen, Rectangle r, int radius)
    {
        using (GraphicsPath path = Rounded(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), radius))
            g.DrawPath(pen, path);
    }

    // ---- Pointer ----

    private Cell CellAt(Point p)
    {
        if (collapsed)
            return null;
        foreach (Cell cell in cells)
            if (cell.Bounds.Contains(p))
                return cell;
        return null;
    }

    private StripButton StripAt(Point p)
    {
        if (collapsed)
            return StripButton.None;
        if (closeRect.Contains(p)) return StripButton.Close;
        if (layoutRect.Contains(p)) return StripButton.Layout;
        if (sizeRect.Contains(p)) return StripButton.Size;
        if (collapseRect.Contains(p)) return StripButton.Collapse;
        return StripButton.None;
    }

    private bool InStrip(Point p)
    {
        return !collapsed && p.Y < pad + stripHeight;
    }

    private void NoteUse()
    {
        DateTime now = DateTime.UtcNow;
        if ((now - lastUsed).TotalSeconds < 1)
            return;
        lastUsed = now;
        Raise(Used);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        NoteUse();

        if (dragging)
        {
            Point cursor = Cursor.Position;
            int dx = cursor.X - dragStartCursor.X, dy = cursor.Y - dragStartCursor.Y;
            Size threshold = SystemInformation.DragSize;
            if (!dragMoved && (Math.Abs(dx) > threshold.Width / 2 || Math.Abs(dy) > threshold.Height / 2))
                dragMoved = true;
            if (dragMoved)
                Location = new Point(dragStartLocation.X + dx, dragStartLocation.Y + dy);
            return;
        }

        Cell newHover = CellAt(e.Location);
        StripButton newStrip = StripAt(e.Location);
        bool inside = pressed != null && pressed.Bounds.Contains(e.Location);
        if (newHover != hover || newStrip != stripHover || inside != pressedInside)
        {
            hover = newHover;
            stripHover = newStrip;
            pressedInside = inside;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (hover != null || stripHover != StripButton.None)
        {
            hover = null;
            stripHover = StripButton.None;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;
        NoteUse();

        StripButton strip = StripAt(e.Location);
        if (strip != StripButton.None)
        {
            stripPressed = strip;
            Capture = true;
            Invalidate();
            return;
        }
        if (collapsed || InStrip(e.Location))
        {
            dragging = true;
            dragMoved = false;
            dragStartCursor = Cursor.Position;
            dragStartLocation = Location;
            Capture = true;
            return;
        }

        Cell cell = CellAt(e.Location);
        if (cell == null)
            return;
        pressed = cell;
        pressedInside = true;
        Capture = true;

        if (cell.Key.Kind == KeyKind.Hold)
        {
            if (!CanReach() || !KeySender.Press(cell.Key.Mods, cell.Key.Vk))
                pressed = null;
        }
        else if (cell.Key.Kind == KeyKind.Repeat)
        {
            if (Fire(cell.Key))
            {
                // Windows' own keyboard repeat settings: delay 0-3 = 250-1000 ms, speed 0-31 = about 2.5-30 per second.
                repeatTimer.Interval = (SystemInformation.KeyboardDelay + 1) * 250;
                repeatTimer.Start();
            }
            else
            {
                pressed = null;
            }
        }
        Invalidate();
    }

    private void OnRepeat(object sender, EventArgs e)
    {
        repeatTimer.Interval = (int)Math.Round(1000.0 / (2.5 + SystemInformation.KeyboardSpeed * 27.5 / 31.0));
        if (pressed == null || pressed.Key.Kind != KeyKind.Repeat)
        {
            repeatTimer.Stop();
            return;
        }
        if (pressedInside && !Fire(pressed.Key))
            repeatTimer.Stop();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left)
            return;

        if (dragging)
        {
            dragging = false;
            if (dragMoved)
                FinishMove();
            else if (collapsed)
                Expand();
            Capture = false;
            return;
        }

        if (stripPressed != StripButton.None)
        {
            StripButton which = stripPressed;
            stripPressed = StripButton.None;
            Capture = false;
            if (StripAt(e.Location) == which)
            {
                if (which == StripButton.Size)
                    CycleSize();
                else if (which == StripButton.Layout)
                    SwitchLayout();
                else if (which == StripButton.Collapse)
                    Collapse(true);
                else
                    Raise(HideRequested);
            }
            Invalidate();
            return;
        }

        Cell cell = pressed;
        pressed = null;
        repeatTimer.Stop();
        Capture = false;
        if (cell != null)
        {
            if (cell.Key.Kind == KeyKind.Hold)
                KeySender.ReleaseAll();
            else if (cell.Key.Kind != KeyKind.Repeat && cell.Bounds.Contains(e.Location))
                Fire(cell.Key);
        }
        Invalidate();
    }

    // Losing the mouse capture without a mouse-up (Alt+Tab, a dialog, locking the PC) must still let go.
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && (pressed != null || dragging || stripPressed != StripButton.None))
            LetGo();
    }

    // Two rows ⇄ three rows. The right edge stays put, so the button stays under the pointer.
    private void SwitchLayout()
    {
        int right = expandedLocation.X + expandedSize.Width;
        layout = layout == KeyLayout.TwoRows ? KeyLayout.ThreeRows : KeyLayout.TwoRows;
        Relayout(false);
        expandedLocation = new Point(right - expandedSize.Width, expandedLocation.Y);
        ApplyBounds();
        Raise(PlaceChanged);
    }

    // Small → Medium → Large → Small. The top-right corner stays put, so the button stays near the pointer.
    private void CycleSize()
    {
        int right = expandedLocation.X + expandedSize.Width;
        sizeIndex = (sizeIndex + 1) % KeyHeights.Length;
        Relayout(false);
        expandedLocation = new Point(right - expandedSize.Width, expandedLocation.Y);
        ApplyBounds();
        Raise(PlaceChanged);
    }

    private void FinishMove()
    {
        RememberExpandedLocation();
        ApplyBounds();
        Raise(PlaceChanged);
    }

    // ---- Doing what a key says ----

    private bool CanReach()
    {
        if (!Native.ForegroundIsOutOfReach())
            return true;
        Raise(Blocked);
        return false;
    }

    private void UpdateAwake(bool enabled)
    {
        bool active = awake.Active, failed = awake.Failed, previous = awake.Enabled;
        awake.Refresh(enabled);
        // Also retry failed releases and catch missed power broadcasts after resume.
        powerTimer.Enabled = awake.Enabled || awake.Active;
        if (active != awake.Active || previous != enabled || failed != awake.Failed)
            Invalidate();
    }

    private bool Fire(KeyDef key)
    {
        switch (key.Kind)
        {
            case KeyKind.Awake:
                UpdateAwake(!awake.Enabled);
                return true;

            case KeyKind.Fold:
                foldOpen = !foldOpen;
                Relayout(true);
                Raise(PlaceChanged);
                return true;

            case KeyKind.Screenshot:
                if (!CanReach())
                    return false;
                screenshot.Capture(HideForScreenshots && Visible);
                return true;

            case KeyKind.Text:
                if (!CanReach())
                    return false;
                return Sent(KeySender.Type(key.Text));

            default:
                if (!CanReach())
                    return false;
                return Sent(KeySender.Tap(key.Mods, key.Vk));
        }
    }

    // SendInput reports fewer keys sent when Windows blocks them (another way an admin window shows up).
    private bool Sent(bool ok)
    {
        if (!ok)
            Raise(Blocked);
        return ok;
    }

    private void Raise(EventHandler handler)
    {
        if (handler != null)
            handler(this, EventArgs.Empty);
    }

    // ---- For the README screenshots ----

    internal void SnapshotLayout(int snapshotDpi, string hoverLabel, bool fold, KeyLayout snapshotLayout)
    {
        dpi = snapshotDpi;
        layout = snapshotLayout;
        foldOpen = fold;
        collapsed = false;
        Relayout(false);
        hover = null;
        foreach (Cell cell in cells)
            if (cell.Key.Label == hoverLabel)
                hover = cell;
    }

    internal Size SnapshotSize { get { return expandedSize; } }
}
