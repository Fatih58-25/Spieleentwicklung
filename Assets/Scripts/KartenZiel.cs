using System.Collections.Generic;
using UnityEngine;

public class KartenZiel : MonoBehaviour
{
    public string titel = "Zuhause";
    public Color farbe = Color.white;
    public bool haus;
    public bool kreuz;

    static readonly List<KartenZiel> alle = new List<KartenZiel>();

    public static IReadOnlyList<KartenZiel> Alle => alle;

    public Vector3 Ort
    {
        get
        {
            var p = transform.position;
            if (p.y > 400f) p.y = 0f;
            return p;
        }
    }

    void OnEnable()
    {
        alle.Add(this);
    }

    void OnDisable()
    {
        alle.Remove(this);
    }
}
