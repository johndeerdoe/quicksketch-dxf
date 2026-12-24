// Window, toolbar, side palette, icons and file handling.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("QuickSketch DXF")]
[assembly: AssemblyProduct("QuickSketch DXF")]
[assembly: AssemblyVersion("1.1.0.0")]

public static class Icons {
    public static string Of(CT t) { switch (t) { case CT.Hor: return "hor"; case CT.Ver: return "ver"; case CT.Par: return "par"; case CT.Perp: return "perp"; case CT.Eq: return "eq"; case CT.Tan: return "tan"; case CT.On: return "coin"; case CT.Mid: return "mid"; default: return "sym"; } }
    public static void Draw(Graphics g, string id, RectangleF r, Color c) {
        GraphicsState st = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias; g.TranslateTransform(r.X, r.Y); g.ScaleTransform(r.Width / 24, r.Height / 24);
        float w = r.Width < 20 ? 2.4f : 1.7f; Color A = Color.FromArgb(6, 150, 215);
        using (Pen p = new Pen(c, w), q = new Pen(A, w), d = new Pen(c, 1.3f)) using (Brush b = new SolidBrush(c), a = new SolidBrush(A)) {
            d.DashPattern = new float[] { 2, 2 }; Action<float, float> dot = delegate(float x, float y) { g.FillEllipse(a, x - 2.2f, y - 2.2f, 4.4f, 4.4f); };
            switch (id) {
                case "select": g.FillPolygon(b, new PointF[] { new PointF(6, 3), new PointF(18, 13), new PointF(12.5f, 13.8f), new PointF(15.5f, 20), new PointF(12.8f, 21), new PointF(10, 15), new PointF(6, 18.5f) }); break;
                case "line": g.DrawLine(p, 4, 19, 20, 5); dot(4, 19); dot(20, 5); break;
                case "rect": g.DrawRectangle(p, 4, 6, 16, 12); dot(4, 18); dot(20, 6); break;
                case "crect": g.DrawRectangle(p, 4, 6, 16, 12); dot(12, 12); dot(20, 6); break;
                case "circle": g.DrawEllipse(p, 4, 4, 16, 16); dot(12, 12); break;
                case "ellipse": g.DrawEllipse(p, 2, 6, 20, 12); dot(12, 12); dot(22, 12); break;
                case "arc3": g.DrawArc(p, 4, 6, 16, 18, 180, 180); dot(4, 15); dot(20, 15); dot(12, 6); break;
                case "arcc": g.DrawArc(p, -8, 6, 26, 26, 270, 90); dot(5, 19); dot(5, 6); dot(18, 19); break;
                case "slot": g.DrawArc(p, 3, 7, 10, 10, 90, 180); g.DrawArc(p, 11, 7, 10, 10, 270, 180); g.DrawLine(p, 8, 7, 16, 7); g.DrawLine(p, 8, 17, 16, 17); dot(8, 12); dot(16, 12); break;
                case "poly": g.DrawPolygon(p, new PointF[] { new PointF(21, 12), new PointF(16.5f, 4.2f), new PointF(7.5f, 4.2f), new PointF(3, 12), new PointF(7.5f, 19.8f), new PointF(16.5f, 19.8f) }); dot(12, 12); break;
                case "point": g.DrawLine(p, 12, 5, 12, 19); g.DrawLine(p, 5, 12, 19, 12); dot(12, 12); break;
                case "trim": g.DrawLine(p, 4, 20, 9, 14); using (Pen e = new Pen(Color.FromArgb(215, 50, 50), 1.7f)) { e.DashPattern = new float[] { 2, 1.5f }; g.DrawLine(e, 9, 14, 19, 3); } g.DrawLine(p, 4, 9, 16, 19); break;
                case "offset": g.DrawArc(p, 3, 3, 30, 30, 180, 90); g.DrawArc(q, 10, 10, 16, 16, 180, 90); break;
                case "fillet": g.DrawLine(p, 4, 21, 4, 14); g.DrawArc(q, 4, 5, 18, 18, 180, 90); g.DrawLine(p, 13, 5, 21, 5); g.DrawLine(d, 4, 13, 4, 5); g.DrawLine(d, 4, 5, 12, 5); break;
                case "mirror": case "sym": g.DrawLine(d, 12, 2, 12, 22); g.DrawPolygon(p, new PointF[] { new PointF(9, 6), new PointF(9, 18), new PointF(2.5f, 18) }); g.DrawPolygon(q, new PointF[] { new PointF(15, 6), new PointF(15, 18), new PointF(21.5f, 18) }); break;
                case "dim": g.DrawLine(p, 4, 6, 4, 20); g.DrawLine(p, 20, 6, 20, 20); g.DrawLine(q, 5, 10, 19, 10); g.FillPolygon(a, new PointF[] { new PointF(4, 10), new PointF(9, 7), new PointF(9, 13) }); g.FillPolygon(a, new PointF[] { new PointF(20, 10), new PointF(15, 7), new PointF(15, 13) }); break;
                case "new": g.DrawPolygon(p, new PointF[] { new PointF(6, 3), new PointF(14, 3), new PointF(19, 8), new PointF(19, 21), new PointF(6, 21) }); g.DrawLine(p, 14, 3, 14, 8); g.DrawLine(p, 14, 8, 19, 8); break;
                case "open": g.DrawPolygon(p, new PointF[] { new PointF(3, 19), new PointF(3, 5), new PointF(9, 5), new PointF(11, 8), new PointF(19, 8), new PointF(19, 19) }); g.DrawLine(q, 3, 19, 7, 12); g.DrawLine(q, 7, 12, 22, 12); g.DrawLine(q, 22, 12, 19, 19); break;
                case "save": g.DrawRectangle(p, 4, 4, 16, 16); g.DrawRectangle(p, 8, 4, 8, 5); g.FillRectangle(a, 7, 13, 10, 7); break;
                case "undo": g.DrawArc(p, 5, 7, 14, 12, 180, 220); g.FillPolygon(b, new PointF[] { new PointF(1.5f, 12), new PointF(9, 12), new PointF(5, 18) }); break;
                case "redo": g.DrawArc(p, 5, 7, 14, 12, 0, -220); g.FillPolygon(b, new PointF[] { new PointF(22.5f, 12), new PointF(15, 12), new PointF(19, 18) }); break;
                case "fit": g.DrawLines(p, new PointF[] { new PointF(4, 9), new PointF(4, 4), new PointF(9, 4) }); g.DrawLines(p, new PointF[] { new PointF(15, 4), new PointF(20, 4), new PointF(20, 9) }); g.DrawLines(p, new PointF[] { new PointF(20, 15), new PointF(20, 20), new PointF(15, 20) }); g.DrawLines(p, new PointF[] { new PointF(9, 20), new PointF(4, 20), new PointF(4, 15) }); g.DrawRectangle(q, 8.5f, 8.5f, 7, 7); break;
                case "hor": g.DrawLine(p, 3, 12, 21, 12); break; case "ver": g.DrawLine(p, 12, 3, 12, 21); break;
                case "hv": g.DrawLine(p, 5, 3, 5, 19); g.DrawLine(q, 5, 19, 21, 19); break; case "par": g.DrawLine(p, 4, 19, 12, 4); g.DrawLine(p, 12, 20, 20, 5); break; case "perp": g.DrawLine(p, 12, 4, 12, 19); g.DrawLine(p, 4, 19, 20, 19); break;
                case "eq": g.DrawLine(p, 4, 9, 20, 9); g.DrawLine(p, 4, 15, 20, 15); break; case "tan": g.DrawEllipse(p, 4, 8, 13, 13); g.DrawLine(q, 9, 3, 22, 14); break; case "coin": g.DrawLine(p, 4, 4, 12, 12); g.DrawLine(p, 12, 12, 21, 8); dot(12, 12); break;
                case "mid": g.DrawPolygon(p, new PointF[] { new PointF(12, 5), new PointF(20, 19), new PointF(4, 19) }); break; case "conc": g.DrawEllipse(p, 3, 3, 18, 18); g.DrawEllipse(q, 8, 8, 8, 8); break;
                case "fix": g.DrawArc(p, 8, 3, 8, 12, 180, 180); g.FillRectangle(b, 5, 10, 14, 10); break; case "con": g.DrawLine(d, 3, 20, 21, 4); break;
            }
        }
        g.Restore(st);
    }
}

