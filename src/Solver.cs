// Geometric constraint solver: damped minimum-movement Newton steps on each connected group of constraints.
using System;
using System.Collections.Generic;

public class Eq { public V[] vs; public Func<double> f; public Con c; public int comp; }

public static class Solver {
    static void Add(List<Eq> o, Con c, Func<double> f, params object[] parts) {
        List<V> l = new List<V>();
        foreach (object p in parts) {
            if (p is V) Put(l, (V)p);
            else if (p is P) { Put(l, ((P)p).X); Put(l, ((P)p).Y); }
            else { foreach (P q in ((Ent)p).Pts) { Put(l, q.X); Put(l, q.Y); } foreach (V q in ((Ent)p).Vars) Put(l, q); }
        }
        Eq e = new Eq(); e.vs = l.ToArray(); e.f = f; e.c = c; o.Add(e);
    }
    static void Put(List<V> l, V v) { if (!v.fix && !l.Contains(v)) l.Add(v); }
    static double CrossN(Line a, Line b, bool dot) {
        double ax = a.b.x - a.a.x, ay = a.b.y - a.a.y, bx = b.b.x - b.a.x, by = b.b.y - b.a.y, n = G.Hyp(ax, ay) * G.Hyp(bx, by);
        return 10 * (dot ? ax * bx + ay * by : ax * by - ay * bx) / Math.Max(n, 1e-12);
    }
    public static P Shared(Ent a, Ent b) {
        P[] q = Ends(b); foreach (P p in Ends(a)) if (Array.IndexOf(q, p) >= 0) return p; return null;
    }
    static P[] Ends(Ent e) { Line l = e as Line; if (l != null) return new P[] { l.a, l.b }; Arc a = e as Arc; return a != null ? new P[] { a.a, a.b } : new P[0]; }
    static double Off(Ent o, Ent n) { return o is Line ? Math.Abs(G.Side((Line)o, ((Line)n).a.x, ((Line)n).a.y)) : Math.Abs(((Round)n).r - ((Round)o).r); }

