// Sketch data model: points, curves, constraints, plus geometry helpers. All lengths are millimetres.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

public class V {
    public double v, w = 1; public bool fix, pos, det; public int i = -1;
    public V(double x) { v = x; }
}
public class P {
    public V X, Y; public int deg, cutDeg, id;
    public P(double x, double y) { X = new V(x); Y = new V(y); }
    public double x { get { return X.v; } }
    public double y { get { return Y.v; } }
    public bool Fix { get { return X.fix; } set { X.fix = Y.fix = value; } }
    public bool Det { get { return X.det && Y.det; } }
}
public abstract class Ent {
    public bool con; public int id;                 // con = construction geometry
    public abstract P[] Pts { get; }
    static readonly V[] none = new V[0];
    public virtual V[] Vars { get { return none; } }       // sizes that are not points
    public virtual bool Closed { get { return false; } }
    public abstract void Swap(P o, P n);
    public abstract void Near(double x, double y, out double nx, out double ny);
    public double Dist(double x, double y) { double a, b; Near(x, y, out a, out b); return G.Hyp(a - x, b - y); }
    public virtual bool Det { get { foreach (P p in Pts) if (!p.Det) return false; foreach (V v in Vars) if (!v.det) return false; return true; } }
    public abstract void Mid(out double x, out double y);
}
public class Line : Ent {
    public P a, b;
    public Line(P a, P b) { this.a = a; this.b = b; }
    public override P[] Pts { get { return new P[] { a, b }; } }
    public override void Swap(P o, P n) { if (a == o) a = n; if (b == o) b = n; }
    public double Len { get { return G.Hyp(b.x - a.x, b.y - a.y); } }
    public override void Near(double x, double y, out double nx, out double ny) {
        double t = Math.Max(0, Math.Min(1, G.LineT(this, x, y)));
        nx = a.x + t * (b.x - a.x); ny = a.y + t * (b.y - a.y);
    }
    public override void Mid(out double x, out double y) { x = (a.x + b.x) / 2; y = (a.y + b.y) / 2; }
}
public abstract class Round : Ent {
    public P c; public V R;
    public double r { get { return R.v; } }
    public override V[] Vars { get { return new V[] { R }; } }
}
public class Circ : Round {
    public override bool Closed { get { return true; } }
    public Circ(P c, double r) { this.c = c; R = new V(r); R.pos = true; }
    public override P[] Pts { get { return new P[] { c }; } }
    public override void Swap(P o, P n) { if (c == o) c = n; }
    public override void Near(double x, double y, out double nx, out double ny) {
        double d = G.Hyp(x - c.x, y - c.y); if (d < 1e-12) { nx = c.x + r; ny = c.y; return; }
        nx = c.x + (x - c.x) / d * r; ny = c.y + (y - c.y) / d * r;
    }
    public override void Mid(out double x, out double y) { x = c.x + r * .7071; y = c.y + r * .7071; }
}
public class Arc : Round {                          // counter-clockwise from a to b
    public P a, b;
    public Arc(P c, P a, P b, double r) { this.c = c; this.a = a; this.b = b; R = new V(r); R.pos = true; }
    public override P[] Pts { get { return new P[] { c, a, b }; } }
    public override void Swap(P o, P n) { if (c == o) c = n; if (a == o) a = n; if (b == o) b = n; }
    public double A0 { get { return Math.Atan2(a.y - c.y, a.x - c.x); } }
    public double Sweep { get { double s = G.Norm(Math.Atan2(b.y - c.y, b.x - c.x) - A0); return s < 1e-9 ? 2 * Math.PI : s; } }
    public override void Near(double x, double y, out double nx, out double ny) {
        double t = G.Norm(Math.Atan2(y - c.y, x - c.x) - A0);
        if (t <= Sweep) { double an = A0 + t; nx = c.x + r * Math.Cos(an); ny = c.y + r * Math.Sin(an); }
        else if (G.Hyp(x - a.x, y - a.y) < G.Hyp(x - b.x, y - b.y)) { nx = a.x; ny = a.y; } else { nx = b.x; ny = b.y; }
    }
    public override void Mid(out double x, out double y) { double m = A0 + Sweep / 2; x = c.x + r * Math.Cos(m); y = c.y + r * Math.Sin(m); }
}
public class Elli : Ent {                         // oval: centre, first half-axis as a vector (U, W), second half-axis R
    public P c; public V U, W, R;
    public Elli(P c, double u, double w, double b) { this.c = c; U = new V(u); W = new V(w); R = new V(b); R.pos = true; }
    public double a { get { return Math.Max(1e-12, G.Hyp(U.v, W.v)); } }
    public double b { get { return R.v; } }
    public override P[] Pts { get { return new P[] { c }; } }
    public override V[] Vars { get { return new V[] { U, W, R }; } }
    public override bool Closed { get { return true; } }
    public override void Swap(P o, P n) { if (c == o) c = n; }
    public void Local(double x, double y, out double p, out double q) { double k = a, dx = x - c.x, dy = y - c.y; p = (dx * U.v + dy * W.v) / k; q = (dy * U.v - dx * W.v) / k; }
    public void World(double p, double q, out double x, out double y) { double k = a; x = c.x + (p * U.v - q * W.v) / k; y = c.y + (p * W.v + q * U.v) / k; }
    // Zero on the curve, negative inside, roughly a distance.
    public double Side(double x, double y) { double p, q; Local(x, y, out p, out q); return (G.Hyp(p / a, q / b) - 1) * Math.Min(a, b); }
    // Distance from the centre to the tangent lines running along direction (dx, dy).
    public double Reach(double dx, double dy) { double k = a, n = G.Hyp(dx, dy), nx = -dy / n, ny = dx / n; return G.Hyp((nx * U.v + ny * W.v), (ny * U.v - nx * W.v) / k * b); }
    public override void Near(double x, double y, out double nx, out double ny) {
        if (Math.Abs(Side(x, y)) < 1e-10) { nx = x; ny = y; return; }
        double p, q, A = a, B = b, tx = Math.Sqrt(.5), ty = tx; Local(x, y, out p, out q); double px = Math.Abs(p), py = Math.Abs(q);
        for (int i = 0; i < 25; i++) {
            double ex = (A * A - B * B) * tx * tx * tx / A, ey = (B * B - A * A) * ty * ty * ty / B, rr = G.Hyp(A * tx - ex, B * ty - ey), qq = G.Hyp(px - ex, py - ey); if (qq < 1e-15) break;
            tx = Math.Max(0, Math.Min(1, ((px - ex) * rr / qq + ex) / A)); ty = Math.Max(0, Math.Min(1, ((py - ey) * rr / qq + ey) / B)); double t = G.Hyp(tx, ty); if (t < 1e-15) { tx = 1; ty = 0; break; } tx /= t; ty /= t;
        }
        World(p < 0 ? -A * tx : A * tx, q < 0 ? -B * ty : B * ty, out nx, out ny);
    }
    public override void Mid(out double x, out double y) { World(a * .7071, b * .7071, out x, out y); }
}
public class Pt : Ent {
    public P p; public Pt(P p) { this.p = p; }
    public override P[] Pts { get { return new P[] { p }; } }
    public override void Swap(P o, P n) { if (p == o) p = n; }
    public override void Near(double x, double y, out double nx, out double ny) { nx = p.x; ny = p.y; }
    public override void Mid(out double x, out double y) { x = p.x; y = p.y; }
}

