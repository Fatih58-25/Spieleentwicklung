using System;
using UnityEngine;

public class ZentralePlan : ScriptableObject
{
    [Serializable]
    public struct Ort
    {
        public string name;
        public Vector3 ort;
        public int rechner;
    }

    public Texture2D bild;
    public Vector2 ecke;
    public Vector2 groesse;
    public Ort[] orte;
    public Vector3[] wachen;
}