    static void Eqs(Con c, List<Eq> o) {
        if (c.driven) return;
        P[] p = c.p; Ent[] e = c.e; double sg = (c.f & 1) != 0 ? -1 : 1;
        switch (c.t) {
            case CT.Hor: case CT.Ver:
                if (e.Length > 0 && e[0] is Elli) { V ax = c.t == CT.Hor ? ((Elli)e[0]).W : ((Elli)e[0]).U; Add(o, c, delegate { return ax.v; }, ax); break; }
                P a = p.Length > 0 ? p[0] : ((Line)e[0]).a, b = p.Length > 0 ? p[1] : ((Line)e[0]).b;
                if (c.t == CT.Hor) Add(o, c, delegate { return a.y - b.y; }, a.Y, b.Y); else Add(o, c, delegate { return a.x - b.x; }, a.X, b.X); break;
            case CT.Par: Add(o, c, delegate { return CrossN((Line)e[0], (Line)e[1], false); }, e[0], e[1]); break;
            case CT.Perp: Add(o, c, delegate { return CrossN((Line)e[0], (Line)e[1], true); }, e[0], e[1]); break;
            case CT.Eq:
                if (e[0] is Line) Add(o, c, delegate { return ((Line)e[0]).Len - ((Line)e[1]).Len; }, e[0], e[1]);
                else { V r0 = e[0].Vars[e[0].Vars.Length - 1], r1 = e[1].Vars[e[1].Vars.Length - 1]; Add(o, c, delegate { return r0.v - r1.v; }, r0, r1); } break;
            case CT.Tan:
                if (e[1] is Elli) { Line T = (Line)e[0]; Elli E = (Elli)e[1]; Add(o, c, delegate { return sg * G.Side(T, E.c.x, E.c.y) - E.Reach(T.b.x - T.a.x, T.b.y - T.a.y); }, T, E); break; }
                P s = Shared(e[0], e[1]); Round R = (Round)e[1]; Line L = e[0] as Line; Round Q = e[0] as Round;
                if (L != null && s != null) Add(o, c, delegate { return ((R.c.x - s.x) * (L.b.x - L.a.x) + (R.c.y - s.y) * (L.b.y - L.a.y)) / Math.Max(L.Len, 1e-12); }, L, R.c);
                else if (L != null) Add(o, c, delegate { return sg * G.Side(L, R.c.x, R.c.y) - R.r; }, L, R.c, R.R);
                else if (s != null) Add(o, c, delegate { return ((R.c.x - s.x) * (Q.c.y - s.y) - (R.c.y - s.y) * (Q.c.x - s.x)) / Math.Max(Math.Max(R.r, Q.r), 1e-12); }, s, R.c, Q.c, R.R, Q.R);
                else Add(o, c, delegate { double d = G.Hyp(R.c.x - Q.c.x, R.c.y - Q.c.y); return sg > 0 ? d - R.r - Q.r : d - Math.Abs(R.r - Q.r); }, R.c, R.R, Q.c, Q.R);
                break;
            case CT.On:
                if (e[0] is Line) Add(o, c, delegate { return G.Side((Line)e[0], p[0].x, p[0].y); }, p[0], e[0]);
                else if (e[0] is Elli) Add(o, c, delegate { return ((Elli)e[0]).Side(p[0].x, p[0].y); }, p[0], e[0]);
                else { Round r = (Round)e[0]; Add(o, c, delegate { return G.Hyp(p[0].x - r.c.x, p[0].y - r.c.y) - r.r; }, p[0], r.c, r.R); } break;
            case CT.Mid: Line m = (Line)e[0];
                Add(o, c, delegate { return p[0].x - (m.a.x + m.b.x) / 2; }, p[0].X, m.a.X, m.b.X);
                Add(o, c, delegate { return p[0].y - (m.a.y + m.b.y) / 2; }, p[0].Y, m.a.Y, m.b.Y); break;
            case CT.Sym: Line x = (Line)e[0];
                Add(o, c, delegate { return G.Side(x, (p[0].x + p[1].x) / 2, (p[0].y + p[1].y) / 2); }, p[0], p[1], x);
                Add(o, c, delegate { return ((p[1].x - p[0].x) * (x.b.x - x.a.x) + (p[1].y - p[0].y) * (x.b.y - x.a.y)) / Math.Max(x.Len, 1e-12); }, p[0], p[1], x); break;
            case CT.EqOff: Add(o, c, delegate { return Off(e[0], e[1]) - Off(e[2], e[3]); }, e[0], e[1], e[2], e[3]); break;
            case CT.MirEl: Elli m0 = (Elli)e[0], m1 = (Elli)e[1]; Line ml = (Line)e[2];
                Add(o, c, delegate { double dx = ml.b.x - ml.a.x, dy = ml.b.y - ml.a.y, n = Math.Max(dx * dx + dy * dy, 1e-18), d = 2 * (m0.U.v * dx + m0.W.v * dy) / n; return d * dx - m0.U.v - m1.U.v; }, m0.U, m0.W, m1.U, ml);
                Add(o, c, delegate { double dx = ml.b.x - ml.a.x, dy = ml.b.y - ml.a.y, n = Math.Max(dx * dx + dy * dy, 1e-18), d = 2 * (m0.U.v * dx + m0.W.v * dy) / n; return d * dy - m0.W.v - m1.W.v; }, m0.U, m0.W, m1.W, ml);
                Add(o, c, delegate { return m0.b - m1.b; }, m0.R, m1.R); break;
            case CT.DEa: Add(o, c, delegate { return c.Measure() - c.v; }, ((Elli)e[0]).U, ((Elli)e[0]).W); break;
            case CT.DEb: Add(o, c, delegate { return c.Measure() - c.v; }, ((Elli)e[0]).R); break;
            case CT.DLin: case CT.DX: case CT.DY: Add(o, c, delegate { return c.Measure() - c.v; }, p[0], p[1]); break;
            case CT.DPL: Add(o, c, delegate { return c.Measure() - c.v; }, p[0], e[0]); break;
            case CT.DR: case CT.DD: Add(o, c, delegate { return c.Measure() - c.v; }, ((Round)e[0]).R); break;
            case CT.DAng: if (e.Length > 1) Add(o, c, delegate { return 10 * G.Wrap(c.Ang() - c.v); }, e[0], e[1]); else Add(o, c, delegate { return 10 * G.Wrap(c.Ang() - c.v); }, e[0]); break;
        }
    }

