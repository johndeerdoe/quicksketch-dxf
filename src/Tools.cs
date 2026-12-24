// Drawing tools: snapping, live geometry construction, trim / offset / fillet / mirror, constraints and dimensions.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

public class Snap {
    public double x, y; public P pt; public Ent on, on2; public Line mid; public bool h, v; public string kind = "";
    public Snap(double x, double y) { this.x = x; this.y = y; }
}
public class Fld { public string name, text = ""; public double val; public bool ang, num; public Fld(string n) { name = n; } }

public partial class Canvas {
    public Sketch s = new Sketch(); public string tool = "select"; public HashSet<object> sel = new HashSet<object>();
    List<Snap> clicks = new List<Snap>(); public List<Fld> flds = new List<Fld>(); int fa; List<Con> pend = new List<Con>(); List<Con> pendDims = new List<Con>();
    Ent lastSeg; double sweepAcc, lastAng; public Snap cur = new Snap(0, 0); public bool conMode, snapGrid = true, showGrid = true, showCons = true, showDims = true, shade = true;
    string filletR = "5", polyN = "6"; List<Ent> chain; bool chainClosed; List<bool> chainRev; Sketch clip; double clipX, clipY;
    List<object> picks = new List<object>(); Con dimPrev; public bool ctrl;

    // ---------- number formatting / fields
    public string Fmt(double mm) { return s.inch ? (mm / 25.4).ToString("0.####", CultureInfo.InvariantCulture) : mm.ToString("0.###", CultureInfo.InvariantCulture); }
    public static string FmtA(double r) { return (r * 180 / Math.PI).ToString("0.###", CultureInfo.InvariantCulture); }
    bool Typed(int i, out double v) {
        v = 0; if (i >= flds.Count || flds[i].text == "") return false; Fld f = flds[i];
        if (f.num) { int n; if (!int.TryParse(f.text, out n)) return false; v = n; return n >= 3 && n <= 64; }
        return Expr.Eval(f.text, s.inch, f.ang, out v) && (f.ang || Math.Abs(v) > 1e-9);
    }
    bool Has(int i) { double v; return Typed(i, out v); }
    void Fields(params string[] n) {
        flds.Clear(); fa = 0;
        foreach (string x in n) { Fld f = new Fld(x); f.ang = x == "Angle"; f.num = x == "Sides"; if (f.num) f.text = polyN; flds.Add(f); }
    }
    void Stage() {
        int n = clicks.Count; Fields();
        switch (tool) {
            case "line": if (n == 1) Fields("Length", "Angle"); break;
            case "rect": case "crect": if (n == 1) Fields("Width", "Height"); break;
            case "circle": if (n == 1) Fields("Diameter"); break;
            case "arc3": if (n == 1) Fields("Length", "Angle"); else if (n == 2) Fields("Radius"); break;
            case "arcc": if (n == 1) Fields("Radius", "Angle"); else if (n == 2) Fields("Angle"); break;
            case "slot": if (n == 1) Fields("Length", "Angle"); else if (n == 2) Fields("Width"); break;
            case "ellipse": if (n == 1) Fields("Width", "Angle"); else if (n == 2) Fields("Height"); break;
            case "poly": if (n == 1) Fields("Radius", "Sides"); break;
            case "fillet": Fields("Radius"); flds[0].text = filletR; fresh = true; break;
            case "offset": if (chain != null) Fields("Distance"); break;
        }
    }
    bool fresh;      // the next keystroke replaces the prefilled text

    // ---------- snapping
    public Snap SnapAt(double mx, double my, Snap from, HashSet<P> skip) {
        double x = WX(mx), y = WY(my), tol = 9 * sc / k; Snap o = new Snap(x, y); if (ctrl) return o;
        P bp = null; double bd = tol * 1.15;
        foreach (P p in s.pts) { if (skip != null && skip.Contains(p)) continue; double d = G.Hyp(p.x - x, p.y - y); if (d < bd) { bd = d; bp = p; } }
        if (bp != null) { o.x = bp.x; o.y = bp.y; o.pt = bp; o.kind = bp == s.origin ? "Origin" : bp.deg == 0 ? "Center" : "Endpoint"; HV(o, from, 1e-9); return o; }
        List<Ent> near = new List<Ent>();
        foreach (Ent e in s.ents) { if (e is Pt || skip != null && Array.Exists(e.Pts, skip.Contains)) continue; if (e.Dist(x, y) < tol) near.Add(e); }
        if (near.Count < 40) for (int i = 0; i < near.Count; i++) for (int j = i + 1; j < near.Count; j++) foreach (double[] q in G.Cross(near[i], near[j], false))
            if (G.Hyp(q[0] - x, q[1] - y) < tol) { o.x = q[0]; o.y = q[1]; o.on = near[i]; o.on2 = near[j]; o.kind = "Intersection"; HV(o, from, 1e-9); return o; }
        foreach (Ent e in near) {
            Line l = e as Line; if (l != null) { double a, b; l.Mid(out a, out b); if (G.Hyp(a - x, b - y) < tol) { o.x = a; o.y = b; o.mid = l; o.kind = "Midpoint"; HV(o, from, 1e-9); return o; } }
            Elli el = e as Elli; if (el != null) for (int q = 0; q < 4; q++) { double a, b; el.World(q == 0 ? el.a : q == 2 ? -el.a : 0, q == 1 ? el.b : q == 3 ? -el.b : 0, out a, out b); if (G.Hyp(a - x, b - y) < tol) { o.x = a; o.y = b; o.on = el; o.kind = "Quadrant"; HV(o, from, 1e-9); return o; } }
            Round r = e as Round;
            if (r != null) for (int q = 0; q < 4; q++) { double a = r.c.x + r.r * (q == 0 ? 1 : q == 2 ? -1 : 0), b = r.c.y + r.r * (q == 1 ? 1 : q == 3 ? -1 : 0); if (G.Hyp(a - x, b - y) < tol && r.Dist(a, b) < 1e-6) { o.x = a; o.y = b; o.on = r; o.kind = "Quadrant"; HV(o, from, 1e-9); return o; } }
        }
        HV(o, from, 6 * sc / k);
        Ent on = null; double od = tol; foreach (Ent e in near) { double d = e.Dist(x, y); if (d < od) { od = d; on = e; } }
        if (on != null) {
            if (o.h || o.v) {
                Line ray = new Line(new P(from.x, from.y), new P(from.x + (o.h ? 1 : 0), from.y + (o.v ? 1 : 0)));
                foreach (double[] q in G.Cross(ray, on, true)) if (G.Hyp(q[0] - x, q[1] - y) < tol * 1.5 && on.Dist(q[0], q[1]) < 1e-6) { o.x = q[0]; o.y = q[1]; o.on = on; o.kind = "On curve"; return o; }
            }
            double nx, ny; on.Near(x, y, out nx, out ny); o.h = o.v = false; o.x = nx; o.y = ny; o.on = on; o.kind = "On curve"; return o;
        }
        if (snapGrid) { double g = GridStep(); if (!o.v) o.x = Math.Round(x / g) * g; if (!o.h) o.y = Math.Round(y / g) * g; HV(o, from, 1e-9); }
        return o;
    }
    void HV(Snap o, Snap from, double tol) {
        o.h = o.v = false; if (from == null) return; double dx = Math.Abs(o.x - from.x), dy = Math.Abs(o.y - from.y);
        if (dx < 1e-9 && dy < 1e-9) return;
        if (dy <= tol && dx > dy) { o.h = true; if (o.pt == null) o.y = from.y; } else if (dx <= tol && dy > dx) { o.v = true; if (o.pt == null) o.x = from.x; }
    }

