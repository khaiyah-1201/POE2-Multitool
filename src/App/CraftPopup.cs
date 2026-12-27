using System.Runtime.InteropServices;

namespace Poe2Multitool;

/// <summary>
/// Says whether an item the player copies with Ctrl+C in the game is worth crafting on. It only reads the copied text,
/// once per copy, and sends nothing to the game or anywhere else.
/// </summary>
sealed class CraftPopup : Form
{
    readonly System.Windows.Forms.Timer watch = new() { Interval = 200 };
    readonly TableLayoutPanel body = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Padding = new Padding(Theme.Px(14), Theme.Px(10), Theme.Px(14), Theme.Px(12)) };
    CraftBook? book;
    CraftCosts? costs;
    bool listening;

    public CraftPopup()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        (BackColor, ForeColor, Font) = (Theme.Back, Theme.Text, Theme.Body);
        body.Location = new Point(1, 1);
        Controls.Add(body);
        watch.Tick += (_, _) =>
        {
            // Moving away puts it back out of sight, and so does leaving the game.
            var at = Cursor.Position;
            int dx = Math.Max(Left - at.X, at.X - Right), dy = Math.Max(Top - at.Y, at.Y - Bottom);
            if (!RitualOverlay.GameInFront() || Math.Max(dx, dy) > Theme.Px(140)) Dismiss();
        };
        _ = Handle;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80 | 0x08000000; // not in Alt+Tab, never focused, so the game keeps the keyboard
            return p;
        }
    }

    public bool Ready => book is not null;
    public void SetBook(CraftBook b) => book = b;
    public void SetCosts(CraftCosts c) => costs = c;

    public void Listen(bool on)
    {
        if (on == listening) return;
        listening = on ? AddClipboardFormatListener(Handle) : !RemoveClipboardFormatListener(Handle);
        if (!on) Dismiss();
    }

    protected override void WndProc(ref Message m)
    {
        // Windows says the clipboard changed: the player pressed Ctrl+C. It is only read when that was in the game.
        if (m.Msg == 0x31D && RitualOverlay.GameInFront()) Copied();
        // A click on it must not take the game's place in front.
        if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; }
        base.WndProc(ref m);
    }

    void Copied()
    {
        try
        {
            if (book is null || !Clipboard.ContainsText()) return;
            if (CopiedItem.Read(Clipboard.GetText(), book.Bases) is { } item && CraftAdvice.For(item, book) is { } advice) Display(item, advice);
            else Dismiss();
        }
        catch (Exception e) { Log.Add("Crafting: " + e.Message); }
    }

    public void Display(CopiedItem item, CraftAdvice advice)
    {
        body.SuspendLayout();
        foreach (var c in body.Controls.Cast<Control>().ToList()) c.Dispose();
        body.Controls.Clear();
        void Line(string left, string right = "", Color? ink = null, Font? font = null, Color? end = null)
        {
            var name = new Label { Text = left, AutoSize = true, UseMnemonic = false, MaximumSize = new Size(Theme.Px(340), 0), Font = font ?? Theme.Body, ForeColor = ink ?? Theme.Text, Margin = new Padding(0, Theme.Px(2), Theme.Px(18), 0) };
            body.Controls.Add(name);
            if (right == "") { body.SetColumnSpan(name, 2); return; }
            body.Controls.Add(new Label { Text = right, AutoSize = true, Anchor = AnchorStyles.Right, ForeColor = end ?? Theme.Accent, Margin = new Padding(0, Theme.Px(2), 0, 0) });
        }

        var (word, ink) = advice.Verdict switch
        {
            CraftVerdict.Done => ("Finished set", Theme.Good),
            CraftVerdict.Craft => ("Craft it", Theme.Good),
            CraftVerdict.Maybe => ("Maybe", Theme.Accent),
            _ => ("Skip", Theme.Bad)
        };
        Line(word, ink: ink, font: Theme.Title);
        Line(item.Name == item.Base ? item.Name : $"{item.Name}, {item.Base}", ink: Theme.Dim, font: Theme.Small);
        Line("", font: Theme.Small);
        foreach (var m in item.Mods)
        {
            var good = advice.Fits.Contains(m);
            Line(m.Text, m.Tier is null ? m.Made == "" ? "No tier" : m.Made : $"Tier {m.Tier}", good ? Theme.Text : Theme.Dim, end: good ? Theme.Accent : Theme.Dim);
        }
        if (item.Mods.Count > 0) Line("", font: Theme.Small);
        foreach (var why in advice.Reasons) Line("\u2022 " + why);
        if (advice.Next != "")
        {
            Line("", font: Theme.Small);
            string Cost(string step) => costs?.Of(step) ?? "";
            Line("Next: " + advice.Use, Cost(advice.Use), font: Theme.Heading);
            Line(advice.Next, ink: Theme.Dim, font: Theme.Small);
            if (advice.Omen != "")
            {
                Line("With " + advice.Omen, Cost(advice.Omen), Theme.Accent, Theme.Small);
                if (costs?.Total(advice.Use, advice.Omen) is { Length: > 0 } total) Line("Both together", total, Theme.Dim, Theme.Small);
            }
            if (advice.Or != "") Line("Or " + advice.Or, Cost(advice.Or), Theme.Dim, Theme.Small, Theme.Dim);
        }
        body.ResumeLayout(true);
        Fit();

        var at = Cursor.Position;
        var area = Screen.FromPoint(at).WorkingArea;
        var size = Size;
        var gap = Theme.Px(18);
        var left = at.X + gap + size.Width > area.Right ? at.X - gap - size.Width : at.X + gap;
        Location = new Point(Math.Max(area.Left, left), Math.Clamp(at.Y - Theme.Px(20), area.Top, Math.Max(area.Top, area.Bottom - size.Height)));
        if (!Visible) Show();
        Refresh(); // at once, not when Windows gets round to it
        watch.Start();
    }

    void Fit()
    {
        var size = body.PreferredSize + new Size(2, 2);
        if (ClientSize == size) return;
        ClientSize = size;
        Invalidate();
    }

    void Dismiss()
    {
        watch.Stop();
        if (Visible) Hide();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Accent);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Listen(false); watch.Dispose(); }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr window);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr window);
}