public enum CT { Hor, Ver, Par, Perp, Eq, Tan, On, Mid, Sym, EqOff, MirEl, DLin, DX, DY, DPL, DR, DD, DAng, DEa, DEb }

public class Con {
    public CT t; public P[] p = new P[0]; public Ent[] e = new Ent[0];
    public double v, lx, ly; public int f; public bool driven;
    public bool IsDim { get { return t >= CT.DLin; } }
    public static Con E(CT t, params Ent[] e) { Con c = new Con(); c.t = t; c.e = e; return c; }
    public static Con Pp(CT t, params P[] p) { Con c = new Con(); c.t = t; c.p = p; return c; }
    public static Con PE(CT t, P p, Ent e) { Con c = new Con(); c.t = t; c.p = new P[] { p }; c.e = new Ent[] { e }; return c; }

    // Record which side / direction the geometry is on now, so solving never flips it.
    public void Orient() {
        if (t == CT.DX) f = p[1].x < p[0].x ? 1 : 0;
        else if (t == CT.DY) f = p[1].y < p[0].y ? 1 : 0;
        else if (t == CT.DPL) f = G.Side((Line)e[0], p[0].x, p[0].y) < 0 ? 1 : 0;
        else if (t == CT.Tan) {
            Line l = e[0] as Line; Round a = e[0] as Round, b = e[1] as Round; P ctr = G.Centre(e[1]);
            if (l != null) f = G.Side(l, ctr.x, ctr.y) < 0 ? 1 : 0;
            else { double d = G.Hyp(a.c.x - b.c.x, a.c.y - b.c.y); f = Math.Abs(d - a.r - b.r) <= Math.Abs(d - Math.Abs(a.r - b.r)) ? 0 : 1; }
        }
        else if (t == CT.DAng) { f &= 3; if (Ang() < 0) f |= 4; }
    }
    public double Ang() {
        Line a = (Line)e[0]; double s = (f & 1) != 0 ? -1 : 1;
        double ax = (a.b.x - a.a.x) * s, ay = (a.b.y - a.a.y) * s, bx = 1, by = 0;
        if (e.Length > 1) { Line b = (Line)e[1]; double q = (f & 2) != 0 ? -1 : 1; bx = (b.b.x - b.a.x) * q; by = (b.b.y - b.a.y) * q; }
        else { double tx = ax, ty = ay; ax = 1; ay = 0; bx = tx; by = ty; }
        return Math.Atan2(ax * by - ay * bx, ax * bx + ay * by) * ((f & 4) != 0 ? -1 : 1);
    }
    public double Measure() {
        double s = (f & 1) != 0 ? -1 : 1;
        switch (t) {
            case CT.DLin: return G.Hyp(p[1].x - p[0].x, p[1].y - p[0].y);
            case CT.DX: return s * (p[1].x - p[0].x);
            case CT.DY: return s * (p[1].y - p[0].y);
            case CT.DPL: return s * G.Side((Line)e[0], p[0].x, p[0].y);
            case CT.DR: return ((Round)e[0]).r;
            case CT.DD: return 2 * ((Round)e[0]).r;
            case CT.DEa: return 2 * ((Elli)e[0]).a;
            case CT.DEb: return 2 * ((Elli)e[0]).b;
            case CT.DAng: double a = Ang(); return a < -1e-9 ? a + 2 * Math.PI : a;
        }
        return 0;
    }
    public void Anchor(out double x, out double y) {
        x = y = 0;
        switch (t) {
            case CT.DLin: case CT.DX: case CT.DY: x = (p[0].x + p[1].x) / 2; y = (p[0].y + p[1].y) / 2; break;
            case CT.DPL: double fx, fy; G.Foot((Line)e[0], p[0].x, p[0].y, out fx, out fy); x = (p[0].x + fx) / 2; y = (p[0].y + fy) / 2; break;
            case CT.DR: case CT.DD: case CT.DEa: case CT.DEb: x = G.Centre(e[0]).x; y = G.Centre(e[0]).y; break;
            case CT.DAng: Line a = (Line)e[0]; x = a.a.x; y = a.a.y; if (e.Length > 1) G.LL(a, (Line)e[1], ref x, ref y); break;
        }
    }
}

