using UnityEngine;

public enum Stoffart
{
    Ocker, Terrakotta, Creme, Blaugrau, Ziegel, Erdgeschoss, DachRot, DachSchiefer,
    Pflaster, Platten, Asphalt, Gras, Wasser, Stein, Holz, MarkiseRot, MarkiseGruen,
    Graffiti, Gully1, Gully2, Flecken, Risse, Anzahl
}

public class StadtDaten : ScriptableObject
{
    [System.Serializable]
    public class Baustein
    {
        public string name;
        public GameObject vorlage;
        public Vector3 mass;
    }

    public Baustein[] bausteine;
    public GameObject[] klaenge;
    public Material[] stoffe;
    public Vector3[] freiKreise;
    public Vector4[] freiKaesten;
}
