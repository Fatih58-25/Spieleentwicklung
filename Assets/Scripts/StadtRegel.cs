using UnityEngine;

public static class StadtRegel
{
    public static readonly Vector3 Mitte = new Vector3(-165f, 0f, -1261f);
    public const float Innen = 945f;
    public const float Aussen = 2000f;
    public const int Baender = 8;
    public const float Band = (Aussen - Innen) / Baender;
    public const float Boden = 0.12f;

    public static bool Winkelfrei(float winkel)
    {
        float w = Mathf.Repeat(winkel, 360f);
        return w >= 285f || w < 105f || (w >= 165f && w < 240f);
    }

    public static int Zellen(int band)
    {
        return Mathf.RoundToInt(2f * Mathf.PI * (Innen + (band + 0.5f) * Band) / 135f);
    }

    public static float Schritt(int band)
    {
        return 360f / Zellen(band);
    }

    public static float Winkel(int band, int zelle)
    {
        return Mathf.Repeat((zelle + 0.5f + band * 0.37f) * Schritt(band), 360f);
    }

    public static bool StadtZelle(int band, int zelle)
    {
        return Winkelfrei(Winkel(band, Mathf.RoundToInt(Mathf.Repeat(zelle, Zellen(band)))));
    }

    public static bool ImGebiet(Vector3 p)
    {
        var d = p - Mitte;
        float r = new Vector2(d.x, d.z).magnitude;
        if (r < Innen - 20f || r >= Aussen) return false;
        int band = Mathf.Clamp(Mathf.FloorToInt((r - Innen) / Band), 0, Baender - 1);
        float w = Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360f);
        int zelle = Mathf.FloorToInt(Mathf.Repeat(w / Schritt(band) - band * 0.37f, Zellen(band)));
        return StadtZelle(band, zelle);
    }

    public static Vector3 Punkt(float winkel, float r, float y = Boden)
    {
        float w = winkel * Mathf.Deg2Rad;
        return new Vector3(Mitte.x + Mathf.Sin(w) * r, y, Mitte.z + Mathf.Cos(w) * r);
    }
}