public static class G {
    public const double TAU = 2 * Math.PI;
    public static double Hyp(double x, double y) { return Math.Sqrt(x * x + y * y); }
    public static P Centre(Ent e) { Round r = e as Round; Elli o = e as Elli; return r != null ? r.c : o != null ? o.c : null; }
    public static double Norm(double a) { a %= TAU; if (a < 0) a += TAU; return a; }
    public static double Wrap(double a) { a = Norm(a); return a > Math.PI ? a - TAU : a; }
    public static double Side(Line l, double x, double y) {
        double dx = l.b.x - l.a.x, dy = l.b.y - l.a.y, n = Hyp(dx, dy); if (n < 1e-12) n = 1e-12;
        return (dx * (y - l.a.y) - dy * (x - l.a.x)) / n;
    }
    public static double LineT(Line l, double x, double y) {
        double dx = l.b.x - l.a.x, dy = l.b.y - l.a.y, n = dx * dx + dy * dy;
        return n < 1e-18 ? 0 : ((x - l.a.x) * dx + (y - l.a.y) * dy) / n;
    }
    public static void Foot(Line l, double x, double y, out double fx, out double fy) {
        double t = LineT(l, x, y); fx = l.a.x + t * (l.b.x - l.a.x); fy = l.a.y + t * (l.b.y - l.a.y);
    }
    public static bool LL(Line a, Line b, ref double x, ref double y) {
        double ax = a.b.x - a.a.x, ay = a.b.y - a.a.y, bx = b.b.x - b.a.x, by = b.b.y - b.a.y, d = ax * by - ay * bx;
        if (Math.Abs(d) < 1e-10 * Hyp(ax, ay) * Hyp(bx, by) || d == 0) return false;
        double t = ((b.a.x - a.a.x) * by - (b.a.y - a.a.y) * bx) / d;
        x = a.a.x + t * ax; y = a.a.y + t * ay; return true;
    }
    // Position of a point along a curve: 0..1 on lines, angle from the start on arcs, plain angle on circles.
    public static double Param(Ent e, double x, double y) {
        if (e is Line) return LineT((Line)e, x, y);
        Elli o = e as Elli; if (o != null) { double p, q; o.Local(x, y, out p, out q); return Norm(Math.Atan2(q / o.b, p / o.a)); }
        Round r = (Round)e; double an = Math.Atan2(y - r.c.y, x - r.c.x);
        return Norm(e is Arc ? an - ((Arc)e).A0 : an);
    }
    public static List<double[]> Cross(Ent a, Ent b, bool infinite) {
        List<double[]> o = new List<double[]>();
        if (a is Pt || b is Pt) return o;
        if (a is Elli || b is Elli) CrossElli((a as Elli) ?? (Elli)b, a is Elli ? b : a, o);
        else if (a is Line && b is Line) { double x = 0, y = 0; if (LL((Line)a, (Line)b, ref x, ref y)) o.Add(new double[] { x, y }); }
        else if (a is Round && b is Round) {
            Round p = (Round)a, q = (Round)b; double dx = q.c.x - p.c.x, dy = q.c.y - p.c.y, d = Hyp(dx, dy);
            if (d > 1e-9 && d <= p.r + q.r + 1e-9 && d >= Math.Abs(p.r - q.r) - 1e-9) {
                double m = (d * d + p.r * p.r - q.r * q.r) / (2 * d), h = Math.Sqrt(Math.Max(0, p.r * p.r - m * m));
                double mx = p.c.x + dx / d * m, my = p.c.y + dy / d * m;
                o.Add(new double[] { mx - dy / d * h, my + dx / d * h });
                if (h > 1e-6) o.Add(new double[] { mx + dy / d * h, my - dx / d * h });
            }
        } else {
            Line l = (a as Line) ?? (Line)b; Round r = (a as Round) ?? (Round)b;
            double fx, fy; Foot(l, r.c.x, r.c.y, out fx, out fy); double d = Hyp(fx - r.c.x, fy - r.c.y);
            if (d <= r.r + 1e-9 && l.Len > 1e-9) {
                double h = Math.Sqrt(Math.Max(0, r.r * r.r - d * d)), ux = (l.b.x - l.a.x) / l.Len, uy = (l.b.y - l.a.y) / l.Len;
                o.Add(new double[] { fx + ux * h, fy + uy * h }); if (h > 1e-6) o.Add(new double[] { fx - ux * h, fy - uy * h });
            }
        }
        if (!infinite) for (int i = o.Count - 1; i >= 0; i--) if (a.Dist(o[i][0], o[i][1]) > 1e-6 || b.Dist(o[i][0], o[i][1]) > 1e-6) o.RemoveAt(i);
        return o;
    }
    static void CrossElli(Elli e, Ent g, List<double[]> o) {
        double x = 0, y = 0; Line l = g as Line;
        if (l != null) {
            double p, q, s, t; e.Local(l.a.x, l.a.y, out p, out q); e.Local(l.b.x, l.b.y, out s, out t); p /= e.a; s /= e.a; q /= e.b; t /= e.b;
            double dx = s - p, dy = t - q, A = dx * dx + dy * dy; if (A < 1e-18) return; double m = -(p * dx + q * dy) / A, fx = p + m * dx, fy = q + m * dy, h = 1 - fx * fx - fy * fy; if (h < -1e-9) return; h = Math.Sqrt(Math.Max(0, h) / A);
            for (int i = -1; i <= 1; i += 2) { if (i > 0 && h < 1e-7) break; double u = m + i * h; o.Add(new double[] { l.a.x + u * (l.b.x - l.a.x), l.a.y + u * (l.b.y - l.a.y) }); } return;
        }
        Round r = g as Round; Elli w = g as Elli; Func<double, double> f = delegate(double t) { e.World(e.a * Math.Cos(t), e.b * Math.Sin(t), out x, out y); return r != null ? Hyp(x - r.c.x, y - r.c.y) - r.r : w.Side(x, y); };
        double f0 = f(.00123); for (int i = 1; i <= 720; i++) {
            double t1 = .00123 + TAU * i / 720, f1 = f(t1); if (f0 < 0 != f1 < 0) { double lo = t1 - TAU / 720, hi = t1; for (int k = 0; k < 60; k++) { double m = (lo + hi) / 2; if (f(m) < 0 == f0 < 0) lo = m; else hi = m; } f(hi); o.Add(new double[] { x, y }); } f0 = f1;
        }
    }
    public static bool Circum(double ax, double ay, double bx, double by, double cx, double cy, out double x, out double y) {
        double d = 2 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by)); x = y = 0;
        double s = Hyp(bx - ax, by - ay); if (Math.Abs(d) < 1e-7 * s * s || s < 1e-9) return false;
        double A = ax * ax + ay * ay, B = bx * bx + by * by, C = cx * cx + cy * cy;
        x = (A * (by - cy) + B * (cy - ay) + C * (ay - by)) / d; y = (A * (cx - bx) + B * (ax - cx) + C * (bx - ax)) / d; return true;
    }
}

