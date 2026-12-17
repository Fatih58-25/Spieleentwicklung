using UnityEngine;

public static class Friedenszone
{
    const float MitteX = -165f;
    const float MitteZ = -1261f;
    const float Innen = 920f;
    const float Aussen = 1600f;

    const float StadtRadius = 905f;

    public static bool InDerStadt(Vector3 ort)
    {
        float x = ort.x - MitteX, z = ort.z - MitteZ;
        return x * x + z * z < StadtRadius * StadtRadius;
    }

    public static bool Gilt(Vector3 ort)
    {
        float x = ort.x - MitteX, z = ort.z - MitteZ;
        float weite = x * x + z * z;
        float aussen = Menschenstadt.Aktiv != null ? 2050f : Aussen;
        return weite > Innen * Innen && weite < aussen * aussen;
    }
}
