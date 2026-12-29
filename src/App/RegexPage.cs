namespace Poe2Multitool;

/// <summary>Tick mods, copy the text, and paste it into a search box in the game.</summary>
sealed class RegexPage : Panel
{
    const string Least = "Least", Want = "Want", Avoid = "Avoid";
    const int MostTyped = 999;

    readonly Settings settings;
    readonly Func<Task<RegexBook>> load;
    readonly TextBox result = new() { Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, Height = Theme.Px(56), AccessibleName = "Search text", Font = new Font("Consolas", 10f) };
    readonly DarkButton copy = new() { Text = "Copy", Main = true, Anchor = AnchorStyles.Right }, clear = new() { Text = "Clear", Anchor = AnchorStyles.Right };
    readonly Label info = new() { AutoSize = true, ForeColor = Theme.Dim, Font = Theme.Small, Anchor = AnchorStyles.Left };
    readonly Toggle all = new() { Text = "Needs every wanted mod", Anchor = AnchorStyles.Left }, corrupted = new() { Text = "Leave out corrupted", Anchor = AnchorStyles.Left };
    readonly DarkGrid grid = new() { Dock = DockStyle.Fill, AccessibleName = "Mods" };
    RegexBook book = new();
    readonly FlowLayoutPanel contents = new() { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, Theme.Px(2), 0, Theme.Px(8)), Visible = false };
    string kind = RegexBook.Waystones, tablet = RegexBook.Tablets, problem = "";
    bool filling, loading;

    RegexPick Pick => settings.Regex.TryGetValue(kind, out var p) ? p : settings.Regex[kind] = new();

    public RegexPage(Settings settings, Func<Task<RegexBook>> load)
    {
        (this.settings, this.load) = (settings, load);
        Padding = new Padding(0, 0, 0, Theme.Px(8));

        grid.ReadOnly = false;
        grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        grid.Columns.Add("Mod", "Mod");
        grid.Columns.Add(Least, "At least");
        grid.Columns.Add(Want, "");
        grid.Columns.Add(Avoid, "");
        foreach (DataGridViewColumn c in grid.Columns)
        {
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            c.ReadOnly = c.Name != Least;
            if (c.Name == "Mod") continue;
            c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            c.Width = Theme.Px(90);
            c.DefaultCellStyle.Alignment = c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false };
        top.Controls.Add(new Label { Text = "Regex", Font = Theme.Title, AutoSize = true, Margin = new Padding(0, 0, Theme.Px(20), 0) });
        foreach (var k in RegexBook.Kinds)
        {
            var tab = new Choice { Text = k, Checked = k == kind, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, Theme.Px(2), 0) };
            tab.CheckedChanged += (_, _) => { if (tab.Checked) Choose(k == RegexBook.Tablets ? tablet : k); };
            top.Controls.Add(tab);
        }
        foreach (var k in RegexBook.TabletKinds.Prepend(RegexBook.Tablets))
        {
            var tab = new Choice { Text = k == RegexBook.Tablets ? "Any tablet" : k, Checked = k == tablet, Margin = new Padding(0, 0, Theme.Px(2), 0) };
            tab.CheckedChanged += (_, _) => { if (tab.Checked) Choose(tablet = k); };
            contents.Controls.Add(tab);
        }
        var note = new Label { Dock = DockStyle.Top, AutoSize = true, ForeColor = Theme.Dim, Font = Theme.Small, Padding = new Padding(Theme.Px(2), Theme.Px(4), 0, Theme.Px(10)),
            Text = "Choose what to look for, press Copy, then paste it with Ctrl+V into the search box of your stash or a vendor. Matching items light up." };
        var box = new Field(result, 100) { Dock = DockStyle.Top, Height = Theme.Px(72) };

        var bar = new TableLayoutPanel { Dock = DockStyle.Top, Height = Theme.Px(48), ColumnCount = 5, RowCount = 1 };
        foreach (var fill in new[] { false, false, true, false, false }) bar.ColumnStyles.Add(fill ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.AutoSize));
        all.Margin = corrupted.Margin = new Padding(0, 0, Theme.Px(18), 0);
        clear.Margin = new Padding(0, 0, Theme.Px(8), 0);
        copy.Margin = Padding.Empty;
        foreach (var c in new Control[] { all, corrupted, info, clear, copy }) bar.Controls.Add(c);

        Controls.Add(grid);
        Controls.Add(bar);
        Controls.Add(box);
        Controls.Add(contents);
        Controls.Add(note);
        Controls.Add(top);

        all.CheckedChanged += (_, _) => Change(p => p.All = all.Checked);
        corrupted.CheckedChanged += (_, _) => Change(p => p.HideCorrupted = corrupted.Checked);
        clear.Click += (_, _) => { grid.CancelEdit(); settings.Regex.Remove(kind); settings.Save(); Fill(); };
        copy.Click += (_, _) => Copy();
        grid.CellClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (grid.Columns[e.ColumnIndex].Name == Least) grid.BeginEdit(true);
            else Tick(e.RowIndex, grid.Columns[e.ColumnIndex].Name);
        };
        grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Space || grid.CurrentCell is not { } cell) return;
            Tick(cell.RowIndex, cell.OwningColumn.Name);
            e.Handled = true;
        };
        grid.CellBeginEdit += (_, e) => e.Cancel = grid.Rows[e.RowIndex].Tag is not RegexOption { HasNumber: true };
        grid.CellEndEdit += (_, e) => Typed(e.RowIndex);
        VisibleChanged += (_, _) => { if (Visible) _ = Open(); };
        Fill();
    }

    void Choose(string to)
    {
        // First, because it still belongs to the kind that was open.
        grid.EndEdit();
        kind = to;
        contents.Visible = kind == tablet;
        Fill();
    }

    async Task Open()
    {
        if (book.HasMods || loading) return;
        loading = true;
        problem = "Reading the game's mods...";
        Fill();
        try
        {
            book = await load();
            problem = book.HasMods ? "" : "The mod list is empty. Try again later.";
        }
        catch (Exception e)
        {
            Log.Add("Could not read the mods for the Regex page: " + e.Message);
            problem = "Could not read the mod list. Open this page again to retry.";
        }
        loading = false;
        grid.EndEdit();
        Fill();
    }

    void Fill()
    {
        filling = true;
        all.Checked = Pick.All;
        corrupted.Checked = Pick.HideCorrupted;
        grid.Rows.Clear();
        grid.Columns[Least].Visible = book.Options(kind).Any(o => o.HasNumber);
        var shared = false;
        foreach (var o in book.Options(kind))
        {
            if (o.IsShared && !shared && grid.Rows.Count > 0)
                Colour(grid.Rows[grid.Rows.Add("Any tablet can have these")].Cells["Mod"], Theme.Accent);
            shared = o.IsShared;
            var row = grid.Rows[grid.Rows.Add(o.Name)];
            row.Tag = o;
            row.Cells["Mod"].ToolTipText = o.Name;
            Show(row, o);
        }
        grid.ClearSelection();
        filling = false;
        ShowResult();
    }

    void Show(DataGridViewRow row, RegexOption o)
    {
        row.Cells[Least].Value = !o.HasNumber ? "" : Pick.AtLeast.TryGetValue(o.Name, out var n) ? n.ToString() : "any";
        Colour(row.Cells[Least], Pick.AtLeast.ContainsKey(o.Name) ? Theme.Accent : Theme.Off);
        if (o.IsProperty) return;
        row.Cells[Want].Value = "Want";
        row.Cells[Avoid].Value = "Avoid";
        Colour(row.Cells[Want], Pick.Want.Contains(o.Name) ? Theme.Good : Theme.Off);
        Colour(row.Cells[Avoid], Pick.Avoid.Contains(o.Name) ? Theme.Bad : Theme.Off);
        Colour(row.Cells["Mod"], Pick.Want.Contains(o.Name) ? Theme.Good : Pick.Avoid.Contains(o.Name) ? Theme.Bad : Theme.Text);
    }

    static void Colour(DataGridViewCell cell, Color c) => cell.Style.ForeColor = cell.Style.SelectionForeColor = c;

    void Tick(int index, string column)
    {
        if (column is not (Want or Avoid) || grid.Rows[index].Tag is not RegexOption { IsProperty: false } o) return;
        Change(p =>
        {
            var (list, other) = column == Want ? (p.Want, p.Avoid) : (p.Avoid, p.Want);
            other.Remove(o.Name);
            if (!list.Remove(o.Name)) list.Add(o.Name);
            if (!p.Want.Contains(o.Name)) p.AtLeast.Remove(o.Name);
        });
        Show(grid.Rows[index], o);
    }

    /// <summary>A number also ticks its mod. Anything that is not a number clears it.</summary>
    void Typed(int index)
    {
        if (filling || grid.Rows[index].Tag is not RegexOption { HasNumber: true } o) return;
        var n = int.TryParse(grid.Rows[index].Cells[Least].Value?.ToString(), out var typed) ? Math.Clamp(typed, 0, MostTyped) : 0;
        Change(p =>
        {
            if (n == 0) { p.AtLeast.Remove(o.Name); return; }
            p.AtLeast[o.Name] = n;
            p.Avoid.Remove(o.Name);
            if (!o.IsProperty && !p.Want.Contains(o.Name)) p.Want.Add(o.Name);
        });
        Show(grid.Rows[index], o);
    }

    void Change(Action<RegexPick> change)
    {
        if (filling) return;
        change(Pick);
        settings.Save();
        ShowResult();
    }

    void ShowResult()
    {
        result.Text = book.Build(kind, Pick);
        var length = result.TextLength;
        copy.Enabled = length is > 0 and <= RegexBook.MaxLength;
        info.ForeColor = length > RegexBook.MaxLength ? Theme.Bad : Theme.Dim;
        info.Text = length > RegexBook.MaxLength ? $"{length} of {RegexBook.MaxLength} characters: too long for the game, untick something"
            : problem != "" && kind != RegexBook.Gear ? problem : length == 0 ? "" : $"{length} of {RegexBook.MaxLength} characters";
    }

    void Copy()
    {
        grid.EndEdit();
        if (!copy.Enabled) return;
        try
        {
            // Another program can hold the clipboard for a moment.
            Clipboard.SetDataObject(result.Text, true, 5, 100);
            info.Text = "Copied. Paste it into a search box in the game.";
        }
        catch (System.Runtime.InteropServices.ExternalException) { info.Text = "Another program is using the clipboard. Press Copy again."; }
    }
}