public class Sketch {
    public List<Ent> ents = new List<Ent>(); public List<Con> cons = new List<Con>();
    public P origin = new P(0, 0); public List<P> pts = new List<P>(); public bool inch;
    public Sketch() { origin.Fix = true; pts.Add(origin); }

    // Drop constraints whose geometry is gone, and refresh the point list and connection counts.
    public void Cleanup() {
        HashSet<P> ps = new HashSet<P>(); HashSet<Ent> es = new HashSet<Ent>(ents); pts.Clear();
        ps.Add(origin); pts.Add(origin); origin.deg = origin.cutDeg = 0;
        foreach (Ent e in ents) foreach (P p in e.Pts) if (ps.Add(p)) { pts.Add(p); p.deg = p.cutDeg = 0; }
        foreach (Ent e in ents) {
            Line l = e as Line; Arc a = e as Arc; P u = l != null ? l.a : a != null ? a.a : null, w = l != null ? l.b : a != null ? a.b : null;
            if (u == null) continue;
            u.deg++; w.deg++; if (!e.con) { u.cutDeg++; w.cutDeg++; }
        }
        cons.RemoveAll(delegate(Con c) {
            foreach (P p in c.p) if (!ps.Contains(p)) return true;
            foreach (Ent e in c.e) if (!es.Contains(e)) return true;
            return c.t == CT.DLin && c.p[0] == c.p[1];
        });
    }
    public bool Bounds(out double x0, out double y0, out double x1, out double y1) {
        x0 = y0 = double.MaxValue; x1 = y1 = double.MinValue;
        foreach (Ent e in ents) {
            if (e is Circ) { Circ c = (Circ)e; Gr(c.c.x - c.r, c.c.y - c.r, ref x0, ref y0, ref x1, ref y1); Gr(c.c.x + c.r, c.c.y + c.r, ref x0, ref y0, ref x1, ref y1); }
            else if (e is Elli) { Elli o = (Elli)e; double w = o.Reach(0, 1), h = o.Reach(1, 0); Gr(o.c.x - w, o.c.y - h, ref x0, ref y0, ref x1, ref y1); Gr(o.c.x + w, o.c.y + h, ref x0, ref y0, ref x1, ref y1); }
            else if (e is Arc) {
                Arc a = (Arc)e; Gr(a.a.x, a.a.y, ref x0, ref y0, ref x1, ref y1); Gr(a.b.x, a.b.y, ref x0, ref y0, ref x1, ref y1);
                for (int q = 0; q < 4; q++) if (G.Norm(q * Math.PI / 2 - a.A0) < a.Sweep) Gr(a.c.x + a.r * Math.Cos(q * Math.PI / 2), a.c.y + a.r * Math.Sin(q * Math.PI / 2), ref x0, ref y0, ref x1, ref y1);
            } else foreach (P p in e.Pts) Gr(p.x, p.y, ref x0, ref y0, ref x1, ref y1);
        }
        return ents.Count > 0;
    }
    static void Gr(double x, double y, ref double x0, ref double y0, ref double x1, ref double y1) { if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y; }

    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    static string N(double d) { return d.ToString("R", CI); }
    public string Save() {
        Cleanup(); StringBuilder b = new StringBuilder();
        b.Append("QUICKSKETCH 1\nU ").Append(inch ? "in" : "mm").Append('\n');
        for (int i = 0; i < pts.Count; i++) { pts[i].id = i; b.Append("P ").Append(N(pts[i].x)).Append(' ').Append(N(pts[i].y)).Append(pts[i].Fix ? " 1\n" : " 0\n"); }
        for (int i = 0; i < ents.Count; i++) {
            Ent e = ents[i]; e.id = i; string k = e.con ? " 1" : " 0";
            if (e is Line) b.Append("L ").Append(((Line)e).a.id).Append(' ').Append(((Line)e).b.id).Append(k);
            else if (e is Circ) b.Append("C ").Append(((Circ)e).c.id).Append(' ').Append(N(((Circ)e).r)).Append(k).Append(((Circ)e).R.fix ? " 1" : " 0");
            else if (e is Arc) { Arc a = (Arc)e; b.Append("A ").Append(a.c.id).Append(' ').Append(a.a.id).Append(' ').Append(a.b.id).Append(' ').Append(N(a.r)).Append(k).Append(a.R.fix ? " 1" : " 0"); }
            else if (e is Elli) { Elli o = (Elli)e; b.Append("E ").Append(o.c.id).Append(' ').Append(N(o.U.v)).Append(' ').Append(N(o.W.v)).Append(' ').Append(N(o.b)).Append(k).Append(o.R.fix ? " 1" : " 0"); }
            else b.Append("T ").Append(((Pt)e).p.id).Append(k);
            b.Append('\n');
        }
        foreach (Con c in cons) {
            b.Append("K ").Append(c.t).Append(' ').Append(N(c.v)).Append(' ').Append(N(c.lx)).Append(' ').Append(N(c.ly)).Append(' ').Append(c.f).Append(c.driven ? " 1 " : " 0 ").Append(c.p.Length);
            foreach (P p in c.p) b.Append(' ').Append(p.id); foreach (Ent e in c.e) b.Append(' ').Append(e.id); b.Append('\n');
        }
        return b.ToString();
    }
    static double D(string s) { return double.Parse(s, CI); }
    public static Sketch Load(string t) {
        string[] ls = t.Replace("\r", "").Split('\n'); if (!ls[0].StartsWith("QUICKSKETCH")) throw new Exception("This is not a QuickSketch file.");
        Sketch s = new Sketch(); s.pts.Clear();
        foreach (string l in ls) {
            string[] a = l.Split(' '); Ent e = null;
            switch (a[0]) {
                case "U": s.inch = a[1] == "in"; break;
                case "P": P p = new P(D(a[1]), D(a[2])); p.Fix = a[3] == "1"; if (s.pts.Count == 0) s.origin = p; s.pts.Add(p); break;
                case "L": e = new Line(s.pts[int.Parse(a[1])], s.pts[int.Parse(a[2])]); e.con = a[3] == "1"; break;
                case "C": Circ c = new Circ(s.pts[int.Parse(a[1])], D(a[2])); c.R.fix = a[4] == "1"; c.con = a[3] == "1"; e = c; break;
                case "A": Arc r = new Arc(s.pts[int.Parse(a[1])], s.pts[int.Parse(a[2])], s.pts[int.Parse(a[3])], D(a[4])); r.con = a[5] == "1"; r.R.fix = a[6] == "1"; e = r; break;
                case "E": Elli o = new Elli(s.pts[int.Parse(a[1])], D(a[2]), D(a[3]), D(a[4])); o.con = a[5] == "1"; o.U.fix = o.W.fix = o.R.fix = a[6] == "1"; e = o; break;
                case "T": e = new Pt(s.pts[int.Parse(a[1])]); e.con = a[2] == "1"; break;
                case "K":
                    Con k = new Con(); k.t = (CT)Enum.Parse(typeof(CT), a[1]); k.v = D(a[2]); k.lx = D(a[3]); k.ly = D(a[4]); k.f = int.Parse(a[5]); k.driven = a[6] == "1";
                    int np = int.Parse(a[7]); k.p = new P[np]; k.e = new Ent[a.Length - 8 - np];
                    for (int i = 0; i < np; i++) k.p[i] = s.pts[int.Parse(a[8 + i])];
                    for (int i = 0; i < k.e.Length; i++) k.e[i] = s.ents[int.Parse(a[8 + np + i])];
                    s.cons.Add(k); break;
            }
            if (e != null) s.ents.Add(e);
        }
        s.Cleanup(); return s;
    }
}

