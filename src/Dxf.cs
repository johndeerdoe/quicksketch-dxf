// DXF reading and writing. Writes an AutoCAD 2000 file (template.dxf) with plain LINE / ARC / CIRCLE / POINT items.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

public static class Dxf {
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    public static void Write(Sketch s, string path) { File.WriteAllText(path, Text(s), Encoding.ASCII); }
    static string N(double d) { if (Math.Abs(d) < 5e-11) d = 0; return d.ToString("0.0#########", CI); }
    static string template;
    public static string Text(Sketch s) {
        if (template == null) using (StreamReader r = new StreamReader(typeof(Dxf).Assembly.GetManifestResourceStream("template.dxf"))) template = r.ReadToEnd();
        double k = s.inch ? 1 / 25.4 : 1; StringBuilder b = new StringBuilder(); int h = 0x1000;
        Action<string, string> w = delegate(string c, string v) { b.Append(c.PadLeft(3)).Append('\n').Append(v).Append('\n'); };
        foreach (Ent e in s.ents) {
            if (e.con) continue;
            Elli q = e as Elli;
            if (q != null) {                                 // DXF wants the longer axis first
                bool sw = q.b > q.a; double ax = sw ? -q.W.v * q.b / q.a : q.U.v, ay = sw ? q.U.v * q.b / q.a : q.W.v, ratio = Math.Min(1, sw ? q.a / q.b : q.b / q.a);
                w("0", "ELLIPSE"); w("5", (h++).ToString("X")); w("330", "17"); w("100", "AcDbEntity"); w("8", "0"); w("100", "AcDbEllipse"); w("10", N(q.c.x * k)); w("20", N(q.c.y * k)); w("30", "0.0");
                w("11", N(ax * k)); w("21", N(ay * k)); w("31", "0.0"); w("210", "0.0"); w("220", "0.0"); w("230", "1.0"); w("40", N(ratio)); w("41", "0.0"); w("42", "6.283185307179586"); continue;
            }
            Line l = e as Line; Round r = e as Round; Pt p = e as Pt; P o = l != null ? l.a : r != null ? r.c : p.p;
            w("0", l != null ? "LINE" : e is Arc ? "ARC" : r != null ? "CIRCLE" : "POINT"); w("5", (h++).ToString("X")); w("330", "17"); w("100", "AcDbEntity"); w("8", "0");
            w("100", l != null ? "AcDbLine" : r != null ? "AcDbCircle" : "AcDbPoint"); w("10", N(o.x * k)); w("20", N(o.y * k)); w("30", "0.0");
            if (l != null) { w("11", N(l.b.x * k)); w("21", N(l.b.y * k)); w("31", "0.0"); }
            if (r != null) w("40", N(r.r * k));
            if (e is Arc) { Arc a = (Arc)e; w("100", "AcDbArc"); w("50", N(G.Norm(a.A0) * 180 / Math.PI)); w("51", N(G.Norm(a.A0 + a.Sweep) * 180 / Math.PI)); }
        }
        return template.Replace("@UNITS@", s.inch ? "1" : "4").Replace("@MEAS@", s.inch ? "0" : "1").Replace("@SEED@", (h + 1).ToString("X")).Replace("@ENTS@", b.ToString()).Replace("\r", "").Replace("\n", "\r\n");
    }

    class Rec {
        public string t; public List<KeyValuePair<int, string>> g = new List<KeyValuePair<int, string>>();
        public double D(int c, double def) { foreach (KeyValuePair<int, string> k in g) if (k.Key == c) return Num(k.Value); return def; }
        public List<double> All(int c) { List<double> l = new List<double>(); foreach (KeyValuePair<int, string> k in g) if (k.Key == c) l.Add(Num(k.Value)); return l; }
    }
    static double Num(string s) { return double.Parse(s.Trim(), NumberStyles.Float, CI); }

