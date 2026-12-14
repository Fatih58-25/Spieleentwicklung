using System;
using UnityEngine;

public class StadtBewegung : MonoBehaviour
{
    [Serializable]
    public class Kreis
    {
        public Transform ding;
        public Vector3 mitte;
        public float radius;
        public float grad;
        public float tempo;
    }

    [Serializable]
    public class Dreher
    {
        public Transform ding;
        public Vector3 achse = Vector3.up;
        public float tempo;
    }

    [Serializable]
    public class Spur
    {
        public Vector3[] punkte;
    }

    [Serializable]
    public class Wagen
    {
        public Transform ding;
        public int spur;
        public float weg;
        public float tempo;
    }

    public Kreis[] kreise;
    public Dreher[] dreher;
    public Spur[] spuren;
    public Wagen[] wagen;

    float[][] summen;

    void Start()
    {
        summen = new float[spuren != null ? spuren.Length : 0][];
        for (int s = 0; s < summen.Length; s++)
        {
            var p = spuren[s].punkte;
            summen[s] = new float[p.Length];
            for (int i = 1; i < p.Length; i++) summen[s][i] = summen[s][i - 1] + Vector3.Distance(p[i - 1], p[i]);
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (kreise != null)
            foreach (var k in kreise)
            {
                if (k.ding == null) continue;
                k.grad += k.tempo / k.radius * Mathf.Rad2Deg * dt;
                float w = k.grad * Mathf.Deg2Rad;
                var ort = k.mitte + new Vector3(Mathf.Sin(w) * k.radius, 0f, Mathf.Cos(w) * k.radius);
                var vor = new Vector3(Mathf.Cos(w), 0f, -Mathf.Sin(w)) * Mathf.Sign(k.tempo);
                k.ding.SetPositionAndRotation(ort, Quaternion.LookRotation(vor));
            }
        if (dreher != null)
            foreach (var d in dreher)
                if (d.ding != null) d.ding.Rotate(d.achse, d.tempo * dt, Space.World);
        if (wagen == null) return;
        foreach (var w in wagen)
        {
            if (w.ding == null) continue;
            var summe = summen[w.spur];
            var p = spuren[w.spur].punkte;
            float lang = summe[summe.Length - 1];
            w.weg = Mathf.Repeat(w.weg + w.tempo * dt, lang);
            int i = Array.BinarySearch(summe, w.weg);
            if (i < 0) i = ~i;
            i = Mathf.Clamp(i, 1, p.Length - 1);
            var a = p[i - 1];
            var b = p[i];
            float t = Mathf.InverseLerp(summe[i - 1], summe[i], w.weg);
            var vor = (b - a) * Mathf.Sign(w.tempo);
            w.ding.SetPositionAndRotation(Vector3.Lerp(a, b, t), Quaternion.LookRotation(vor));
        }
    }
}
