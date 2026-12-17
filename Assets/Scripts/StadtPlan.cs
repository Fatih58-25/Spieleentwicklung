using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class StadtPlan
{
    public class Haus
    {
        public Vector3 ort;
        public float dreh, breit, tief;
        public int etagen, lageU, lageV;
        public Stoffart wand, dach;
        public bool flach, laden, kamin;
    }

    public class Stueck
    {
        public string name;
        public Vector3 ort;
        public float dreh, groesse;
    }

    public class Aufkleber
    {
        public Stoffart stoff;
        public Rect uv;
        public Vector3 ort;
        public Quaternion lage;
        public float breit, hoch;
    }

    public struct Viereck
    {
        public Stoffart stoff;
        public Vector3 a, b, c, d;
    }

    enum Art { Altstadt, Backstein, Kirche, Markt, Garten, Kanal, Werk, Belegt, Tanklager, Hochhaus, Dorf, Leuchtturm, Funkturm }

    class Viertel
    {
        public int band, zelle;
        public float winkel, rm, hb, ht;
        public Art art;

        public Vector3 P(float u, float v, float y = StadtRegel.Boden)
        {
            return StadtRegel.Punkt(winkel + u / rm * Mathf.Rad2Deg, rm + v, y);
        }

        public float Dreh(float u)
        {
            return winkel + u / rm * Mathf.Rad2Deg;
        }
    }

    public readonly List<Haus> haeuser = new List<Haus>();
    public readonly List<Stueck> stuecke = new List<Stueck>();
    public readonly List<Aufkleber> aufkleber = new List<Aufkleber>();
    public readonly List<Viereck> boden = new List<Viereck>();
    public readonly List<Viereck> mauern = new List<Viereck>();
    public readonly List<Vector3> punkte = new List<Vector3>();
    public readonly List<List<int>> kanten = new List<List<int>>();
    public readonly List<(int klang, Vector3 ort)> klaenge = new List<(int, Vector3)>();

    static readonly Rect[] Graffiti =
    {
        new Rect(0.406f, 0.012f, 0.309f, 0.199f), new Rect(0.035f, 0.023f, 0.336f, 0.168f), new Rect(0.77f, 0.184f, 0.215f, 0.445f),
        new Rect(0.383f, 0.234f, 0.336f, 0.125f), new Rect(0.004f, 0.379f, 0.387f, 0.184f), new Rect(0.422f, 0.488f, 0.32f, 0.098f),
        new Rect(0.012f, 0.59f, 0.406f, 0.164f), new Rect(0.82f, 0.648f, 0.164f, 0.34f), new Rect(0.004f, 0.793f, 0.207f, 0.121f),
        new Rect(0.059f, 0.809f, 0.379f, 0.184f)
    };

    static readonly Rect[] Gully1 = { new Rect(0.039f, 0.039f, 0.426f, 0.426f), new Rect(0.043f, 0.547f, 0.426f, 0.422f), new Rect(0.539f, 0.547f, 0.434f, 0.414f) };
    static readonly Rect[] Gully2 = { new Rect(0.102f, 0.109f, 0.312f, 0.332f), new Rect(0.531f, 0.133f, 0.449f, 0.344f) };
    static readonly Rect[] Flecken = { new Rect(0.066f, 0.039f, 0.293f, 0.121f), new Rect(0.797f, 0.605f, 0.168f, 0.277f), new Rect(0.008f, 0.77f, 0.219f, 0.207f), new Rect(0.297f, 0.789f, 0.195f, 0.176f) };
    static readonly Rect[] Risse = { new Rect(0.516f, 0.031f, 0.449f, 0.207f), new Rect(0.516f, 0.266f, 0.473f, 0.223f) };

    readonly System.Random zufall = new System.Random(2047);
    readonly Dictionary<string, Vector3> masse = new Dictionary<string, Vector3>();
    readonly StadtDaten daten;
    readonly Dictionary<Vector2Int, List<Haus>> hausFeld = new Dictionary<Vector2Int, List<Haus>>();
    readonly Dictionary<Vector2Int, List<int>> punktFeld = new Dictionary<Vector2Int, List<int>>();
    readonly List<Vector3[]> linien = new List<Vector3[]>();

    public StadtPlan(StadtDaten daten)
    {
        this.daten = daten;
        foreach (var b in daten.bausteine) masse[b.name] = b.mass;
        Entwerfen();
        Netz();
    }

    float Zahl(float a, float b)
    {
        return a + (float)zufall.NextDouble() * (b - a);
    }

    bool Wurf(double chance)
    {
        return zufall.NextDouble() < chance;
    }

    string Eins(params string[] namen)
    {
        var da = namen.Where(masse.ContainsKey).ToArray();
        return da.Length == 0 ? "" : da[zufall.Next(da.Length)];
    }

    string Aus(string anfang)
    {
        var da = masse.Keys.Where(n => n.StartsWith(anfang)).OrderBy(n => n, System.StringComparer.Ordinal).ToArray();
        return da.Length == 0 ? "" : da[zufall.Next(da.Length)];
    }

    readonly Dictionary<string, int> reihe = new Dictionary<string, int>();

    string Reihum(params string[] namen)
    {
        var da = namen.Where(masse.ContainsKey).ToArray();
        if (da.Length == 0) return "";
        reihe.TryGetValue(namen[0], out int n);
        reihe[namen[0]] = n + 1;
        return da[n % da.Length];
    }

    bool untertasse;

    bool Frei(Vector3 o, float radius)
    {
        var rel = o - StadtRegel.Mitte;
        if (rel.x * rel.x + rel.z * rel.z < 1080f * 1080f && (Mathf.Abs(rel.x) < 10f + radius || Mathf.Abs(rel.z) < 10f + radius)) return false;
        foreach (var k in daten.freiKreise)
        {
            float dx = o.x - k.x, dz = o.z - k.y, weit = k.z + radius;
            if (dx * dx + dz * dz < weit * weit) return false;
        }
        foreach (var k in daten.freiKaesten)
            if (Mathf.Abs(o.x - k.x) < k.z + radius && Mathf.Abs(o.z - k.y) < k.w + radius) return false;
        return true;
    }

    bool Setze(string name, Vector3 ort, float dreh, float groesse = 1f, bool pruefen = true)
    {
        if (!masse.TryGetValue(name, out var m)) return false;
        if (pruefen && !Frei(ort, Mathf.Max(m.x, m.z) * groesse * 0.45f)) return false;
        stuecke.Add(new Stueck { name = name, ort = ort, dreh = dreh, groesse = groesse });
        return true;
    }

    void Entwerfen()
    {
        var alle = new List<Viertel>();
        for (int band = 0; band < StadtRegel.Baender; band++)
            for (int i = 0; i < StadtRegel.Zellen(band); i++)
            {
                if (!StadtRegel.StadtZelle(band, i)) continue;
                float rm = StadtRegel.Innen + (band + 0.5f) * StadtRegel.Band;
                alle.Add(new Viertel
                {
                    band = band, zelle = i, winkel = StadtRegel.Winkel(band, i), rm = rm,
                    hb = rm * StadtRegel.Schritt(band) * Mathf.Deg2Rad * 0.5f, ht = StadtRegel.Band * 0.5f
                });
            }
        Zuteilen(alle);
        foreach (var v in alle)
        {
            if (v.art == Art.Belegt) continue;
            Grund(v);
            Bebauen(v);
        }
        Ringstrasse(alle);
        Tore();
    }

    void Zuteilen(List<Viertel> alle)
    {
        var misch = alle.OrderBy(_ => zufall.Next()).ToList();
        var vergeben = new List<(Art art, Vector3 ort)>();

        void Verteile(Art art, int menge, int vonBand, int bisBand, float abstand)
        {
            foreach (var v in misch)
            {
                if (menge <= 0) return;
                if (v.art != Art.Altstadt || v.band < vonBand || v.band > bisBand) continue;
                var ort = v.P(0f, 0f);
                if (vergeben.Any(x => x.art == art && (x.ort - ort).magnitude < abstand)) continue;
                v.art = art;
                vergeben.Add((art, ort));
                menge--;
            }
        }

        int werke = 0;
        foreach (var v in misch)
        {
            if (werke >= 2) break;
            if (v.band < 2 || v.band > 6 || v.art != Art.Altstadt) continue;
            var nachbar = alle.FirstOrDefault(n => n.band == v.band && n.zelle == v.zelle + 1 && n.art == Art.Altstadt);
            if (nachbar == null) continue;
            var ort = v.P(v.hb, 0f);
            if (vergeben.Any(x => (x.ort - ort).magnitude < 600f) || !Frei(ort, 90f)) continue;
            v.winkel = Mathf.Repeat(v.winkel + StadtRegel.Schritt(v.band) * 0.5f, 360f);
            v.hb *= 2f;
            v.art = Art.Werk;
            nachbar.art = Art.Belegt;
            vergeben.Add((Art.Werk, ort));
            werke++;
        }

        var reihe = alle.Where(v => v.band == 3 && v.art == Art.Altstadt).OrderBy(v => v.zelle).ToList();
        for (int i = 0; i + 3 < reihe.Count; i++)
        {
            if (reihe[i + 3].zelle - reihe[i].zelle != 3 || reihe[i].winkel > 80f) continue;
            for (int k = 0; k < 4; k++) reihe[i + k].art = Art.Kanal;
            break;
        }

        Verteile(Art.Kirche, 6, 0, 6, 420f);
        Verteile(Art.Markt, 6, 0, 5, 420f);
        Verteile(Art.Garten, 7, 2, 7, 350f);
        Verteile(Art.Hochhaus, 7, 1, 6, 350f);
        Verteile(Art.Tanklager, 4, 5, 7, 500f);
        Verteile(Art.Leuchtturm, 2, 7, 7, 700f);
        Verteile(Art.Funkturm, 3, 4, 7, 600f);
        Verteile(Art.Backstein, alle.Count / 8, 0, 6, 160f);
        foreach (var v in misch)
            if (v.art == Art.Altstadt && v.band == 7 && Wurf(0.55)) v.art = Art.Dorf;
    }

    void Flaeche(Viertel v, Stoffart stoff, float u0, float v0, float u1, float v1, float y, float raster = 9f)
    {
        int nu = Mathf.Max(1, Mathf.CeilToInt((u1 - u0) / raster)), nv = Mathf.Max(1, Mathf.CeilToInt((v1 - v0) / raster));
        for (int i = 0; i < nu; i++)
            for (int k = 0; k < nv; k++)
            {
                float a = Mathf.Lerp(u0, u1, i / (float)nu), b = Mathf.Lerp(u0, u1, (i + 1) / (float)nu);
                float c = Mathf.Lerp(v0, v1, k / (float)nv), d = Mathf.Lerp(v0, v1, (k + 1) / (float)nv);
                var mitte = v.P((a + b) * 0.5f, (c + d) * 0.5f);
                if (daten.freiKreise.Any(f => (new Vector2(mitte.x - f.x, mitte.z - f.y)).sqrMagnitude < f.z * f.z)) continue;
                boden.Add(new Viereck { stoff = stoff, a = v.P(a, c, y), b = v.P(a, d, y), c = v.P(b, d, y), d = v.P(b, c, y) });
            }
    }

    void Grund(Viertel v)
    {
        Flaeche(v, Stoffart.Pflaster, -v.hb, -v.ht, v.hb, v.ht, StadtRegel.Boden);
        float h = StadtRegel.Boden + 0.02f;
        Flaeche(v, Stoffart.Platten, -v.hb, -v.ht, -v.hb + 3.5f, v.ht, h);
        Flaeche(v, Stoffart.Platten, v.hb - 3.5f, -v.ht, v.hb, v.ht, h);
        Flaeche(v, Stoffart.Platten, -v.hb + 3.5f, -v.ht, v.hb - 3.5f, -v.ht + 3.5f, h);
        Flaeche(v, Stoffart.Platten, -v.hb + 3.5f, v.ht - 3.5f, v.hb - 3.5f, v.ht, h);
        Gasse(v, -v.hb, -v.ht, -v.hb, v.ht, 6f);
        Gasse(v, -v.hb, -v.ht, v.hb, -v.ht, 6f);
        Gasse(v, v.hb, -v.ht, v.hb, v.ht, 6f);
        Gasse(v, -v.hb, v.ht, v.hb, v.ht, 6f);
    }

    void Linie(Viertel v, float u0, float v0, float u1, float v1)
    {
        float lang = new Vector2(u1 - u0, v1 - v0).magnitude;
        int n = Mathf.Max(1, Mathf.CeilToInt(lang / 10f));
        var p = new Vector3[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            p[i] = v.P(Mathf.Lerp(u0, u1, t), Mathf.Lerp(v0, v1, t));
        }
        linien.Add(p);
    }

    void Gasse(Viertel v, float u0, float v0, float u1, float v1, float breit)
    {
        Linie(v, u0, v0, u1, v1);
        var richtung = new Vector2(u1 - u0, v1 - v0);
        float lang = richtung.magnitude;
        richtung /= lang;
        var quer = new Vector2(-richtung.y, richtung.x);
        float dreh = Mathf.Atan2(richtung.x, richtung.y) * Mathf.Rad2Deg;
        Vector3 An(float t, float seite) => v.P(u0 + richtung.x * t + quer.x * seite, v0 + richtung.y * t + quer.y * seite);
        float rand = breit * 0.5f - 0.45f;

        for (float t = Zahl(6f, 16f); t < lang - 4f; t += Zahl(24f, 38f))
        {
            bool links = Wurf(0.5);
            Setze("Struct_Pole_B", An(t, (links ? 1f : -1f) * (rand - 0.55f)), v.winkel + dreh + (links ? 0f : 180f));
        }

        for (float t = Zahl(3f, 9f); t < lang - 3f; t += Zahl(7f, 15f))
        {
            var ort = An(t, Wurf(0.5) ? rand : -rand);
            float d = v.winkel + dreh;
            double w = zufall.NextDouble();
            if (w < 0.11) Setze(Aus("Barrel_"), ort, d + Zahl(-20f, 20f), 0.8f);
            else if (w < 0.2) Setze(Aus("Wooden_box"), ort, d + Zahl(-25f, 25f));
            else if (w < 0.23) Setze(Aus("Palet_"), ort, d);
            else if (w < 0.25) Setze(Aus("Bags_on"), ort, d);
            else if (w < 0.27) Setze(Aus("Struct_FlowerBox"), ort, d + 90f);
        }

        for (float t = Zahl(4f, 14f); t < lang - 3f; t += Zahl(12f, 24f))
        {
            double w = zufall.NextDouble();
            var ort = An(t, Zahl(-rand * 0.6f, rand * 0.6f));
            if (!Frei(ort, 1f)) continue;
            if (w < 0.35) Boden(Stoffart.Gully1, Gully1, ort, v.winkel + dreh, 0.9f);
            else if (w < 0.55) Boden(Stoffart.Gully2, Gully2, ort, v.winkel + dreh, 1f);
            else if (w < 0.85) Boden(Stoffart.Flecken, Flecken, ort, Zahl(0f, 360f), Zahl(1.4f, 3f));
            else Boden(Stoffart.Risse, Risse, ort, Zahl(0f, 360f), Zahl(2f, 3.6f));
        }
    }

    void Boden(Stoffart stoff, Rect[] wahl, Vector3 ort, float dreh, float breit)
    {
        var uv = wahl[zufall.Next(wahl.Length)];
        aufkleber.Add(new Aufkleber
        {
            stoff = stoff, uv = uv, ort = ort + Vector3.up * 0.04f, lage = Quaternion.Euler(90f, dreh, 0f),
            breit = breit, hoch = breit * uv.height / uv.width
        });
    }

    void Bloecke(Viertel v, float u0, float v0, float u1, float v1, float hoechst, List<Rect> aus)
    {
        float w = u1 - u0, h = v1 - v0;
        if (Mathf.Max(w, h) <= hoechst)
        {
            aus.Add(new Rect(u0, v0, w, h));
            return;
        }
        float breit = Zahl(3.4f, 5.2f);
        if (w >= h)
        {
            float s = u0 + w * Zahl(0.4f, 0.6f);
            Gasse(v, s, v0, s, v1, breit);
            Bloecke(v, u0, v0, s - breit * 0.5f, v1, hoechst, aus);
            Bloecke(v, s + breit * 0.5f, v0, u1, v1, hoechst, aus);
        }
        else
        {
            float s = v0 + h * Zahl(0.4f, 0.6f);
            Gasse(v, u0, s, u1, s, breit);
            Bloecke(v, u0, v0, u1, s - breit * 0.5f, hoechst, aus);
            Bloecke(v, u0, s + breit * 0.5f, u1, v1, hoechst, aus);
        }
    }

    List<Rect> Raster(Viertel v, float hoechst = 34f, params Rect[] reserviert)
    {
        var gebiete = new List<Rect> { Rect.MinMaxRect(-v.hb + 3.8f, -v.ht + 3.8f, v.hb - 3.8f, v.ht - 3.8f) };
        const float g = 3.6f;
        foreach (var r in reserviert)
        {
            var s = Rect.MinMaxRect(r.xMin - g, r.yMin - g, r.xMax + g, r.yMax + g);
            var rest = new List<Rect>();
            void Nimm(float x0, float y0, float x1, float y1)
            {
                if (x1 - x0 >= 8f && y1 - y0 >= 8f) rest.Add(Rect.MinMaxRect(x0, y0, x1, y1));
            }
            foreach (var a in gebiete)
            {
                if (!a.Overlaps(s))
                {
                    rest.Add(a);
                    continue;
                }
                Nimm(a.xMin, a.yMin, Mathf.Min(s.xMin, a.xMax), a.yMax);
                Nimm(Mathf.Max(s.xMax, a.xMin), a.yMin, a.xMax, a.yMax);
                float x0 = a.xMin < s.xMin ? s.xMin + g : a.xMin;
                float x1 = a.xMax > s.xMax ? s.xMax - g : a.xMax;
                Nimm(x0, a.yMin, x1, Mathf.Min(s.yMin, a.yMax));
                Nimm(x0, Mathf.Max(s.yMax, a.yMin), x1, a.yMax);
            }
            gebiete = rest;
            float l = Mathf.Max(-v.hb, r.xMin - g * 0.5f), rr = Mathf.Min(v.hb, r.xMax + g * 0.5f);
            float u = Mathf.Max(-v.ht, r.yMin - g * 0.5f), o = Mathf.Min(v.ht, r.yMax + g * 0.5f);
            Linie(v, l, u, rr, u);
            Linie(v, l, o, rr, o);
            Linie(v, l, u, l, o);
            Linie(v, rr, u, rr, o);
        }
        var aus = new List<Rect>();
        foreach (var a in gebiete) Bloecke(v, a.xMin, a.yMin, a.xMax, a.yMax, hoechst, aus);
        return aus;
    }

    void Bebauen(Viertel v)
    {
        switch (v.art)
        {
            case Art.Altstadt:
                foreach (var b in Raster(v)) Block(v, b);
                break;
            case Art.Backstein:
                Backstein(v);
                break;
            case Art.Kirche:
                Kirche(v);
                break;
            case Art.Markt:
                Markt(v);
                break;
            case Art.Garten:
                Garten(v);
                break;
            case Art.Kanal:
                Kanal(v);
                break;
            case Art.Werk:
                Werk(v);
                break;
            case Art.Tanklager:
                Tanklager(v);
                break;
            case Art.Hochhaus:
                Hochhaus(v);
                break;
            case Art.Dorf:
                Dorf(v);
                break;
            case Art.Leuchtturm:
                Turmplatz(v, "LightHouse_A");
                break;
            case Art.Funkturm:
                Turmplatz(v, "Struct_RadioTower_A");
                break;
        }
    }

    void Block(Viertel v, Rect b)
    {
        double w = zufall.NextDouble();
        if (w < 0.055) Platz(v, b);
        else if (w < 0.09) Gruen(v, b);
        else if (w < 0.135) Hof(v, b);
        else Haeuserblock(v, b);
    }

    void Haeuserblock(Viertel v, Rect b)
    {
        float tief = Mathf.Clamp(Mathf.Min(b.width, b.height) * 0.34f, 4.5f, 9.5f);
        if (b.width < 9f || b.height < 9f) tief = Mathf.Min(b.width, b.height) * 0.5f;
        var farben = new[] { Stoffart.Ocker, Stoffart.Terrakotta, Stoffart.Creme, Stoffart.Blaugrau, Stoffart.Ziegel };
        var a = farben[zufall.Next(farben.Length)];
        var c = farben[zufall.Next(farben.Length)];
        int basis = v.band < 2 ? 4 : v.band < 5 ? 3 : 2;
        bool zweiSeiten = b.width < tief * 2f + 0.5f || b.height < tief * 2f + 0.5f;

        for (int seite = 0; seite < 4; seite++)
        {
            bool quer = seite % 2 == 0;
            if (zweiSeiten && (b.width >= b.height) != quer) continue;
            float von = quer ? b.xMin : b.yMin + (zweiSeiten ? 0f : tief);
            float bis = quer ? b.xMax : b.yMax - (zweiSeiten ? 0f : tief);
            float s = von;
            while (bis - s >= 3.6f)
            {
                float breit = Zahl(5f, 9.5f);
                if (bis - s - breit < 4.5f) breit = bis - s;
                if (breit > 11f) breit *= 0.5f;
                if (s > von && bis - s - breit > 4.5f && Wurf(0.07))
                {
                    s += 2.4f;
                    continue;
                }
                float mu = quer ? s + breit * 0.5f : seite == 1 ? b.xMax - tief * 0.5f : b.xMin + tief * 0.5f;
                float mv = quer ? seite == 0 ? b.yMax - tief * 0.5f : b.yMin + tief * 0.5f : s + breit * 0.5f;
                Gebaeude(v, mu, mv, seite * 90f, breit, tief, Mathf.Clamp(basis + zufall.Next(-1, 2), 2, 6), Wurf(0.65) ? a : c);
                s += breit;
            }
        }

        if (b.width - tief * 2f > 5f && b.height - tief * 2f > 5f)
        {
            var mitte = v.P(b.center.x, b.center.y);
            double w = zufall.NextDouble();
            if (w < 0.3) Setze(Aus("TreeCreator_Small"), mitte, Zahl(0f, 360f), Zahl(0.6f, 0.9f));
            else if (w < 0.42) Setze(Aus("Dumpsters"), mitte, v.winkel);
            else if (w < 0.52) Setze(Aus("Prop_SmallTable"), mitte, v.winkel);
            else if (w < 0.6) Setze("Struct_Pole_A", mitte, v.winkel);
        }
    }

    void Gebaeude(Viertel v, float u, float mv, float seite, float breit, float tief, int etagen, Stoffart wand)
    {
        var ort = v.P(u, mv);
        float dreh = v.Dreh(u) + seite;
        if (!Frei(ort, Mathf.Max(breit, tief) * 0.5f)) return;
        var h = new Haus
        {
            ort = ort, dreh = dreh, breit = breit, tief = tief, etagen = etagen, wand = wand,
            flach = Wurf(0.22), dach = Wurf(0.62) ? Stoffart.DachRot : Stoffart.DachSchiefer,
            laden = Wurf(0.3), kamin = Wurf(0.55), lageU = zufall.Next(4), lageV = zufall.Next(4)
        };
        haeuser.Add(h);
        var lage = Quaternion.Euler(0f, dreh, 0f);
        if (breit > 4.5f && Wurf(0.075))
        {
            var uv = Graffiti[zufall.Next(Graffiti.Length)];
            float hoch = Zahl(1.4f, 2.1f);
            float weit = Mathf.Min(hoch * uv.width / uv.height, breit - 0.8f);
            aufkleber.Add(new Aufkleber
            {
                stoff = Stoffart.Graffiti, uv = uv, breit = weit, hoch = weit * uv.height / uv.width,
                ort = ort + lage * new Vector3(Zahl(-0.3f, 0.3f), 1.3f, tief * 0.5f + 0.03f), lage = Quaternion.Euler(0f, dreh + 180f, 0f)
            });
        }
        if (Wurf(0.14)) Setze("Prop_Lamp_E", ort + lage * new Vector3(Zahl(-0.35f, 0.35f) * breit, 2.9f, tief * 0.5f + 0.17f), dreh, 1f, false);
        if (Wurf(0.045)) Setze(Eins("Conditioner_v1", "Electric_box_v1"), ort + lage * new Vector3(Zahl(-0.35f, 0.35f) * breit, Zahl(3.6f, 5.2f), tief * 0.5f + 0.16f), dreh, 1f, false);
    }

    void Platz(Viertel v, Rect b)
    {
        Flaeche(v, Stoffart.Platten, b.xMin, b.yMin, b.xMax, b.yMax, StadtRegel.Boden + 0.02f);
        var mitte = v.P(b.center.x, b.center.y);
        Setze(Eins("Prop_Clock_A", "Struct_Pavilion_A", "Struct_Pavilion_B", "Struct_Kiosk_A", "Struct_Roundabout_A", "TreeCreator_Crinkly_A"), mitte, v.winkel + 90f * zufall.Next(4), 1f);
        for (int i = 0; i < 4; i++)
        {
            var richtung = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward;
            float weit = Mathf.Min(b.width, b.height) * 0.36f;
            var ort = v.P(b.center.x + richtung.x * weit, b.center.y + richtung.z * weit);
            Setze("Prop_ParkBench_A", ort, v.winkel + i * 90f + 180f);
            var ecke = v.P(b.center.x + (i < 2 ? 1f : -1f) * b.width * 0.42f, b.center.y + (i % 2 == 0 ? 1f : -1f) * b.height * 0.42f);
            if (Wurf(0.5)) Setze("Struct_Pole_B", ecke, v.winkel + (i < 2 ? 180f : 0f));
            else Stand(v, ecke, v.winkel + i * 90f);
        }
        Linie(v, b.xMin - 2.5f, b.center.y + 3f, b.xMax + 2.5f, b.center.y + 3f);
        Linie(v, b.center.x + 3f, b.yMin - 2.5f, b.center.x + 3f, b.yMax + 2.5f);
    }

    void Stand(Viertel v, Vector3 ort, float dreh)
    {
        if (!Frei(ort, 2f)) return;
        var lage = Quaternion.Euler(0f, dreh, 0f);
        var tisch = Eins("Prop_LargeTable_A", "Prop_SmallTable_A", "Prop_SmallTable_B");
        Setze(tisch, ort, dreh);
        float platte = masse.TryGetValue(tisch, out var tm) ? tm.y : 0.8f;
        Setze(Aus("Prop_Chair"), ort + lage * new Vector3(0f, 0f, -1.2f), dreh);
        Setze(Aus("Prop_Vase"), ort + lage * new Vector3(0.2f, platte, 0.05f), dreh, 1f, false);
        if (Wurf(0.25)) Setze("Prop_Lamp_A", ort + lage * new Vector3(-0.2f, platte, 0f), dreh, 1f, false);
        if (Wurf(0.4)) Setze(Reihum("Prop_Lamp_C", "Prop_Lamp_D", "Prop_Lamp_B"), ort + Vector3.up * 1.45f + lage * new Vector3(0.9f, 0f, 0f), dreh, 0.7f, false);
        if (Wurf(0.6)) Setze(Aus("Prop_Rug"), ort + lage * new Vector3(0f, 0.02f, 1.6f), dreh, 0.7f, false);
        if (Wurf(0.35)) Setze(Aus("Prop_Painting"), ort + lage * new Vector3(-1.4f, 0.55f, 0f), dreh + Zahl(-15f, 15f), 1f, false);
        var kante = lage * Vector3.right;
        var vorn = lage * Vector3.forward;
        var stoff = Wurf(0.5) ? Stoffart.MarkiseRot : Stoffart.MarkiseGruen;
        var hinten = ort + Vector3.up * 2.75f - vorn * 1.1f;
        var front = ort + Vector3.up * 2.3f + vorn * 1.1f;
        mauern.Add(new Viereck { stoff = stoff, a = front - kante * 1.6f, b = hinten - kante * 1.6f, c = hinten + kante * 1.6f, d = front + kante * 1.6f });
        mauern.Add(new Viereck { stoff = stoff, a = front + kante * 1.6f, b = hinten + kante * 1.6f, c = hinten - kante * 1.6f, d = front - kante * 1.6f });
        foreach (float x in new[] { -1.55f, 1.55f })
        {
            Quader(ort + lage * new Vector3(x, 0f, 1.05f), dreh, new Vector3(0.1f, 2.3f, 0.1f), Stoffart.Holz);
            Quader(ort + lage * new Vector3(x, 0f, -1.05f), dreh, new Vector3(0.1f, 2.72f, 0.1f), Stoffart.Holz);
        }
    }

    void Gruen(Viertel v, Rect b)
    {
        Flaeche(v, Stoffart.Gras, b.xMin, b.yMin, b.xMax, b.yMax, StadtRegel.Boden + 0.02f);
        Vector3 Irgendwo(float rand) => v.P(Zahl(b.xMin + rand, b.xMax - rand), Zahl(b.yMin + rand, b.yMax - rand));
        int menge = Mathf.RoundToInt(b.width * b.height / 130f);
        for (int i = 0; i < menge; i++) Setze(Aus("TreeCreator"), Irgendwo(2f), Zahl(0f, 360f), Zahl(0.55f, 0.95f));
        for (int i = 0; i < menge; i++) Setze(Aus("DecoBush"), Irgendwo(1f), Zahl(0f, 360f), Zahl(0.8f, 1.3f));
        for (int i = 0; i < menge * 4; i++) Setze(Aus("Grass_"), Irgendwo(0.5f), Zahl(0f, 360f), Zahl(0.8f, 1.4f));
        for (int i = 0; i < 3; i++) Setze(Eins("Rock_A", "Rock_B", "CobbleRock_A", "CobbleRock_C", "CobbleRock_E"), Irgendwo(2f), Zahl(0f, 360f));
        Setze("Prop_ParkBench_A", v.P(b.center.x, b.yMin + 1.2f), v.winkel);
        Setze("Prop_ParkBench_A", v.P(b.center.x, b.yMax - 1.2f), v.winkel + 180f);
        Linie(v, b.xMin - 2.5f, b.center.y, b.xMax + 2.5f, b.center.y);
    }

    void Hof(Viertel v, Rect b)
    {
        Flaeche(v, Stoffart.Asphalt, b.xMin, b.yMin, b.xMax, b.yMax, StadtRegel.Boden + 0.02f);
        var mitte = v.P(b.center.x, b.center.y);
        float platz = Mathf.Min(b.width, b.height);
        var halle = platz > 25f ? Eins("Hangar_v3", "Hangar_v4", "Hangar_v2_basic") : Eins("Hangar_v1_full", "Barn1_B");
        if (masse.TryGetValue(halle, out var m))
        {
            float g = Mathf.Min(1f, (platz - 4f) / Mathf.Max(m.x, m.z));
            Setze(halle, mitte, v.winkel + 90f * zufall.Next(4), g);
        }
        for (int i = 0; i < 10; i++)
        {
            float rand = zufall.Next(4);
            var ort = v.P(
                rand < 2 ? (rand == 0 ? b.xMin + 1.6f : b.xMax - 1.6f) : Zahl(b.xMin + 2f, b.xMax - 2f),
                rand < 2 ? Zahl(b.yMin + 2f, b.yMax - 2f) : (rand == 2 ? b.yMin + 1.6f : b.yMax - 1.6f));
            var name = Eins("Barrel_v2_quadro", "Barrel_v3_single", "Wooden_box_v1_LD1", "Wooden_box_v1_LD2square", "Palet_v1_set", "Bags_on_pallet_v1_1", "Dumpsters_v1_empty", "Generator_v1", "Prop_Cabinet_A", "Prop_Sofa_A", "Prop_Bed_A", "UNIConcrete_wall_v1_S_single");
            Setze(name, ort, v.winkel + 90f * zufall.Next(4));
        }
        Linie(v, b.xMin - 2.5f, b.yMin + 3f, b.xMax + 2.5f, b.yMin + 3f);
    }

    void Backstein(Viertel v)
    {
        foreach (var b in Raster(v, 66f))
        {
            for (int seite = 0; seite < 4; seite++)
            {
                bool quer = seite % 2 == 0;
                float halb = (quer ? b.width : b.height - 18f) * 0.5f;
                float aussen = (quer ? b.height : b.width) * 0.5f;
                float x = -halb;
                while (x < halb - 8f)
                {
                    var name = Eins("BrickHouse_A", "BrickHouse_B", "BrickHouse_C", "IndBuilding2_A", "IndBuilding2_B", "IndBuilding1_A", "IndBuilding1_C", "IndBuilding1_B");
                    if (name == "") break;
                    var m = masse[name];
                    bool drehen = m.z > m.x;
                    float breit = Mathf.Max(m.x, m.z), tief = Mathf.Min(m.x, m.z);
                    if (x + breit > halb + 1f)
                    {
                        name = Eins("IndBuilding2_A");
                        if (name == "" || x + masse[name].x > halb + 1.5f) break;
                        m = masse[name];
                        drehen = false;
                        breit = m.x;
                        tief = m.z;
                    }
                    if (tief > aussen) break;
                    float entlang = x + breit * 0.5f, innen = aussen - tief * 0.5f;
                    float u = b.center.x + (seite == 0 ? entlang : seite == 2 ? -entlang : seite == 1 ? innen : -innen);
                    float mv = b.center.y + (seite == 0 ? innen : seite == 2 ? -innen : seite == 1 ? -entlang : entlang);
                    Setze(name, v.P(u, mv), v.Dreh(u) + seite * 90f + (drehen ? 90f : 0f));
                    x += breit + Zahl(0.2f, 1.6f);
                }
            }
            if (b.width > 40f && b.height > 40f)
                for (int i = 0; i < 6; i++)
                    Setze(Eins("TreeCreator_Small_A", "TreeCreator_Small_B", "Prop_ParkBench_A", "Barrel_v2_quadro", "Dumpsters_v1_garbadge"), v.P(b.center.x + Zahl(-7f, 7f), b.center.y + Zahl(-7f, 7f)), Zahl(0f, 360f));
        }
    }

    void Kirche(Viertel v)
    {
        var frei = new Rect(-30f, -34f, 60f, 68f);
        foreach (var b in Raster(v, 30f, frei)) Haeuserblock(v, b);
        var name = Eins("Church1_A", "Church1_B");
        Setze(name, v.P(-10f, 2f), v.winkel);
        for (float u = 6f; u <= 28f; u += 3.2f)
            for (float t = -30f; t <= 6f; t += 3.6f)
                if (Wurf(0.75)) Setze(Aus("Prop_Gravestone"), v.P(u + Zahl(-0.5f, 0.5f), t), v.winkel + 180f + Zahl(-8f, 8f));
        Flaeche(v, Stoffart.Gras, 4f, -32f, 30f, 9f, StadtRegel.Boden + 0.02f);
        for (int i = 0; i < 9; i++) Setze(Eins("TreeCreator_Tall_C_Dead", "TreeCreator_Tall_A", "TreeCreator_Tall_B"), v.P(Zahl(8f, 30f), Zahl(10f, 32f)), Zahl(0f, 360f), 0.8f);
        for (int i = 0; i < 40; i++) Setze(Aus("Grass_"), v.P(Zahl(5f, 29f), Zahl(-31f, 8f)), Zahl(0f, 360f));
        for (int i = -2; i <= 2; i++) Setze("Prop_ChurchBench_A", v.P(16f + i * 3.4f, 22f), v.winkel + 180f);
        Setze("Prop_Pulpit_A", v.P(16f, 17f), v.winkel);
        Zaun(v, "Struct_Fence1_Mid_A", 31f, -33f, 31f, 10f);
        Zaun(v, "Struct_Fence1_Mid_A", 4f, -33f, 31f, -33f);
        Linie(v, -v.hb, -36f, v.hb, -36f);
        Linie(v, 2f, -36f, 2f, 36f);
        Klang(0, v.P(0f, 0f, 12f));
    }

    void Klang(int welcher, Vector3 ort)
    {
        if (daten.klaenge != null && welcher < daten.klaenge.Length) klaenge.Add((welcher, ort));
    }

    void Zaun(Viertel v, string name, float u0, float v0, float u1, float v1)
    {
        if (!masse.TryGetValue(name, out var m)) return;
        float stueck = Mathf.Max(m.x, m.z, 1.5f);
        bool entlangX = m.x >= m.z;
        float lang = new Vector2(u1 - u0, v1 - v0).magnitude;
        int n = Mathf.Max(1, Mathf.FloorToInt(lang / stueck));
        float richtung = Mathf.Atan2(u1 - u0, v1 - v0) * Mathf.Rad2Deg;
        for (int i = 0; i < n; i++)
        {
            float t = (i + 0.5f) / n;
            float u = Mathf.Lerp(u0, u1, t);
            Setze(name, v.P(u, Mathf.Lerp(v0, v1, t)), v.Dreh(u) + richtung + (entlangX ? 90f : 0f));
        }
    }

    void Markt(Viertel v)
    {
        var frei = new Rect(-32f, -32f, 64f, 64f);
        foreach (var b in Raster(v, 30f, frei)) Haeuserblock(v, b);
        Flaeche(v, Stoffart.Platten, -34f, -34f, 34f, 34f, StadtRegel.Boden + 0.02f);
        for (float u = -26f; u <= 26f; u += 7.5f)
            for (float t = -20f; t <= 14f; t += 8.5f)
                if (Wurf(0.7)) Stand(v, v.P(u + Zahl(-0.8f, 0.8f), t), v.winkel + (Wurf(0.5) ? 0f : 180f));
        Setze("Hangar_v2_basic", v.P(-14f, 25f), v.winkel + 180f);
        Setze(Reihum("Struct_BillBoard_A", "Struct_Billboard_B", "Struct_Billboard_C"), v.P(18f, 28f), v.winkel + 180f);
        Setze("Prop_Clock_A", v.P(0f, -28f), v.winkel);
        Setze("Struct_Kiosk_A", v.P(24f, -28f), v.winkel);
        Setze("Struct_Pavilion_B", v.P(-22f, -28f), v.winkel);
        if (!untertasse) untertasse = Setze("Prop_FlyingSaucer", v.P(9f, 23f), Zahl(0f, 360f));
        for (int i = 0; i < 14; i++)
            Setze(Eins("Prop_Sofa_A", "Prop_Cabinet_A", "Prop_Cabinet_B", "Prop_Bed_A", "Prop_Bed_B", "Wooden_box_v1_LD1", "Wooden_box_v1_LD2", "Barrel_v3_single", "Bags_on_pallet_v1_2"), v.P(Zahl(-30f, 30f), Wurf(0.5) ? Zahl(17f, 22f) : Zahl(-25f, -23f)), Zahl(0f, 360f));
        Linie(v, -v.hb, -24f, v.hb, -24f);
        Linie(v, -v.hb, 19f, v.hb, 19f);
        Linie(v, 3.5f, -36f, 3.5f, 36f);
    }

    void Garten(Viertel v)
    {
        var frei = new Rect(-36f, -30f, 72f, 60f);
        foreach (var b in Raster(v, 30f, frei))
        {
            if (Wurf(0.45))
            {
                Gruen(v, b);
                var haus = Aus("Green");
                if (masse.TryGetValue(haus, out var m))
                    Setze(haus, v.P(b.center.x, b.center.y), v.Dreh(b.center.x) + (b.width > b.height == m.x > m.z ? 0f : 90f), Mathf.Min(1f, (Mathf.Min(b.width, b.height) - 4f) / Mathf.Min(m.x, m.z)));
            }
            else if (Wurf(0.5)) Gruen(v, b);
            else Haeuserblock(v, b);
        }
        Flaeche(v, Stoffart.Gras, -36f, -30f, 36f, 30f, StadtRegel.Boden + 0.02f);
        var villa = Reihum("Villa1_A", "Villa2_A", "Villa1_B", "Villa2_B", "Villa1_C", "Villa2_C", "Villa2_D");
        if (masse.TryGetValue(villa, out var vm)) Setze(villa, v.P(0f, 0f), v.winkel, Mathf.Min(1f, 56f / Mathf.Max(vm.x, vm.z)));
        for (int i = 0; i < 10; i++) Setze(Aus("TreeCreator"), v.P(Wurf(0.5) ? Zahl(-35f, -29f) : Zahl(29f, 35f), Zahl(-28f, 28f)), Zahl(0f, 360f), 0.8f);
        for (int i = 0; i < 12; i++) Setze(Aus("DecoBush"), v.P(Zahl(-34f, 34f), Wurf(0.5) ? Zahl(-29f, -25f) : Zahl(25f, 29f)), Zahl(0f, 360f));
        Zaun(v, "Struct_Fence2_Mid_A", -37f, -31f, -5f, -31f);
        Zaun(v, "Struct_Fence2_Mid_A", 5f, -31f, 37f, -31f);
        Linie(v, -v.hb, -33f, v.hb, -33f);
        Linie(v, -v.hb, 33f, v.hb, 33f);
        Klang(1, v.P(0f, 0f, 6f));
    }

    void Kanal(Viertel v)
    {
        var frei = new Rect(-v.hb, -11f, v.hb * 2f, 22f);
        foreach (var b in Raster(v, 34f, frei)) Block(v, b);
        Flaeche(v, Stoffart.Platten, -v.hb, -11f, v.hb, -6f, StadtRegel.Boden + 0.03f);
        Flaeche(v, Stoffart.Platten, -v.hb, 6f, v.hb, 11f, StadtRegel.Boden + 0.03f);
        Flaeche(v, Stoffart.Wasser, -v.hb, -6f, v.hb, 6f, StadtRegel.Boden + 0.035f);
        var bruecken = new[] { -v.hb * 0.45f, v.hb * 0.45f };
        foreach (float seite in new[] { -6f, 6f })
        {
            float u = -v.hb;
            while (u < v.hb - 0.1f)
            {
                float bis = Mathf.Min(u + 6f, v.hb);
                if (!bruecken.Any(x => Mathf.Abs((u + bis) * 0.5f - x) < 6f)) Quader(v.P((u + bis) * 0.5f, seite), v.Dreh((u + bis) * 0.5f), new Vector3(bis - u, 0.55f, 0.5f), Stoffart.Stein);
                u = bis;
            }
        }
        for (int i = 0; i < bruecken.Length; i++)
        {
            var name = i == 0 ? "BLD_Bridge_A" : "BLD_Bridge_B";
            if (masse.TryGetValue(name, out var m))
                Setze(name, v.P(bruecken[i], 0f), v.Dreh(bruecken[i]) + (m.x > m.z ? 90f : 0f), Mathf.Min(1f, 16f / Mathf.Max(m.x, m.z)), false);
            Linie(v, bruecken[i], -v.ht, bruecken[i], v.ht);
        }
        Setze("Prop_Boat_A", v.P(Zahl(-12f, 12f), Zahl(-2.5f, 2.5f), 0.1f), v.winkel + 90f);
        Setze("Prop_Boat_A", v.P(v.hb * 0.75f, 2f, 0.1f), v.winkel + 80f);
        if (v.zelle % 2 == 0) Setze("Prop_Ship_A", v.P(-v.hb * 0.78f, 0f, 0.1f), v.winkel + 90f, 0.45f);
        for (float u = -v.hb + 5f; u < v.hb; u += 18f) Setze("Struct_Pole_B", v.P(u, 9.5f), v.Dreh(u) + 90f);
        Linie(v, -v.hb, -9f, v.hb, -9f);
        Linie(v, -v.hb, 9f, v.hb, 9f);
    }

    void Quader(Vector3 fuss, float dreh, Vector3 mass, Stoffart stoff)
    {
        var lage = Quaternion.Euler(0f, dreh, 0f);
        Vector3 E(float x, float y, float z) => fuss + lage * new Vector3(x * mass.x * 0.5f, y * mass.y, z * mass.z * 0.5f);
        void V(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => mauern.Add(new Viereck { stoff = stoff, a = a, b = b, c = c, d = d });
        V(E(-1, 0, 1), E(1, 0, 1), E(1, 1, 1), E(-1, 1, 1));
        V(E(1, 0, -1), E(-1, 0, -1), E(-1, 1, -1), E(1, 1, -1));
        V(E(-1, 0, -1), E(-1, 0, 1), E(-1, 1, 1), E(-1, 1, -1));
        V(E(1, 0, 1), E(1, 0, -1), E(1, 1, -1), E(1, 1, 1));
        V(E(-1, 1, 1), E(1, 1, 1), E(1, 1, -1), E(-1, 1, -1));
    }

    void Werk(Viertel v)
    {
        var frei = new Rect(-66f, -v.ht, 132f, v.ht * 2f);
        foreach (var b in Raster(v, 30f, frei)) Haeuserblock(v, b);
        Flaeche(v, Stoffart.Asphalt, -64f, -v.ht + 4f, 64f, v.ht - 4f, StadtRegel.Boden + 0.02f);
        if (masse.TryGetValue("Werk", out var m)) Setze("Werk", v.P(0f, 0f, 0.06f), v.winkel, Mathf.Min(1f, Mathf.Min(122f / m.x, (v.ht * 2f - 10f) / m.z)), false);
        float t = v.ht - 2.5f;
        Zaun(v, "Concrete_fence_v2_S", -65f, -t, -8f, -t);
        Zaun(v, "Concrete_fence_v2_S", 8f, -t, 65f, -t);
        Zaun(v, "Concrete_fence_v2_S", -65f, t, -8f, t);
        Zaun(v, "Concrete_fence_v2_S", 8f, t, 65f, t);
        Zaun(v, "Concrete_fence_v2_S", -65f, -t, -65f, t);
        Zaun(v, "Concrete_fence_v2_S", 65f, -t, 65f, t);
        Setze("Road_block_v1", v.P(-6f, -t - 1.5f), v.winkel);
        Setze("Road_block_v1", v.P(6f, -t - 1.5f), v.winkel);
        Linie(v, 0f, -v.ht, 0f, -t - 3f);
        Linie(v, 0f, v.ht, 0f, t + 3f);
        Klang(2, v.P(0f, 0f, 8f));
    }

    void Tanklager(Viertel v)
    {
        float b = Mathf.Min(v.hb - 6f, 56f), t = v.ht - 6f;
        foreach (var r in Raster(v, 30f, new Rect(-b, -t, b * 2f, t * 2f))) Haeuserblock(v, r);
        Flaeche(v, Stoffart.Asphalt, -b, -t, b, t, StadtRegel.Boden + 0.02f);
        for (float u = -b + 10f; u <= -6f; u += 14f)
            for (float w = -t + 12f; w <= 4f; w += 14f)
                Setze(Aus("Oil_tank"), v.P(u, w), Zahl(0f, 360f));
        for (float u = 10f; u <= b - 8f; u += 11f)
        {
            Setze(Reihum("Pipes_set_v1_U_set_v1", "Pipes_set_v1_H_set_v1"), v.P(u, -t + 10f), v.winkel);
            Setze("Industrial_pipe_v1", v.P(u, -t + 24f), v.winkel + 90f);
            Setze(Eins("Generator_v1", "Electric_box_v1"), v.P(u, -t + 34f), v.winkel);
        }
        for (float u = -b + 8f; u <= b - 8f; u += 9f)
        {
            var ort = v.P(u, t - 10f);
            var name = Aus("Cargo_container");
            if (!Setze(name, ort, v.winkel + 90f) || !Wurf(0.45)) continue;
            Setze(name, ort + Vector3.up * masse[name].y, v.winkel + 90f + Zahl(-4f, 4f), 1f, false);
        }
        Setze(Eins("BGR_Factory_A", "BGR_Factory_B"), v.P(14f, 14f), v.winkel + 180f, 0.45f);
        Setze(Reihum("BGR_LargePipe_A", "BGR_Pipe_A", "BGR_Pipe_B"), v.P(-20f, 16f), v.winkel + 90f, 0.6f);
        Zaun(v, "Concrete_fence_v2_S", -b - 1f, -t - 1f, -6f, -t - 1f);
        Zaun(v, "Concrete_fence_v2_S", 6f, -t - 1f, b + 1f, -t - 1f);
        Zaun(v, "Concrete_fence_v2_S", -b - 1f, t + 1f, b + 1f, t + 1f);
        Zaun(v, "Concrete_fence_v2_S", -b - 1f, -t, -b - 1f, t);
        Zaun(v, "Concrete_fence_v2_S", b + 1f, -t, b + 1f, t);
        for (int i = 0; i < 4; i++) Setze("Concrete_fence_v1_L1", v.P(i < 2 ? b + 1f : -b - 1f, i % 2 == 0 ? t + 1f : -t - 1f), v.winkel + i * 90f);
        Linie(v, 0f, -v.ht, 0f, t - 16f);
        Linie(v, -b + 4f, 8f, b - 4f, 8f);
        Klang(2, v.P(0f, 0f, 8f));
    }

    void Hochhaus(Viertel v)
    {
        var platz = new[] { new Vector2(-30f, -30f), new Vector2(30f, 30f), new Vector2(-30f, 30f), new Vector2(30f, -30f) };
        var frei = platz.Select(p => new Rect(p.x - 17f, p.y - 19f, 34f, 38f)).ToArray();
        foreach (var b in Raster(v, 30f, frei)) Block(v, b);
        for (int i = 0; i < platz.Length; i++)
        {
            if (i > 1 && Wurf(0.5)) continue;
            Setze(Eins("Turm_A", "Turm_B", "Turm_C"), v.P(platz[i].x, platz[i].y), v.Dreh(platz[i].x) + 90f * zufall.Next(4), 0.9f);
        }
    }

    void Dorf(Viertel v)
    {
        Flaeche(v, Stoffart.Gras, -v.hb + 4f, -v.ht + 4f, v.hb - 4f, v.ht - 4f, StadtRegel.Boden + 0.02f);
        for (float t = -v.ht + 18f; t <= v.ht - 14f; t += 30f)
            for (float u = -v.hb + 16f; u <= v.hb - 14f; u += 24f)
                Setze(Eins("Cabin1_A", "Cabin1_B", "Cabin2_A", "Cabin2_B", "Barn1_A", "Barn1_B", "Barn2_A", "Barn2_B"), v.P(u + Zahl(-2f, 2f), t + Zahl(-2f, 2f)), v.Dreh(u) + 90f * zufall.Next(4), 0.8f);
        for (int i = 0; i < 26; i++) Setze(Aus("TreeCreator"), v.P(Zahl(-v.hb + 6f, v.hb - 6f), Zahl(-v.ht + 6f, v.ht - 6f)), Zahl(0f, 360f));
        for (int i = 0; i < 12; i++) Setze(Eins("Rock_A", "Rock_B", "CobbleRock_B", "CobbleRock_D", "CobbleRock_F"), v.P(Zahl(-v.hb, v.hb), Zahl(-v.ht, v.ht)), Zahl(0f, 360f));
        for (int i = 0; i < 80; i++) Setze(Aus("Grass_"), v.P(Zahl(-v.hb + 5f, v.hb - 5f), Zahl(-v.ht + 5f, v.ht - 5f)), Zahl(0f, 360f), 1.3f);
        Linie(v, -v.hb, 0f, v.hb, 0f);
        Linie(v, 0f, -v.ht, 0f, v.ht);
        Klang(3, v.P(0f, 0f, 10f));
    }

    void Turmplatz(Viertel v, string turm)
    {
        var frei = new Rect(-20f, -20f, 40f, 40f);
        foreach (var b in Raster(v, 30f, frei)) Block(v, b);
        Flaeche(v, Stoffart.Platten, -20f, -20f, 20f, 20f, StadtRegel.Boden + 0.02f);
        Setze(turm, v.P(0f, 0f), v.winkel);
        for (int i = 0; i < 4; i++) Setze("Prop_ParkBench_A", v.P(i < 2 ? 14f : -14f, i % 2 == 0 ? 14f : -14f), v.winkel + i * 90f);
        Linie(v, -v.hb, -18f, v.hb, -18f);
        Klang(3, v.P(0f, 0f, 20f));
    }

    void Ringstrasse(List<Viertel> alle)
    {
        foreach (var v in alle.Where(a => a.band == 4 && a.art != Art.Belegt))
        {
            float t = -v.ht;
            Flaeche(v, Stoffart.Asphalt, -v.hb, t - 4.5f, v.hb, t + 4.5f, StadtRegel.Boden + 0.04f);
            for (float u = -v.hb + 6f; u < v.hb - 4f; u += 13f)
                if (Wurf(0.45)) Setze(Aus("Prop_Car"), v.P(u, t + 2.8f), v.Dreh(u) + 90f + (Wurf(0.5) ? 0f : 180f));
        }
    }

    void Tore()
    {
        foreach (float w in new[] { 0f, 90f, 180f, 270f })
        {
            if (!StadtRegel.Winkelfrei(w)) continue;
            Setze("GuardHouse_A", StadtRegel.Punkt(w + 1.3f, StadtRegel.Innen + 26f), w);
            foreach (float s in new[] { -0.55f, 0.55f }) Setze("Road_block_v1", StadtRegel.Punkt(w + s, StadtRegel.Innen + 14f), w);
        }
    }

    static Vector2Int Feld(Vector3 p, float raster)
    {
        return new Vector2Int(Mathf.FloorToInt(p.x / raster), Mathf.FloorToInt(p.z / raster));
    }

    bool ImHaus(Vector3 p, float luft)
    {
        if (!hausFeld.TryGetValue(Feld(p, 16f), out var liste)) return false;
        foreach (var h in liste)
        {
            var rel = Quaternion.Euler(0f, -h.dreh, 0f) * (p - h.ort);
            if (Mathf.Abs(rel.x) < h.breit * 0.5f + luft && Mathf.Abs(rel.z) < h.tief * 0.5f + luft) return true;
        }
        return false;
    }

    int Knoten(Vector3 p)
    {
        var feld = Feld(p, 6f);
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
                if (punktFeld.TryGetValue(feld + new Vector2Int(x, z), out var liste))
                    foreach (int i in liste)
                        if ((punkte[i] - p).sqrMagnitude < 9f) return i;
        punkte.Add(p);
        kanten.Add(new List<int>());
        if (!punktFeld.TryGetValue(feld, out var neu)) punktFeld[feld] = neu = new List<int>();
        neu.Add(punkte.Count - 1);
        return punkte.Count - 1;
    }

    void Verbinde(int a, int b)
    {
        if (a == b || kanten[a].Contains(b)) return;
        if (ImHaus(Vector3.Lerp(punkte[a], punkte[b], 0.5f), 0f) || ImHaus(Vector3.Lerp(punkte[a], punkte[b], 0.25f), 0f) || ImHaus(Vector3.Lerp(punkte[a], punkte[b], 0.75f), 0f)) return;
        kanten[a].Add(b);
        kanten[b].Add(a);
    }

    void Netz()
    {
        var klaetze = new List<Haus>(haeuser);
        var offen = new[] { "TreeCreator", "BLD_", "Struct_", "Prop_", "DecoBush", "Rock", "Concrete_", "UNI", "Road_", "GuardHouse", "Pipes_", "BGR_", "Industrial_", "Werk" };
        foreach (var s in stuecke)
        {
            if (offen.Any(s.name.StartsWith)) continue;
            var m = masse[s.name] * s.groesse;
            if (m.y > 2.5f && Mathf.Max(m.x, m.z) > 6f) klaetze.Add(new Haus { ort = s.ort, dreh = s.dreh, breit = m.x, tief = m.z });
        }
        foreach (var h in klaetze)
        {
            float r = new Vector2(h.breit, h.tief).magnitude * 0.5f + 0.5f;
            var von = Feld(h.ort - new Vector3(r, 0f, r), 16f);
            var bis = Feld(h.ort + new Vector3(r, 0f, r), 16f);
            for (int x = von.x; x <= bis.x; x++)
                for (int z = von.y; z <= bis.y; z++)
                {
                    var feld = new Vector2Int(x, z);
                    if (!hausFeld.TryGetValue(feld, out var liste)) hausFeld[feld] = liste = new List<Haus>();
                    liste.Add(h);
                }
        }
        foreach (var linie in linien)
        {
            int davor = -1;
            foreach (var p in linie)
            {
                if (ImHaus(p, 0.3f))
                {
                    davor = -1;
                    continue;
                }
                int k = Knoten(p);
                if (davor >= 0) Verbinde(davor, k);
                davor = k;
            }
        }
        for (int i = 0; i < punkte.Count; i++)
        {
            var feld = Feld(punkte[i], 6f);
            for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                    if (punktFeld.TryGetValue(feld + new Vector2Int(x, z), out var liste))
                        foreach (int k in liste)
                            if (k > i && (punkte[k] - punkte[i]).sqrMagnitude < 81f) Verbinde(i, k);
        }
    }
}