    class Reader {
        public Sketch s = new Sketch(); public double k = 1; Dictionary<long, List<P>> grid = new Dictionary<long, List<P>>();
        const double W = 1e-3;                       // endpoints closer than a micron are joined
        static long Key(long a, long b) { return a * 73856093L ^ b * 19349663L; }
        public P Pnt(double x, double y) {
            long ix = (long)Math.Floor(x / W), iy = (long)Math.Floor(y / W); List<P> l;
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (grid.TryGetValue(Key(ix + i, iy + j), out l)) foreach (P q in l) if (G.Hyp(q.x - x, q.y - y) < W) return q;
            P p = new P(x, y); if (!grid.TryGetValue(Key(ix, iy), out l)) grid[Key(ix, iy)] = l = new List<P>(); l.Add(p); return p;
        }
        public void Ln(double x0, double y0, double x1, double y1) { P a = Pnt(x0, y0), b = Pnt(x1, y1); if (a != b) s.ents.Add(new Line(a, b)); }
        public void Ar(double cx, double cy, double r, double a0, double a1) {
            if (r < 1e-6) return; P a = Pnt(cx + r * Math.Cos(a0), cy + r * Math.Sin(a0)), b = Pnt(cx + r * Math.Cos(a1), cy + r * Math.Sin(a1));
            if (a == b) { if (Math.Abs(a1 - a0) * r > 1) s.ents.Add(new Circ(new P(cx, cy), r)); } else s.ents.Add(new Arc(new P(cx, cy), a, b, r));
        }
        public void Bulge(double x0, double y0, double x1, double y1, double bu) {
            if (Math.Abs(bu) < 1e-9) { Ln(x0, y0, x1, y1); return; }
            double d = G.Hyp(x1 - x0, y1 - y0); if (d < 1e-9) return;
            double q = (1 / bu - bu) / 4, cx = (x0 + x1) / 2 - (y1 - y0) * q, cy = (y0 + y1) / 2 + (x1 - x0) * q, r = G.Hyp(x0 - cx, y0 - cy);
            double a0 = Math.Atan2(y0 - cy, x0 - cx), a1 = Math.Atan2(y1 - cy, x1 - cx); if (bu > 0) Ar(cx, cy, r, a0, a1); else Ar(cx, cy, r, a1, a0);
        }
        public void Poly(List<double[]> v, bool closed) {
            for (int i = 0; i + 1 < v.Count || closed && i < v.Count && v.Count > 1; i++) { double[] a = v[i], b = v[(i + 1) % v.Count]; Bulge(a[0], a[1], b[0], b[1], a[2]); }
        }
    }

