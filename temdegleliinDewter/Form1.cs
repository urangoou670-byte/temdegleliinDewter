using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace temdegleliinDewter;

// ANHAAR: "namespace temdegleliinDewter;" нь Form1.Designer.cs-ийн namespace-тэй ижил байх ёстой.

// "Тэмдэглэлийн дэвтэр": чиний Designer дээрх цэс, багажны мөр, таб, төлөвийн мөрийг
// control-ын нэрээр биш ТӨРЛӨӨР нь олж, үйлдлүүдийг нь холбоно.
public partial class Form1 : Form
{
    // ===== About цонхонд харагдах мэдээлэл. Өөрийнхөөрөө солиорой =====
    const string AppTitle = "Тэмдэглэлийн дэвтэр";
    const string VersionText = "Version 1.0";
    const string CopyrightText = "Copyright : © 2019 ПХ-3 (МУБИС)";
    const string StudentName = "Оюутан: Б.Урангоо";
    const string StudentCode = "Оюутны код: M.SW24D004";

    // Таб бүрийн мэдээлэл
    class Doc
    {
        public TabPage Page { get; }
        public RichTextBox Editor { get; }
        public string BaseName { get; set; }
        public string? FilePath { get; set; }

        public Doc(TabPage page, RichTextBox editor, string baseName)
        {
            Page = page;
            Editor = editor;
            BaseName = baseName;
        }
    }

    // Designer-ийн control-уудтай нэр давхцахгүйн тулд "_" угтвартай
    MenuStrip _menu = null!;
    ToolStrip? _tool;
    TabControl _tabs = null!;
    StatusStrip _status = null!;
    readonly ToolStripStatusLabel _lblReady = new ToolStripStatusLabel("Ready") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    readonly ToolStripStatusLabel _lblRow = new ToolStripStatusLabel("Мөр: 1");
    readonly ToolStripStatusLabel _lblCol = new ToolStripStatusLabel("Багана: 1");
    readonly ToolStripStatusLabel _lblLines = new ToolStripStatusLabel("Line : 1");

    int _docCounter;
    string _lastQuery = "";
    bool _wordWrap = true;
    Font _editorFont = new Font("Segoe UI", 14F);

    Doc? Current => _tabs.SelectedTab?.Tag as Doc;
    List<Doc> AllDocs => _tabs.TabPages.Cast<TabPage>().Select(p => p.Tag).OfType<Doc>().ToList();

    public Form1()
    {
        InitializeComponent();
        Text = AppTitle;

        FindControls();
        BuildMenus();
        WireToolbar();
        SetupStatus();

        _tabs.SelectedIndexChanged += (s, e) => UpdateStatus();
        NewDoc();
    }

    // ================= Control-уудыг төрлөөр нь олох =================
    void FindControls()
    {
        _menu = Controls.OfType<MenuStrip>().FirstOrDefault()
            ?? throw new InvalidOperationException("Design дээр MenuStrip байх ёстой.");

        // StatusStrip, MenuStrip нь ToolStrip-ээс удамшдаг тул хасаж шүүнэ
        _tool = Controls.OfType<ToolStrip>().FirstOrDefault(t => t is not MenuStrip && t is not StatusStrip);

        _tabs = Controls.OfType<TabControl>().FirstOrDefault()
            ?? throw new InvalidOperationException("Design дээр TabControl байх ёстой.");
        if (_tabs.Dock == DockStyle.None)
            _tabs.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        // Design дээрх tabPage1, tabPage2-ыг цэвэрлээд, кодоор шинэ таб үүсгэнэ
        foreach (var page in _tabs.TabPages.Cast<TabPage>().ToList())
        {
            _tabs.TabPages.Remove(page);
            page.Dispose();
        }

        _status = Controls.OfType<StatusStrip>().FirstOrDefault()!;
        if (_status == null)
        {
            _status = new StatusStrip();
            Controls.Add(_status);
            _tabs.BringToFront();
        }
    }

    void SetupStatus()
    {
        _status.Items.Clear();
        _status.Items.AddRange(new ToolStripItem[] { _lblReady, _lblRow, _lblCol, _lblLines });
    }

    // ================= Цэс =================
    static string Clean(string text) => text.Replace("&", "").Trim().ToLowerInvariant();

    static ToolStripMenuItem Mi(string text, EventHandler? click = null, Keys keys = Keys.None, string? hint = null)
    {
        var item = new ToolStripMenuItem(text);
        if (click != null) item.Click += click;
        if (keys != Keys.None) item.ShortcutKeys = keys;
        if (hint != null) item.ShortcutKeyDisplayString = hint;
        return item;
    }