    // Apply typed values to the mouse position and refresh the live read-outs.
    Snap Adjust(Snap m) {
        if (clicks.Count == 0 || flds.Count == 0) return m;
        Snap a = clicks[0], b = clicks[clicks.Count - 1]; double dx = m.x - b.x, dy = m.y - b.y, L = G.Hyp(dx, dy), an = Math.Atan2(dy, dx), v, w; bool t0, t1; Snap r = m;
        switch (tool) {
            case "rect": case "crect":
                double q = tool == "crect" ? 2 : 1; t0 = Typed(0, out v); t1 = Typed(1, out w); flds[0].val = Math.Abs(dx) * q; flds[1].val = Math.Abs(dy) * q;
                if (t0 || t1) r = new Snap(t0 ? b.x + (dx < 0 ? -1 : 1) * Math.Abs(v) / q : m.x, t1 ? b.y + (dy < 0 ? -1 : 1) * Math.Abs(w) / q : m.y); return r;
            case "circle": t0 = Typed(0, out v); flds[0].val = 2 * L; return t0 ? new Snap(b.x + Math.Abs(v) / 2 * Math.Cos(an), b.y + Math.Abs(v) / 2 * Math.Sin(an)) : m;
            case "poly": t0 = Typed(0, out v); flds[0].val = L; return t0 ? new Snap(b.x + Math.Abs(v) * Math.Cos(an), b.y + Math.Abs(v) * Math.Sin(an)) : m;
            case "arc3": if (clicks.Count == 2) return m; break;
            case "arcc": if (clicks.Count == 2) {
                    double now = Math.Atan2(m.y - a.y, m.x - a.x); sweepAcc += G.Wrap(now - lastAng); lastAng = now; if (sweepAcc > G.TAU) sweepAcc -= G.TAU; if (sweepAcc < -G.TAU) sweepAcc += G.TAU;
                    flds[0].val = Math.Abs(sweepAcc); return m;
                } break;
            case "slot": case "ellipse": if (clicks.Count == 2) {
                    double wd = 2 * Math.Abs(G.Side(new Line(new P(a.x, a.y), new P(b.x, b.y)), m.x, m.y)); flds[0].val = Typed(0, out v) ? Math.Abs(v) : wd; return m;
                } break;
            case "offset": case "fillet": return m;
        }
        double hf = tool == "ellipse" ? .5 : 1; t0 = Typed(0, out v); t1 = Typed(1, out w); v *= hf; flds[0].val = L / hf; flds[1].val = an;
        if (t0 || t1) {
            double l = t0 ? Math.Abs(v) : L, g = t1 ? w : an; if (!t0 && t1) l = Math.Max(0, dx * Math.Cos(w) + dy * Math.Sin(w));
            r = new Snap(b.x + l * Math.Cos(g), b.y + l * Math.Sin(g)); if (!t1) { r.h = m.h; r.v = m.v; }
            else { if (Math.Abs(Math.Sin(w)) < 1e-9) { r.h = true; r.y = b.y; } if (Math.Abs(Math.Cos(w)) < 1e-9) { r.v = true; r.x = b.x; } }
        }
        return r;
    }