    public static Sketch Read(string path, bool inchDefault, out string note) {
        string t = File.ReadAllText(path, Encoding.Default); if (t.StartsWith("AutoCAD Binary DXF")) throw new Exception("This is a binary DXF. Please re-save it as a text (ASCII) DXF.");
        return Parse(t, inchDefault, out note);
    }
    public static Sketch Parse(string text, bool inchDefault, out string note) {
        string[] L = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'); List<Rec> rs = new List<Rec>(); Rec cur = null; int unit = 0, skip = 0;
        string sec = "", hv = ""; bool seenSec = false;
        for (int i = 0; i + 1 < L.Length; i += 2) {
            int c; if (!int.TryParse(L[i].Trim(), out c)) { if (L[i].Trim() == "") break; throw new Exception("The DXF file is damaged near line " + (i + 1) + "."); }
            string v = L[i + 1].Trim();
            if (c == 0 && v == "SECTION") { sec = "?"; cur = null; continue; }
            if (sec == "?" && c == 2) { sec = v; seenSec = true; continue; }
            if (sec == "HEADER") { if (c == 9) hv = v; else if (hv == "$INSUNITS" && c == 70) int.TryParse(v, out unit); }
            if (sec != "ENTITIES") continue;
            if (c == 0) { cur = new Rec(); cur.t = v; rs.Add(cur); } else if (cur != null) cur.g.Add(new KeyValuePair<int, string>(c, v));
        }
        if (!seenSec) throw new Exception("This does not look like a DXF file.");
        Reader R = new Reader(); double k = unit == 1 ? 25.4 : unit == 2 ? 304.8 : unit == 5 ? 10 : unit == 6 ? 1000 : unit == 4 ? 1 : inchDefault ? 25.4 : 1;
        R.s.inch = unit == 1 || unit == 2 || unit == 0 && inchDefault; bool approx = false;
        for (int i = 0; i < rs.Count; i++) {
            Rec r = rs[i]; bool m = r.D(230, 1) < 0; double mx = m ? -k : k, dg = Math.PI / 180;
            switch (r.t) {
                case "LINE": R.Ln(r.D(10, 0) * k, r.D(20, 0) * k, r.D(11, 0) * k, r.D(21, 0) * k); break;
                case "POINT": R.s.ents.Add(new Pt(R.Pnt(r.D(10, 0) * k, r.D(20, 0) * k))); break;
                case "CIRCLE": if (r.D(40, 0) > 0) R.s.ents.Add(new Circ(new P(r.D(10, 0) * mx, r.D(20, 0) * k), r.D(40, 0) * k)); break;
                case "ARC": double a0 = r.D(50, 0) * dg, a1 = r.D(51, 0) * dg; if (m) { double q = a0; a0 = Math.PI - a1; a1 = Math.PI - q; } R.Ar(r.D(10, 0) * mx, r.D(20, 0) * k, r.D(40, 0) * k, a0, a1); break;
                case "LWPOLYLINE":
                    List<double[]> v = new List<double[]>();
                    foreach (KeyValuePair<int, string> g in r.g) { if (g.Key == 10) v.Add(new double[] { Num(g.Value) * mx, 0, 0 }); else if (g.Key == 20 && v.Count > 0) v[v.Count - 1][1] = Num(g.Value) * k; else if (g.Key == 42 && v.Count > 0) v[v.Count - 1][2] = Num(g.Value) * (m ? -1 : 1); }
                    R.Poly(v, ((int)r.D(70, 0) & 1) != 0); break;
                case "POLYLINE":
                    List<double[]> u = new List<double[]>(); int fl = (int)r.D(70, 0); bool flat = (fl & (16 | 64)) == 0;
                    while (i + 1 < rs.Count && rs[i + 1].t == "VERTEX") { i++; if (((int)rs[i].D(70, 0) & 16) == 0) u.Add(new double[] { rs[i].D(10, 0) * mx, rs[i].D(20, 0) * k, rs[i].D(42, 0) * (m ? -1 : 1) }); }
                    if (flat) R.Poly(u, (fl & 1) != 0); else skip++; break;
                case "SEQEND": case "ENDSEC": case "EOF": break;
                case "ELLIPSE":
                    double ex = r.D(11, 1), ey = r.D(21, 0), ra = r.D(40, 1) * (m ? -1 : 1), t0 = r.D(41, 0), t1 = r.D(42, G.TAU); if (t1 <= t0) t1 += G.TAU;
                    if (t1 - t0 > G.TAU - 1e-6 && Math.Abs(ra) > 1e-4 && G.Hyp(ex, ey) * k > 1e-6) { R.s.ents.Add(new Elli(new P(r.D(10, 0) * k, r.D(20, 0) * k), ex * k, ey * k, G.Hyp(ex, ey) * Math.Abs(ra) * k)); break; }
                    approx = true;
                    List<double[]> ep = new List<double[]>(); int en = Math.Max(12, (int)(128 * (t1 - t0) / G.TAU));
                    for (int j = 0; j <= en; j++) { double a = t0 + (t1 - t0) * j / en, c = Math.Cos(a), q = Math.Sin(a) * ra; ep.Add(new double[] { (r.D(10, 0) + ex * c - ey * q) * k, (r.D(20, 0) + ey * c + ex * q) * k, 0 }); }
                    R.Poly(ep, false); break;
                case "SPLINE": List<double[]> sp = Spline(r, k); if (sp == null) skip++; else { approx = true; R.Poly(sp, false); } break;
                default: skip++; break;
            }
        }
        R.s.Cleanup(); Solver.Solve(R.s);
        note = (approx ? "Splines and partial ovals became short line segments. " : "") + (skip > 0 ? skip + " unsupported item(s) skipped (text, blocks, etc.)." : ""); return R.s;
    }
    static List<double[]> Spline(Rec r, double k) {
        List<double> x = r.All(10), y = r.All(20), kn = r.All(40), w = r.All(41); int d = (int)r.D(71, 3), n = x.Count; List<double[]> o = new List<double[]>();
        if (n < 2 || kn.Count != n + d + 1) { x = r.All(11); y = r.All(21); if (x.Count < 2) return null; for (int i = 0; i < x.Count; i++) o.Add(new double[] { x[i] * k, y[i] * k, 0 }); return o; }
        double t0 = kn[d], t1 = kn[n]; int seg = Math.Min(2000, Math.Max(16, (n - d) * 12));
        for (int q = 0; q <= seg; q++) {
            double t = t0 + (t1 - t0) * q / seg; int s = d; while (s < n - 1 && t >= kn[s + 1]) s++;
            double[][] p = new double[d + 1][]; for (int j = 0; j <= d; j++) { double wt = w.Count == n ? w[s - d + j] : 1; p[j] = new double[] { x[s - d + j] * wt, y[s - d + j] * wt, wt }; }
            for (int a = 1; a <= d; a++) for (int j = d; j >= a; j--) { double den = kn[j + 1 + s - a] - kn[j + s - d], f = den == 0 ? 0 : (t - kn[j + s - d]) / den; for (int c = 0; c < 3; c++) p[j][c] = (1 - f) * p[j - 1][c] + f * p[j][c]; }
            o.Add(new double[] { p[d][0] / p[d][2] * k, p[d][1] / p[d][2] * k, 0 });
        }
        return o;
    }
}
