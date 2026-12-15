using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class LabyrinthBauen
{
    static readonly List<Vector2[]> lose = new List<Vector2[]>();
    static readonly List<(Vector2 p, int art)> tuerme = new List<(Vector2, int)>();
    static List<Mesh> alleNetze;
    static Material asphalt, pflaster, markierung;
    const float Deckhoehe = 10f;

    static Vector2 V(float[] a, int i = 0) => new Vector2(a[i], a[i + 1]);
    static Vector3 O(Vector2 p, float hoehe = 0f) => Ort(p.x, p.y, hoehe);

    static List<Vector2> Schnitt(List<Vector2> p, Vector2 n, float c)
    {
        var aus = new List<Vector2>();
        for (int i = 0; i < p.Count; i++)
        {
            var a = p[i];
            var b = p[(i + 1) % p.Count];
            float da = Vector2.Dot(n, a) - c, db = Vector2.Dot(n, b) - c;
            if (da <= 0f) aus.Add(a);
            if (da < 0f && db > 0f || da > 0f && db < 0f) aus.Add(Vector2.Lerp(a, b, da / (da - db)));
        }
        return aus;
    }

    static float Flaecheninhalt(List<Vector2> p)
    {
        float s = 0f;
        for (int i = 0; i < p.Count; i++) s += p[i].x * p[(i + 1) % p.Count].y - p[(i + 1) % p.Count].x * p[i].y;
        return Mathf.Abs(s) * 0.5f;
    }

    static Vector2 Schwerpunkt(List<Vector2> p) => p.Aggregate(Vector2.zero, (s, v) => s + v) / p.Count;

    static float Randabstand(List<Vector2> p, Vector2 m)
    {
        float best = float.MaxValue;
        for (int i = 0; i < p.Count; i++) best = Mathf.Min(best, Abstand2(m, p[i], p[(i + 1) % p.Count]));
        return best;
    }

    static float Abstand2(Vector2 p, Vector2 a, Vector2 b)
    {
        var d = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(d.sqrMagnitude, 0.001f));
        return Vector2.Distance(p, a + d * t);
    }

    static bool Kreuzen(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float Seite(Vector2 p, Vector2 q, Vector2 r) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
        return Seite(a, b, c) * Seite(a, b, d) < 0f && Seite(c, d, a) * Seite(c, d, b) < 0f;
    }

    static bool Innen(IList<Vector2> p, Vector2 m)
    {
        bool drin = false;
        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
            if (p[i].y > m.y != p[j].y > m.y && m.x < (p[j].x - p[i].x) * (m.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) drin = !drin;
        return drin;
    }

    static float Streckenabstand(IList<Vector2> p, Vector2 a, Vector2 b)
    {
        if (Innen(p, a) || Innen(p, b)) return 0f;
        float best = float.MaxValue;
        for (int i = 0; i < p.Count; i++)
        {
            var c = p[i];
            var d = p[(i + 1) % p.Count];
            if (Kreuzen(a, b, c, d)) return 0f;
            best = Mathf.Min(best, Mathf.Min(Abstand2(c, a, b), Mathf.Min(Abstand2(a, c, d), Abstand2(b, c, d))));
        }
        return best;
    }

    static float Hoechstens(List<Vector2> p)
    {
        float deckel = 1000f;
        var welt = p.Select(v => new Vector2(Mitte.x + v.x, Mitte.z + v.y)).ToList();
        var m = Schwerpunkt(welt);
        float weite = welt.Max(v => Vector2.Distance(v, m));
        foreach (var s in schneisen)
        {
            if (s.hoehe >= deckel) continue;
            Vector2 a = new Vector2(s.a.x, s.a.z), b = new Vector2(s.b.x, s.b.z);
            if (Abstand2(m, a, b) > s.breite + weite) continue;
            if (Streckenabstand(welt, a, b) < s.breite) deckel = s.hoehe;
        }
        return deckel;
    }

    static List<Vector2> Aufgeblasen(List<Vector2> p, float um)
    {
        var m = Schwerpunkt(p);
        float f = 1f + um / Mathf.Max(2f, Randabstand(p, m));
        return p.Select(v => m + (v - m) * f).ToList();
    }

    static void Flaechenstueck(Netz n, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        int i = n.punkte.Count;
        n.punkte.Add(a); n.punkte.Add(b); n.punkte.Add(c); n.punkte.Add(d);
        n.uv.Add(ua); n.uv.Add(ub); n.uv.Add(uc); n.uv.Add(ud);
        n.tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
    }

    static void Prisma(List<Vector2> p, float unten, float oben, Material wandstoff, Material deckstoff, float kachelU = 24f, float kachelV = 28f)
    {
        var mitte = O(Schwerpunkt(p));
        var w = N(mitte, wandstoff);
        float lauf = 0f;
        for (int i = 0; i < p.Count; i++)
        {
            var a = p[i];
            var b = p[(i + 1) % p.Count];
            float l = Vector2.Distance(a, b);
            if (l < 0.05f) continue;
            float u0 = lauf / kachelU, u1 = (lauf + l) / kachelU, v0 = unten / kachelV, v1 = oben / kachelV;
            Flaechenstueck(w, O(a, unten), O(a, oben), O(b, oben), O(b, unten), new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
            lauf += l;
        }
        if (deckstoff == null) return;
        var d = N(mitte, deckstoff);
        int start = d.punkte.Count;
        foreach (var v in p)
        {
            d.punkte.Add(O(v, oben));
            d.uv.Add(v / 4f);
        }
        for (int i = 1; i + 1 < p.Count; i++) d.tris.AddRange(new[] { start, start + i + 1, start + i });
    }

    static void Kollider(List<Vector2> p, float hoehe)
    {
        var punkte = new List<Vector3>();
        var tris = new List<int>();
        int n = p.Count;
        foreach (var v in p) punkte.Add(O(v, 0f));
        foreach (var v in p) punkte.Add(O(v, hoehe));
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            tris.AddRange(new[] { i, i + n, j + n, i, j + n, j });
        }
        for (int i = 1; i + 1 < n; i++)
        {
            tris.AddRange(new[] { n, n + i + 1, n + i });
            tris.AddRange(new[] { 0, i, i + 1 });
        }
        var netz = new Mesh { name = "K" + alleNetze.Count };
        netz.SetVertices(punkte);
        netz.SetTriangles(tris, 0);
        netz.RecalculateBounds();
        alleNetze.Add(netz);
        var go = new GameObject("Haus");
        go.transform.SetParent(sperren, false);
        var k = go.AddComponent<MeshCollider>();
        k.sharedMesh = netz;
        k.convex = true;
        lose.Add(p.ToArray());
    }

    static void Teilen(List<Vector2> p, System.Random z, int tiefe, List<List<Vector2>> aus)
    {
        if (p.Count < 3) return;
        if (tiefe >= 3 || Flaecheninhalt(p) < 950f)
        {
            aus.Add(p);
            return;
        }
        int lang = 0;
        for (int i = 1; i < p.Count; i++)
            if (Vector2.Distance(p[i], p[(i + 1) % p.Count]) > Vector2.Distance(p[lang], p[(lang + 1) % p.Count])) lang = i;
        var richtung = (p[(lang + 1) % p.Count] - p[lang]).normalized;
        float min = p.Min(v => Vector2.Dot(v, richtung)), max = p.Max(v => Vector2.Dot(v, richtung));
        float c = Mathf.Lerp(min, max, Zufall(z, 0.38f, 0.62f));
        Teilen(Schnitt(p, richtung, c), z, tiefe + 1, aus);
        Teilen(Schnitt(p, -richtung, -c), z, tiefe + 1, aus);
    }

    static void Erdgeschoss(List<Vector2> lot, List<Vector2> block, System.Random z, Material neon)
    {
        for (int i = 0; i < lot.Count; i++)
        {
            var a = lot[i];
            var b = lot[(i + 1) % lot.Count];
            float l = Vector2.Distance(a, b);
            var m = (a + b) * 0.5f;
            if (l < 5f || Randabstand(block, m) > 0.15f) continue;
            var d = (b - a) / l;
            var aussen = new Vector2(d.y, -d.x);
            var dreh = Quaternion.LookRotation(new Vector3(aussen.x, 0f, aussen.y));
            var vorn = O(m + aussen * 0.06f);
            N(vorn, z.Next(3) == 0 ? neon : warm).Kasten(vorn + Vector3.up * 1.7f, new Vector3(l * Zufall(z, 0.35f, 0.75f), 2.1f, 0.06f), dreh);
            N(vorn, dach).Kasten(O(m + aussen * 0.45f, 3.2f), new Vector3(l * 0.8f, 0.14f, 0.9f), dreh);
            if (z.NextDouble() < 0.55)
            {
                var s = O(Vector2.Lerp(a, b, Zufall(z, 0.2f, 0.8f)) + aussen * 0.35f, Zufall(z, 4f, 9f));
                var farbe = new[] { neonPink, neonGold, licht, frei }[z.Next(4)];
                N(s, farbe).Kasten(s, new Vector3(0.14f, Zufall(z, 1.2f, 3.6f), 0.55f), dreh);
            }
            for (float t = 0.15f; t < 0.9f; t += Zufall(z, 0.25f, 0.45f))
            {
                var s = O(Vector2.Lerp(a, b, t) + aussen * 0.2f, Zufall(z, 6f, 11f));
                N(s, kante).Kasten(s, new Vector3(1.1f, 0.7f, 0.4f), dreh);
            }
        }
    }

    static void Gebaeude(List<Vector2> lot, List<Vector2> block, System.Random z)
    {
        var mitte = Schwerpunkt(lot);
        float r = mitte.magnitude;
        float grund = Mathf.Lerp(105f, 38f, Mathf.InverseLerp(260f, 890f, r));
        float hoehe = z.NextDouble() < 0.3 ? Zufall(z, 12f, 30f) : grund * Zufall(z, 0.55f, 1.35f);
        if (z.NextDouble() < 0.035) hoehe = Zufall(z, 130f, 200f);
        float deckel = Hoechstens(lot);
        hoehe = Mathf.Min(hoehe, deckel);
        var stoff = fassaden[z.Next(fassaden.Length)];
        var neon = new[] { licht, licht, neonPink, neonGold }[z.Next(4)];
        Kollider(lot, hoehe);

        float sockel = Mathf.Min(5.5f, hoehe * 0.8f);
        float unten = hoehe > 55f ? hoehe * Zufall(z, 0.55f, 0.75f) : hoehe;
        Prisma(lot, 0f, sockel, wand, null, 4f, 4f);
        Prisma(Aufgeblasen(lot, 0.12f), sockel, sockel + 0.22f, neon, neon);
        Prisma(lot, sockel, unten, stoff, null);
        Prisma(Aufgeblasen(lot, 0.2f), unten, unten + 0.8f, dach, dach);
        if (unten < hoehe)
        {
            var m = Schwerpunkt(lot);
            float f = Zufall(z, 0.55f, 0.75f);
            var oben = lot.Select(v => m + (v - m) * f).ToList();
            Prisma(oben, unten + 0.8f, hoehe, stoff, null);
            Prisma(Aufgeblasen(oben, 0.25f), hoehe, hoehe + 0.6f, neon, dach);
            if (z.NextDouble() < 0.4)
            {
                float mast = Zufall(z, 8f, 24f);
                var fuss = O(m, hoehe);
                N(fuss, kante).Kasten(fuss + Vector3.up * (mast / 2f), new Vector3(0.5f, mast, 0.5f), Quaternion.identity);
                N(fuss, neonPink).Kasten(fuss + Vector3.up * mast, Vector3.one * 1.2f, Quaternion.identity);
            }
        }
        else
        {
            var m = Schwerpunkt(lot);
            float platz = Randabstand(lot, m);
            for (int i = z.Next(4); i > 0 && platz > 3f && deckel > 20f; i--)
            {
                var o = O(m + new Vector2(Zufall(z, -0.5f, 0.5f), Zufall(z, -0.5f, 0.5f)) * platz, hoehe + 0.8f);
                var g = new Vector3(Zufall(z, 1.5f, 4f), Zufall(z, 1f, 3f), Zufall(z, 1.5f, 4f));
                N(o, z.Next(2) == 0 ? wand : kante).Kasten(o + Vector3.up * (g.y / 2f), g, Quaternion.Euler(0f, Zufall(z, 0f, 90f), 0f));
            }
        }
        Erdgeschoss(lot, block, z, neon);
    }

    static void Koerper(Vector2 mitte, float unten, float oben, int stufen, int seiten, Func<float, float> radius, Material stoff, Func<float, float> form = null, float drehung = 0f, bool deckel = true, bool boeden = false, Material kappe = null)
    {
        var netz = N(O(mitte), stoff);
        float umfang = Mathf.Max(1f, Mathf.Round(2f * Mathf.PI * radius(0.5f) / 24f));
        Vector3 Ecke(int k, float t)
        {
            float w = k * Mathf.PI * 2f / seiten;
            float rr = radius(t) * (form == null ? 1f : form(w));
            float g = w + drehung * t * Mathf.Deg2Rad;
            return O(mitte + new Vector2(Mathf.Sin(g), Mathf.Cos(g)) * rr, Mathf.Lerp(unten, oben, t));
        }
        for (int i = 0; i < stufen; i++)
        {
            float t0 = i / (float)stufen, t1 = (i + 1) / (float)stufen;
            float v0 = Mathf.Lerp(unten, oben, t0) / 28f, v1 = Mathf.Lerp(unten, oben, t1) / 28f;
            for (int k = 0; k < seiten; k++)
            {
                float u0 = k / (float)seiten * umfang, u1 = (k + 1) / (float)seiten * umfang;
                Flaechenstueck(netz, Ecke(k + 1, t0), Ecke(k + 1, t1), Ecke(k, t1), Ecke(k, t0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1), new Vector2(u0, v0));
            }
        }
        void Scheibe(float t, bool nachOben)
        {
            var n = N(O(mitte), kappe != null ? kappe : dach);
            int start = n.punkte.Count;
            n.punkte.Add(O(mitte, Mathf.Lerp(unten, oben, t)));
            n.uv.Add(Vector2.zero);
            for (int k = 0; k <= seiten; k++)
            {
                var p = Ecke(k, t);
                n.punkte.Add(p);
                n.uv.Add(new Vector2(p.x, p.z) / 4f);
            }
            for (int k = 0; k < seiten; k++)
                n.tris.AddRange(nachOben ? new[] { start, start + 1 + k, start + 2 + k } : new[] { start, start + 2 + k, start + 1 + k });
        }
        if (deckel) Scheibe(1f, true);
        if (boeden) Scheibe(0f, false);
    }

    static void Teller(Vector2 m, float y, float r, float dick, Material stoff, int seiten = 28)
    {
        Koerper(m, y, y + dick, 1, seiten, t => r, stoff, null, 0f, true, true);
    }

    static void Spitze(Vector2 m, float y, float hoch, Material leuchte)
    {
        var fuss = O(m, y);
        N(fuss, kante).Kasten(fuss + Vector3.up * (hoch / 2f), new Vector3(0.6f, hoch, 0.6f), Quaternion.identity);
        N(fuss, leuchte).Kasten(fuss + Vector3.up * hoch, Vector3.one * 1.4f, Quaternion.identity);
    }

    static int Turmart(Vector2 p, System.Random z)
    {
        const int arten = 10;
        var nah = new HashSet<int>(tuerme.Where(t => Vector2.Distance(t.p, p) < 190f).Select(t => t.art));
        var wahl = Enumerable.Range(0, arten).Where(a => !nah.Contains(a)).ToList();
        if (wahl.Count == 0) wahl = Enumerable.Range(0, arten).ToList();
        int art = wahl.OrderBy(a => tuerme.Count(t => t.art == a)).ThenBy(a => z.Next()).First();
        tuerme.Add((p, art));
        return art;
    }

    static void Rundturm(Vector2 m, float r, float unten, float hoehe, int art, System.Random z)
    {
        var stoff = fassaden[z.Next(fassaden.Length)];
        var neon = new[] { licht, neonPink, neonGold, frei }[z.Next(4)];
        float h = hoehe - unten;
        switch (art)
        {
            case 0:
                Koerper(m, unten, hoehe, 1, 28, t => r * 0.72f, stoff);
                for (float y = unten + 8f; y < hoehe - 2f; y += 9f) Teller(m, y, r, 0.7f, kante);
                Teller(m, hoehe, r * 0.85f, 0.5f, neon);
                Spitze(m, hoehe + 0.5f, 10f, neon);
                break;
            case 1:
                Koerper(m, unten, hoehe, 8, 24, t => r * (1f - 0.5f * t), stoff);
                Teller(m, unten + h * 0.82f, r * 0.82f, 1.2f, neon);
                Spitze(m, hoehe, h * 0.22f, neon);
                break;
            case 2:
                float[] stufen = { 0f, 0.45f, 0.75f, 1f };
                for (int i = 0; i < 3; i++)
                {
                    float rr = r * (1f - i * 0.24f);
                    Koerper(m, unten + h * stufen[i], unten + h * stufen[i + 1], 1, 32, t => rr, stoff);
                    Teller(m, unten + h * stufen[i + 1], rr + 0.5f, 0.45f, neon);
                }
                break;
            case 3:
                Koerper(m, unten, unten + h * 0.76f, 1, 16, t => r * 0.38f, wand);
                Koerper(m, unten + h * 0.76f, unten + h * 0.86f, 4, 32, t => Mathf.Lerp(r * 0.38f, r * 1.08f, t), kante, null, 0f, false, false);
                Koerper(m, unten + h * 0.86f, unten + h * 0.93f, 1, 32, t => r * 1.08f, stoff);
                Koerper(m, unten + h * 0.93f, hoehe, 4, 32, t => Mathf.Lerp(r * 1.08f, r * 0.3f, t), dach);
                Teller(m, unten + h * 0.86f, r * 1.14f, 0.4f, neon, 32);
                break;
            case 4:
                for (int i = 0; i < 3; i++)
                {
                    float w = i * Mathf.PI * 2f / 3f + 0.3f;
                    var p = m + new Vector2(Mathf.Sin(w), Mathf.Cos(w)) * r * 0.52f;
                    float oben = unten + h * (1f - i * 0.17f);
                    Koerper(p, unten, oben, 1, 20, t => r * 0.46f, stoff);
                    Teller(p, oben, r * 0.5f, 0.4f, neon, 20);
                }
                for (float y = unten + h * 0.22f; y < unten + h * 0.66f; y += h * 0.21f) Teller(m, y, r * 0.55f, 2.2f, wand);
                break;
            case 5:
                Koerper(m, unten, hoehe, 22, 32, t => r * 0.92f, stoff, w => 0.82f + 0.18f * Mathf.Cos(4f * w), 100f);
                Koerper(m, hoehe, hoehe + 1.2f, 1, 32, t => r * 0.95f, neon, w => 0.82f + 0.18f * Mathf.Cos(4f * w), 0f);
                break;
            case 6:
                float rumpf = unten + Mathf.Max(h - r, h * 0.6f);
                Koerper(m, unten, rumpf, 1, 30, t => r * 0.9f, stoff);
                Teller(m, rumpf, r, 0.9f, neon);
                Koerper(m, rumpf + 0.9f, rumpf + 0.9f + r * 0.85f, 7, 30, t => r * 0.9f * Mathf.Cos(t * Mathf.PI * 0.48f), kante, null, 0f, true, false, kante);
                Spitze(m, rumpf + 0.9f + r * 0.85f, 9f, neon);
                break;
            case 7:
                Koerper(m, unten, hoehe, 18, 28, t => r * (0.56f + 0.44f * (2f * t - 1f) * (2f * t - 1f)), stoff);
                Teller(m, unten + h * 0.5f, r * 0.75f, 1f, neon);
                Teller(m, hoehe, r * 1.05f, 0.5f, kante);
                break;
            case 8:
                Koerper(m, unten, hoehe, 18, 28, t => r * (0.66f + 0.34f * Mathf.Sin(Mathf.PI * t)), stoff);
                foreach (float t in new[] { 0.25f, 0.5f, 0.75f }) Teller(m, unten + h * t, r * (0.69f + 0.34f * Mathf.Sin(Mathf.PI * t)), 0.35f, neon);
                Spitze(m, hoehe, 12f, neon);
                break;
            default:
                Func<float, float> oval = w => 1f / Mathf.Sqrt(Mathf.Cos(w) * Mathf.Cos(w) + Mathf.Sin(w) * Mathf.Sin(w) / 0.36f);
                Koerper(m, unten, hoehe, 1, 32, t => r, stoff, oval);
                Koerper(m, hoehe, hoehe + 0.8f, 1, 32, t => r * 1.03f, dach, oval);
                for (int i = 0; i < 8; i++)
                {
                    float w = (i + 0.5f) * Mathf.PI / 4f;
                    var p = O(m + new Vector2(Mathf.Sin(w), Mathf.Cos(w)) * (r * oval(w) + 0.35f), unten + h / 2f);
                    N(p, i % 2 == 0 ? neon : kante).Kasten(p, new Vector3(0.35f, h + 4f, 1f), Quaternion.Euler(0f, w * Mathf.Rad2Deg, 0f));
                }
                break;
        }
    }

    static bool Ueberschneidet(List<Vector2> a, List<Vector2> b)
    {
        if (a.Any(v => Innen(b, v)) || b.Any(v => Innen(a, v))) return true;
        for (int i = 0; i < a.Count; i++)
            for (int k = 0; k < b.Count; k++)
                if (Kreuzen(a[i], a[(i + 1) % a.Count], b[k], b[(k + 1) % b.Count])) return true;
        return false;
    }

    static List<Vector2> Hallenfeld(float um)
    {
        var h = plan.halle;
        var m = new Vector2(h.x, h.y);
        var vor = new Vector2(h.dx, h.dy);
        var quer = new Vector2(vor.y, -vor.x);
        return new List<Vector2>
        {
            m - vor * (48f + um) - quer * (23f + um), m - vor * (48f + um) + quer * (23f + um),
            m + vor * (48f + um) + quer * (23f + um), m + vor * (48f + um) - quer * (23f + um)
        };
    }

    static void Blockbau()
    {
        var z = new System.Random(77);
        var halle = Hallenfeld(7f);
        var alte = AlteRunde();
        int runde = 0, alt = 0;
        foreach (var b in plan.bloecke)
        {
            var block = new List<Vector2>();
            for (int i = 0; i < b.p.Length; i += 2) block.Add(V(b.p, i));
            if (block.Count < 3 || Flaecheninhalt(block) < 30f) continue;
            var mitte = Schwerpunkt(block);
            float platz = Randabstand(block, mitte);
            if (b.rund && platz > 8f && Hoechstens(block) > 100f && !Ueberschneidet(block, halle))
            {
                float sockel = Zufall(z, 7f, 11f);
                Kollider(block, sockel);
                Prisma(block, 0f, sockel, wand, null, 4f, 4f);
                Prisma(Aufgeblasen(block, 0.15f), sockel, sockel + 0.3f, licht, dach);
                Erdgeschoss(block, block, z, neonGold);
                float r = Mathf.Min(platz * 0.92f, 26f);
                float hoehe = Mathf.Lerp(120f, 55f, Mathf.InverseLerp(260f, 890f, mitte.magnitude)) * Zufall(z, 0.75f, 1.35f);
                runde++;
                if (alte.Count > 0 && runde % 3 == 0) Altbau(alte[alt++ % alte.Count], mitte, r, sockel, hoehe);
                else Rundturm(mitte, r, sockel + 0.3f, sockel + hoehe, Turmart(mitte, z), z);
                continue;
            }
            var lots = new List<List<Vector2>>();
            Teilen(block, z, 0, lots);
            foreach (var lot in lots)
                if (lot.Count >= 3 && Flaecheninhalt(lot) > 12f && !Ueberschneidet(lot, halle)) Gebaeude(lot, block, z);
        }
        Debug.Log("Spiel: runde Bauten " + runde + ", davon alte " + alt + ", Formen " + string.Join(",", Enumerable.Range(0, 10).Select(a => tuerme.Count(t => t.art == a))));
    }

    static void Strassenbau()
    {
        var z = new System.Random(11);
        float[] belag = { 12f, 6.4f, 4.6f, 11f, 5f };
        float[] hoehe = { 0.022f, 0.018f, 0.012f, 0.02f, 0.015f };
        foreach (var w in plan.strassen)
        {
            Vector2 a = V(w.a), b = V(w.b);
            float l = Vector2.Distance(a, b);
            if (l < 0.5f) continue;
            var d = (b - a) / l;
            var quer = new Vector2(d.y, -d.x);
            var dreh = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
            float breit = belag[w.art];
            var m = O((a + b) * 0.5f);
            N(m, w.art == 2 ? pflaster : asphalt).Kasten(m + Vector3.up * (hoehe[w.art] - 0.04f), new Vector3(breit, 0.08f, l + breit * 0.6f), dreh);
            float kurz = l - breit;
            if (w.art != 2 && kurz > 2f)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    var r = O((a + b) * 0.5f + quer * s * (breit / 2f + 0.15f));
                    N(r, kante).Kasten(r + Vector3.up * 0.04f, new Vector3(0.22f, 0.08f, kurz), dreh);
                }
                if (w.art == 0 || w.art == 3)
                    for (float t = breit / 2f + 1.5f; t < l - breit / 2f - 1.5f; t += 6f)
                    {
                        var p = O(a + d * t);
                        N(p, markierung).Kasten(p + Vector3.up * 0.03f, new Vector3(0.22f, 0.02f, 3f), dreh);
                    }
            }
            if (w.art == 0 && l > 12f)
                for (float t = 8f; t < l - 6f; t += 26f)
                {
                    float s = z.Next(2) == 0 ? -1f : 1f;
                    var p = O(a + d * t + quer * s * 7.6f);
                    N(p, dach).Kasten(p + Vector3.up * 3.2f, new Vector3(0.24f, 6.4f, 0.24f), dreh);
                    var kopf = O(a + d * t + quer * s * 6.7f, 6.4f);
                    N(kopf, licht).Kasten(kopf, new Vector3(2f, 0.2f, 0.5f), dreh);
                }
            if (w.art == 2 && l > 8f && z.NextDouble() < 0.4)
            {
                var p = O(a + d * (l * Zufall(z, 0.3f, 0.7f)));
                N(p, dach).Kasten(p + Vector3.up * 6.6f, new Vector3(breit + 0.6f, 0.06f, 0.06f), dreh);
                foreach (float s in new[] { -1.2f, 0.2f, 1.4f })
                {
                    var lampe = O(a + d * (l * 0.5f) + quer * s);
                    N(lampe, z.Next(2) == 0 ? neonPink : warm).Kasten(new Vector3(p.x, 6.25f, p.z) + new Vector3(quer.x, 0f, quer.y) * s, new Vector3(0.35f, 0.5f, 0.35f), dreh);
                }
            }
        }
    }

    static List<Vector3> Gueterpunkte()
    {
        var punkte = new List<Vector3>();
        for (int i = 0; i < plan.gueter.Length; i += 2) punkte.Add(O(V(plan.gueter, i), Deckhoehe));
        punkte.Add(punkte[punkte.Count - 1] + new Vector3(plan.halle.dx, 0f, plan.halle.dy) * 34f);
        return punkte;
    }

    static void Stuetze(Vector3 p, float hoch, Transform eltern)
    {
        var mitte = new Vector3(p.x, hoch / 2f, p.z);
        N(mitte, dach).Kasten(mitte, new Vector3(1.6f, hoch, 1.6f), Quaternion.identity);
        var k = Punkt("Haus", eltern, mitte, Quaternion.identity).gameObject.AddComponent<BoxCollider>();
        k.size = new Vector3(1.6f, hoch, 1.6f);
    }

    static void Gueterbahn(Transform wurzel)
    {
        var p = Gueterpunkte();
        float seit = 12f;
        for (int i = 0; i + 1 < p.Count; i++)
        {
            Vector3 a = p[i], b = p[i + 1];
            if (Radius(a) > 937f) continue;
            var d = b - a;
            float l = d.magnitude;
            if (l < 0.1f) continue;
            var dreh = Quaternion.LookRotation(d);
            var m = (a + b) * 0.5f;
            N(m, wand).Kasten(m - Vector3.up * 0.49f, new Vector3(6.4f, 0.82f, l + 0.6f), dreh);
            foreach (float s in new[] { -1.4f, 1.4f }) N(m, kante).Kasten(m + dreh * new Vector3(s, -0.02f, 0f), new Vector3(0.3f, 0.14f, l + 0.3f), dreh);
            foreach (float s in new[] { -3.1f, 3.1f }) N(m, neonGold).Kasten(m + dreh * new Vector3(s, 0.1f, 0f), new Vector3(0.18f, 0.25f, l + 0.3f), dreh);
            seit += l;
            var lokal = new Vector2(a.x - Mitte.x, a.z - Mitte.z);
            if (seit < 20f || !lose.Any(poly => Innen(poly, lokal)) && !Innen(Hallenfeld(0f), lokal)) continue;
            seit = 0f;
            Stuetze(a, Deckhoehe - 0.85f, sperren);
        }
        Bahnhofshalle(wurzel);

        var tor = p.First(x => Radius(x) < 925f);
        var vor = Vector3.ProjectOnPlane(p[p.IndexOf(tor) + 1] - tor, Vector3.up).normalized;
        var quer = Vector3.Cross(Vector3.up, vor);
        var rahmen = Quaternion.LookRotation(vor);
        foreach (float s in new[] { -7.5f, 7.5f })
        {
            var o = new Vector3(tor.x, 10f, tor.z) + quer * s;
            N(o, dach).Kasten(o, new Vector3(3f, 20f, 21f), rahmen);
        }
        var sturz = new Vector3(tor.x, 19f, tor.z);
        N(sturz, dach).Kasten(sturz, new Vector3(18f, 3f, 21f), rahmen);
        N(sturz, neonGold).Kasten(sturz - Vector3.up * 1.6f, new Vector3(12f, 0.25f, 21.4f), rahmen);
    }

    static void Bahnhofshalle(Transform wurzel)
    {
        var halter = new GameObject("Gueterbahnhof").transform;
        halter.SetParent(wurzel, false);
        var h = plan.halle;
        var mitte = Ort(h.x, h.y);
        var dreh = Quaternion.LookRotation(new Vector3(h.dx, 0f, h.dy));
        Vector3 L(float x, float y, float z) => mitte + dreh * new Vector3(x, y, z);

        void Stueck(float x, float y, float z, float bx, float by, float bz, Material m, bool fest)
        {
            var o = L(x, y, z);
            N(o, m).Kasten(o, new Vector3(bx, by, bz), dreh);
            if (!fest) return;
            Punkt("Haus", halter, o, dreh).gameObject.AddComponent<BoxCollider>().size = new Vector3(bx, by, bz);
        }

        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * 22.4f;
            foreach (var (von, bis) in new[] { (-48f, -28f), (-20f, -4f), (4f, 20f), (28f, 48f) })
                Stueck(x, 3.5f, (von + bis) / 2f, 1.2f, 7f, bis - von, wand, true);
            Stueck(x, 13.5f, 0f, 1.2f, 13f, 96f, wand, true);
            for (float z = -42f; z <= 42f; z += 12f)
            {
                Stueck(x + s * 0.65f, 13.5f, z, 0.1f, 9f, 6f, warm, false);
                Stueck(x + s * 0.72f, 13.5f, z, 0.1f, 9f, 0.4f, dach, false);
                Stueck(x + s * 0.9f, 11f, z + 6f, 1f, 22f, 1.4f, kante, false);
            }
            foreach (float z in new[] { -24f, 0f, 24f })
            {
                Stueck(x + s * 0.6f, 7.2f, z, 0.6f, 0.5f, 9f, neonGold, false);
                foreach (float k in new[] { -4.2f, 4.2f }) Stueck(x, 3.5f, z + k, 1.6f, 7f, 0.5f, kante, false);
            }
        }
        Stueck(0f, 10f, 47.4f, 46f, 20f, 1.2f, wand, true);
        foreach (float s in new[] { -1f, 1f })
        {
            Stueck(s * 14.5f, 10f, -47.4f, 17f, 20f, 1.2f, wand, true);
            Stueck(s * 6.4f, 9.4f, -48.2f, 0.8f, 19f, 0.6f, neonGold, false);
        }
        Stueck(0f, 19.5f, -47.4f, 12f, 1f, 1.2f, wand, false);
        Stueck(0f, 18.7f, -48.2f, 13.6f, 0.7f, 0.6f, neonGold, false);
        Stueck(0f, 8f, -47.4f, 12f, 1.2f, 1.2f, wand, false);

        const int teile = 14;
        for (int i = 0; i < teile; i++)
        {
            float a0 = Mathf.Lerp(-90f, 90f, i / (float)teile) * Mathf.Deg2Rad, a1 = Mathf.Lerp(-90f, 90f, (i + 1) / (float)teile) * Mathf.Deg2Rad;
            Vector2 p0 = new Vector2(Mathf.Sin(a0) * 23f, 20f + Mathf.Cos(a0) * 11f), p1 = new Vector2(Mathf.Sin(a1) * 23f, 20f + Mathf.Cos(a1) * 11f);
            var m = (p0 + p1) * 0.5f;
            var d = p1 - p0;
            var o = L(m.x, m.y, 0f);
            var kipp = dreh * Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            bool glas = i == 5 || i == 8;
            N(o, glas ? licht : dach).Kasten(o, new Vector3(d.magnitude + 0.2f, 0.5f, 97f), kipp);
            foreach (float z in new[] { -47.4f, 47.4f })
            {
                var g = L(m.x, (20f + m.y) / 2f, z);
                N(g, wand).Kasten(g, new Vector3(Mathf.Abs(d.x) + 0.1f, m.y - 20f, 1.2f), dreh);
            }
            for (float z = -36f; z <= 36f; z += 24f)
            {
                var rippe = L(m.x, m.y - 0.5f, z);
                N(rippe, kante).Kasten(rippe, new Vector3(d.magnitude + 0.2f, 0.4f, 0.5f), kipp);
            }
        }

        foreach (float s in new[] { -1f, 1f })
        {
            Stueck(s * 8.5f, 9.6f, 8f, 9f, 0.5f, 74f, kante, false);
            for (float z = -26f; z <= 44f; z += 14f)
            {
                Stueck(s * 12.4f, 4.7f, z, 0.6f, 9.4f, 0.6f, dach, true);
                Stueck(s * 8.5f, 11.3f, z + 5f, 2.6f, 2.8f, 6f, new[] { linien[2], linien[1], kante, neonPink }[Mathf.Abs((int)z) % 4], false);
            }
            foreach (var (z, hoch) in new[] { (-38f, 2), (-12f, 1), (14f, 3), (34f, 2) })
                for (int i = 0; i < hoch; i++) Stueck(s * 17.6f, 1.3f + i * 2.6f, z, 3f, 2.6f, 7f, i % 2 == 0 ? wand : dach, i == 0);
        }
        foreach (float z in new[] { -16f, 22f })
        {
            Stueck(0f, 18.5f, z, 44f, 0.9f, 1.4f, neonGold, false);
            Stueck(7f, 17.4f, z, 2.4f, 1.4f, 2f, dach, false);
            Stueck(7f, 14.8f, z, 0.12f, 4f, 0.12f, kante, false);
        }
        for (float z = -36f; z <= 36f; z += 24f)
        {
            var lampe = Punkt("Lampe", halter, L(0f, 21f, z), Quaternion.identity).gameObject.AddComponent<Light>();
            lampe.type = LightType.Point;
            lampe.range = 34f;
            lampe.intensity = 30f;
            lampe.color = new Color(1f, 0.82f, 0.55f);
        }
    }

    static float ZielLaenge(string pfad, bool faehrt)
    {
        if (pfad.Contains("Transporter")) return faehrt ? 14.5f : 12f;
        if (pfad.Contains("Muldenkipper")) return faehrt ? 10f : 8.5f;
        return faehrt ? 9f : 7.5f;
    }

    static void Parkplaetze(Transform eltern, List<string> fahrzeuge)
    {
        var z = new System.Random(29);
        var haupt = plan.strassen.Where(w => w.art == 0 && Vector2.Distance(V(w.a), V(w.b)) > 22f).OrderBy(w => z.Next()).Take(45).ToList();
        var halter = new GameObject("Geparkt").transform;
        halter.SetParent(eltern, false);
        foreach (var w in haupt)
        {
            Vector2 a = V(w.a), b = V(w.b);
            var d = (b - a).normalized;
            var quer = new Vector2(d.y, -d.x) * (z.Next(2) == 0 ? -1f : 1f);
            var platz = new GameObject("Wagen").transform;
            platz.SetParent(halter, false);
            string vorlagePfad = fahrzeuge[z.Next(fahrzeuge.Count)];
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(vorlagePfad), eltern.gameObject.scene);
            go.transform.SetParent(platz, false);
            foreach (var an in go.GetComponentsInChildren<Animator>()) an.enabled = false;
            var g = Grenzen(go);
            go.transform.localScale *= ZielLaenge(vorlagePfad, false) / Mathf.Max(g.size.x, g.size.z);
            g = Grenzen(go);
            go.transform.localRotation = Quaternion.Euler(0f, g.size.x > g.size.z ? 90f : 0f, 0f) * go.transform.localRotation;
            g = Grenzen(go);
            go.transform.position += new Vector3(-g.center.x, -g.min.y, -g.center.z);
            var kasten = platz.gameObject.AddComponent<BoxCollider>();
            g = Grenzen(go);
            kasten.center = new Vector3(0f, g.size.y / 2f, 0f);
            kasten.size = g.size;
            platz.SetPositionAndRotation(O((a + b) * 0.5f + quer * 4.6f), Quaternion.LookRotation(new Vector3(d.x, 0f, d.y)));
        }
    }
}