    // ---------- building geometry (the same code draws the preview and commits the result)
    P Mk(Snap q, bool commit) {
        if (!commit) return new P(q.x, q.y); if (q.pt != null) return q.pt;
        P p = new P(q.x, q.y); if (q.mid != null) pend.Add(Con.PE(CT.Mid, p, q.mid)); if (q.on != null) pend.Add(Con.PE(CT.On, p, q.on)); if (q.on2 != null) pend.Add(Con.PE(CT.On, p, q.on2));
        q.pt = p; return p;
    }
    void Dim(Con c, double lx, double ly) { c.Orient(); c.v = c.Measure(); c.lx = lx; c.ly = ly; pendDims.Add(c); }
    static bool Same(P a, P b) { return a == b || G.Hyp(a.x - b.x, a.y - b.y) < 1e-7; }
    List<Ent> Make(Snap c, bool commit) {
        pend.Clear(); pendDims.Clear(); List<Ent> o = new List<Ent>(); int n = clicks.Count; double off = 26 * sc / k, v;
        if (tool == "point") { P p = Mk(c, commit); o.Add(new Pt(p)); return o; }
        if (n == 0) return o; Snap s0 = clicks[0], s1 = clicks[n - 1];
        switch (tool) {
            case "line": case "arc3": case "slot": case "ellipse":
                if (n == 1) {
                    if (G.Hyp(c.x - s0.x, c.y - s0.y) < 1e-6) return o; if (tool != "line" && commit) return o;
                    Line l = new Line(Mk(s0, commit), Mk(c, commit)); if (tool != "line") l.con = true; o.Add(l);
                    if (c.h) pend.Add(Con.E(CT.Hor, l)); if (c.v) pend.Add(Con.E(CT.Ver, l));
                    if (Has(1) && !c.h && !c.v) { Con g = Con.E(CT.DAng, l); Dim(g, off * 1.6, off * .5); }
                    if (Has(0)) { double nx = -(c.y - s0.y) / l.Len, ny = (c.x - s0.x) / l.Len; Dim(Con.Pp(CT.DLin, l.a, l.b), nx * off, ny * off); }
                    return o;
                }
                if (tool == "arc3") {
                    double cx, cy; bool left = G.Side(new Line(new P(s0.x, s0.y), new P(s1.x, s1.y)), c.x, c.y) > 0, big = false; double r;
                    if (!G.Circum(s0.x, s0.y, s1.x, s1.y, c.x, c.y, out cx, out cy)) return o;
                    big = G.Side(new Line(new P(s0.x, s0.y), new P(s1.x, s1.y)), cx, cy) > 0 == left; r = G.Hyp(cx - s0.x, cy - s0.y); flds[0].val = r;
                    if (Typed(0, out v)) {
                        double h = G.Hyp(s1.x - s0.x, s1.y - s0.y); if (v < h / 2) { if (commit) Say("Radius must be at least " + Fmt(h / 2)); return o; } r = v;
                        double d = Math.Sqrt(Math.Max(0, r * r - h * h / 4)) * (big == left ? 1 : -1); cx = (s0.x + s1.x) / 2 - (s1.y - s0.y) / h * d; cy = (s0.y + s1.y) / 2 + (s1.x - s0.x) / h * d;
                    }
                    P a = Mk(s0, commit), b = Mk(s1, commit); Arc arc = left ? new Arc(new P(cx, cy), b, a, r) : new Arc(new P(cx, cy), a, b, r); o.Add(arc);
                    if (Has(0)) Dim(Con.E(CT.DR, arc), (c.x - cx) * .6, (c.y - cy) * .6); else if (commit && c.pt != null) pend.Add(Con.PE(CT.On, c.pt, arc)); return o;
                }
                if (tool == "ellipse") {
                    double au = s1.x - s0.x, aw = s1.y - s0.y, la_ = G.Hyp(au, aw), eb = flds[0].val / 2; if (eb < 1e-6 || la_ < 1e-6) return o;
                    Elli el = new Elli(Mk(s0, commit), au, aw, eb); o.Add(el); if (s1.h) pend.Add(Con.E(CT.Hor, el)); if (s1.v) pend.Add(Con.E(CT.Ver, el)); if (commit && s1.pt != null) pend.Add(Con.PE(CT.On, s1.pt, el));
                    if (slotL) Dim(Con.E(CT.DEa, el), aw / la_ * (eb + off), -au / la_ * (eb + off)); if (Has(0)) Dim(Con.E(CT.DEb, el), au / la_ * (la_ + off), aw / la_ * (la_ + off)); return o;
                }
                double sl = G.Hyp(s1.x - s0.x, s1.y - s0.y), hw = flds[0].val / 2; if (hw < 1e-6 || sl < 1e-6) return o;
                double ux = (s1.x - s0.x) / sl, uy = (s1.y - s0.y) / sl, px = -uy * hw, py = ux * hw; P c0 = Mk(s0, commit), c1 = Mk(s1, commit);
                P e0 = new P(s0.x + px, s0.y + py), e1 = new P(s0.x - px, s0.y - py), f0 = new P(s1.x + px, s1.y + py), f1 = new P(s1.x - px, s1.y - py);
                Line la = new Line(e1, f1), lb = new Line(f0, e0), lc = new Line(c0, c1); Arc a0 = new Arc(c0, e0, e1, hw), a1 = new Arc(c1, f1, f0, hw); lc.con = true;
                o.AddRange(new Ent[] { la, a1, lb, a0, lc }); foreach (Line l in new Line[] { la, lb }) { pend.Add(Con.E(CT.Tan, l, a0)); pend.Add(Con.E(CT.Tan, l, a1)); } pend.Add(Con.E(CT.Eq, a0, a1));
                if (s1.h) pend.Add(Con.E(CT.Hor, lc)); if (s1.v) pend.Add(Con.E(CT.Ver, lc));
                if (slotL) Dim(Con.Pp(CT.DLin, c0, c1), -uy * (hw + off), ux * (hw + off)); if (Has(0)) Dim(Con.E(CT.DD, a1), ux * (hw + off), uy * (hw + off)); return o;
            case "rect": case "crect":
                bool ctr = tool == "crect"; double x0 = ctr ? 2 * s0.x - c.x : s0.x, y0 = ctr ? 2 * s0.y - c.y : s0.y; if (Math.Abs(c.x - x0) < 1e-6 || Math.Abs(c.y - y0) < 1e-6) return o;
                P r0 = ctr ? new P(x0, y0) : Mk(s0, commit), r2 = Mk(c, commit), r1 = new P(c.x, y0), r3 = new P(x0, c.y);
                Line[] R = { new Line(r0, r1), new Line(r1, r2), new Line(r2, r3), new Line(r3, r0) }; o.AddRange(R);
                pend.Add(Con.E(CT.Hor, R[0])); pend.Add(Con.E(CT.Ver, R[1])); pend.Add(Con.E(CT.Hor, R[2])); pend.Add(Con.E(CT.Ver, R[3]));
                if (ctr) { bool own = s0.pt == null; Line dg = new Line(r0, r2); dg.con = true; o.Add(dg); P m = Mk(s0, commit); if (own) { Pt mp = new Pt(m); mp.con = true; o.Add(mp); } pend.Add(Con.PE(CT.Mid, m, dg)); }
                if (Has(0)) Dim(Con.Pp(CT.DX, r0, r1), 0, y0 < c.y ? -off : off); if (Has(1)) Dim(Con.Pp(CT.DY, r1, r2), x0 < c.x ? off : -off, 0); return o;
            case "circle":
                double cr = G.Hyp(c.x - s0.x, c.y - s0.y); if (cr < 1e-6) return o; Circ ci = new Circ(Mk(s0, commit), cr); o.Add(ci);
                if (Has(0)) Dim(Con.E(CT.DD, ci), cr * .7 + off * .7, cr * .7 + off * .7); else if (commit && c.pt != null) pend.Add(Con.PE(CT.On, c.pt, ci)); return o;
            case "arcc":
                double ar = G.Hyp(s1.x - s0.x, s1.y - s0.y); if (n == 1) { if (!commit) { Line l = new Line(new P(s0.x, s0.y), new P(c.x, c.y)); l.con = true; o.Add(l); } return o; }
                double sw = Typed(0, out v) ? Math.Abs(v) * (sweepAcc < 0 ? -1 : 1) : sweepAcc, st = Math.Atan2(s1.y - s0.y, s1.x - s0.x); if (Math.Abs(sw) < 1e-4 || Math.Abs(sw) > G.TAU - 1e-4) return o;
                P ac = Mk(s0, commit), aa = Mk(s1, commit), ab = new P(s0.x + ar * Math.Cos(st + sw), s0.y + ar * Math.Sin(st + sw));
                if (commit && c.pt != null && Same(c.pt, ab)) ab = c.pt; Arc A = sw > 0 ? new Arc(ac, aa, ab, ar) : new Arc(ac, ab, aa, ar); o.Add(A);
                if (arcR) Dim(Con.E(CT.DR, A), ar * .6 * Math.Cos(st + sw / 2), ar * .6 * Math.Sin(st + sw / 2)); return o;
            case "poly":
                double pr = G.Hyp(c.x - s0.x, c.y - s0.y), p0 = Math.Atan2(c.y - s0.y, c.x - s0.x), sd; if (pr < 1e-6 || !Typed(1, out sd)) return o; int N = (int)sd;
                P pc = Mk(s0, commit); Circ pg = new Circ(pc, pr); pg.con = true; o.Add(pg); P[] q = new P[N]; for (int i = 0; i < N; i++) q[i] = i == 0 ? Mk(c, commit) : new P(s0.x + pr * Math.Cos(p0 + G.TAU * i / N), s0.y + pr * Math.Sin(p0 + G.TAU * i / N));
                for (int i = 0; i < N; i++) { Line l = new Line(q[i], q[(i + 1) % N]); o.Add(l); pend.Add(Con.PE(CT.On, q[i], pg)); if (i > 0 && i < N) pend.Add(Con.E(CT.Eq, o[1], l)); }
                if (Has(0)) Dim(Con.E(CT.DR, pg), pr * .5 * Math.Cos(p0 + .3), pr * .5 * Math.Sin(p0 + .3)); return o;
        }
        return o;
    }
    bool slotL, arcR;