    static List<List<Eq>> Build(Sketch s) {
        List<Eq> all = new List<Eq>();
        foreach (Ent en in s.ents) {
            Arc a = en as Arc; if (a == null) continue;
            Add(all, null, delegate { return G.Hyp(a.a.x - a.c.x, a.a.y - a.c.y) - a.r; }, a.c, a.a, a.R);
            Add(all, null, delegate { return G.Hyp(a.b.x - a.c.x, a.b.y - a.c.y) - a.r; }, a.c, a.b, a.R);
        }
        foreach (Con c in s.cons) Eqs(c, all);
        List<V> vs = new List<V>(); foreach (Eq e in all) foreach (V v in e.vs) v.i = -1;
        foreach (Eq e in all) foreach (V v in e.vs) if (v.i < 0) { v.i = vs.Count; vs.Add(v); }
        int[] uf = new int[vs.Count]; for (int i = 0; i < uf.Length; i++) uf[i] = i;
        foreach (Eq e in all) for (int k = 1; k < e.vs.Length; k++) uf[Find(uf, e.vs[k].i)] = Find(uf, e.vs[0].i);
        Dictionary<int, List<Eq>> d = new Dictionary<int, List<Eq>>(); List<List<Eq>> o = new List<List<Eq>>();
        foreach (Eq e in all) {
            int r = e.vs.Length == 0 ? -1 : Find(uf, e.vs[0].i); List<Eq> l;
            if (!d.TryGetValue(r, out l)) { l = new List<Eq>(); d[r] = l; o.Add(l); } l.Add(e);
        }
        return o;
    }
    static int Find(int[] u, int i) { while (u[i] != i) { u[i] = u[u[i]]; i = u[i]; } return i; }
    static List<V> Index(List<Eq> eq) {
        List<V> vs = new List<V>(); foreach (Eq e in eq) foreach (V v in e.vs) v.i = -1;
        foreach (Eq e in eq) foreach (V v in e.vs) if (v.i < 0) { v.i = vs.Count; vs.Add(v); } return vs;
    }
    static double[] Grad(Eq e) {
        double[] g = new double[e.vs.Length]; const double h = 1e-5;
        for (int k = 0; k < g.Length; k++) { V v = e.vs[k]; double o = v.v; v.v = o + h; double a = e.f(); v.v = o - h; double b = e.f(); v.v = o; g[k] = (a - b) / (2 * h); }
        return g;
    }

    public static bool Solve(Sketch s) { bool ok = true; foreach (List<Eq> c in Build(s)) if (!SolveComp(c)) ok = false; return ok; }

    static bool SolveComp(List<Eq> eq) {
        int n = eq.Count; double[] r = new double[n]; double lam = 1e-9; List<V> vs = null; double[][] J = new double[n][];
        for (int it = 0; it < 100; it++) {
            double mx = 0, norm = 0; for (int i = 0; i < n; i++) { r[i] = eq[i].f(); if (double.IsNaN(r[i])) return false; mx = Math.Max(mx, Math.Abs(r[i])); norm += r[i] * r[i]; }
            if (mx < 1e-9) return true;
            if (vs == null) { vs = Index(eq); if (vs.Count == 0) return mx < 1e-6; }
            for (int i = 0; i < n; i++) J[i] = Grad(eq[i]);
            double[] y = n <= 250 ? Dense(eq, J, r, lam) : CG(eq, J, r, lam, vs.Count);
            double[] dx = new double[vs.Count], old = new double[vs.Count];
            if (y != null) for (int i = 0; i < n; i++) for (int k = 0; k < J[i].Length; k++) dx[eq[i].vs[k].i] -= J[i][k] * y[i];
            for (int j = 0; j < dx.Length; j++) { dx[j] *= vs[j].w; old[j] = vs[j].v; }
            double t = 1; bool good = false;
            for (int q = 0; y != null && q < 14 && !good; q++, t /= 2) {
                bool bad = false; for (int j = 0; j < dx.Length; j++) { vs[j].v = old[j] + t * dx[j]; if (vs[j].pos && vs[j].v <= 1e-9) bad = true; }
                double nn = 0; if (!bad) { for (int i = 0; i < n; i++) { double f = eq[i].f(); nn += f * f; } good = nn < norm * (1 - 1e-4 * t); }
            }
            if (!good) { for (int j = 0; j < dx.Length; j++) vs[j].v = old[j]; if (mx < 1e-7) return true; lam *= 1000; if (lam > 10) return false; }
            else lam = Math.Max(1e-9, lam / 10);
        }
        return false;
    }
    static double[] Dense(List<Eq> eq, double[][] J, double[] r, double lam) {
        int n = eq.Count; double[,] A = new double[n, n]; double tr = 0;
        Dictionary<V, List<int>> by = new Dictionary<V, List<int>>();
        for (int i = 0; i < n; i++) for (int k = 0; k < J[i].Length; k++) {
            List<int> l; if (!by.TryGetValue(eq[i].vs[k], out l)) by[eq[i].vs[k]] = l = new List<int>(); l.Add(i * 64 + k);
        }
        foreach (KeyValuePair<V, List<int>> q in by) foreach (int u in q.Value) foreach (int w in q.Value)
            if (w / 64 <= u / 64) A[u / 64, w / 64] += J[u / 64][u % 64] * J[w / 64][w % 64] * q.Key.w;
        for (int i = 0; i < n; i++) tr = Math.Max(tr, A[i, i]);
        for (int i = 0; i < n; i++) A[i, i] += lam * tr + 1e-300;
        for (int i = 0; i < n; i++) for (int j = 0; j <= i; j++) {
            double s = A[i, j]; for (int k = 0; k < j; k++) s -= A[i, k] * A[j, k];
            if (i == j) { if (s <= 0) return null; A[i, i] = Math.Sqrt(s); } else A[i, j] = s / A[j, j];
        }
        double[] y = new double[n];
        for (int i = 0; i < n; i++) { double s = r[i]; for (int k = 0; k < i; k++) s -= A[i, k] * y[k]; y[i] = s / A[i, i]; }
        for (int i = n - 1; i >= 0; i--) { double s = y[i]; for (int k = i + 1; k < n; k++) s -= A[k, i] * y[k]; y[i] = s / A[i, i]; }
        return y;
    }
    // Conjugate gradient for big groups (imported outlines), so memory and time stay small.
    static double[] CG(List<Eq> eq, double[][] J, double[] r, double lam, int nv) {
        int n = eq.Count; double[] y = new double[n], q = (double[])r.Clone(), p = (double[])r.Clone(), t = new double[nv], Ap = new double[n];
        double rr = 0; for (int i = 0; i < n; i++) rr += q[i] * q[i]; double stop = rr * 1e-20;
        for (int it = 0; it < 2 * n + 50 && rr > stop; it++) {
            Array.Clear(t, 0, nv);
            for (int i = 0; i < n; i++) for (int k = 0; k < J[i].Length; k++) t[eq[i].vs[k].i] += J[i][k] * p[i];
            double pAp = 0;
            for (int i = 0; i < n; i++) { double s = lam * p[i]; for (int k = 0; k < J[i].Length; k++) s += J[i][k] * t[eq[i].vs[k].i] * eq[i].vs[k].w; Ap[i] = s; pAp += s * p[i]; }
            if (pAp <= 0) break; double a = rr / pAp, o = rr; rr = 0;
            for (int i = 0; i < n; i++) { y[i] += a * p[i]; q[i] -= a * Ap[i]; rr += q[i] * q[i]; }
            for (int i = 0; i < n; i++) p[i] = q[i] + rr / o * p[i];
        }
        return y;
    }

