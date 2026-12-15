using UnityEngine;

public class Lichtschwert : MonoBehaviour
{
    public Transform schwert;
    public Renderer klinge;
    public TrailRenderer spur;
    public AudioClip summen;
    public AudioClip[] schwung;

    public int Schwuenge { get; private set; }

    Transform hand, zeigefinger, kleinerFinger;
    AudioSource dauerton, einzelton;
    float schwingtBis;

    void Start()
    {
        var figur = GetComponentInChildren<Animator>();
        if (figur != null && figur.isHuman)
        {
            hand = figur.GetBoneTransform(HumanBodyBones.RightHand);
            zeigefinger = figur.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            kleinerFinger = figur.GetBoneTransform(HumanBodyBones.RightLittleProximal);
        }
        if (Klang.Alle != null && Klang.Alle.schwertSummen != null) summen = Klang.Alle.schwertSummen;
        if (Klang.Alle != null && Klang.Alle.schwertKampf != null) schwung = new[] { Klang.Alle.schwertKampf };
        dauerton = Quelle(0.25f, 14f);
        dauerton.clip = summen;
        dauerton.loop = true;
        dauerton.pitch = Random.Range(0.93f, 1.07f);
        einzelton = Quelle(1f, 35f);
    }

    AudioSource Quelle(float lautstaerke, float weite)
    {
        var q = gameObject.AddComponent<AudioSource>();
        q.playOnAwake = false;
        q.spatialBlend = 1f;
        q.rolloffMode = AudioRolloffMode.Linear;
        q.minDistance = 2f;
        q.maxDistance = weite;
        q.dopplerLevel = 0f;
        q.volume = lautstaerke;
        return q;
    }

    public void Schwingen(float zeit)
    {
        Schwuenge++;
        schwingtBis = Time.time + zeit;
        if (einzelton == null || schwung == null || schwung.Length == 0) return;
        einzelton.pitch = Random.Range(0.9f, 1.15f);
        einzelton.clip = schwung[Random.Range(0, schwung.Length)];
        einzelton.volume = 0.7f;
        einzelton.time = 0f;
        einzelton.Play();
        einzelton.SetScheduledEndTime(AudioSettings.dspTime + Mathf.Clamp(zeit + 0.35f, 0.6f, 1.4f));
    }

    void LateUpdate()
    {
        if (schwert == null || hand == null) return;
        bool an = klinge != null && klinge.enabled;
        if (dauerton != null && dauerton.clip != null && an != dauerton.isPlaying)
        {
            if (an) dauerton.Play();
            else dauerton.Stop();
        }

        Vector3 griff = hand.position;
        Vector3 vor = hand.up;
        Vector3 oben = transform.up;
        if (zeigefinger != null && kleinerFinger != null)
        {
            Vector3 mitte = (zeigefinger.position + kleinerFinger.position) * 0.5f;
            griff = Vector3.Lerp(hand.position, mitte, 0.75f);
            vor = (zeigefinger.position - kleinerFinger.position).normalized;
            oben = (mitte - hand.position).normalized;
        }
        schwert.SetPositionAndRotation(griff, Quaternion.LookRotation(vor, oben));
        if (spur != null) spur.emitting = an && Time.time < schwingtBis;
    }
}