    void WithEditor(Action<RichTextBox> action)
    {
        var ed = Current?.Editor;
        if (ed != null) action(ed);
    }

    void BuildMenus()
    {
        // "Вэб" ба "Апп" тусдаа хоёр цэс болчихсон бол нэг "Вэб Апп" болгоно
        for (int i = 0; i < _menu.Items.Count - 1; i++)
        {
            if (Clean(_menu.Items[i].Text ?? "") == "вэб" && Clean(_menu.Items[i + 1].Text ?? "") == "апп")
            {
                _menu.Items[i].Text = "Вэб Апп";
                _menu.Items.RemoveAt(i + 1);
                break;
            }
        }

        // Цэс бүрийг нэрээр нь таньж, доторх мөрүүдийг нь үүсгэнэ
        foreach (var top in _menu.Items.OfType<ToolStripMenuItem>())
        {
            ToolStripItem[]? items = Clean(top.Text ?? "") switch
            {
                "файл" => FileItems(),
                "засвар" => EditItems(),
                "үзэх" => ViewItems(),
                "вэб апп" => WebItems(),
                "цонх" => WindowItems(),
                "тусламж" => HelpItems(),
                "бусад" => OtherItems(),
                _ => null
            };
            if (items == null) continue;

            top.DropDownItems.Clear();
            top.DropDownItems.AddRange(items);
        }
    }

    ToolStripItem[] FileItems() => new ToolStripItem[]
    {
        Mi("Шинэ", (s, e) => NewDoc(), Keys.Control | Keys.N),
        Mi("Нээх...", (s, e) => OpenFiles(), Keys.Control | Keys.O),
        Mi("Хадгалах", (s, e) => SaveCurrent(), Keys.Control | Keys.S),
        Mi("Нэрээр хадгалах...", (s, e) => SaveCurrentAs(), Keys.Control | Keys.Shift | Keys.S),
        new ToolStripSeparator(),
        Mi("Хэвлэх...", (s, e) => PrintCurrent(), Keys.Control | Keys.P),
        new ToolStripSeparator(),
        Mi("Гарах", (s, e) => Close())
    };

    ToolStripItem[] EditItems() => new ToolStripItem[]
    {
        Mi("Буцаах", (s, e) => WithEditor(x => x.Undo()), hint: "Ctrl+Z"),
        Mi("Дахин хийх", (s, e) => WithEditor(x => x.Redo()), hint: "Ctrl+Y"),
        new ToolStripSeparator(),
        Mi("Таслах", (s, e) => WithEditor(x => x.Cut()), hint: "Ctrl+X"),
        Mi("Хуулах", (s, e) => WithEditor(x => x.Copy()), hint: "Ctrl+C"),
        Mi("Буулгах", (s, e) => WithEditor(x => x.Paste(DataFormats.GetFormat(DataFormats.UnicodeText))), hint: "Ctrl+V"),
        Mi("Бүгдийг сонгох", (s, e) => WithEditor(x => x.SelectAll()), hint: "Ctrl+A"),
        new ToolStripSeparator(),
        Mi("Хайх...", (s, e) => FindText(), Keys.Control | Keys.F),
        Mi("Дараагийнийг хайх", (s, e) => FindNext(), Keys.F3)
    };

    ToolStripItem[] ViewItems()
    {
        var wrap = Mi("Мөр таслах");
        wrap.CheckOnClick = true;
        wrap.Checked = true;
        wrap.Click += (s, e) =>
        {
            _wordWrap = wrap.Checked;
            foreach (var d in AllDocs) d.Editor.WordWrap = _wordWrap;
        };

        var showStatus = Mi("Төлөвийн мөр");
        showStatus.CheckOnClick = true;
        showStatus.Checked = true;
        showStatus.Click += (s, e) => _status.Visible = showStatus.Checked;

        return new ToolStripItem[] { Mi("Үсгийн хэв...", (s, e) => ChooseFont()), wrap, showStatus };
    }

    ToolStripItem[] WebItems() => new ToolStripItem[]
    {
        Mi("Сонгосон бичвэрийг Google-ээр хайх", (s, e) => GoogleSearch()),
        Mi("Вэб хуудас нээх...", (s, e) => OpenWebPage())
    };