    // Orthonormal basis of the constraint directions; returns the leftover length of each row.
    static double[] Ortho(List<Eq> eq, int nv, List<double[]> Q) {
        double[] left = new double[eq.Count];
        for (int i = 0; i < eq.Count; i++) {
            double[] g = Grad(eq[i]), w = new double[nv]; double n0 = 0; foreach (double d in g) n0 += d * d; n0 = Math.Sqrt(n0);
            if (n0 < 1e-9) continue; for (int k = 0; k < g.Length; k++) w[eq[i].vs[k].i] += g[k] / n0;
            for (int pass = 0; pass < 2; pass++) foreach (double[] q in Q) { double d = 0; for (int j = 0; j < nv; j++) d += q[j] * w[j]; if (d != 0) for (int j = 0; j < nv; j++) w[j] -= d * q[j]; }
            double m = 0; for (int j = 0; j < nv; j++) m += w[j] * w[j]; m = Math.Sqrt(m); left[i] = m;
            if (m > 1e-5) { for (int j = 0; j < nv; j++) w[j] /= m; Q.Add(w); }
        }
        return left;
    }
    // True when a constraint adds nothing the others don't already force.
    public static bool Redundant(Sketch s, Con c) {
        foreach (List<Eq> comp in Build(s)) {
            if (!comp.Exists(delegate(Eq e) { return e.c == c; })) continue;
            if (comp.Count > 250) return false;
            List<Eq> o = comp.FindAll(delegate(Eq e) { return e.c != c; }); int k = o.Count; o.AddRange(comp.FindAll(delegate(Eq e) { return e.c == c; }));
            double[] l = Ortho(o, Index(o).Count, new List<double[]>());
            for (int i = k; i < l.Length; i++) if (l[i] > 1e-5) return false;
            return true;
        }
        return true;
    }
    // Mark which coordinates are fully pinned down. Returns the remaining degrees of freedom.
    public static int Analyze(Sketch s) {
        List<V> all = new List<V>(); foreach (P p in s.pts) { all.Add(p.X); all.Add(p.Y); }
        foreach (Ent e in s.ents) all.AddRange(e.Vars);
        int free = 0; foreach (V v in all) { v.det = v.fix; if (!v.fix) free++; }
        foreach (List<Eq> comp in Build(s)) {
            if (comp.Count > 400) continue;
            List<V> vs = Index(comp); List<double[]> Q = new List<double[]>(); Ortho(comp, vs.Count, Q); free -= Q.Count;
            for (int j = 0; j < vs.Count; j++) { double m = 0; foreach (double[] q in Q) m += q[j] * q[j]; if (m > 1 - 1e-6) vs[j].det = true; }
        }
        return free;
    }
}
