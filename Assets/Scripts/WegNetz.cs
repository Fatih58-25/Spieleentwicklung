using System.Collections.Generic;
using UnityEngine;

public class WegNetz : MonoBehaviour
{
    public Vector3[] punkte;
    public int[] anfang;
    public int[] nachbarn;

    float[] kosten;
    int[] davor;
    int[] offen;
    int[] fertig;
    int lauf;
    readonly List<(float wert, int knoten)> haufen = new List<(float, int)>();

    public int Naechster(Vector3 p)
    {
        int best = 0;
        float weite = float.MaxValue;
        for (int i = 0; i < punkte.Length; i++)
        {
            float dx = punkte[i].x - p.x, dz = punkte[i].z - p.z;
            float d = dx * dx + dz * dz;
            if (d >= weite) continue;
            weite = d;
            best = i;
        }
        return best;
    }

    public int ImRing(Vector3 mitte, float von, float bis)
    {
        int start = Random.Range(0, punkte.Length);
        for (int k = 0; k < punkte.Length; k++)
        {
            int i = (start + k * 7919) % punkte.Length;
            float dx = punkte[i].x - mitte.x, dz = punkte[i].z - mitte.z;
            float d = dx * dx + dz * dz;
            if (d >= von * von && d <= bis * bis) return i;
        }
        return -1;
    }

    public bool Weg(int von, int nach, List<Vector3> aus)
    {
        aus.Clear();
        if (kosten == null)
        {
            kosten = new float[punkte.Length];
            davor = new int[punkte.Length];
            offen = new int[punkte.Length];
            fertig = new int[punkte.Length];
        }
        lauf++;
        haufen.Clear();
        kosten[von] = 0f;
        davor[von] = -1;
        offen[von] = lauf;
        Rein(Vector3.Distance(punkte[von], punkte[nach]), von);
        while (haufen.Count > 0)
        {
            int k = Raus();
            if (fertig[k] == lauf) continue;
            fertig[k] = lauf;
            if (k == nach)
            {
                for (int i = k; i >= 0; i = davor[i]) aus.Add(punkte[i]);
                aus.Reverse();
                return true;
            }
            for (int n = anfang[k]; n < anfang[k + 1]; n++)
            {
                int j = nachbarn[n];
                if (fertig[j] == lauf) continue;
                float g = kosten[k] + Vector3.Distance(punkte[k], punkte[j]);
                if (offen[j] == lauf && g >= kosten[j]) continue;
                offen[j] = lauf;
                kosten[j] = g;
                davor[j] = k;
                Rein(g + Vector3.Distance(punkte[j], punkte[nach]), j);
            }
        }
        return false;
    }

    void Rein(float wert, int knoten)
    {
        haufen.Add((wert, knoten));
        int i = haufen.Count - 1;
        while (i > 0)
        {
            int eltern = (i - 1) / 2;
            if (haufen[eltern].wert <= haufen[i].wert) break;
            (haufen[eltern], haufen[i]) = (haufen[i], haufen[eltern]);
            i = eltern;
        }
    }

    int Raus()
    {
        int oben = haufen[0].knoten;
        haufen[0] = haufen[haufen.Count - 1];
        haufen.RemoveAt(haufen.Count - 1);
        int i = 0;
        while (true)
        {
            int l = i * 2 + 1, r = l + 1, klein = i;
            if (l < haufen.Count && haufen[l].wert < haufen[klein].wert) klein = l;
            if (r < haufen.Count && haufen[r].wert < haufen[klein].wert) klein = r;
            if (klein == i) return oben;
            (haufen[klein], haufen[i]) = (haufen[i], haufen[klein]);
            i = klein;
        }
    }
}