    void PlaceAt(Snap m) {
        int n = clicks.Count; Snap c = Adjust(m);
        for (int i = 0; i < flds.Count; i++) if (flds[i].text != "" && !Has(i)) { Say("Can't read \"" + flds[i].text + "\" - check the " + flds[i].name.ToLower()); return; }
        int need = tool == "point" ? 0 : tool == "arc3" || tool == "arcc" || tool == "slot" || tool == "ellipse" ? 2 : 1;
        if (n < need) {
            if (n > 0 && G.Hyp(c.x - clicks[n - 1].x, c.y - clicks[n - 1].y) < 1e-6) return;
            if (n == 1) { slotL = (tool == "slot" || tool == "ellipse") && Has(0); arcR = tool == "arcc" && Has(0); if (tool == "arcc") { lastAng = Math.Atan2(c.y - clicks[0].y, c.x - clicks[0].x); sweepAcc = 0; } }
            clicks.Add(c); if (tool == "line" && n == 0) { lastSeg = null; if (c.pt != null) foreach (Ent e in s.ents) if ((e is Line || e is Arc) && !e.con && Array.IndexOf(e.Pts, c.pt) >= (e is Arc ? 1 : 0)) lastSeg = e; }
            Stage(); return;
        }
        bool hitPt = c.pt != null; if (tool == "poly") polyN = flds[1].text;
        List<Ent> o = Make(c, true); if (o.Count == 0) return;
        Ent f = o[0]; if (!Commit(o)) { clicks.Clear(); Stage(); return; }
        clicks.Clear(); if (tool == "line" && !hitPt) { Line l = (Line)f; Snap q = new Snap(l.b.x, l.b.y); q.pt = l.b; clicks.Add(q); lastSeg = l; }
        Stage();
    }
    bool Commit(List<Ent> o) {
        foreach (Ent e in o) { if (conMode) e.con = true; s.ents.Add(e); }
        s.Cleanup(); foreach (Con c in new List<Con>(pend)) Auto(c); foreach (Con c in new List<Con>(pendDims)) Auto(c); return Done(true);
    }
    // Add a helper constraint only if it is independent of what is already there.
    void Auto(Con c) { if (!c.IsDim) c.Orient(); s.cons.Add(c); if (Solver.Redundant(s, c)) s.cons.Remove(c); }

    // ---------- tangent arc dragged out of the end of a line (as in Fusion)
    List<Ent> TanArc(Snap c, bool commit) {
        List<Ent> o = new List<Ent>(); pend.Clear(); pendDims.Clear(); Snap a = clicks[0]; double tx, ty; Line l = lastSeg as Line; Arc r = lastSeg as Arc;
        bool atB; if (l != null) { atB = Same2(l.b, a); double g = atB ? 1 : -1; tx = (l.b.x - l.a.x) / l.Len * g; ty = (l.b.y - l.a.y) / l.Len * g; }
        else { atB = Same2(r.b, a); double g = atB ? 1 : -1; tx = -(a.y - r.c.y) / r.r * g; ty = (a.x - r.c.x) / r.r * g; }
        double dx = c.x - a.x, dy = c.y - a.y, cr = tx * dy - ty * dx, d2 = dx * dx + dy * dy; if (d2 < 1e-9 || Math.Abs(cr) < 1e-4 * Math.Sqrt(d2)) return o;
        double R = d2 / (2 * cr); P p = Mk(a, commit), q = Mk(c, commit), ce = new P(a.x - ty * R, a.y + tx * R); Arc n = R > 0 ? new Arc(ce, p, q, R) : new Arc(ce, q, p, -R); o.Add(n);
        pend.Add(Con.E(CT.Tan, lastSeg, n)); return o;
    }
    static bool Same2(P p, Snap a) { return G.Hyp(p.x - a.x, p.y - a.y) < 1e-6; }