public class Btn { public string id, label, tip; public Rectangle r; public bool check, head; public Func<bool> on; public Action act; }

// A flat, self-drawn strip of buttons (top ribbon or side palette).
public class Bar : Control {
    public List<Btn> b = new List<Btn>(); public bool vert; float sc; Btn hot; ToolTip tt = new ToolTip();
    public Bar(float s) { sc = s; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); Font = new Font("Segoe UI", 8.25f); BackColor = Color.FromArgb(238, 240, 243); }
    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); Place(); }
    void Place() {
        if (b.Count == 0) return; int gaps = 0; foreach (Btn x in b) if (x.id == "-") gaps++; float p = 3 * sc;
        if (vert) { int heads = 0; foreach (Btn x in b) if (x.head) heads++; float h = Math.Min(27 * sc, (Height - 6 * sc - heads * 20 * sc) / Math.Max(1, b.Count - heads)); foreach (Btn x in b) { float q = x.head ? 20 * sc : h; x.r = Rectangle.Round(new RectangleF(3 * sc, p, Width - 6 * sc, q)); p += q; } }
        else { float w = Math.Min(56 * sc, (Width - 6 * sc - gaps * 9 * sc) / Math.Max(1, b.Count - gaps)); foreach (Btn x in b) { float q = x.id == "-" ? 9 * sc : w; x.r = Rectangle.Round(new RectangleF(p, 3 * sc, q, Height - 7 * sc)); p += q; } }
    }
    Btn At(int x, int y) { foreach (Btn q in b) if (q.id != "-" && !q.head && q.r.Contains(x, y)) return q; return null; }
    protected override void OnMouseMove(MouseEventArgs e) { Btn n = At(e.X, e.Y); if (n != hot) { hot = n; tt.SetToolTip(this, n == null ? "" : n.tip); Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { hot = null; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { Btn n = At(e.X, e.Y); if (n != null && e.Button == MouseButtons.Left) { n.act(); Invalidate(); } }
    protected override void OnPaint(PaintEventArgs e) {
        Place(); Graphics g = e.Graphics; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; StringFormat c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }, l = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        using (Pen ln = new Pen(Color.FromArgb(205, 209, 215))) { if (vert) g.DrawLine(ln, 0, 0, 0, Height); else g.DrawLine(ln, 0, Height - 1, Width, Height - 1);
            foreach (Btn x in b) {
                if (x.id == "-") { g.DrawLine(ln, x.r.X + x.r.Width / 2, 8 * sc, x.r.X + x.r.Width / 2, Height - 9 * sc); continue; } if (x.head) { using (Font f = new Font("Segoe UI", 7.5f, FontStyle.Bold)) g.DrawString(x.label, f, Brushes.SlateGray, new RectangleF(x.r.X + 2, x.r.Y, x.r.Width, x.r.Height), l); continue; }
                bool on = x.on != null && x.on(); if (on && !x.check) using (Brush q = new SolidBrush(Color.FromArgb(190, 224, 243))) g.FillRectangle(q, x.r); else if (x == hot) using (Brush q = new SolidBrush(Color.FromArgb(222, 227, 233))) g.FillRectangle(q, x.r); Color ic = Color.FromArgb(60, 68, 78);
                if (vert) { float z = Math.Min(18 * sc, x.r.Height - 4); RectangleF r = new RectangleF(x.r.X + 4 * sc, x.r.Y + (x.r.Height - z) / 2, z, z); if (x.check) { g.SmoothingMode = SmoothingMode.AntiAlias; RectangleF k = RectangleF.Inflate(r, -2.5f * sc, -2.5f * sc); using (Pen p = new Pen(ic, sc)) g.DrawRectangle(p, k.X, k.Y, k.Width, k.Height); if (on) using (Pen p = new Pen(Color.FromArgb(6, 130, 195), 2.2f * sc)) g.DrawLines(p, new PointF[] { new PointF(k.X + k.Width * .15f, k.Y + k.Height * .5f), new PointF(k.X + k.Width * .4f, k.Y + k.Height * .8f), new PointF(k.X + k.Width * .9f, k.Y + k.Height * .15f) }); g.SmoothingMode = SmoothingMode.Default; } else Icons.Draw(g, x.id, r, ic); g.DrawString(x.label, Font, Brushes.Black, new RectangleF(r.Right + 4 * sc, x.r.Y, x.r.Width, x.r.Height), l); }
                else { bool lab = x.r.Width >= 40 * sc; float z = 24 * sc; Icons.Draw(g, x.id, new RectangleF(x.r.X + (x.r.Width - z) / 2, x.r.Y + (lab ? 4 * sc : (x.r.Height - z) / 2), z, z), ic); if (lab) using (Font f = new Font("Segoe UI", x.r.Width < 48 * sc ? 7f : 8f)) g.DrawString(x.label, f, Brushes.Black, new RectangleF(x.r.X - 4, x.r.Y + 29 * sc, x.r.Width + 8, 17 * sc), c); }
            }
        }
    }
}

public class MainForm : Form {
    public Canvas cv; Bar top, side; Label st = new Label(), xy = new Label(); Panel bot = new Panel(); public string path; float sc; bool toldDims;
    public MainForm(string file) {
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sc = g.DpiX / 96f; AutoScaleMode = AutoScaleMode.None; Font = new Font("Segoe UI", 9f); Rectangle wa = Screen.PrimaryScreen.WorkingArea; ClientSize = new Size((int)Math.Min(1180 * sc, wa.Width - 40), (int)Math.Min(740 * sc, wa.Height - 60)); MinimumSize = new Size((int)(640 * sc), (int)(440 * sc)); StartPosition = FormStartPosition.CenterScreen; if (wa.Width < 1300 * sc) WindowState = FormWindowState.Maximized;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { } KeyPreview = true; AllowDrop = true;
        cv = new Canvas(sc); cv.Dock = DockStyle.Fill; top = new Bar(sc); top.Dock = DockStyle.Top; top.Height = (int)(56 * sc); side = new Bar(sc); side.vert = true; side.Dock = DockStyle.Right; side.Width = (int)(122 * sc);
        bot.Dock = DockStyle.Bottom; bot.Height = (int)(24 * sc); bot.BackColor = Color.FromArgb(238, 240, 243); xy.Dock = DockStyle.Right; xy.Width = (int)(330 * sc); xy.TextAlign = ContentAlignment.MiddleRight; st.Dock = DockStyle.Fill; st.TextAlign = ContentAlignment.MiddleLeft; st.Padding = new Padding(6, 0, 0, 0); st.AutoEllipsis = true; bot.Controls.Add(st); bot.Controls.Add(xy);
        Controls.Add(cv); Controls.Add(side); Controls.Add(top); Controls.Add(bot);
        A("new", "New", "New drawing (Ctrl+N)", New); A("open", "Open", "Open a DXF or sketch (Ctrl+O)", Open); A("save", "Save", "Save as DXF, or as an editable sketch (Ctrl+S)", delegate { Save(false); }); A("undo", "Undo", "Undo (Ctrl+Z)", cv.Undo); A("redo", "Redo", "Redo (Ctrl+Y)", cv.Redo); top.b.Add(new Btn { id = "-" });
        T("select", "Select", "Select and drag (Esc)"); T("line", "Line", "Line (L)"); T("rect", "Rect", "Rectangle from corner to corner (R)"); T("crect", "Ctr Rect", "Rectangle from its centre (R twice)"); T("circle", "Circle", "Circle by diameter (C)"); T("ellipse", "Oval", "Oval by width and height (E)"); T("arc3", "Arc", "Arc through 3 points (A)"); T("arcc", "Ctr Arc", "Arc from its centre (A twice)"); T("slot", "Slot", "Slot (S)"); T("poly", "Polygon", "Polygon (G)"); T("point", "Point", "Point (P)"); top.b.Add(new Btn { id = "-" });
        T("trim", "Trim", "Trim away a piece (T)"); T("offset", "Offset", "Offset an outline (O)"); T("fillet", "Fillet", "Round a corner (F)"); T("mirror", "Mirror", "Mirror (M)"); top.b.Add(new Btn { id = "-" }); T("dim", "Dimension", "Add a dimension (D)"); A("fit", "Fit", "Zoom to fit (F6)", cv.Fit);
        H("CONSTRAINTS"); K("hv", "Horiz / Vert", "Make lines horizontal or vertical (H)"); K("coin", "Coincident", "Join a point to a point or curve"); K("tan", "Tangent", "Make curves flow smoothly"); K("eq", "Equal", "Make sizes equal"); K("par", "Parallel", "Make lines parallel"); K("perp", "Perpendicular", "Make lines square to each other"); K("mid", "Midpoint", "Put a point at the middle of a line"); K("conc", "Concentric", "Share one centre"); K("sym", "Symmetry", "Mirror two points about a line"); K("fix", "Lock", "Lock or unlock in place");
        H("OPTIONS"); C("Construction", "Draw guide lines that are left out of the DXF (X)", delegate { return cv.conMode; }, cv.ToggleCon); C("Snap to grid", "Snap to grid", delegate { return cv.snapGrid; }, delegate { cv.snapGrid ^= true; }); C("Show grid", "Show grid", delegate { return cv.showGrid; }, delegate { cv.showGrid ^= true; }); C("Constraints", "Show constraint symbols", delegate { return cv.showCons; }, delegate { cv.showCons ^= true; }); C("Dimensions", "Show dimensions", delegate { return cv.showDims; }, delegate { cv.showDims ^= true; }); C("Shade shapes", "Shade closed shapes", delegate { return cv.shade; }, delegate { cv.shade ^= true; }); C("Inches", "Work in inches instead of millimetres", delegate { return cv.s.inch; }, delegate { cv.SetInch(!cv.s.inch); });
        cv.Changed += Upd; DragEnter += delegate(object o, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; }; DragDrop += delegate(object o, DragEventArgs e) { string[] f = (string[])e.Data.GetData(DataFormats.FileDrop); if (f.Length > 0 && Ask()) Load(f[0]); };
        KeyPress += delegate(object o, KeyPressEventArgs e) { if (cv.DoChar(e.KeyChar)) e.Handled = true; }; FormClosing += delegate(object o, FormClosingEventArgs e) { if (!Ask()) e.Cancel = true; }; Shown += delegate { cv.Focus(); if (file != null) Load(file); }; Upd();
    }
    void A(string id, string l, string tip, Action a) { top.b.Add(new Btn { id = id, label = l, tip = tip, act = a }); }
    void T(string id, string l, string tip) { top.b.Add(new Btn { id = id, label = l, tip = tip, act = delegate { cv.SetTool(id); cv.Focus(); }, on = delegate { return cv.tool == id; } }); }
    void K(string id, string l, string tip) { side.b.Add(new Btn { id = id, label = l, tip = tip, act = delegate { cv.SetTool("c:" + id); cv.Focus(); }, on = delegate { return cv.tool == "c:" + id; } }); }
    void H(string l) { side.b.Add(new Btn { id = "h", label = l, head = true }); }
    void C(string l, string tip, Func<bool> on, Action a) { side.b.Add(new Btn { id = "chk", label = l, tip = tip, check = true, on = on, act = delegate { a(); cv.Invalidate(); Upd(); } }); }
    string lastTool = "", lastXy = "";
    void Upd() {
        st.Text = cv.Hint(); string u = cv.s.inch ? "in" : "mm"; string t = "X " + cv.Fmt(cv.cur.x) + "   Y " + cv.Fmt(cv.cur.y) + " " + u + "     " + (cv.s.ents.Count == 0 ? "" : cv.dof == 0 ? "Fully defined" : cv.dof + " free") + "  "; if (t != lastXy) xy.Text = lastXy = t;
        string k = cv.tool + cv.conMode + cv.s.inch; if (k != lastTool) { lastTool = k; top.Invalidate(); side.Invalidate(); } string h = (path == null ? "Untitled" : Path.GetFileName(path)) + (cv.dirty ? "*" : "") + " - QuickSketch DXF"; if (Text != h) Text = h;
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) {
        if (cv.tb.Focused) return base.ProcessCmdKey(ref m, k);
        switch (k) { case Keys.Control | Keys.N: New(); return true; case Keys.Control | Keys.O: Open(); return true; case Keys.Control | Keys.S: Save(false); return true; case Keys.Control | Keys.Shift | Keys.S: Save(true); return true; }
        return cv.DoKey(k) || base.ProcessCmdKey(ref m, k);
    }
    bool Ask() {
        cv.EndEdit(true); if (!cv.dirty || cv.s.ents.Count == 0) return true; DialogResult r = MessageBox.Show(this, "Save your changes to " + (path == null ? "this drawing" : Path.GetFileName(path)) + "?", "QuickSketch DXF", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question); return r == DialogResult.No || r == DialogResult.Yes && Save(false);
    }
    void New() { if (!Ask()) return; Sketch n = new Sketch(); n.inch = cv.s.inch; path = null; cv.SetDoc(n); Upd(); }
    void Open() { if (!Ask()) return; using (OpenFileDialog d = new OpenFileDialog()) { d.Filter = "Drawings (*.dxf;*.qsk)|*.dxf;*.qsk|All files|*.*"; if (d.ShowDialog(this) == DialogResult.OK) Load(d.FileName); } }
    public new void Load(string f) {
        try { string note = ""; Sketch n; if (f.EndsWith(".qsk", StringComparison.OrdinalIgnoreCase)) n = Sketch.Load(File.ReadAllText(f)); else n = Dxf.Read(f, cv.s.inch, out note); path = f; cv.SetDoc(n); if (note != "") cv.Say(note); Upd(); }
        catch (Exception e) { MessageBox.Show(this, "Couldn't open " + Path.GetFileName(f) + ".\n\n" + e.Message, "QuickSketch DXF", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    public bool Save(bool ask) {
        cv.EndEdit(true); string f = path;
        if (f == null || ask) using (SaveFileDialog d = new SaveFileDialog()) { d.Filter = "DXF drawing (*.dxf)|*.dxf|Editable sketch - keeps dimensions (*.qsk)|*.qsk"; d.FileName = path == null ? "drawing" : Path.GetFileNameWithoutExtension(path); d.AddExtension = true; if (path != null && path.EndsWith(".qsk", StringComparison.OrdinalIgnoreCase)) d.FilterIndex = 2; if (d.ShowDialog(this) != DialogResult.OK) return false; f = d.FileName; }
        try { SaveTo(f); return true; } catch (Exception e) { MessageBox.Show(this, "Couldn't save the file.\n\n" + e.Message, "QuickSketch DXF", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
    }
    public void SaveTo(string f) {
        bool q = f.EndsWith(".qsk", StringComparison.OrdinalIgnoreCase); if (q) File.WriteAllText(f, cv.s.Save()); else Dxf.Write(cv.s, f); path = f; cv.dirty = false; int n = cv.OpenEnds(); string m = "Saved " + Path.GetFileName(f); if (!q && n > 0) m += "  -  note: " + n + " open end" + (n > 1 ? "s" : "") + " (hollow dots)";
        else if (!q && !toldDims && cv.s.cons.Exists(delegate(Con c) { return c.IsDim; })) { toldDims = true; m += "  -  a DXF holds only the shapes. Ctrl+Shift+S can also save an editable sketch with its dimensions"; } cv.Say(m); Upd();
    }
}
static class Program {
    [STAThread] static void Main(string[] a) {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate(object o, System.Threading.ThreadExceptionEventArgs e) { MessageBox.Show("Something went wrong, but your drawing is still open. Save it if you're unsure.\n\n" + e.Exception.Message, "QuickSketch DXF", MessageBoxButtons.OK, MessageBoxIcon.Warning); };
        Application.Run(new MainForm(a.Length > 0 && File.Exists(a[0]) ? a[0] : null));
    }
}
