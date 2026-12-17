using UnityEngine;

public class BriefHologramm : MonoBehaviour
{
    public Transform figur;
    public Light schein;
    public float aufbau = 1f;

    Vector3 mass;
    Vector3 ort;
    float staerke;
    float anteil;

    void Awake()
    {
        mass = figur.localScale;
        ort = figur.localPosition;
        staerke = schein != null ? schein.intensity : 0f;
    }

    void Update()
    {
        anteil = Mathf.MoveTowards(anteil, aufbau, Time.deltaTime * 0.9f);
        float flackern = Random.value < 0.05f ? Random.Range(0.55f, 0.85f) : 1f;
        figur.localScale = new Vector3(mass.x * flackern, mass.y * Mathf.Max(0.02f, anteil), mass.z * flackern);
        figur.localPosition = ort + Vector3.up * Mathf.Sin(Time.time * 1.5f) * 0.015f;
        if (schein != null) schein.intensity = staerke * anteil * flackern;
    }
}