    // ---------- trim
    bool TrimSpan(Ent e, double x, double y, out double lo, out double hi, out List<KeyValuePair<double, Ent>> cuts) {
        cuts = new List<KeyValuePair<double, Ent>>(); lo = hi = 0; if (e is Pt || e is Elli) return false; bool ring = e is Circ; double full = e is Line ? 1 : e is Arc ? ((Arc)e).Sweep : G.TAU, unit = e is Line ? ((Line)e).Len : ((Round)e).r, eps = 1e-6 / unit;
        foreach (Ent q in s.ents) if (q != e && !(q is Pt)) foreach (double[] c in G.Cross(e, q, false)) { double t = G.Param(e, c[0], c[1]); if (ring || t > eps && t < full - eps) cuts.Add(new KeyValuePair<double, Ent>(t, q)); }
        cuts.Sort(delegate(KeyValuePair<double, Ent> a, KeyValuePair<double, Ent> b) { return a.Key.CompareTo(b.Key); });
        for (int i = cuts.Count - 1; i > 0; i--) if (cuts[i].Key - cuts[i - 1].Key < eps) cuts.RemoveAt(i);
        double at = G.Param(e, x, y); lo = 0; hi = full; if (cuts.Count == 0 || ring && cuts.Count < 2) { cuts.Clear(); return true; }
        if (ring) { lo = cuts[cuts.Count - 1].Key; hi = cuts[0].Key; }
        for (int i = 0; i < cuts.Count; i++) { if (cuts[i].Key <= at) lo = cuts[i].Key; }
        for (int i = cuts.Count - 1; i >= 0; i--) if (cuts[i].Key > at) hi = cuts[i].Key;
        return true;
    }
    static void At(Ent e, double t, out double x, out double y) {
        Line l = e as Line; if (l != null) { x = l.a.x + t * (l.b.x - l.a.x); y = l.a.y + t * (l.b.y - l.a.y); return; }
        Elli o = e as Elli; if (o != null) { o.World(o.a * Math.Cos(t), o.b * Math.Sin(t), out x, out y); return; }
        Round r = (Round)e; double a = t + (e is Arc ? ((Arc)e).A0 : 0); x = r.c.x + r.r * Math.Cos(a); y = r.c.y + r.r * Math.Sin(a);
    }
    P CutPt(Ent e, double t, List<KeyValuePair<double, Ent>> cuts) {
        double x, y; At(e, t, out x, out y); foreach (P p in s.pts) if (p.deg > 0 && G.Hyp(p.x - x, p.y - y) < 1e-5) return p;
        P n = new P(x, y); foreach (KeyValuePair<double, Ent> c in cuts) if (c.Key == t) pend.Add(Con.PE(CT.On, n, c.Value)); return n;
    }
    void Trim(Ent e, double x, double y) {
        if (e is Elli) { Say("Ovals can't be trimmed yet, but they can trim other shapes. Press Del to remove one"); return; }
        double lo, hi; List<KeyValuePair<double, Ent>> cuts; pend.Clear(); pendDims.Clear(); if (!TrimSpan(e, x, y, out lo, out hi, out cuts)) { s.ents.Remove(e); Done(true); return; }
        List<Ent> add = new List<Ent>();
        if (cuts.Count == 0) s.ents.Remove(e);
        else if (e is Circ) {
            Circ c = (Circ)e; P a = CutPt(e, hi, cuts), b = CutPt(e, lo, cuts); Arc n = new Arc(c.c, a, b, c.r); n.R = c.R; n.con = c.con; s.ents.Remove(e); add.Add(n);
            foreach (Con k in s.cons) if (k.e.Length > 0) { for (int i = 0; i < k.e.Length; i++) if (k.e[i] == e) k.e[i] = n; }
        } else {
            double full = e is Line ? 1 : ((Arc)e).Sweep; bool l = lo > 1e-9, r = hi < full - 1e-9; P pl = l ? CutPt(e, lo, cuts) : null, pr = r ? CutPt(e, hi, cuts) : null; Line L = e as Line; Arc A = e as Arc;
            if (l && r) { if (L != null) { add.Add(new Line(pr, L.b)); L.b = pl; pend.Add(Con.E(CT.Par, L, add[0])); } else { Arc n = new Arc(A.c, pr, A.b, A.r); A.b = pl; add.Add(n); pend.Add(Con.E(CT.Eq, A, n)); } add[0].con = e.con; }
            else if (l) { if (L != null) L.b = pl; else A.b = pl; } else if (r) { if (L != null) L.a = pr; else A.a = pr; } else s.ents.Remove(e);
        }
        s.ents.AddRange(add); s.Cleanup(); 
        foreach (Con c in new List<Con>(pend)) if (Array.TrueForAll(c.p, s.pts.Contains) && Array.TrueForAll(c.e, s.ents.Contains)) Auto(c); hover = null; Done(true);
    }

    // ---------- fillet
    bool FilletCorner(P p, out Line a, out Line b) {
        a = b = null; int n = 0; if (p == null) return false;
        foreach (Ent e in s.ents) { if (e.con || e is Pt || e.Closed || Array.IndexOf(e.Pts, p) < 0) continue; n++; if (e is Line) { if (a == null) a = (Line)e; else b = (Line)e; } } return n == 2 && b != null;
    }
    bool Fillet(P p, double r, bool commit, List<Ent> prev, out string why) {
        Line a, b; why = "Point at a corner where two lines meet"; if (!FilletCorner(p, out a, out b)) return false;
        P fa_ = a.a == p ? a.b : a.a, fb = b.a == p ? b.b : b.a; double ux = (fa_.x - p.x) / a.Len, uy = (fa_.y - p.y) / a.Len, vx = (fb.x - p.x) / b.Len, vy = (fb.y - p.y) / b.Len;
        double ang = Math.Acos(Math.Max(-1, Math.Min(1, ux * vx + uy * vy))); if (ang < 1e-3 || ang > Math.PI - 1e-3) { why = "Those lines are parallel"; return false; }
        double d = r / Math.Tan(ang / 2), h = r / Math.Sin(ang / 2), bx = ux + vx, by = uy + vy, bl = G.Hyp(bx, by); if (d > Math.Min(a.Len, b.Len) - 1e-6) { why = "Radius is too big for this corner"; return false; }
        P ta = new P(p.x + ux * d, p.y + uy * d), tb = new P(p.x + vx * d, p.y + vy * d), c = new P(p.x + bx / bl * h, p.y + by / bl * h); Arc f = ux * vy - uy * vx > 0 ? new Arc(c, tb, ta, r) : new Arc(c, ta, tb, r);
        if (!commit) { prev.Add(f); return true; }
        bool keep = p == s.origin || p.Fix || s.cons.Exists(delegate(Con q) { return Array.IndexOf(q.p, p) >= 0; });
        if (a.a == p) a.a = ta; else a.b = ta; if (b.a == p) b.a = tb; else b.b = tb; s.ents.Add(f);
        if (keep) { Pt q = new Pt(p); q.con = true; s.ents.Add(q); } s.Cleanup();
        Auto(Con.E(CT.Tan, a, f)); Auto(Con.E(CT.Tan, b, f)); if (keep) { Auto(Con.PE(CT.On, p, a)); Auto(Con.PE(CT.On, p, b)); }
        Con dm = Con.E(CT.DR, f); dm.Orient(); dm.v = r; dm.lx = -bx / bl * (r + 22 * sc / k); dm.ly = -by / bl * (r + 22 * sc / k); Auto(dm); return Done(true);
    }