    ToolStripItem[] WindowItems() => new ToolStripItem[]
    {
        Mi("Дараагийн таб", (s, e) => SwitchTab(1), hint: "Ctrl+Tab"),
        Mi("Өмнөх таб", (s, e) => SwitchTab(-1), hint: "Ctrl+Shift+Tab"),
        new ToolStripSeparator(),
        Mi("Табыг хаах", (s, e) => CloseCurrent(), Keys.Control | Keys.W),
        Mi("Бусад табыг хаах", (s, e) => CloseOthers())
    };

    ToolStripItem[] HelpItems() => new ToolStripItem[]
    {
        Mi("Тухай (About)", (s, e) => ShowAbout())
    };

    ToolStripItem[] OtherItems() => new ToolStripItem[]
    {
        Mi("Огноо, цаг оруулах", (s, e) => WithEditor(x => x.SelectedText = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))),
        Mi("Үг, тэмдэгтийн тоо", (s, e) => ShowCounts()),
        Mi("Зураг харах...", (s, e) => ViewImage()),
        new ToolStripSeparator(),
        Mi("ТОМ ҮСЭГ", (s, e) => WithEditor(x => { if (x.SelectionLength > 0) x.SelectedText = x.SelectedText.ToUpper(); })),
        Mi("жижиг үсэг", (s, e) => WithEditor(x => { if (x.SelectionLength > 0) x.SelectedText = x.SelectedText.ToLower(); }))
    };

    // ================= Багажны мөр =================
    // Товчнуудыг нэрээр нь (newToolStripButton гэх мэт), таарахгүй бол дарааллаар нь холбоно:
    // Шинэ, Нээх, Хадгалах, Хэвлэх, Таслах, Хуулах, Буулгах, Тусламж
    void WireToolbar()
    {
        if (_tool == null) return;

        var keys = new[] { "new", "open", "save", "print", "cut", "copy", "paste", "help" };
        var map = new Dictionary<string, Action>
        {
            ["new"] = NewDoc,
            ["open"] = OpenFiles,
            ["save"] = SaveCurrent,
            ["print"] = PrintCurrent,
            ["cut"] = () => WithEditor(x => x.Cut()),
            ["copy"] = () => WithEditor(x => x.Copy()),
            ["paste"] = () => WithEditor(x => x.Paste(DataFormats.GetFormat(DataFormats.UnicodeText))),
            ["help"] = ShowAbout
        };

        var buttons = _tool.Items.OfType<ToolStripButton>().ToList();
        for (int i = 0; i < buttons.Count; i++)
        {
            var b = buttons[i];
            string? key = keys.FirstOrDefault(k => (b.Name ?? "").IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
            if (key == null && i < keys.Length) key = keys[i];
            if (key == null) continue;

            var action = map[key];
            b.Click += (s, e) => action();
        }
    }

    // ================= Таб, файл =================
    Doc AddDoc(string baseName, string text = "", string? path = null)
    {
        var editor = new RichTextBox
        {
            Dock = DockStyle.Fill,
            Font = _editorFont,
            WordWrap = _wordWrap,
            AcceptsTab = true,
            BorderStyle = BorderStyle.FixedSingle,
            HideSelection = false,
            DetectUrls = false
        };
        var page = new TabPage(baseName);
        page.Controls.Add(editor);

        var doc = new Doc(page, editor, baseName) { FilePath = path };
        page.Tag = doc;

        editor.Text = text;
        editor.Modified = false;
        editor.TextChanged += (s, e) => { RefreshTitle(doc); UpdateStatus(); };
        editor.SelectionChanged += (s, e) => UpdateStatus();

        _tabs.TabPages.Add(page);
        _tabs.SelectedTab = page;
        RefreshTitle(doc);
        UpdateStatus();
        editor.Focus();
        return doc;
    }

    // Өөрчлөгдсөн таб нэрийн ард "*" тавина
    static void RefreshTitle(Doc doc)
    {
        doc.Page.Text = doc.BaseName + (doc.Editor.Modified ? "*" : "");
    }

    void NewDoc()
    {
        _docCounter++;
        AddDoc("Тэмдэглэл" + _docCounter);
    }

    void OpenFiles()
    {
        using var dlg = new OpenFileDialog { Filter = "Текст (*.txt)|*.txt|Бүх файл|*.*", Multiselect = true };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        foreach (var path in dlg.FileNames)
        {
            try
            {
                AddDoc(Path.GetFileName(path), File.ReadAllText(path, Encoding.UTF8), path);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Файл нээж чадсангүй:\n" + ex.Message, "Алдаа", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    bool Save(Doc doc)
    {
        return doc.FilePath == null ? SaveAs(doc) : WriteFile(doc, doc.FilePath);
    }

    bool SaveAs(Doc doc)
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "Текст (*.txt)|*.txt|Бүх файл|*.*",
            DefaultExt = "txt",
            FileName = doc.BaseName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? doc.BaseName : doc.BaseName + ".txt"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return false;
        return WriteFile(doc, dlg.FileName);
    }

    bool WriteFile(Doc doc, string path)
    {
        try
        {
            string text = doc.Editor.Text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            MessageBox.Show("Хадгалж чадсангүй:\n" + ex.Message, "Алдаа", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }

        doc.FilePath = path;
        doc.BaseName = Path.GetFileName(path);
        doc.Editor.Modified = false;
        RefreshTitle(doc);
        _lblReady.Text = "Хадгалагдлаа: " + path;
        return true;
    }

    void SaveCurrent()
    {
        var d = Current;
        if (d != null) Save(d);
    }

    void SaveCurrentAs()
    {
        var d = Current;
        if (d != null) SaveAs(d);
    }

    // Хаахын өмнө хадгалах эсэхийг асууна. false = цуцалсан
    bool ConfirmSave(Doc doc)
    {
        if (!doc.Editor.Modified) return true;

        _tabs.SelectedTab = doc.Page;
        var r = MessageBox.Show("\"" + doc.BaseName + "\" өөрчлөгдсөн байна. Хадгалах уу?", AppTitle,
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return false;
        if (r == DialogResult.Yes) return Save(doc);
        return true;
    }

    bool CloseDoc(Doc doc)
    {
        if (!ConfirmSave(doc)) return false;
        _tabs.TabPages.Remove(doc.Page);
        doc.Page.Dispose();
        if (_tabs.TabPages.Count == 0) NewDoc();
        return true;
    }

    void CloseCurrent()
    {
        var d = Current;
        if (d != null) CloseDoc(d);
    }

    void CloseOthers()
    {
        var keep = Current;
        foreach (var d in AllDocs)
        {
            if (d == keep) continue;
            if (!CloseDoc(d)) break;
        }
    }

    void SwitchTab(int step)
    {
        int n = _tabs.TabPages.Count;
        if (n == 0) return;
        _tabs.SelectedIndex = (_tabs.SelectedIndex + step + n) % n;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        foreach (var d in AllDocs)
        {
            if (!ConfirmSave(d))
            {
                e.Cancel = true;
                return;
            }
        }
    }

    // ================= Хайх, засах =================
    string? Prompt(string title, string label, string def = "")
    {
        using var f = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(380, 110)
        };
        var lbl = new Label { Text = label, Location = new Point(12, 12), AutoSize = true };
        var tb = new TextBox { Text = def, Location = new Point(12, 36), Width = 356 };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(212, 70), Size = new Size(75, 28) };
        var cancel = new Button { Text = "Болих", DialogResult = DialogResult.Cancel, Location = new Point(293, 70), Size = new Size(75, 28) };
        f.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        return f.ShowDialog(this) == DialogResult.OK ? tb.Text : null;
    }

    void FindText()
    {
        var ed = Current?.Editor;
        if (ed == null) return;

        string? q = Prompt("Хайх", "Хайх үг:", ed.SelectionLength > 0 ? ed.SelectedText : _lastQuery);
        if (string.IsNullOrEmpty(q)) return;
        _lastQuery = q;
        FindNext();
    }

    void FindNext()
    {
        var ed = Current?.Editor;
        if (ed == null || _lastQuery.Length == 0) return;

        string text = ed.Text;
        int start = ed.SelectionStart + ed.SelectionLength;
        int idx = text.IndexOf(_lastQuery, Math.Min(start, text.Length), StringComparison.CurrentCultureIgnoreCase);
        if (idx < 0 && start > 0)
            idx = text.IndexOf(_lastQuery, 0, StringComparison.CurrentCultureIgnoreCase);   // эхнээс нь дахин

        if (idx < 0)
        {
            MessageBox.Show("\"" + _lastQuery + "\" олдсонгүй.", "Хайх", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        ed.Select(idx, _lastQuery.Length);
        ed.ScrollToCaret();
        ed.Focus();
    }

    void ChooseFont()
    {
        using var dlg = new FontDialog { Font = _editorFont };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        _editorFont = dlg.Font;
        foreach (var d in AllDocs) d.Editor.Font = _editorFont;
    }

    void ShowCounts()
    {
        var ed = Current?.Editor;
        if (ed == null) return;

        string t = ed.Text;
        int words = t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        MessageBox.Show(
            "Тэмдэгт: " + t.Length + "\nҮг: " + words + "\nМөр: " + Math.Max(1, ed.Lines.Length),
            "Тоо", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // ================= Вэб Апп =================
    void OpenUrl(string url)
    {
        url = url.Trim();
        if (!url.Contains("://")) url = "https://" + url;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            MessageBox.Show("Зөв http/https хаяг оруулна уу.", "Вэб Апп", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    void GoogleSearch()
    {
        var ed = Current?.Editor;
        string q = ed != null ? ed.SelectedText : "";
        if (q.Length == 0) q = Prompt("Google хайлт", "Хайх үг:") ?? "";
        if (q.Length == 0) return;
        OpenUrl("https://www.google.com/search?q=" + Uri.EscapeDataString(q));
    }

    void OpenWebPage()
    {
        string? url = Prompt("Вэб хуудас", "Хаяг (URL):", "https://");
        if (!string.IsNullOrWhiteSpace(url)) OpenUrl(url);
    }

    // ================= Хэвлэх =================
    void PrintCurrent()
    {
        var doc = Current;
        if (doc == null) return;

        string text = doc.Editor.Text;
        Font font = doc.Editor.Font;
        int pos = 0;

        using var pd = new PrintDocument { DocumentName = doc.BaseName };
        pd.PrintPage += (s, e) =>
        {
            var g = e.Graphics;
            if (g == null) return;

            var area = new RectangleF(e.MarginBounds.Left, e.MarginBounds.Top, e.MarginBounds.Width, e.MarginBounds.Height);
            using var fmt = new StringFormat(StringFormatFlags.LineLimit);
            string rest = text.Substring(pos);
            g.MeasureString(rest, font, area.Size, fmt, out int chars, out int lines);
            if (chars == 0) chars = rest.Length;

            g.DrawString(rest.Substring(0, chars), font, Brushes.Black, area, fmt);
            pos += chars;
            e.HasMorePages = pos < text.Length;
        };

        using var dlg = new PrintDialog { Document = pd };
        if (dlg.ShowDialog(this) == DialogResult.OK) pd.Print();
    }

    // ================= Зураг, About =================
    void ViewImage()
    {
        using var dlg = new OpenFileDialog { Filter = "Зураг|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            using var img = new Bitmap(dlg.FileName);
            using var f = new Form
            {
                Text = Path.GetFileName(dlg.FileName),
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(Math.Min(img.Width, 900), Math.Min(img.Height, 600))
            };
            f.Controls.Add(new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Image = img });
            f.ShowDialog(this);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Зураг нээж чадсангүй:\n" + ex.Message, "Алдаа", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    void ShowAbout()
    {
        using var f = new Form
        {
            Text = "About",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(590, 430),
            BackColor = Color.FromArgb(0, 128, 128)
        };

        string[] lines = { AppTitle, VersionText, CopyrightText, "All rights reserved", StudentName, StudentCode };
        for (int i = 0; i < lines.Length; i++)
        {
            f.Controls.Add(new Label
            {
                Text = lines[i],
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 14F),
                AutoSize = true,
                Location = new Point(36, 30 + i * 52)
            });
        }

        var ok = new Button
        {
            Text = "OK",
            DialogResult = DialogResult.OK,
            Size = new Size(100, 30),
            Location = new Point(470, 385),
            BackColor = SystemColors.Control,
            ForeColor = Color.Black
        };
        f.Controls.Add(ok);
        f.AcceptButton = ok;
        f.ShowDialog(this);
    }

    // ================= Төлөвийн мөр =================
    void UpdateStatus()
    {
        var ed = Current?.Editor;
        if (ed == null) return;

        int idx = ed.SelectionStart;
        int line = ed.GetLineFromCharIndex(idx);
        int col = idx - ed.GetFirstCharIndexFromLine(line);

        _lblRow.Text = "Мөр: " + (line + 1);
        _lblCol.Text = "Багана: " + (col + 1);
        _lblLines.Text = "Line : " + Math.Max(1, ed.Lines.Length);
    }

    // Designer-т (давхар товшсоноос) холбогдсон хоосон handler-ууд. Устгаж болохгүй.
    private void toolStrip1_ItemClicked(object? sender, ToolStripItemClickedEventArgs e) { }

    private void statusStrip1_ItemClicked(object? sender, ToolStripItemClickedEventArgs e) { }
}