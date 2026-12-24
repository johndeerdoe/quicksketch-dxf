// The drawing area: view, painting, mouse and keyboard handling, undo.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

public partial class Canvas : Control {
    public float sc = 1; public double k = 4, vx, vy; string state; List<string> undo = new List<string>(), redo = new List<string>(); public bool dirty; public int dof;
    public event Action Changed; public TextBox tb = new TextBox(); Con editing; bool editNew; public object hover; string msg = ""; DateTime msgT; Timer tm = new Timer();
    int mx, my, dx0, dy0; bool down, moved, panning, arcDrag, boxSel; Point panFrom; Dictionary<V, double> drag; Con dragDim; object downHit; double dragX, dragY; double[] good; P dropOn;
    List<KeyValuePair<RectangleF, Con>> tags = new List<KeyValuePair<RectangleF, Con>>(); List<PointF[]> fills = new List<PointF[]>(); List<List<KeyValuePair<Ent, bool>>> loops = new List<List<KeyValuePair<Ent, bool>>>(); public bool help;
    static readonly Color Blue = Color.FromArgb(0, 105, 200), Ink = Color.FromArgb(25, 25, 25), Acc = Color.FromArgb(6, 150, 215), Orange = Color.FromArgb(230, 120, 0);

    public Canvas(float scale) {
        sc = scale; k = 4 * sc; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.FromArgb(247, 248, 250); Font = new Font("Segoe UI", 9f); tb.Visible = false; tb.BorderStyle = BorderStyle.FixedSingle; tb.Font = new Font("Segoe UI", 10f); tb.Width = (int)(92 * sc); Controls.Add(tb);
        tb.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Tab) { e.SuppressKeyPress = true; EndEdit(true); } else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; EndEdit(false); } };
        tb.LostFocus += delegate { EndEdit(true); };
        tm.Interval = 400; tm.Tick += delegate { if (msg != "" && DateTime.Now > msgT) { msg = ""; Invalidate(); } }; tm.Start(); state = s.Save(); dof = Solver.Analyze(s);
    }
    public double SX(double x) { return Width / 2.0 + (x - vx) * k; }
    public double SY(double y) { return Height / 2.0 - (y - vy) * k; }
    public double WX(double x) { return vx + (x - Width / 2.0) / k; }
    public double WY(double y) { return vy - (y - Height / 2.0) / k; }
    PointF S(double x, double y) { return new PointF((float)Math.Max(-1e6, Math.Min(1e6, SX(x))), (float)Math.Max(-1e6, Math.Min(1e6, SY(y)))); }
    public void Say(string m) { msg = m; msgT = DateTime.Now.AddSeconds(4.5); Invalidate(); }
    public string Msg { get { return msg; } }
    public double GridStep() {
        double min = 11 * sc / k;
        if (s.inch) { foreach (double f in new double[] { 1 / 64.0, 1 / 32.0, 1 / 16.0, 1 / 8.0, .25, .5, 1 }) if (f * 25.4 >= min && f >= 1 / 64.0) { if (f == 1 / 64.0 && min < 25.4 / 1000) break; return f * 25.4; } min /= 25.4; }
        double p = Math.Pow(10, Math.Floor(Math.Log10(min) + 1e-9)), g = p >= min ? p : 2 * p >= min ? 2 * p : 5 * p >= min ? 5 * p : 10 * p; return s.inch ? g * 25.4 : g;
    }

    // ---------- document state
    bool Done(bool push) {
        s.Cleanup(); if (!Solver.Solve(s)) { Restore("That can't be solved with the current constraints"); return false; }
        foreach (Con c in s.cons) if (c.driven) c.v = c.Measure();
        string n = s.Save(); if (n != state) { if (push) { undo.Add(state); if (undo.Count > 80) undo.RemoveAt(0); redo.Clear(); dirty = true; } state = n; } Refresh2(); return true;
    }
    void Refresh2() {
        dof = Solver.Analyze(s); FindLoops(); HashSet<object> alive = new HashSet<object>(); foreach (P p in s.pts) alive.Add(p); foreach (Ent e in s.ents) alive.Add(e); foreach (Con c in s.cons) alive.Add(c);
        sel.RemoveWhere(delegate(object o) { return !alive.Contains(o); }); hover = null; if (Changed != null) Changed(); Invalidate();
    }
    void Restore(string m) { s = Sketch.Load(state); Reset(); Refresh2(); if (m != null) Say(m); }
    void Reset() { clicks.Clear(); picks.Clear(); sel.Clear(); chain = null; lastSeg = null; arcDrag = false; dimPrev = null; drag = null; down = false; dragDim = null; boxSel = false; Stage(); }
    public void Undo() { if (clicks.Count > 0 && tool != "line") { clicks.RemoveAt(clicks.Count - 1); Stage(); Invalidate(); return; } if (undo.Count == 0) { Say("Nothing to undo"); return; } redo.Add(state); state = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1); dirty = true; bool i = s.inch; Restore(null); }
    public void Redo() { if (redo.Count == 0) { Say("Nothing to redo"); return; } undo.Add(state); state = redo[redo.Count - 1]; redo.RemoveAt(redo.Count - 1); dirty = true; Restore(null); }
    public void SetDoc(Sketch n) { EndEdit(false); s = n; undo.Clear(); redo.Clear(); s.Cleanup(); state = s.Save(); SetTool("select"); Reset(); Refresh2(); dirty = false; Fit(); }
    public void SetInch(bool i) { if (s.inch == i) return; s.inch = i; Done(true); Stage(); }
    public void Fit() {
        double a, b, c, d; if (!s.Bounds(out a, out b, out c, out d)) { k = 4 * sc; vx = vy = 0; Invalidate(); return; }
        if (showDims) foreach (Con q in s.cons) if (q.IsDim) { double x, y; q.Anchor(out x, out y); x += q.lx; y += q.ly; double w = c - a + d - b; if (x > a - w && x < c + w && y > b - w && y < d + w) { a = Math.Min(a, x); c = Math.Max(c, x); b = Math.Min(b, y); d = Math.Max(d, y); } }
        vx = (a + c) / 2; vy = (b + d) / 2; k = Math.Min(Width * .78 / Math.Max(c - a, 1e-3), Height * .74 / Math.Max(d - b, 1e-3)); k = Math.Max(1e-4, Math.Min(k, 200 * sc)); Invalidate();
    }
    void FindLoops() {
        loops.Clear(); Dictionary<P, List<Ent>> at = new Dictionary<P, List<Ent>>(); HashSet<Ent> seen = new HashSet<Ent>();
        foreach (Ent e in s.ents) {
            if (e.con || e is Pt) continue; if (e.Closed) { List<KeyValuePair<Ent, bool>> o = new List<KeyValuePair<Ent, bool>>(); o.Add(new KeyValuePair<Ent, bool>(e, false)); loops.Add(o); continue; }
            foreach (P p in Ends(e)) { List<Ent> l; if (!at.TryGetValue(p, out l)) at[p] = l = new List<Ent>(); l.Add(e); }
        }
        foreach (Ent e0 in s.ents) {
            if (e0.con || e0 is Pt || e0.Closed || seen.Contains(e0)) continue; List<KeyValuePair<Ent, bool>> o = new List<KeyValuePair<Ent, bool>>(); Ent e = e0; P st = Ends(e0)[0], p = st; bool ok = false;
            while (true) { bool rev = Ends(e)[0] != p; seen.Add(e); o.Add(new KeyValuePair<Ent, bool>(e, rev)); p = Ends(e)[rev ? 0 : 1]; List<Ent> l = at[p]; if (l.Count != 2) break; if (p == st) { ok = true; break; } e = l[0] == e ? l[1] : l[0]; if (seen.Contains(e)) break; }
            if (ok) loops.Add(o);
        }
    }
    public int OpenEnds() { int n = 0; foreach (P p in s.pts) if (p.cutDeg == 1) n++; return n; }

    // ---------- tools & keyboard
    public void SetTool(string t) {
        EndEdit(true); if (help) help = false; if (t == "mirror") picks.Clear(); clicks.Clear(); picks.Clear(); chain = null; dimPrev = null; lastSeg = null; arcDrag = false; hover = null; tool = t; mirrorPick = t == "mirror" && HasEnt();
        if (t.StartsWith("c:") && sel.Count > 0) {
            bool done; Con c = BuildCon(t.Substring(2), new List<object>(sel), out done); if (c != null || done) { if (c != null) AddCon(c); sel.Clear(); tool = "select"; }
            else if (t == "c:hv" || t == "c:eq" || t == "c:par") { List<object> l = new List<object>(sel); bool any = false; int st = t == "c:hv" ? 0 : 1; for (int i = st; i < l.Count; i++) { List<object> q = new List<object>(); if (st == 1) q.Add(l[0]); q.Add(l[i]); bool dn; c = BuildCon(t.Substring(2), q, out dn); if (c != null) { AddCon(c); any = true; } } if (any) { sel.Clear(); tool = "select"; } }
        }
        if (t != "select" && t != "mirror") sel.Clear(); Stage(); Cursor = tool == "select" ? Cursors.Default : Cursors.Cross; if (Changed != null) Changed(); MMove(MouseButtons.None, mx, my); Invalidate();
    }
    bool mirrorPick; bool HasEnt() { foreach (object o in sel) if (o is Ent) return true; return false; }
    public string Hint() {
        int n = clicks.Count; if (tool.StartsWith("c:")) return Need(tool.Substring(2));
        switch (tool) {
            case "line": return n == 0 ? "Line: click the start point" : "Click the next point or type a length (Tab = angle). Drag from the last point for a tangent arc. Esc ends";
            case "rect": return n == 0 ? "Rectangle: click the first corner" : "Click the opposite corner, or type width, Tab, height, Enter"; case "crect": return n == 0 ? "Centre rectangle: click the centre" : "Click a corner, or type width, Tab, height, Enter";
            case "circle": return n == 0 ? "Circle: click the centre" : "Click the edge, or type a diameter and Enter"; case "arc3": return n == 0 ? "3-point arc: click the start" : n == 1 ? "Click the end" : "Click a point on the arc, or type a radius";
            case "arcc": return n == 0 ? "Centre arc: click the centre" : n == 1 ? "Click the start, or type a radius" : "Sweep round and click, or type an angle"; case "slot": return n == 0 ? "Slot: click the first centre" : n == 1 ? "Click the second centre, or type a length" : "Click the width, or type it";
            case "ellipse": return n == 0 ? "Oval: click the centre" : n == 1 ? "Click the end of the width, or type the full width and Enter" : "Click the height, or type the full height and Enter";
            case "poly": return n == 0 ? "Polygon: click the centre" : "Click a corner, or type radius, Tab, number of sides"; case "point": return "Point: click to place"; case "trim": return "Trim: click the piece to remove"; case "offset": return chain == null ? "Offset: click an edge" : "Pick the side and click, or type a distance and Enter";
            case "fillet": return "Fillet: type a radius, then click corners"; case "mirror": return mirrorPick ? "Mirror: click the mirror line" : "Mirror: click the shapes to copy, then press Enter"; case "dim": return picks.Count == 0 ? "Dimension: click a line, circle or point" : "Click to place, or click a second item"; case "paste": return "Click to place the copy. Esc ends";
        }
        if (sel.Count == 1) foreach (object o in sel) { Elli z = o as Elli; if (z != null) return "Oval  " + Fmt(2 * z.a) + " x " + Fmt(2 * z.b) + "   angle " + FmtA(Math.Atan2(z.W.v, z.U.v)) + "\u00B0"; Line l = o as Line; Round r = o as Round; if (l != null) return "Line  length " + Fmt(l.Len) + "   angle " + FmtA(Math.Atan2(l.b.y - l.a.y, l.b.x - l.a.x)) + "\u00B0"; if (r != null) return (r is Arc ? "Arc  radius " + Fmt(r.r) + "   sweep " + FmtA(((Arc)r).Sweep) + "\u00B0" : "Circle  diameter " + Fmt(2 * r.r)); if (o is P) return "Point  " + Fmt(((P)o).x) + ", " + Fmt(((P)o).y); if (o is Con && ((Con)o).IsDim) return "Dimension: double-click to change it"; }
        return sel.Count > 1 ? sel.Count + " selected. Drag to move, Del to delete, X for construction" : "Click or drag a box to select. Drag geometry to reshape it. Double-click a dimension to edit";
    }
    public bool DoKey(Keys key) {
        if (tb.Visible) return false; if (help) { help = false; Invalidate(); return true; }
        switch (key) {
            case Keys.Escape:
                if (down && drag != null) { Restore(null); return true; } if (tool == "line" && clicks.Count > 0 || clicks.Count > 0 || chain != null || picks.Count > 0) { clicks.Clear(); picks.Clear(); chain = null; dimPrev = null; arcDrag = false; Stage(); Invalidate(); Fire(); } else if (tool != "select") SetTool("select"); else { sel.Clear(); Invalidate(); Fire(); } return true;
            case Keys.Enter: if (tool == "mirror" && !mirrorPick) { if (HasEnt()) { mirrorPick = true; Invalidate(); Fire(); } else Say("Select something to mirror first"); return true; }
                if (clicks.Count > 0 && flds.Count > 0) { if (tool == "line" && !Has(0)) { clicks.Clear(); Stage(); Invalidate(); Fire(); return true; } PlaceAt(cur); MMove(MouseButtons.None, mx, my); Fire(); return true; } if (chain != null) { DoOffset(); return true; } if (tool != "select") SetTool("select"); return true;
            case Keys.Tab: if (flds.Count > 0) { fa = (fa + 1) % flds.Count; fresh = flds[fa].num; Invalidate(); } return true;
            case Keys.Back: if (flds.Count > 0 && flds[fa].text != "") { flds[fa].text = fresh ? "" : flds[fa].text.Substring(0, flds[fa].text.Length - 1); fresh = false; MMove(MouseButtons.None, mx, my); return true; } if (flds.Count > 0) return true; Delete(); return true;
            case Keys.Delete: Delete(); return true; case Keys.F6: Fit(); return true; case Keys.F1: help = true; Invalidate(); return true;
            case Keys.Control | Keys.Z: Undo(); return true; case Keys.Control | Keys.Y: case Keys.Control | Keys.Shift | Keys.Z: Redo(); return true; case Keys.Control | Keys.C: Copy(); return true; case Keys.Control | Keys.V: Paste(); return true;
            case Keys.Control | Keys.A: SetTool("select"); foreach (Ent e in s.ents) sel.Add(e); Invalidate(); Fire(); return true;
        }
        return false;
    }
    public bool DoChar(char c) {
        if (tb.Visible || c < ' ') return false; bool typing = flds.Count > 0 && flds[fa].text != "" && !fresh;
        if (flds.Count > 0 && (char.IsDigit(c) || ".,-+*/(".IndexOf(c) >= 0 || typing && ") \"mincMINC".IndexOf(c) >= 0)) {
            if (flds[fa].num && !char.IsDigit(c)) return true; if (fresh) flds[fa].text = ""; fresh = false; flds[fa].text += c; if (tool == "fillet") filletR = flds[0].text; MMove(MouseButtons.None, mx, my); return true;
        }
        if (typing) return true;
        switch (char.ToLower(c)) {
            case 'l': SetTool("line"); break; case 'r': SetTool(tool == "rect" ? "crect" : "rect"); break; case 'c': SetTool("circle"); break; case 'a': SetTool(tool == "arc3" ? "arcc" : "arc3"); break; case 's': SetTool("slot"); break; case 'e': SetTool("ellipse"); break; case 'g': SetTool("poly"); break; case 'p': SetTool("point"); break;
            case 'd': SetTool("dim"); break; case 't': SetTool("trim"); break; case 'o': SetTool("offset"); break; case 'f': SetTool("fillet"); break; case 'm': SetTool("mirror"); break; case 'h': SetTool("c:hv"); break; case 'v': SetTool("select"); break; case 'x': ToggleCon(); break; default: return false;
        }
        return true;
    }
    void Fire() { if (Changed != null) Changed(); }
    public void ToggleCon() { if (HasEnt()) { bool on = false; foreach (object o in sel) if (o is Ent && !((Ent)o).con) on = true; foreach (object o in sel) if (o is Ent) ((Ent)o).con = on; Done(true); } else { conMode = !conMode; Say(conMode ? "Construction lines ON - these are left out of the DXF" : "Construction lines off"); Fire(); } }
    public void Delete() {
        if (sel.Count == 0) return; HashSet<P> ps = new HashSet<P>(); foreach (object o in sel) if (o is P && o != s.origin) ps.Add((P)o);
        s.ents.RemoveAll(delegate(Ent e) { return sel.Contains(e) || Array.Exists(e.Pts, ps.Contains); }); s.cons.RemoveAll(sel.Contains); sel.Clear(); Done(true);
    }

    // ---------- hit testing
    object Hit(double px, double py, bool points, bool dims) {
        if (dims) for (int i = tags.Count - 1; i >= 0; i--) if (tags[i].Key.Contains((float)px, (float)py)) return tags[i].Value;
        double x = WX(px), y = WY(py), b = 8 * sc / k; object o = null;
        if (points) { foreach (P p in s.pts) { double d = G.Hyp(p.x - x, p.y - y); if (d < b) { b = d; o = p; } } if (o != null) return o; }
        b = 7 * sc / k; foreach (Ent e in s.ents) { if (e is Pt && !points) continue; double d = e.Dist(x, y); if (d < b) { b = d; o = e; } } return o;
    }

    // ---------- mouse
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); ctrl = (ModifierKeys & Keys.Control) != 0; if (e.Clicks == 2 && e.Button == MouseButtons.Left && DoubleClick2(e.X, e.Y)) return; if (e.Clicks == 2 && e.Button == MouseButtons.Middle) { Fit(); return; } MDown(e.Button, e.X, e.Y); }
    protected override void OnMouseMove(MouseEventArgs e) { bool c = (ModifierKeys & Keys.Control) != 0; if (e.X == mx && e.Y == my && c == ctrl) return; ctrl = c; MMove(e.Button, e.X, e.Y); }
    protected override void OnMouseUp(MouseEventArgs e) { MUp(e.Button, e.X, e.Y); }
    protected override void OnMouseWheel(MouseEventArgs e) { Zoom(e.X, e.Y, Math.Pow(1.0015, e.Delta)); }
    public void Zoom(double px, double py, double f) { double x = WX(px), y = WY(py); k = Math.Max(1e-4, Math.Min(k * f, 5000)); vx = x - (px - Width / 2.0) / k; vy = y + (py - Height / 2.0) / k; EndEdit(true); Fire(); Invalidate(); }

    public bool DoubleClick2(int x, int y) {
        if (tool != "select") return false; Con c = Hit(x, y, true, true) as Con; if (c == null || !c.IsDim) return false; down = false; dragDim = null; StartEdit(c, false); return true;
    }
    public void MDown(MouseButtons b, int x, int y) {
        EndEdit(true); if (help) { help = false; Invalidate(); return; } mx = x; my = y; dx0 = x; dy0 = y; moved = false; if (b == MouseButtons.Middle || b == MouseButtons.Right) { panning = true; panFrom = new Point(x, y); return; } if (b != MouseButtons.Left) return;
        MMove(MouseButtons.None, x, y); down = true; double wx = WX(x), wy = WY(y);
        if (tool == "select") {
            object h = Hit(x, y, true, true); downHit = h; boxSel = h == null; bool add = ctrl || (ModifierKeys & Keys.Shift) != 0;
            if (h == null) { if (!add) sel.Clear(); } else if (add) { if (!sel.Remove(h)) sel.Add(h); } else if (!sel.Contains(h)) { sel.Clear(); sel.Add(h); }
            if (h is Con && ((Con)h).IsDim) dragDim = (Con)h; dragX = wx; dragY = wy; Fire(); Invalidate(); return;
        }
        if (tool == "trim") { Ent e = Hit(x, y, false, false) as Ent; if (e != null) Trim(e, wx, wy); return; }
        if (tool == "fillet") { double r; string why; if (!Typed(0, out r) || r <= 0) { Say("Type a radius first"); return; } P p = Corner(wx, wy); if (p == null) { Say("Point at a corner where two lines meet"); return; } if (!Fillet(p, r, true, null, out why)) { if (why != null && msg == "") Say(why); } fresh = true; return; }
        if (tool == "offset") { if (chain == null) { Ent e = Hit(x, y, false, false) as Ent; if (e is Elli) Say("Ovals can't be offset yet"); else if (e != null && !(e is Pt)) { PickChain(e); Stage(); Fire(); } } else DoOffset(); Invalidate(); return; }
        if (tool == "mirror") {
            Ent e = Hit(x, y, false, false) as Ent; if (mirrorPick) { if (e is Line) Mirror((Line)e); else Say("Click a straight line to mirror across"); } else if (e != null) { if (!sel.Remove(e)) sel.Add(e); } Invalidate(); return;
        }
        if (tool == "paste") { Sketch q = PasteAt(cur); s.ents.AddRange(q.ents); s.cons.AddRange(q.cons); Done(true); return; }
        if (tool.StartsWith("c:")) {
            string t = tool.Substring(2); bool ptsOk = t == "hv" || t == "coin" || t == "mid" || t == "sym" || t == "fix"; object h = Hit(x, y, ptsOk, false); if (h == null || h is Con) { return; } if (picks.Contains(h)) return; picks.Add(h); bool done; Con c = BuildCon(t, picks, out done);
            if (c != null || done) { picks.Clear(); if (c != null) AddCon(c); } else if (picks.Count >= 3 || picks.Count == 2 && t != "sym") { picks.Clear(); Say(Need(t)); } Invalidate(); return;
        }
        if (tool == "dim") {
            object h = Hit(x, y, true, false);
            if (h != null && !picks.Contains(h) && picks.Count < 2) { picks.Add(h); Con t = DimFor(wx, wy); if (t == null && picks.Count == 2 || picks.Count == 1 && t == null && !(h is P || h is Pt)) picks.RemoveAt(picks.Count - 1); if (picks.Count == 2 || picks.Count == 1) { Fire(); MMove(MouseButtons.None, x, y); return; } }
            Con c = DimFor(wx, wy); if (c == null) return; picks.Clear(); dimPrev = null; if (AddCon(c)) { if (!c.driven) StartEdit(s.cons[s.cons.Count - 1], true); } Fire(); return;
        }
        if (tool == "line" && clicks.Count == 1 && G.Hyp(SX(clicks[0].x) - x, SY(clicks[0].y) - y) < 9 * sc) { if (lastSeg != null) { arcDrag = true; return; } return; }
        PlaceAt(cur); MMove(MouseButtons.None, x, y); Fire();
    }
    P Corner(double x, double y) { P o = null; double b = 16 * sc / k; Line l, m; foreach (P p in s.pts) { double d = G.Hyp(p.x - x, p.y - y); if (d < b && FilletCorner(p, out l, out m)) { b = d; o = p; } } return o; }
    void DoOffset() {
        double v; string why; double side = OffsetSide(WX(mx), WY(my)); bool ty = Typed(0, out v); if (flds[0].text != "" && !ty) { Say("Can't read that distance"); return; } double d = ty ? Math.Abs(v) * (side < 0 ? -1 : 1) : OffSnap(side);
        List<Ent> o = Offset(d, true, out why); if (o.Count == 0) { Say(why); return; } bool cm = conMode; conMode = false;
        foreach (Ent e in o) s.ents.Add(e); s.Cleanup(); foreach (Con c in new List<Con>(pend)) { c.Orient(); s.cons.Add(c); } foreach (Con c in new List<Con>(pendDims)) Auto(c); Done(true); conMode = cm; chain = null; Stage(); Fire();
    }
    double OffSnap(double d) { if (!snapGrid || ctrl) return d; double g = GridStep(); double r = Math.Round(d / g) * g; return r == 0 ? d : r; }

    public void MMove(MouseButtons b, int x, int y) {
        if (panning) { if (Math.Abs(x - dx0) + Math.Abs(y - dy0) > 4) moved = true; if (moved) { vx -= (x - panFrom.X) / k; vy += (y - panFrom.Y) / k; panFrom = new Point(x, y); if (tb.Visible) EndEdit(true); } mx = x; my = y; Invalidate(); return; }
        mx = x; my = y; double wx = WX(x), wy = WY(y);
        if (down && Math.Abs(x - dx0) + Math.Abs(y - dy0) > 4 * sc) moved = true;
        if (tool == "select") {
            if (down && moved && !boxSel) { if (dragDim != null) { dragDim.lx += wx - dragX; dragDim.ly += wy - dragY; dragX = wx; dragY = wy; } else if (downHit is P || downHit is Ent) DragGeo(wx, wy); }
            else if (!down) hover = Hit(x, y, true, true); cur = new Snap(wx, wy); Fire(); Invalidate(); return;
        }
        Snap from = clicks.Count > 0 && (tool != "arcc" || clicks.Count == 1) && !((tool == "slot" || tool == "ellipse") && clicks.Count == 2) && tool != "rect" && tool != "crect" && tool != "circle" && tool != "arc3" || tool == "arc3" && clicks.Count == 1 ? clicks[clicks.Count - 1] : null;
        if (tool == "trim" || tool == "offset" || tool == "mirror") { hover = chain != null ? null : Hit(x, y, false, false); cur = new Snap(wx, wy); }
        else if (tool == "dim" || tool.StartsWith("c:")) { hover = Hit(x, y, !(tool == "c:par" || tool == "c:perp" || tool == "c:eq" || tool == "c:tan" || tool == "c:conc"), false); cur = new Snap(wx, wy); dimPrev = tool == "dim" && picks.Count > 0 ? DimFor(wx, wy) : null; }
        else if (tool == "fillet") { hover = Corner(wx, wy); cur = new Snap(wx, wy); }
        else { hover = null; cur = SnapAt(x, y, from, null); if (tool == "circle" && clicks.Count == 1 && cur.pt == null && cur.on == null && snapGrid && !ctrl) { double d = G.Hyp(wx - clicks[0].x, wy - clicks[0].y), g = GridStep() / 2, r = Math.Max(g, Math.Round(d / g) * g); if (d > 1e-9) cur = new Snap(clicks[0].x + (wx - clicks[0].x) / d * r, clicks[0].y + (wy - clicks[0].y) / d * r); } }
        Fire(); Invalidate();
    }
    void DragGeo(double wx, double wy) {
        if (drag == null) {
            drag = new Dictionary<V, double>(); good = Vals(); List<object> l = new List<object>(); if (sel.Contains(downHit) && sel.Count > 1) l.AddRange(sel); else l.Add(downHit);
            foreach (object o in l) { if (o is P) Grab((P)o); else if (o is Circ && l.Count == 1) drag[((Circ)o).R] = ((Circ)o).r; else if (o is Elli && l.Count == 1) { Elli z = (Elli)o; double p, q; z.Local(dragX, dragY, out p, out q); if (Math.Abs(p) / z.a > .85) { drag[z.U] = z.U.v; drag[z.W] = z.W.v; ovalEnd = p < 0 ? -1 : 1; } else drag[z.R] = z.b; } else if (o is Ent) foreach (P p in ((Ent)o).Pts) Grab(p); }
        }
        double ddx = wx - dragX, ddy = wy - dragY; dropOn = null; P one = downHit as P; bool single = one != null && !(sel.Contains(one) && sel.Count > 1);
        if (single && !one.Fix) {
            HashSet<P> skip = new HashSet<P>(); skip.Add(one); foreach (Ent e in s.ents) if (Array.IndexOf(e.Pts, one) >= 0) foreach (P p in e.Pts) skip.Add(p);
            double bd = 10 * sc / k; if (!ctrl) foreach (P p in s.pts) if (!skip.Contains(p)) { double d = G.Hyp(p.x - wx, p.y - wy); if (d < bd) { bd = d; dropOn = p; } }
            double ox = drag[one.X], oy = drag[one.Y]; if (dropOn != null) { ddx = dropOn.x - ox; ddy = dropOn.y - oy; } else if (snapGrid && !ctrl) { double g = GridStep(); ddx = Math.Round((ox + ddx) / g) * g - ox; ddy = Math.Round((oy + ddy) / g) * g - oy; }
        } else if (snapGrid && !ctrl && !(downHit is Circ && drag.Count == 1) && !OvalDrag()) { double g = GridStep(); ddx = Math.Round(ddx / g) * g; ddy = Math.Round(ddy / g) * g; }
        Circ ci = downHit as Circ; Elli oe = downHit as Elli;
        foreach (KeyValuePair<V, double> q in drag) q.Key.w = 1e-4;
        if (ci != null && drag.Count == 1 && drag.ContainsKey(ci.R)) { if (!ci.R.fix) { double r = G.Hyp(wx - ci.c.x, wy - ci.c.y); if (snapGrid && !ctrl) { double g = GridStep() / 2; r = Math.Max(g, Math.Round(r / g) * g); } ci.R.v = Math.Max(1e-3, r); } }
        else if (OvalDrag()) {                              // near the end: stretch and turn; elsewhere: change the height
            double p, q, g = snapGrid && !ctrl ? GridStep() / 2 : 0;
            if (drag.ContainsKey(oe.R)) { oe.Local(wx, wy, out p, out q); double t = Math.Abs(p) / oe.a, h = Math.Abs(q) / Math.Sqrt(1 - Math.Min(.8, t * t)); if (g > 0) h = Math.Max(g, Math.Round(h / g) * g); if (!oe.R.fix) oe.R.v = Math.Max(1e-3, h); }
            else if (!oe.U.fix) { double u = (wx - oe.c.x) * ovalEnd, w = (wy - oe.c.y) * ovalEnd; if (g > 0) { u = Math.Round(u / g) * g; w = Math.Round(w / g) * g; } if (G.Hyp(u, w) > 1e-3) { oe.U.v = u; oe.W.v = w; } }
        }
        else { HashSet<V> xs = new HashSet<V>(); foreach (P p in s.pts) xs.Add(p.X); foreach (KeyValuePair<V, double> q in drag) if (!q.Key.fix) q.Key.v = q.Value + (xs.Contains(q.Key) ? ddx : ddy); }
        bool ok = Solver.Solve(s) && !Degenerate(); foreach (KeyValuePair<V, double> q in drag) q.Key.w = 1; if (ok) good = Vals(); else Put(good);
    }
    double ovalEnd = 1; bool OvalDrag() { Elli z = downHit as Elli; return z != null && (drag.ContainsKey(z.R) || drag.ContainsKey(z.U)); }
    void Grab(P p) { drag[p.X] = p.x; drag[p.Y] = p.y; }

    public void MUp(MouseButtons b, int x, int y) {
        if (panning) {
            panning = false; if (b == MouseButtons.Right && !moved) RightClick(x, y); return;
        }
        if (b != MouseButtons.Left) return; bool was = down; down = false;
        if (tool == "line" && arcDrag) { arcDrag = false; if (!moved) { clicks.Clear(); lastSeg = null; Stage(); } else { List<Ent> o = TanArc(cur, true); bool hit = cur.pt != null && cur.pt.deg > 0; if (o.Count > 0 && Commit(o)) { clicks.Clear(); if (!hit) { Snap q = new Snap(cur.x, cur.y); q.pt = cur.pt; clicks.Add(q); lastSeg = o[0]; } Stage(); } } Fire(); Invalidate(); return; }
        if (tool != "select" || !was) return;
        if (boxSel) { boxSel = false; if (moved) BoxSelect(); }
        else if (drag != null) { P d = downHit as P, on = dropOn; drag = null; dropOn = null; if (on != null && d != null) Merge(on, d); else Done(true); }
        else if (dragDim != null && moved) Done(true); else if (!moved && !ctrl && (ModifierKeys & Keys.Shift) == 0 && downHit != null && sel.Count > 1) { sel.Clear(); sel.Add(downHit); }
        dragDim = null; Fire(); Invalidate();
    }
    void BoxSelect() {
        double x0 = Math.Min(WX(dx0), WX(mx)), x1 = Math.Max(WX(dx0), WX(mx)), y0 = Math.Min(WY(dy0), WY(my)), y1 = Math.Max(WY(dy0), WY(my)); bool cross = mx < dx0;
        P a = new P(x0, y0), b = new P(x1, y0), c = new P(x1, y1), d = new P(x0, y1); Line[] box = { new Line(a, b), new Line(b, c), new Line(c, d), new Line(d, a) };
        foreach (Ent e in s.ents) {
            Sketch t = new Sketch(); t.ents.Add(e); double p, q, r, w; t.Bounds(out p, out q, out r, out w); bool inside = p >= x0 && r <= x1 && q >= y0 && w <= y1;
            if (!inside && cross) foreach (Line l in box) if (G.Cross(l, e, false).Count > 0) { inside = true; break; } if (inside) sel.Add(e);
        }
    }
    void RightClick(int x, int y) {
        if (clicks.Count > 0 || chain != null || picks.Count > 0) { DoKey(Keys.Escape); return; } if (tool == "mirror" && !mirrorPick && HasEnt()) { DoKey(Keys.Enter); return; }
        ContextMenuStrip m = new ContextMenuStrip(); object h = Hit(x, y, true, true); if (tool != "select") { m.Items.Add("Done (Esc)", null, delegate { SetTool("select"); }); m.Items.Add("-"); } else if (h != null && !sel.Contains(h)) { sel.Clear(); sel.Add(h); Invalidate(); }
        if (tool == "select" && sel.Count > 0) { Con c = h as Con; if (c != null && c.IsDim && !c.driven) m.Items.Add("Edit dimension", null, delegate { StartEdit(c, false); }); if (HasEnt()) { m.Items.Add("Construction on/off (X)", null, delegate { ToggleCon(); }); m.Items.Add("Copy", null, delegate { Copy(); }); m.Items.Add("Mirror (M)", null, delegate { SetTool("mirror"); }); } m.Items.Add("Delete", null, delegate { Delete(); }); m.Items.Add("-"); }
        foreach (string[] t in new string[][] { new string[] { "Line (L)", "line" }, new string[] { "Rectangle (R)", "rect" }, new string[] { "Circle (C)", "circle" }, new string[] { "Dimension (D)", "dim" }, new string[] { "Trim (T)", "trim" } }) { string id = t[1]; m.Items.Add(t[0], null, delegate { SetTool(id); }); }
        m.Items.Add("-"); m.Items.Add("Zoom to fit (F6)", null, delegate { Fit(); }); m.Show(this, new Point(x, y));
    }

    // ---------- dimension edit box
    public void StartEdit(Con c, bool isNew) {
        if (c.driven) { Say("Reference dimension - it can't drive the sketch"); return; } editing = c; editNew = isNew; double x, y; c.Anchor(out x, out y); PointF p = S(x + c.lx, y + c.ly);
        tb.Text = c.t == CT.DAng ? FmtA(c.v) : Fmt(c.v); tb.Location = new Point((int)Math.Max(2, Math.Min(Width - tb.Width - 4, p.X - tb.Width / 2)), (int)Math.Max(2, Math.Min(Height - tb.Height - 4, p.Y - tb.Height / 2))); tb.Visible = true; tb.Focus(); tb.SelectAll(); Invalidate();
    }
    public void EndEdit(bool ok) {
        if (editing == null) return; Con c = editing; editing = null; string t = tb.Text; tb.Visible = false; if (IsHandleCreated && Form.ActiveForm != null) Focus(); Invalidate(); if (!ok || !s.cons.Contains(c)) return;
        if (t == (c.t == CT.DAng ? FmtA(c.v) : Fmt(c.v))) return; double v; if (!Expr.Eval(t, s.inch, c.t == CT.DAng, out v)) { Say("Can't read \"" + t + "\""); return; } SetDim(c, v);
    }

    // ---------- painting
    PointF[] Curve(Ent e, double t0, double t1) {
        Line l = e as Line; double x, y; if (l != null) { PointF[] q = new PointF[2]; At(l, t0, out x, out y); q[0] = S(x, y); At(l, t1, out x, out y); q[1] = S(x, y); return q; }
        double R = (e is Elli ? Math.Max(((Elli)e).a, ((Elli)e).b) : ((Round)e).r) * k, st = R < 2 ? .8 : 2 * Math.Acos(Math.Max(.7, 1 - .15 / R)); if (t1 < t0) t1 += G.TAU; int n = (int)Math.Min(6000, Math.Max(3, Math.Ceiling((t1 - t0) / st))); PointF[] p = new PointF[n + 1]; for (int i = 0; i <= n; i++) { At(e, t0 + (t1 - t0) * i / n, out x, out y); p[i] = S(x, y); } return p;
    }
    static double Full(Ent e) { return e is Line ? 1 : e is Arc ? ((Arc)e).Sweep : G.TAU; }
    void Stroke(Graphics g, Pen p, Ent e, double t0, double t1) {
        PointF[] q = Curve(e, t0, t1); RectangleF v = new RectangleF(-50, -50, Width + 100, Height + 100); float a = 1e9f, b = 1e9f, c = -1e9f, d = -1e9f; foreach (PointF f in q) { a = Math.Min(a, f.X); b = Math.Min(b, f.Y); c = Math.Max(c, f.X); d = Math.Max(d, f.Y); }
        if (c < v.Left || a > v.Right || d < v.Top || b > v.Bottom) return; if (c - a < 4000 && d - b < 4000) { g.DrawLines(p, q); return; }
        for (int i = 0; i + 1 < q.Length; i++) { PointF s0 = q[i], s1 = q[i + 1]; if (Clip(ref s0, ref s1, v)) g.DrawLine(p, s0, s1); }
    }
    static bool Clip(ref PointF a, ref PointF b, RectangleF r) {
        double t0 = 0, t1 = 1, dx = (double)b.X - a.X, dy = (double)b.Y - a.Y; double[] p = { -dx, dx, -dy, dy }, q = { a.X - r.Left, r.Right - a.X, a.Y - r.Top, r.Bottom - a.Y };
        for (int i = 0; i < 4; i++) { if (p[i] == 0) { if (q[i] < 0) return false; } else { double t = q[i] / p[i]; if (p[i] < 0) t0 = Math.Max(t0, t); else t1 = Math.Min(t1, t); } } if (t0 > t1) return false; PointF o = a; a = new PointF((float)(o.X + t0 * dx), (float)(o.Y + t0 * dy)); b = new PointF((float)(o.X + t1 * dx), (float)(o.Y + t1 * dy)); return true;
    }
    protected override void OnPaint(PaintEventArgs a) {
        Graphics g = a.Graphics; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit; if (showGrid) Grid(g); g.SmoothingMode = s.ents.Count > 4000 ? SmoothingMode.HighSpeed : SmoothingMode.AntiAlias; tags.Clear();
        if (shade && loops.Count > 0 && s.ents.Count < 6000) using (GraphicsPath gp = new GraphicsPath(FillMode.Alternate)) using (Brush br = new SolidBrush(Color.FromArgb(46, 60, 150, 230))) {
            foreach (List<KeyValuePair<Ent, bool>> l in loops) { List<PointF> p = new List<PointF>(); foreach (KeyValuePair<Ent, bool> q in l) { PointF[] c = Curve(q.Key, 0, Full(q.Key)); if (q.Value) Array.Reverse(c); p.AddRange(c); } if (p.Count > 2) { gp.StartFigure(); gp.AddPolygon(p.ToArray()); } } try { g.FillPath(br, gp); } catch (OverflowException) { } catch (OutOfMemoryException) { }
        }
        HashSet<object> hot = new HashSet<object>(picks); if (chain != null) foreach (Ent e in chain) hot.Add(e); Con hc = hover as Con; if (hc != null) foreach (Ent e in hc.e) hot.Add(e); foreach (object o in sel) if (o is Con) foreach (Ent e in ((Con)o).e) hot.Add(e);
        using (Pen pu = new Pen(Blue, 1.5f * sc), pd = new Pen(Ink, 1.6f * sc), ps = new Pen(Acc, 3f * sc), ph = new Pen(Color.FromArgb(120, 6, 150, 215), 4.5f * sc), pc = new Pen(Orange, 1.2f * sc), po = new Pen(Orange, 2.6f * sc)) {
            pc.DashPattern = new float[] { 6, 4 };
            foreach (Ent e in s.ents) { if (e is Pt) continue; if (e == hover && tool != "trim") Stroke(g, ph, e, 0, Full(e)); Stroke(g, sel.Contains(e) ? ps : hot.Contains(e) ? po : e.con ? pc : e.Det ? pd : pu, e, 0, Full(e)); }
            if (tool == "trim" && hover is Ent) { double lo, hi; List<KeyValuePair<double, Ent>> c; if (TrimSpan((Ent)hover, WX(mx), WY(my), out lo, out hi, out c)) using (Pen r = new Pen(Color.FromArgb(220, 40, 40), 3.4f * sc)) Stroke(g, r, (Ent)hover, lo, hi); }
        }
        if (s.pts.Count < 4000) Points(g, hot); if (showDims) foreach (Con c in s.cons) if (c.IsDim && c != editing) DrawDim(g, c, sel.Contains(c) || c == hover); if (showCons && s.cons.Count < 1500) Glyphs(g);
        Preview(g); if (boxSel && down && moved) { bool cr = mx < dx0; Rectangle r = Rectangle.FromLTRB(Math.Min(dx0, mx), Math.Min(dy0, my), Math.Max(dx0, mx), Math.Max(dy0, my)); Color c = cr ? Color.FromArgb(60, 160, 60) : Acc; using (Brush b = new SolidBrush(Color.FromArgb(30, c))) g.FillRectangle(b, r); using (Pen p = new Pen(c)) { if (cr) p.DashStyle = DashStyle.Dash; g.DrawRectangle(p, r); } }
        if (s.ents.Count == 0 && tool == "select" && !help) { string t = "Press L for line, R for rectangle, C for circle, D to dimension.   F1 shows all shortcuts"; SizeF z = g.MeasureString(t, Font); g.DrawString(t, Font, Brushes.Gray, (Width - z.Width) / 2, Height - z.Height - 14 * sc); }
        if (msg != "") { SizeF z = g.MeasureString(msg, Font); RectangleF r = new RectangleF((Width - z.Width) / 2 - 12 * sc, 12 * sc, z.Width + 24 * sc, z.Height + 10 * sc); using (Brush b = new SolidBrush(Color.FromArgb(235, 50, 58, 68))) g.FillRectangle(b, r); g.DrawString(msg, Font, Brushes.White, r.X + 12 * sc, r.Y + 5 * sc); }
        if (help) Help(g);
    }
    void Grid(Graphics g) {
        double st = GridStep(), mj = st * (s.inch && st < 25 ? 4 : 5); using (Pen a = new Pen(Color.FromArgb(234, 237, 241)), b = new Pen(Color.FromArgb(214, 219, 226)), x = new Pen(Color.FromArgb(214, 90, 90)), y = new Pen(Color.FromArgb(80, 170, 90)))
            for (int pass = 0; pass < 2; pass++) { double q = pass == 0 ? st : mj; for (double i = Math.Ceiling(WX(0) / q); i * q <= WX(Width); i++) { float p = (float)SX(i * q); g.DrawLine(pass == 0 ? a : i == 0 ? y : b, p, 0, p, Height); } for (double i = Math.Ceiling(WY(Height) / q); i * q <= WY(0); i++) { float p = (float)SY(i * q); g.DrawLine(pass == 0 ? a : i == 0 ? x : b, 0, p, Width, p); } }
    }
    void Points(Graphics g, HashSet<object> hot) {
        HashSet<P> cen = new HashSet<P>(), alone = new HashSet<P>(); foreach (Ent e in s.ents) { if (G.Centre(e) != null) cen.Add(G.Centre(e)); if (e is Pt) alone.Add(((Pt)e).p); }
        using (Pen u = new Pen(Blue, 1.2f * sc), d = new Pen(Ink, 1.2f * sc), r = new Pen(Color.FromArgb(200, 60, 0), 1.4f * sc)) foreach (P p in s.pts) {
            PointF q = S(p.x, p.y); if (q.X < -9 || q.Y < -9 || q.X > Width + 9 || q.Y > Height + 9) continue; float z = 2.6f * sc; bool big = p == hover || sel.Contains(p) || hot.Contains(p); Pen pen = p.Det ? d : u;
            if (p == s.origin) { using (Pen o = new Pen(Color.FromArgb(120, 120, 120), 1.4f * sc)) g.DrawEllipse(o, q.X - 4 * sc, q.Y - 4 * sc, 8 * sc, 8 * sc); }
            if (big) { z = 5 * sc; using (Brush b = new SolidBrush(sel.Contains(p) ? Acc : Color.FromArgb(150, 6, 150, 215))) g.FillEllipse(b, q.X - z, q.Y - z, 2 * z, 2 * z); continue; }
            if (p.deg > 0) { if (p.cutDeg == 1) { z = 3.6f * sc; g.FillEllipse(Brushes.White, q.X - z, q.Y - z, 2 * z, 2 * z); g.DrawEllipse(r, q.X - z, q.Y - z, 2 * z, 2 * z); } else using (Brush b = new SolidBrush(pen.Color)) g.FillEllipse(b, q.X - z, q.Y - z, 2 * z, 2 * z); }
            else if (cen.Contains(p) || alone.Contains(p)) { z = (alone.Contains(p) ? 4 : 3) * sc; g.DrawLine(pen, q.X - z, q.Y, q.X + z, q.Y); g.DrawLine(pen, q.X, q.Y - z, q.X, q.Y + z); }
        }
    }
    void Glyphs(Graphics g) {
        Dictionary<object, int> cnt = new Dictionary<object, int>(); foreach (Con c in s.cons) {
            if (c.IsDim || c.t == CT.EqOff || c.t == CT.MirEl || c.t == CT.On && c.p[0].deg == 0) continue; List<object> at = new List<object>(); foreach (Ent e in c.e) at.Add(e); if (c.t == CT.On || c.t == CT.Mid || c.e.Length == 0) { at.Clear(); at.Add(c.p[0]); } if (c.t == CT.Sym) { at.Clear(); at.Add(c.p[1]); } if (c.t == CT.Tan) { at.Clear(); object sh = Solver.Shared(c.e[0], c.e[1]); at.Add(sh ?? c.e[1]); }
            foreach (object o in at) {
                double x, y; PointF n = new PointF(0, -1); if (o is P) { x = ((P)o).x; y = ((P)o).y; n = new PointF(.7f, .7f); } else { ((Ent)o).Mid(out x, out y); if (o is Line) { Line l = (Line)o; double L = Math.Max(l.Len, 1e-9); n = new PointF((float)((l.b.y - l.a.y) / L), (float)((l.b.x - l.a.x) / L)); if (n.Y > .01f || Math.Abs(n.Y) <= .01f && n.X < 0) n = new PointF(-n.X, -n.Y); if (l.Len * k < 30 * sc) continue; } }
                int i; cnt.TryGetValue(o, out i); cnt[o] = i + 1; PointF p = S(x, y); float w = 13 * sc; RectangleF r = new RectangleF(p.X + n.X * 14 * sc - w / 2 + (Math.Abs(n.Y) > .5 ? i * (w + 2 * sc) : 0), p.Y + n.Y * 14 * sc - w / 2 + (Math.Abs(n.Y) > .5 ? 0 : i * (w + 2 * sc)), w, w);
                if (r.Right < 0 || r.Bottom < 0 || r.X > Width || r.Y > Height) continue; bool on = c == hover || sel.Contains(c); using (Brush b = new SolidBrush(on ? Color.FromArgb(255, 190, 228, 246) : Color.FromArgb(215, 255, 255, 255))) g.FillRectangle(b, r); Icons.Draw(g, Icons.Of(c.t), r, on ? Acc : Color.FromArgb(90, 100, 112)); tags.Add(new KeyValuePair<RectangleF, Con>(r, c));
            }
        }
    }
    void Arrow(Graphics g, Brush b, PointF p, double dx, double dy) { double n = G.Hyp(dx, dy); if (n < 1e-6) return; dx /= n; dy /= n; float L = 8 * sc, w = 2.8f * sc; g.FillPolygon(b, new PointF[] { p, new PointF((float)(p.X - dx * L - dy * w), (float)(p.Y - dy * L + dx * w)), new PointF((float)(p.X - dx * L + dy * w), (float)(p.Y - dy * L - dx * w)) }); }
    void DrawDim(Graphics g, Con c, bool hot) {
        double ax, ay; c.Anchor(out ax, out ay); PointF L = S(ax + c.lx, ay + c.ly); Color col = hot ? Acc : c.driven ? Color.Gray : Color.FromArgb(70, 78, 88); string t = c.t == CT.DAng ? FmtA(c.Measure()) + "\u00B0" : Fmt(c.driven ? c.Measure() : c.v); if (c.t == CT.DD) t = "\u00D8" + t; if (c.t == CT.DR) t = "R" + t; if (c.driven) t = "(" + t + ")";
        using (Pen p = new Pen(col, 1f * sc)) using (Brush b = new SolidBrush(col)) {
            if (c.t == CT.DR || c.t == CT.DD) {
                Round r = (Round)c.e[0]; double d = G.Hyp(c.lx, c.ly); if (d < 1e-9) d = 1; double ux = c.lx / d, uy = c.ly / d; PointF e = S(r.c.x + ux * r.r, r.c.y + uy * r.r); if (c.t == CT.DD) { PointF o = S(r.c.x - ux * r.r, r.c.y - uy * r.r); g.DrawLine(p, o, e); Arrow(g, b, o, -ux, uy); if (d > r.r) g.DrawLine(p, e, L); } else g.DrawLine(p, d > r.r ? e : S(r.c.x, r.c.y), d > r.r ? L : e); Arrow(g, b, e, c.t == CT.DR && d > r.r ? -ux : ux, c.t == CT.DR && d > r.r ? uy : -uy);
            } else if (c.t == CT.DAng) {
                Line a = (Line)c.e[0], m = c.e.Length > 1 ? (Line)c.e[1] : null; double s1 = (c.f & 1) != 0 ? Math.PI : 0, st = m == null ? 0 : Math.Atan2(a.b.y - a.a.y, a.b.x - a.a.x) + s1, sw = c.Measure() * ((c.f & 4) != 0 ? -1 : 1), R = Math.Max(G.Hyp(c.lx, c.ly), 1e-6); if (sw < 0) { st += sw; sw = -sw; }
                P ce = new P(ax, ay); Arc q = new Arc(ce, new P(ax + R * Math.Cos(st), ay + R * Math.Sin(st)), new P(ax + R * Math.Cos(st + sw), ay + R * Math.Sin(st + sw)), R); if (sw > 1e-6) { Stroke(g, p, q, 0, q.Sweep); Arrow(g, b, S(q.a.x, q.a.y), Math.Sin(st), Math.Cos(st)); Arrow(g, b, S(q.b.x, q.b.y), -Math.Sin(st + sw), -Math.Cos(st + sw)); }
                if (m == null) g.DrawLine(p, S(ax, ay), S(ax + R * 1.15, ay));
            } else {
                double x0, y0, x1, y1, ux, uy; Elli z0 = c.e.Length > 0 ? c.e[0] as Elli : null; if (z0 != null) { double m = c.t == CT.DEa ? z0.a : 0, n = c.t == CT.DEa ? 0 : z0.b; z0.World(-m, -n, out x0, out y0); z0.World(m, n, out x1, out y1); } else { x0 = c.p[0].x; y0 = c.p[0].y; x1 = y1 = 0; }
                if (z0 != null) { } else if (c.t == CT.DPL) G.Foot((Line)c.e[0], x0, y0, out x1, out y1); else { x1 = c.p[1].x; y1 = c.p[1].y; }
                if (c.t == CT.DX) { ux = 1; uy = 0; } else if (c.t == CT.DY) { ux = 0; uy = 1; } else { double d = Math.Max(G.Hyp(x1 - x0, y1 - y0), 1e-12); ux = (x1 - x0) / d; uy = (y1 - y0) / d; }
                double nx = -uy, ny = ux, lx = ax + c.lx, ly = ay + c.ly, o0 = (lx - x0) * nx + (ly - y0) * ny, o1 = (lx - x1) * nx + (ly - y1) * ny; PointF a = S(x0, y0), b2 = S(x1, y1), p0 = S(x0 + nx * o0, y0 + ny * o0), p1 = S(x1 + nx * o1, y1 + ny * o1);
                using (Pen f = new Pen(Color.FromArgb(150, col), 1f * sc)) { g.DrawLine(f, a, p0); g.DrawLine(f, b2, p1); } g.DrawLine(p, p0, p1); double len = G.Hyp(p1.X - p0.X, p1.Y - p0.Y), vx_ = p1.X - p0.X, vy_ = p1.Y - p0.Y; double sg = len < 26 * sc ? -1 : 1; Arrow(g, b, p0, -vx_ * sg, -vy_ * sg); Arrow(g, b, p1, vx_ * sg, vy_ * sg);
                double tt = len < 1e-6 ? 0 : ((L.X - p0.X) * vx_ + (L.Y - p0.Y) * vy_) / len / len; if (tt < 0) g.DrawLine(p, p0, L); else if (tt > 1) g.DrawLine(p, p1, L);
            }
            SizeF z = g.MeasureString(t, Font); RectangleF R2 = new RectangleF(L.X - z.Width / 2, L.Y - z.Height / 2, z.Width, z.Height); using (Brush w = new SolidBrush(Color.FromArgb(235, BackColor))) g.FillRectangle(w, R2.X + 2, R2.Y + 1, R2.Width - 4, R2.Height - 2); g.DrawString(t, Font, b, R2.X, R2.Y); tags.Add(new KeyValuePair<RectangleF, Con>(R2, c));
        }
    }
    void Preview(Graphics g) {
        List<Ent> o = new List<Ent>(); Snap c = cur; string why = null, tip = null; bool draws = !(tool == "select" || tool == "trim" || tool == "dim" || tool == "mirror" || tool == "fillet" || tool == "offset" || tool.StartsWith("c:"));
        if (arcDrag && moved) o = TanArc(cur, false); else if (tool == "fillet") { double r; if (hover is P && Typed(0, out r) && r > 0 && !Fillet((P)hover, r, false, o, out why)) tip = why; }
        else if (tool == "offset" && chain != null) { double sd = OffsetSide(WX(mx), WY(my)), v, d = Typed(0, out v) ? Math.Abs(v) * (sd < 0 ? -1 : 1) : OffSnap(sd); flds[0].val = Math.Abs(d); o = Offset(d, false, out why); if (o.Count == 0) tip = why; }
        else if (tool == "paste" && clip != null) o = PasteAt(cur).ents; else if (draws) { c = Adjust(cur); if (clicks.Count > 0) o = Make(c, false); }
        using (Pen p = new Pen(Acc, 1.8f * sc), d = new Pen(Orange, 1.1f * sc)) { d.DashPattern = new float[] { 5, 4 }; foreach (Ent e in o) if (!(e is Pt)) Stroke(g, e.con || conMode && tool != "paste" ? d : p, e, 0, Full(e)); }
        if (tool == "dim" && dimPrev != null) DrawDimNoTag(g, dimPrev); if (drag != null && dropOn != null) Mark(g, dropOn.x, dropOn.y, "Endpoint");
        if (draws) { if (clicks.Count > 0) { PointF q = S(clicks[0].x, clicks[0].y); using (Brush b = new SolidBrush(Acc)) g.FillEllipse(b, q.X - 3 * sc, q.Y - 3 * sc, 6 * sc, 6 * sc); } if (c.kind != "") Mark(g, c.x, c.y, c.kind); else { PointF q = S(c.x, c.y); using (Brush b = new SolidBrush(Acc)) g.FillEllipse(b, q.X - 2.5f * sc, q.Y - 2.5f * sc, 5 * sc, 5 * sc); } if ((c.h || c.v) && clicks.Count > 0) { PointF q = S(c.x, c.y); RectangleF r = new RectangleF(q.X - 24 * sc, q.Y - 24 * sc, 15 * sc, 15 * sc); g.FillRectangle(Brushes.White, r); Icons.Draw(g, c.h ? "hor" : "ver", r, Acc); } }
        if (flds.Count > 0 && (tool != "fillet" || true)) {
            float x = mx + 20 * sc, y = my + 20 * sc, w = 0, h = 24 * sc; foreach (Fld f in flds) w = Math.Max(w, g.MeasureString(f.name, Font).Width); float bw = 78 * sc; if (x + w + bw + 10 * sc > Width) x = mx - w - bw - 26 * sc; if (y + h * flds.Count > Height) y = my - h * flds.Count - 16 * sc;
            for (int i = 0; i < flds.Count; i++) { Fld f = flds[i]; RectangleF r = new RectangleF(x + w + 4 * sc, y + i * (h + 2 * sc), bw, h); using (Brush b = new SolidBrush(Color.FromArgb(225, 247, 248, 250))) g.FillRectangle(b, x - 2 * sc, r.Y, w + 6 * sc, h); g.DrawString(f.name, Font, Brushes.DimGray, x, r.Y + 3 * sc); g.FillRectangle(Brushes.White, r); using (Pen p = new Pen(i == fa ? Acc : Color.Silver, (i == fa ? 2 : 1) * sc)) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
                string t = f.text != "" ? f.text : (f.ang ? FmtA(f.val) + "\u00B0" : Fmt(f.val)); SizeF z = g.MeasureString(t, Font); if (i == fa && (f.text == "" || fresh)) using (Brush b = new SolidBrush(Color.FromArgb(200, 228, 246))) g.FillRectangle(b, r.X + 4 * sc, r.Y + 4 * sc, z.Width, z.Height - 2 * sc); g.DrawString(t, f.text != "" ? new Font(Font, FontStyle.Bold) : Font, Brushes.Black, r.X + 4 * sc, r.Y + 3 * sc); }
            if (tip != null) g.DrawString(tip, Font, Brushes.Firebrick, x, y + flds.Count * (h + 3 * sc));
        }
    }
    void DrawDimNoTag(Graphics g, Con c) { DrawDim(g, c, true); tags.RemoveAt(tags.Count - 1); }
    void Mark(Graphics g, double x, double y, string kind) {
        PointF q = S(x, y); float z = 6 * sc; using (Pen p = new Pen(Color.FromArgb(230, 110, 0), 1.8f * sc)) { if (kind == "Midpoint") g.DrawPolygon(p, new PointF[] { new PointF(q.X, q.Y - z), new PointF(q.X + z, q.Y + z), new PointF(q.X - z, q.Y + z) }); else if (kind == "Intersection" || kind == "On curve") { g.DrawLine(p, q.X - z, q.Y - z, q.X + z, q.Y + z); g.DrawLine(p, q.X - z, q.Y + z, q.X + z, q.Y - z); } else if (kind == "Center" || kind == "Origin" || kind == "Quadrant") g.DrawEllipse(p, q.X - z, q.Y - z, 2 * z, 2 * z); else g.DrawRectangle(p, q.X - z, q.Y - z, 2 * z, 2 * z); }
        g.DrawString(kind, Font, Brushes.DimGray, q.X + 9 * sc, q.Y - 22 * sc);
    }
    void Help(Graphics g) {
        string[] l = { "DRAW", "L  Line (drag from the last point = tangent arc)", "R  Rectangle  (R again = from centre)", "C  Circle      E  Oval", "A  3-point arc  (A again = centre arc)", "S  Slot", "G  Polygon", "P  Point", "X  Construction line on/off", "", "TYPE SIZES WHILE DRAWING", "Just type a number.  Tab = next box.  Enter = accept", "Works: 25.4/2   10mm   1 1/2   3/8\"", "Hold Ctrl = no snapping",
            "CHANGE", "D  Dimension (double-click it later to edit)", "T  Trim", "O  Offset", "F  Fillet (round a corner)", "M  Mirror", "H  Horizontal / vertical", "Ctrl+C / Ctrl+V  Copy, paste", "Ctrl+Z / Ctrl+Y  Undo, redo", "Del  Delete        Esc  Finish / cancel", "VIEW", "Wheel  Zoom        Middle or right drag  Pan", "F6 or double middle-click  Zoom to fit", "Blue = can still move.  Black = fully defined.  Hollow dot = open end" };
        float w = 800 * sc, h = 330 * sc, z = Math.Min(1, Math.Min((Width - 20) / w, (Height - 20) / h)); GraphicsState st = g.Save(); g.TranslateTransform((Width - w * z) / 2, (Height - h * z) / 2); g.ScaleTransform(z, z);
        using (Brush b = new SolidBrush(Color.FromArgb(248, 255, 255, 255))) g.FillRectangle(b, 0, 0, w, h); using (Pen p = new Pen(Color.Silver)) g.DrawRectangle(p, 0, 0, w, h); using (Font f = new Font(Font, FontStyle.Bold)) for (int i = 0; i < l.Length; i++) { bool hd = l[i].Length > 2 && l[i] == l[i].ToUpper() && char.IsLetter(l[i][1]); g.DrawString(l[i], hd ? f : Font, hd ? Brushes.SteelBlue : Brushes.Black, (i < 14 ? 18 : 380) * sc, (14 + (i % 14) * 21.5f) * sc); } g.Restore(st);
    }
}