    // ---------- offset
    void PickChain(Ent e) {
        chain = new List<Ent>(); chainRev = new List<bool>(); chainClosed = false; chain.Add(e); chainRev.Add(false); if (e is Circ) { chainClosed = true; return; }
        for (int dir = 0; dir < 2 && !chainClosed; dir++) {
            while (true) {
                Ent t = dir == 0 ? chain[chain.Count - 1] : chain[0]; bool rv = dir == 0 ? chainRev[chain.Count - 1] : chainRev[0]; P[] q = Ends(t); P at = dir == 0 ? q[rv ? 0 : 1] : q[rv ? 1 : 0]; Ent nx = null; int cnt = 0;
                foreach (Ent g in s.ents) if (!(g is Pt) && !g.Closed && g != t && g.con == e.con && Array.IndexOf(Ends(g), at) >= 0) { nx = g; cnt++; }
                if (cnt != 1) break; if (nx == chain[0] && dir == 0 || nx == chain[chain.Count - 1] && dir == 1) { chainClosed = chain.Count > 1; break; } if (chain.Contains(nx)) break;
                if (dir == 0) { chain.Add(nx); chainRev.Add(Ends(nx)[1] == at); } else { chain.Insert(0, nx); chainRev.Insert(0, Ends(nx)[0] == at); }
            }
        }
    }
    static P[] Ends(Ent e) { Line l = e as Line; if (l != null) return new P[] { l.a, l.b }; Arc a = (Arc)e; return new P[] { a.a, a.b }; }
    double OffsetSide(double x, double y) {
        Ent b = null; int bi = 0; double bd = double.MaxValue; for (int i = 0; i < chain.Count; i++) { double d = chain[i].Dist(x, y); if (d < bd - 1e-9) { bd = d; b = chain[i]; bi = i; } }
        double sg; if (b is Line) sg = G.Side((Line)b, x, y); else sg = ((Round)b).r - G.Hyp(x - ((Round)b).c.x, y - ((Round)b).c.y); return (sg < 0 ? -1 : 1) * (chainRev[bi] ? -1 : 1) * bd;
    }
    List<Ent> Offset(double d, bool commit, out string why) {
        pend.Clear(); pendDims.Clear(); why = "That distance doesn't fit this shape"; int n = chain.Count; List<Ent> o = new List<Ent>(), none = new List<Ent>(); if (Math.Abs(d) < 1e-6) return none;
        if (chain[0] is Circ) { Circ c = (Circ)chain[0]; if (c.r - d < 1e-6) return none; o.Add(new Circ(c.c, c.r - d)); o[0].con = c.con; return o; }
        for (int i = 0; i < n; i++) {
            double g = chainRev[i] ? -d : d; Line l = chain[i] as Line; Ent e;
            if (l != null) { double nx = -(l.b.y - l.a.y) / l.Len * g, ny = (l.b.x - l.a.x) / l.Len * g; e = new Line(new P(l.a.x + nx, l.a.y + ny), new P(l.b.x + nx, l.b.y + ny)); }
            else { Arc a = (Arc)chain[i]; double r = a.r - g; if (r < 1e-6) return none; e = new Arc(a.c, new P(a.c.x + (a.a.x - a.c.x) * r / a.r, a.c.y + (a.a.y - a.c.y) * r / a.r), new P(a.c.x + (a.b.x - a.c.x) * r / a.r, a.c.y + (a.b.y - a.c.y) * r / a.r), r); }
            e.con = chain[i].con; o.Add(e);
        }
        List<Ent> geo = new List<Ent>(); foreach (Ent e in o) { Line l = e as Line; if (l != null) geo.Add(new Line(new P(l.a.x, l.a.y), new P(l.b.x, l.b.y))); else geo.Add(new Circ(((Arc)e).c, ((Arc)e).r)); }
        bool[] tanA = new bool[n];
        for (int i = 0; i < (chainClosed ? n : n - 1); i++) {
            int j = (i + 1) % n; P p = Ends(o[i])[chainRev[i] ? 0 : 1], q = Ends(o[j])[chainRev[j] ? 1 : 0]; double x = p.x, y = p.y;
            if (G.Hyp(p.x - q.x, p.y - q.y) > 1e-6) {
                P jn = Ends(chain[i])[chainRev[i] ? 0 : 1]; double best = double.MaxValue; foreach (double[] c in G.Cross(geo[i], geo[j], true)) { double w = G.Hyp(c[0] - jn.x, c[1] - jn.y); if (w < best) { best = w; x = c[0]; y = c[1]; } }
                if (best == double.MaxValue) return none;
            } else if (chain[i] is Arc || chain[j] is Arc) {
                Ent u = o[i], w = o[j]; if (u is Arc && w is Line) { u = o[j]; w = o[i]; } pend.Add(Con.E(CT.Tan, u, w)); if (u is Line) tanA[u == o[i] ? j : i] = true;
            }
            P m = new P(x, y); o[i].Swap(p, m); o[j].Swap(q, m);
        }
        Ent d0 = null, d1 = null; for (int i = 0; i < n; i++) if (chain[i] is Line) { d0 = chain[i]; d1 = o[i]; break; }
        for (int i = 0; i < n; i++) {
            Line l = o[i] as Line, l0 = chain[i] as Line; if (l != null) { if (l.Len < 1e-6 || (l.b.x - l.a.x) * (l0.b.x - l0.a.x) + (l.b.y - l.a.y) * (l0.b.y - l0.a.y) <= 0) return none; pend.Add(Con.E(CT.Par, l0, l)); }
            else if (Math.Abs(((Arc)o[i]).Sweep - ((Arc)chain[i]).Sweep) > Math.PI) return none;
            if (chain[i] != d0 && !tanA[i]) { if (d0 != null) pend.Add(Con.E(CT.EqOff, d0, d1, chain[i], o[i])); else if (i > 0) pend.Add(Con.E(CT.EqOff, chain[0], o[0], chain[i], o[i])); }
        }
        if (d0 != null) { P q = ((Line)d1).a; Con c = Con.PE(CT.DPL, q, d0); Line L = (Line)d1; double sg = G.Side((Line)d0, q.x, q.y); double t = Math.Min(.3, 30 * sc / k / L.Len); Dim(c, (L.b.x - L.a.x) * t, (L.b.y - L.a.y) * t); }
        return o;
    }