// Typed values: arithmetic, mm / cm / in units and fractions such as 1 1/2 or 3/8".
public static class Expr {
    public static bool Eval(string t, bool inch, bool angle, out double mm) {
        mm = 0; t = t.Trim().ToLowerInvariant().Replace(',', '.'); if (t == "") return false;
        t = System.Text.RegularExpressions.Regex.Replace(t, @"(\d+)\s+(\d+)\s*/\s*(\d+)", "($1+$2/$3)");
        t = System.Text.RegularExpressions.Regex.Replace(t, @"(?<![\d./])(\d+)\s*/\s*(\d+)\s*(in|""|mm|cm)", "($1/$2)$3");
        t = t.Replace(" ", ""); int i = 0;
        try { double v = Sum(t, ref i, inch, angle); if (i != t.Length || double.IsNaN(v) || double.IsInfinity(v)) return false; mm = angle ? v * Math.PI / 180 : inch ? v * 25.4 : v; return true; }
        catch (FormatException) { return false; }
    }
    static double Sum(string t, ref int i, bool q, bool a) {
        double v = Mul(t, ref i, q, a);
        while (i < t.Length && (t[i] == '+' || t[i] == '-')) { char c = t[i++]; double w = Mul(t, ref i, q, a); v = c == '+' ? v + w : v - w; } return v;
    }
    static double Mul(string t, ref int i, bool q, bool a) {
        double v = Un(t, ref i, q, a);
        while (i < t.Length && (t[i] == '*' || t[i] == '/')) { char c = t[i++]; double w = Un(t, ref i, q, a); v = c == '*' ? v * w : v / w; } return v;
    }
    static double Un(string t, ref int i, bool q, bool a) {
        if (i < t.Length && t[i] == '-') { i++; return -Un(t, ref i, q, a); }
        double v;
        if (i < t.Length && t[i] == '(') { i++; v = Sum(t, ref i, q, a); if (i >= t.Length || t[i] != ')') throw new FormatException(); i++; }
        else { int s = i; while (i < t.Length && (char.IsDigit(t[i]) || t[i] == '.')) i++; v = double.Parse(t.Substring(s, i - s), NumberStyles.Float, CultureInfo.InvariantCulture); }
        if (!a) {
            string r = t.Substring(i);
            if (r.StartsWith("mm")) { i += 2; if (q) v /= 25.4; } else if (r.StartsWith("cm")) { i += 2; v *= q ? 1 / 2.54 : 10; }
            else if (r.StartsWith("in")) { i += 2; if (!q) v *= 25.4; } else if (r.StartsWith("\"")) { i++; if (!q) v *= 25.4; }
        }
        return v;
    }
}