    // ---------- mirror, copy & paste
    void Mirror(Line m) {
        pend.Clear(); pendDims.Clear(); Dictionary<P, P> map = new Dictionary<P, P>(); List<Ent> o = new List<Ent>();
        Func<P, P> f = delegate(P p) {
            P q; if (map.TryGetValue(p, out q)) return q; if (Math.Abs(G.Side(m, p.x, p.y)) < 1e-6) { map[p] = p; return p; }
            double x, y; G.Foot(m, p.x, p.y, out x, out y); q = new P(2 * x - p.x, 2 * y - p.y); map[p] = q; pend.Add(new Con { t = CT.Sym, p = new P[] { p, q }, e = new Ent[] { m } }); return q;
        };
        foreach (object x in sel) {
            Ent e = x as Ent, n = null; if (e == null || e == m) continue;
            if (e is Line) n = new Line(f(((Line)e).a), f(((Line)e).b)); else if (e is Circ) n = new Circ(f(((Circ)e).c), ((Circ)e).r); else if (e is Arc) { Arc a = (Arc)e; n = new Arc(f(a.c), f(a.b), f(a.a), a.r); } else if (e is Elli) { Elli q = (Elli)e; double dx = m.b.x - m.a.x, dy = m.b.y - m.a.y, d = 2 * (q.U.v * dx + q.W.v * dy) / (dx * dx + dy * dy); n = new Elli(f(q.c), d * dx - q.U.v, d * dy - q.W.v, q.b); if (((Elli)n).c == q.c) continue; pend.Add(Con.E(CT.MirEl, e, n, m)); } else n = new Pt(f(((Pt)e).p));
            if (e is Circ) { if (((Circ)n).c == ((Circ)e).c) continue; pend.Add(Con.E(CT.Eq, e, n)); }
            if (e is Pt && ((Pt)n).p == ((Pt)e).p || e is Line && ((Line)n).a == ((Line)e).a && ((Line)n).b == ((Line)e).b) continue;
            n.con = e.con; o.Add(n);
        }
        bool cm = conMode; conMode = false; if (o.Count > 0) Commit(o); conMode = cm; sel.Clear(); SetTool("select");
    }
    public void Copy() {
        List<int> ix = new List<int>(); for (int i = 0; i < s.ents.Count; i++) if (sel.Contains(s.ents[i])) ix.Add(i); if (ix.Count == 0) { Say("Select something to copy first"); return; }
        Sketch c = Sketch.Load(s.Save()); List<Ent> l = new List<Ent>(); foreach (int i in ix) l.Add(c.ents[i]); c.ents = l; c.Cleanup(); double a, b, d, e; c.Bounds(out a, out b, out d, out e); clip = c; clipX = (a + d) / 2; clipY = (b + e) / 2; Say("Copied - Ctrl+V to paste");
    }
    public void Paste() { if (clip == null) { Say("Nothing copied yet"); return; } SetTool("paste"); }
    Sketch PasteAt(Snap c) {
        Sketch q = Sketch.Load(clip.Save()); P no = new P(q.origin.x, q.origin.y); foreach (Ent e in q.ents) e.Swap(q.origin, no); foreach (Con k in q.cons) for (int i = 0; i < k.p.Length; i++) if (k.p[i] == q.origin) k.p[i] = no;
        List<Con> kept = new List<Con>(q.cons); q.Cleanup(); foreach (P p in q.pts) if (p != q.origin) { p.Fix = false; p.X.v += c.x - clipX; p.Y.v += c.y - clipY; } return q;
    }

    // ---------- constraints
    Con BuildCon(string t, List<object> k, out bool done) {
        done = false; List<P> p = new List<P>(); List<Ent> e = new List<Ent>(); foreach (object o in k) { if (o is P) p.Add((P)o); else if (o is Pt) p.Add(((Pt)o).p); else if (o is Ent) e.Add((Ent)o); }
        Line l0 = e.Count > 0 ? e[0] as Line : null, l1 = e.Count > 1 ? e[1] as Line : null; Round r0 = e.Count > 0 ? e[0] as Round : null, r1 = e.Count > 1 ? e[1] as Round : null;
        Elli z0 = e.Count > 0 ? e[0] as Elli : null, z1 = e.Count > 1 ? e[1] as Elli : null;
        switch (t) {
            case "hv": if (z0 != null) return Con.E(Math.Abs(z0.U.v) >= Math.Abs(z0.W.v) ? CT.Hor : CT.Ver, z0); if (l0 != null) return Con.E(Math.Abs(l0.b.x - l0.a.x) >= Math.Abs(l0.b.y - l0.a.y) ? CT.Hor : CT.Ver, l0); if (p.Count == 2) return Con.Pp(Math.Abs(p[1].x - p[0].x) >= Math.Abs(p[1].y - p[0].y) ? CT.Hor : CT.Ver, p[0], p[1]); break;
            case "coin": if (p.Count == 2) { done = true; Merge(p[0], p[1]); } else if (p.Count == 1 && e.Count == 1 && Array.IndexOf(e[0].Pts, p[0]) < 0) return Con.PE(CT.On, p[0], e[0]); break;
            case "par": if (l1 != null && l0 != null) return Con.E(CT.Par, l0, l1); break;
            case "perp": if (l1 != null && l0 != null) return Con.E(CT.Perp, l0, l1); break;
            case "eq": if (l0 != null && l1 != null || r0 != null && r1 != null) return Con.E(CT.Eq, e[0], e[1]); break;
            case "tan": if (l0 != null && r1 != null || r0 != null && r1 != null) return Con.E(CT.Tan, e[0], e[1]); if (r0 != null && l1 != null) return Con.E(CT.Tan, l1, r0); if (l0 != null && z1 != null) return Con.E(CT.Tan, l0, z1); if (z0 != null && l1 != null) return Con.E(CT.Tan, l1, z0); break;
            case "conc": if (e.Count == 2 && G.Centre(e[0]) != null && G.Centre(e[1]) != null) { done = true; Merge(G.Centre(e[0]), G.Centre(e[1])); } break;
            case "mid": if (p.Count == 1 && l0 != null && Array.IndexOf(l0.Pts, p[0]) < 0) return Con.PE(CT.Mid, p[0], l0); break;
            case "sym": if (p.Count == 2 && l0 != null) return new Con { t = CT.Sym, p = p.ToArray(), e = new Ent[] { l0 } }; break;
            case "fix":
                if (p.Count + e.Count > 0) { List<V> vs = new List<V>(); foreach (P q in p) { vs.Add(q.X); vs.Add(q.Y); } foreach (Ent q in e) { foreach (P w in q.Pts) { vs.Add(w.X); vs.Add(w.Y); } vs.AddRange(q.Vars); }
                    vs.Remove(s.origin.X); vs.Remove(s.origin.Y); bool on = vs.Exists(delegate(V v) { return !v.fix; }); foreach (V v in vs) v.fix = on; done = true; Say(on ? "Locked in place" : "Unlocked"); Done(true); } break;
        }
        return null;
    }
    static string Need(string t) {
        switch (t) {
            case "hv": return "Horizontal/Vertical: click a line, or two points"; case "coin": return "Coincident: click a point, then another point or curve"; case "par": return "Parallel: click two lines"; case "perp": return "Perpendicular: click two lines";
            case "eq": return "Equal: click two lines, or two circles/arcs"; case "tan": return "Tangent: click a line and a circle/arc, or two circles/arcs"; case "conc": return "Concentric: click two circles/arcs"; case "mid": return "Midpoint: click a point, then a line";
            case "sym": return "Symmetry: click two points, then the centre line"; default: return "Lock: click a point or curve to lock / unlock it";
        }
    }
    double[] Vals() { List<double> l = new List<double>(); foreach (P p in s.pts) { l.Add(p.x); l.Add(p.y); } foreach (Ent e in s.ents) foreach (V v in e.Vars) l.Add(v.v); return l.ToArray(); }
    void Put(double[] d) { int i = 0; foreach (P p in s.pts) { p.X.v = d[i++]; p.Y.v = d[i++]; } foreach (Ent e in s.ents) foreach (V v in e.Vars) v.v = d[i++]; }
    bool Degenerate() { foreach (Ent e in s.ents) { if (e is Line && ((Line)e).Len < 1e-6) return true; if (e is Round && ((Round)e).r < 1e-6) return true; if (e is Elli && (((Elli)e).a < 1e-6 || ((Elli)e).b < 1e-6)) return true; if (e is Arc && Same(((Arc)e).a, ((Arc)e).b)) return true; } return false; }

    public bool AddCon(Con c) {
        if (c.e.Length > 1 && c.e[0] == c.e[1]) return false; double[] old = Vals(); c.Orient(); if (c.IsDim) c.v = c.Measure(); s.cons.Add(c);
        if (!Solver.Solve(s) || Degenerate()) { Put(old); s.cons.Remove(c); Say("That conflicts with the existing constraints"); return false; }
        if (Solver.Redundant(s, c)) { if (c.IsDim) { c.driven = true; Say("Already defined - added as a reference dimension"); } else { s.cons.Remove(c); Put(old); Say("Already constrained that way"); return false; } }
        return Done(true);
    }
    bool Merge(P a, P b) {
        if (a == b) return false; if (b.Fix) { P t = a; a = b; b = t; } if (b.Fix) { Say("Both points are locked"); return false; }
        foreach (Ent e in s.ents) e.Swap(b, a); foreach (Con c in s.cons) for (int i = 0; i < c.p.Length; i++) if (c.p[i] == b) c.p[i] = a;
        s.Cleanup(); if (!Solver.Solve(s) || Degenerate()) { Restore("Those points can't be joined"); return false; } return Done(true);
    }
    public bool SetDim(Con c, double v) {
        if (c.driven) { Say("Reference dimension - it can't drive the sketch"); return false; } if (c.t != CT.DAng && v <= 1e-9) { Say("Enter a value above zero"); return false; }
        double qx, qy, zx, zy; c.Anchor(out qx, out qy); double[] old = Vals(); double o = c.v; c.v = v; bool ok = Solver.Solve(s) && !Degenerate();
        if (!ok) { Put(old); ok = true; for (int i = 1; i <= 25 && ok; i++) { c.v = o + (v - o) * i / 25; ok = Solver.Solve(s) && !Degenerate(); } }
        if (!ok) { Put(old); c.v = o; Say("That size isn't possible with the other constraints"); return false; }
        if (c.t == CT.DAng && c.e.Length > 1) { c.Anchor(out zx, out zy); c.lx += qx - zx; c.ly += qy - zy; }    // keep the label where it was
        return Done(true);
    }

    // ---------- dimension tool
    Con DimFor(double mx, double my) {
        List<P> p = new List<P>(); List<Ent> e = new List<Ent>(); foreach (object o in picks) { if (o is P) p.Add((P)o); else if (o is Pt) p.Add(((Pt)o).p); else e.Add((Ent)o); } Con c = null;
        foreach (Ent q in e.ToArray()) if (G.Centre(q) != null && picks.Count > 1) { e.Remove(q); p.Add(G.Centre(q)); }
        if (p.Count == 0 && e.Count == 1) { Line l = e[0] as Line; Elli z = e[0] as Elli; if (l != null) c = LinDim(l.a, l.b, mx, my); else if (z != null) { double q, w; z.Local(mx, my, out q, out w); c = Con.E(Math.Abs(w) / z.b > Math.Abs(q) / z.a ? CT.DEa : CT.DEb, z); } else c = Con.E(e[0] is Circ ? CT.DD : CT.DR, e[0]); }
        else if (p.Count == 2) c = p[0] == p[1] ? null : LinDim(p[0], p[1], mx, my);
        else if (p.Count == 1 && e.Count == 1 && e[0] is Line) { if (Math.Abs(G.Side((Line)e[0], p[0].x, p[0].y)) > 1e-7) c = Con.PE(CT.DPL, p[0], e[0]); }
        else if (e.Count == 2) {
            Line a = (Line)e[0], b = (Line)e[1]; double x = 0, y = 0, cr = ((a.b.x - a.a.x) * (b.b.y - b.a.y) - (a.b.y - a.a.y) * (b.b.x - b.a.x)) / a.Len / b.Len;
            if (Math.Abs(cr) < 1e-6) { if (Math.Abs(G.Side(a, b.a.x, b.a.y)) > 1e-7) c = Con.PE(CT.DPL, b.a, a); }
            else if (G.LL(a, b, ref x, ref y)) {
                c = Con.E(CT.DAng, a, b); double ax = (a.b.x - a.a.x) / a.Len, ay = (a.b.y - a.a.y) / a.Len, bx = (b.b.x - b.a.x) / b.Len, by = (b.b.y - b.a.y) / b.Len, qx = mx - x, qy = my - y;
                if ((qx * by - qy * bx) / cr < 0) c.f |= 1; if ((ax * qy - ay * qx) / cr < 0) c.f |= 2;
            }
        }
        if (c == null) return null; c.Orient(); c.v = c.Measure(); double q0, q1; c.Anchor(out q0, out q1); c.lx = mx - q0; c.ly = my - q1; return c;
    }
    static Con LinDim(P a, P b, double mx, double my) {
        double dx = Math.Abs(a.x - b.x), dy = Math.Abs(a.y - b.y), e = 1e-7; if (dx < e || dy < e) return Con.Pp(CT.DLin, a, b);
        bool ix = mx > Math.Min(a.x, b.x) && mx < Math.Max(a.x, b.x), iy = my > Math.Min(a.y, b.y) && my < Math.Max(a.y, b.y); return Con.Pp(ix && !iy ? CT.DX : iy && !ix ? CT.DY : CT.DLin, a, b);
    }
}
