using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

/// <summary>
/// Dusman ana objesine tak (robot, orumcek, dinozor...). Hasar, denge (poise/stagger),
/// geri tepme, prosedurel sarsilma, vurus parlamasi, ses efektleri ve can barini yonetir.
/// </summary>
[DisallowMultipleComponent]
public class EnemyHitReceiver : MonoBehaviour, IDamageable
{
    [Header("Health")]
    public float maxHealth = 100f;
    [Tooltip("0 = yok etme. Oldukten kac saniye sonra obje silinsin.")]
    public float destroyDelayAfterDeath = 0f;

    [Header("Niederschlag")]
    public bool nurKlinge;
    public float liegedauer = 4.5f;
    public float aufstehLeben = 0.4f;

    [Header("Poise / Stagger (Horizon tarzi denge)")]
    [Tooltip("Dengeyi bozmak icin gereken toplam 'poiseDamage'. Buyuk dusman = yuksek deger.")]
    public float maxPoise = 60f;
    public float poiseRegenDelay = 2.5f;
    public float poiseRegenRate = 20f;
    public float staggerDuration = 1.2f;
    [Tooltip("Dengesiz (stagger) halindeyken alinan hasar carpani")]
    public float staggerDamageMultiplier = 1.5f;
    [Tooltip("Stagger / olum aninda geri tepme carpani")]
    public float staggerKnockbackMultiplier = 1.6f;

    [Header("Knockback")]
    [Tooltip("0 = hafif (orumcek ~0.1), 1 = hic itilmez. Robot ~0.4, dinozor ~0.75")]
    [Range(0f, 1f)] public float knockbackResistance = 0.3f;
    [Tooltip("Surtunme: buyudukce kisa ve sert, kuculdukce uzun ve kayarak iter.")]
    public float knockbackDrag = 7f;
    [Tooltip("Sadece non-kinematic Rigidbody icin yukari sicrama orani")]
    public float rigidbodyLift = 0.15f;

    [Header("Flinch (prosedurel sarsilma)")]
    [Tooltip("Modelin bulundugu CHILD obje. Animator'un kendi kokunu degil, bir wrapper ('Visual') ver.")]
    public Transform visualRoot;
    public float flinchDistance = 0.2f;
    public float flinchTiltAngle = 10f;
    public float flinchRecoverTime = 0.12f;
    [Tooltip("Hit stop sirasinda modelin titremesi")]
    public float shudderAmount = 0.025f;

    [Header("Hit Flash")]
    public Color flashColor = Color.white;
    public float flashDuration = 0.1f;

    [Header("Audio Effects (Vuruş Sesleri)")]
    [Tooltip("9 adet vuruş sesini buraya sürükle (1-6 normal, 7-9 farklı tonlar).")]
    public AudioClip[] hitSfxList;
    [Range(0f, 1f)] public float sfxVolume = 0.5f;

    [Tooltip("Robotun canı sıfırlandığında (ölümde) çalacak patlama sesi.")]
    public AudioClip deathSfx; // <-- YENİ
    [Range(0f, 1f)] public float deathSfxVolume = 0.8f;
    
    public enum SFXPlayMode { SmartRandom, PureRandom, Sequential }
    [Tooltip("SmartRandom: Üst üste aynı sesin çalmasını engeller (Tavsiye edilen).")]
    public SFXPlayMode sfxPlayMode = SFXPlayMode.SmartRandom;
    
    private int lastPlayedSfxIndex = -1;
    private int sequentialSfxIndex = 0;

   [Header("Effects")]
    [Tooltip("Normal vuruş efektleri ve her birinin kendi özel boyutu.")]
    public HitVfxEntry[] hitVfxEntries;

    [Tooltip("Ölüm anında çıkacak özel patlama efekti.")]
    public GameObject deathVfxPrefab;
    public float deathVfxScale = 1.5f;

    public float vfxLifetime = 2f;

    [System.Serializable]
    public struct HitVfxEntry
    {
        public GameObject prefab;
        public float scale;
    }
    
    [Header("VFX Size")]
    public float hitVfxScale = 1f; 
    

    public bool slowMoOnKill = true;
    public float killSlowScale = 0.3f;
    public float killSlowDuration = 0.35f;

    [Header("Animator Triggers (opsiyonel, yoksa atlanir)")]
    public string hitTrigger = "Hit";
    public string staggerTrigger = "Stagger";
    public string deathTrigger = "Die";

    [Header("Events")]
    public UnityEvent onHit;
    public UnityEvent onStagger;
    public UnityEvent onDeath;

    [Header("Health Bar")]
    [Tooltip("Boss gibi ozel can bari olanlarda kapat.")]
    public bool showHealthBar = true;
    [Tooltip("Bos birakirsan collider'larin tepesinden otomatik hesaplanir.")]
    public Transform healthBarAnchor;
    [Tooltip("Anchor / tepe noktasinin ustune eklenen yukseklik")]
    public float healthBarExtraHeight = 0.4f;

    // --- Disaridan okunabilir durum ---
    public float CurrentHealth => currentHealth;
    public float CurrentPoise => currentPoise;
    public bool IsDead => isDead;
    public bool IsStaggered => isStaggered;
    public bool Liegt => liegt;
    /// <summary>true iken AI hareket etmemeli / saldirmamali.</summary>
    public bool IsBusy => isDead || liegt || isStaggered || hitStopTimer > 0f || knockbackVelocity.sqrMagnitude > 0.01f || rigidbodyBusyTimer > 0f;
    public Animator HitAnimator => animator;

    public float MaxHealth => maxHealth;
    public float HealthPercentage => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;

    /// <summary>Herhangi bir dusman hasar aldiginda tetiklenir: (dusman, kaybedilen can). Can barlari bunu dinler.</summary>
    public static event System.Action<EnemyHitReceiver, float> AnyDamaged;

    private float barLocalTop = 2f;

    /// <summary>Can barinin dunya pozisyonu (dusmanin basinin ustu).</summary>
    public Vector3 HealthBarWorldPosition
    {
        get
        {
            if (healthBarAnchor != null) return healthBarAnchor.position + Vector3.up * healthBarExtraHeight;
            return transform.position + Vector3.up * (barLocalTop + healthBarExtraHeight);
        }
    }

    // --- Cache ---
    private Animator animator;
    private NavMeshAgent agent;
    private CharacterController characterController;
    private Rigidbody body;

    private float currentHealth;
    private float currentPoise;
    private bool isDead;
    private bool isStaggered;
    private bool liegt;
    private Coroutine liegeFahrt;
    private Vector3 liegeOrt;
    private Quaternion liegeDreh;
    private bool liegeBereit;
    private float staggerEndTime;
    private float lastHitTime = -999f;

    private float hitStopTimer;
    private Vector3 pendingKnockback;
    private Vector3 knockbackVelocity;
    private float rigidbodyBusyTimer;

    private bool wasBusy;
    private bool agentWasStopped;

    // Flash
    private class FlashTarget
    {
        public Renderer renderer;
        public int property;
        public Color original;
    }
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP / HDRP
    private static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in
    private readonly List<FlashTarget> flashTargets = new List<FlashTarget>();
    private MaterialPropertyBlock propertyBlock;
    private float flashTimer;

    // Flinch
    private Vector3 baseLocalPos;
    private Quaternion baseLocalRot;
    private Vector3 flinchOffset;
    private Vector3 flinchOffsetVelocity;
    private float tiltAngle;
    private float tiltVelocity;
    private Vector3 tiltAxis = Vector3.right;
    private bool flinchApplied;

    private readonly HashSet<string> triggerNames = new HashSet<string>();

    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        agent = GetComponent<NavMeshAgent>();
        characterController = GetComponent<CharacterController>();
        body = GetComponent<Rigidbody>();

        currentHealth = maxHealth;
        currentPoise = maxPoise;

        CacheTriggers();
        CacheRenderers();
        CacheBarHeight();

        if (visualRoot != null)
        {
            baseLocalPos = visualRoot.localPosition;
            baseLocalRot = visualRoot.localRotation;
        }
    }

    private void CacheBarHeight()
    {
        bool found = false;
        Bounds b = new Bounds(transform.position, Vector3.zero);

        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger) continue;
            if (!found) { b = c.bounds; found = true; }
            else b.Encapsulate(c.bounds);
        }

        if (!found)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (!found) { b = r.bounds; found = true; }
                else b.Encapsulate(r.bounds);
            }
        }

        barLocalTop = found ? Mathf.Max(0.5f, b.max.y - transform.position.y) : 2f;
    }

    private void CacheTriggers()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Trigger) triggerNames.Add(p.name);
        }
    }

    private void CacheRenderers()
    {
        propertyBlock = new MaterialPropertyBlock();

        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;

            Material m = r.sharedMaterial;
            if (m == null) continue;

            int prop;
            if (m.HasProperty(BaseColorId)) prop = BaseColorId;
            else if (m.HasProperty(ColorId)) prop = ColorId;
            else continue;

            flashTargets.Add(new FlashTarget { renderer = r, property = prop, original = m.GetColor(prop) });
        }
    }

    // ------------------------------------------------------------
    //  HASAR ALMA
    // ------------------------------------------------------------
    public bool TakeHit(HitInfo hit)
    {
        if (isDead) return false;
        if (liegt && !hit.klinge) return false;

        // Hasar (dengesizken daha fazla)
        float damage = hit.damage * (isStaggered ? staggerDamageMultiplier : 1f);
        float healthBefore = currentHealth;
        currentHealth = Mathf.Max(0f, currentHealth - damage);
        lastHitTime = Time.time;

        bool dies = currentHealth <= 0f;
        bool umgeworfen = false;
        if (dies && nurKlinge && !hit.klinge)
        {
            currentHealth = Mathf.Max(1f, maxHealth * 0.02f);
            dies = false;
            umgeworfen = true;
        }

        AnyDamaged?.Invoke(this, healthBefore - currentHealth);

        // Efektler ve Ölüm kontrolü
        if (dies)
        {
            SpawnDeathVfx(hit);
            Die();
        }
        else
        {
            SpawnHitVfx(hit);
        }

        // Akıllı ses çalma
        PlaySmartHitSfx(hit.point);

        if (umgeworfen) Hinlegen(hit.direction);

        // Denge (poise)
        bool staggeredNow = false;
        if (!isStaggered && !dies && !umgeworfen)
        {
            currentPoise -= hit.poiseDamage;
            if (currentPoise <= 0f)
            {
                StartStagger();
                staggeredNow = true;
            }
        }

        // Gorsel tepkiler
        flashTimer = flashDuration;
        ApplyFlinch(hit);
        onHit?.Invoke();
        if (!dies && !staggeredNow && !umgeworfen) TriggerAnimator(hitTrigger);

        // Geri tepme: hit stop BITINCE patlasin (once donma, sonra firlama)
        Vector3 dir = new Vector3(hit.direction.x, 0f, hit.direction.z);
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : -transform.forward;

        float distance = hit.knockbackDistance * (1f - knockbackResistance);
        if (isStaggered || isDead) distance *= staggerKnockbackMultiplier;

        // Mesafeyi baslangic hizina cevir: ustel sonumde toplam yol = v0 / drag
        pendingKnockback += dir * distance * knockbackDrag;
        hitStopTimer = Mathf.Max(hitStopTimer, hit.hitStopTime);
        if (hit.hitStopTime <= 0f) FireKnockback();

        return true;
    }

    private void StartStagger()
    {
        isStaggered = true;
        staggerEndTime = Time.time + staggerDuration;
        TriggerAnimator(staggerTrigger);
        onStagger?.Invoke();
    }

    void Hinlegen(Vector3 richtung)
    {
        if (liegt) return;
        liegt = true;
        isStaggered = false;
        liegeFahrt = StartCoroutine(Liegen(richtung));
    }

    System.Collections.IEnumerator Liegen(Vector3 richtung)
    {
        richtung.y = 0f;
        if (richtung.sqrMagnitude < 0.001f) richtung = -transform.forward;
        richtung.Normalize();
        liegeBereit = false;
        var gestoppt = new List<Behaviour>();
        foreach (var b in GetComponentsInChildren<Behaviour>(false))
        {
            if (b == this || !b.enabled) continue;
            if (b is MonoBehaviour || b is Animator || b is NavMeshAgent)
            {
                b.enabled = false;
                gestoppt.Add(b);
            }
        }

        foreach (var b in new Behaviour[] { GetComponentInParent<Waechter>(), GetComponentInParent<MaschinenPatrouille>() })
            if (b != null && b.enabled && !gestoppt.Contains(b))
            {
                b.enabled = false;
                gestoppt.Add(b);
            }

        var teile = GetComponentsInChildren<Renderer>(false).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
        var startDrehung = transform.rotation;
        var startOrt = transform.position;
        var achse = Vector3.Cross(Vector3.up, richtung);
        var drehung = Quaternion.AngleAxis(84f, achse);
        float bodenY = startOrt.y;
        var strahlStart = startOrt + Vector3.up * 0.5f;
        foreach (var h in Physics.RaycastAll(strahlStart, Vector3.down, 80f, ~(1 << 2), QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
        {
            if (h.collider.transform.IsChildOf(transform) || h.collider is CharacterController || h.collider.GetComponentInParent<EnemyHitReceiver>() != null) continue;
            bodenY = h.point.y;
            break;
        }
        liegeDreh = drehung * startDrehung;
        transform.rotation = liegeDreh;
        float tiefstes = TiefsterPunkt(teile);
        transform.rotation = startDrehung;
        if (tiefstes == float.MaxValue) tiefstes = startOrt.y;
        liegeOrt = new Vector3(startOrt.x, bodenY - (tiefstes - startOrt.y) + 0.02f, startOrt.z);
        liegeBereit = true;

        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            float w = t * t;
            transform.rotation = Quaternion.AngleAxis(84f * w, achse) * startDrehung;
            transform.position = Vector3.Lerp(startOrt, liegeOrt, w);
            yield return null;
        }
        transform.rotation = liegeDreh;
        transform.position = liegeOrt;

        yield return new WaitForSeconds(liegedauer);

        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
        {
            float w = Mathf.SmoothStep(0f, 1f, t);
            transform.rotation = Quaternion.AngleAxis(84f * (1f - w), achse) * startDrehung;
            transform.position = Vector3.Lerp(liegeOrt, startOrt, w);
            yield return null;
        }
        transform.rotation = startDrehung;
        transform.position = startOrt;

        foreach (var b in gestoppt) if (b != null) b.enabled = true;
        currentHealth = Mathf.Max(currentHealth, maxHealth * aufstehLeben);
        currentPoise = maxPoise;
        lastHitTime = Time.time;
        liegt = false;
        liegeFahrt = null;
    }

    public static float TiefsterPunkt(Renderer[] teile)
    {
        float tief = float.MaxValue;
        var netz = new Mesh();
        var punkte = new List<Vector3>();
        foreach (var r in teile)
        {
            if (r == null || !r.enabled) continue;
            var welt = r.transform.localToWorldMatrix;
            Mesh quelle = null;
            if (r is SkinnedMeshRenderer haut)
            {
                if (haut.sharedMesh == null) continue;
                if (haut.sharedMesh.isReadable || Application.isEditor)
                {
                    haut.BakeMesh(netz, true);
                    quelle = netz;
                }
                else
                {
                    foreach (var knochen in haut.bones)
                        if (knochen != null) tief = Mathf.Min(tief, knochen.position.y - 0.12f);
                    continue;
                }
            }
            else
            {
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                if (filter.sharedMesh.isReadable) quelle = filter.sharedMesh;
                else
                {
                    var kasten = filter.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                        tief = Mathf.Min(tief, welt.MultiplyPoint3x4(kasten.center + Vector3.Scale(kasten.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))).y);
                    continue;
                }
            }
            quelle.GetVertices(punkte);
            foreach (var p in punkte) tief = Mathf.Min(tief, welt.MultiplyPoint3x4(p).y);
        }
        if (Application.isPlaying) Destroy(netz);
        else DestroyImmediate(netz);
        return tief;
    }

    private void Die()
    {
        if (liegeFahrt != null)
        {
            StopCoroutine(liegeFahrt);
            liegeFahrt = null;
        }
        if (liegt && liegeBereit)
        {
            transform.rotation = liegeDreh;
            transform.position = liegeOrt;
        }
        liegt = false;
        isDead = true;
        isStaggered = false;
        TriggerAnimator(deathTrigger);
        onDeath?.Invoke();

        if (slowMoOnKill) HitStopManager.SlowMotion(killSlowScale, killSlowDuration);
        if (destroyDelayAfterDeath > 0f) Destroy(gameObject, destroyDelayAfterDeath);
    }

    // ------------------------------------------------------------
    //  UPDATE
    // ------------------------------------------------------------
    void Update()
    {
        // Hit stop (gercek zaman) bitince bekleyen geri tepmeyi uygula
        if (hitStopTimer > 0f)
        {
            hitStopTimer -= Time.unscaledDeltaTime;
            if (hitStopTimer <= 0f) FireKnockback();
        }

        if (rigidbodyBusyTimer > 0f) rigidbodyBusyTimer -= Time.deltaTime;

        ApplyKnockbackMovement();
        UpdateStaggerAndPoise();
        UpdateAgentState();
        UpdateFlash();
    }

    private void FireKnockback()
    {
        if (pendingKnockback.sqrMagnitude < 0.000001f) return;

        Vector3 v = pendingKnockback;
        pendingKnockback = Vector3.zero;

        if (agent == null && body != null && !body.isKinematic)
        {
            body.AddForce(v + Vector3.up * (v.magnitude * rigidbodyLift), ForceMode.VelocityChange);
            rigidbodyBusyTimer = 0.4f;
        }
        else
        {
            knockbackVelocity += v;
        }
    }

    private void ApplyKnockbackMovement()
    {
        if (knockbackVelocity.sqrMagnitude <= 0.01f)
        {
            knockbackVelocity = Vector3.zero;
            return;
        }

        Vector3 delta = knockbackVelocity * Time.deltaTime;

        if (agent != null && agent.enabled && agent.isOnNavMesh)
            agent.Move(delta);                       
        else if (characterController != null && characterController.enabled)
            characterController.Move(delta);         
        else
            transform.position += delta;             

        knockbackVelocity *= Mathf.Exp(-knockbackDrag * Time.deltaTime);
    }

    private void UpdateStaggerAndPoise()
    {
        if (isDead) return;

        if (isStaggered)
        {
            if (Time.time >= staggerEndTime)
            {
                isStaggered = false;
                currentPoise = maxPoise;
            }
        }
        else if (currentPoise < maxPoise && Time.time - lastHitTime > poiseRegenDelay)
        {
            currentPoise = Mathf.Min(maxPoise, currentPoise + poiseRegenRate * Time.deltaTime);
        }
    }

    private void UpdateAgentState()
    {
        bool busy = IsBusy;

        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            if (busy && !wasBusy)
            {
                agentWasStopped = agent.isStopped;
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
            else if (!busy && wasBusy)
            {
                agent.isStopped = agentWasStopped;
            }
        }

        wasBusy = busy;
    }

    // ------------------------------------------------------------
    //  GORSEL: FLASH + FLINCH
    // ------------------------------------------------------------
    private void UpdateFlash()
    {
        if (flashTimer <= 0f || flashTargets.Count == 0) return;

        flashTimer -= Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(flashTimer / Mathf.Max(0.0001f, flashDuration));

        for (int i = 0; i < flashTargets.Count; i++)
        {
            FlashTarget ft = flashTargets[i];
            if (ft.renderer == null) continue;

            if (flashTimer <= 0f)
            {
                ft.renderer.SetPropertyBlock(null); 
            }
            else
            {
                ft.renderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(ft.property, Color.Lerp(ft.original, flashColor, t));
                ft.renderer.SetPropertyBlock(propertyBlock);
            }
        }
    }

    private void ApplyFlinch(HitInfo hit)
    {
        if (visualRoot == null) return;

        Vector3 dirWorld = new Vector3(hit.direction.x, 0f, hit.direction.z);
        dirWorld = dirWorld.sqrMagnitude > 0.0001f ? dirWorld.normalized : -transform.forward;

        Transform parent = visualRoot.parent;
        Vector3 dirLocal = parent != null ? parent.InverseTransformDirection(dirWorld) : dirWorld;

        float scale = 1f - knockbackResistance * 0.5f;
        flinchOffset = dirLocal * flinchDistance * scale;
        flinchOffsetVelocity = Vector3.zero;

        Vector3 axisWorld = Vector3.Cross(Vector3.up, dirWorld);
        tiltAxis = parent != null ? parent.InverseTransformDirection(axisWorld) : axisWorld;
        tiltAngle = flinchTiltAngle * scale;
        tiltVelocity = 0f;
    }

    void LateUpdate()
    {
        if (visualRoot == null) return;

        bool frozen = hitStopTimer > 0f;

        if (!frozen)
        {
            flinchOffset = Vector3.SmoothDamp(flinchOffset, Vector3.zero, ref flinchOffsetVelocity, flinchRecoverTime);
            tiltAngle = Mathf.SmoothDamp(tiltAngle, 0f, ref tiltVelocity, flinchRecoverTime * 1.5f);
        }

        bool active = frozen || flinchOffset.sqrMagnitude > 0.000001f || Mathf.Abs(tiltAngle) > 0.01f;

        if (!active)
        {
            if (flinchApplied)
            {
                visualRoot.localPosition = baseLocalPos;
                visualRoot.localRotation = baseLocalRot;
                flinchApplied = false;
            }
            return;
        }

        Vector3 jitter = frozen ? Random.insideUnitSphere * shudderAmount : Vector3.zero;

        visualRoot.localPosition = baseLocalPos + flinchOffset + jitter;
        visualRoot.localRotation = Quaternion.AngleAxis(tiltAngle, tiltAxis) * baseLocalRot;
        flinchApplied = true;
    }

    // ------------------------------------------------------------
    //  YARDIMCILAR
    // ------------------------------------------------------------
    private void TriggerAnimator(string triggerName)
    {
        if (animator == null || string.IsNullOrEmpty(triggerName)) return;
        if (!triggerNames.Contains(triggerName)) return;
        animator.SetTrigger(triggerName);
    }

    private void PlaySmartHitSfx(Vector3 point)
    {
        if (hitSfxList == null || hitSfxList.Length == 0) return;

        AudioClip clipToPlay = null;

        if (hitSfxList.Length == 1)
        {
            clipToPlay = hitSfxList[0];
        }
        else
        {
            switch (sfxPlayMode)
            {
                case SFXPlayMode.PureRandom:
                    int randIdx = Random.Range(0, hitSfxList.Length);
                    clipToPlay = hitSfxList[randIdx];
                    break;

                case SFXPlayMode.Sequential:
                    clipToPlay = hitSfxList[sequentialSfxIndex];
                    sequentialSfxIndex = (sequentialSfxIndex + 1) % hitSfxList.Length;
                    break;

                case SFXPlayMode.SmartRandom:
                default:
                    int newIdx;
                    do
                    {
                        newIdx = Random.Range(0, hitSfxList.Length);
                    } while (newIdx == lastPlayedSfxIndex && hitSfxList.Length > 1);

                    lastPlayedSfxIndex = newIdx;
                    clipToPlay = hitSfxList[newIdx];
                    break;
            }
        }

        if (clipToPlay != null)
        {
            AudioSource.PlayClipAtPoint(clipToPlay, point, sfxVolume);
        }
    }

    private void SpawnHitVfx(HitInfo hit)
    {
        if (hitVfxEntries == null || hitVfxEntries.Length == 0) return;

        // Listeden rastgele bir vuruş efekti seç
        int randIdx = Random.Range(0, hitVfxEntries.Length);
        HitVfxEntry entry = hitVfxEntries[randIdx];
        if (entry.prefab == null) return;

        Quaternion rot = hit.normal.sqrMagnitude > 0.001f ? Quaternion.LookRotation(hit.normal) : Quaternion.identity;
        GameObject fx = Instantiate(entry.prefab, hit.point, rot);
        
        // O efekte özel ayarlanmış boyutu uygula
        fx.transform.localScale = Vector3.one * entry.scale;

        Destroy(fx, vfxLifetime);
    }

    private void SpawnDeathVfx(HitInfo hit)
    {
        // 1. Ölüm Patlama Efekti (VFX)
        if (deathVfxPrefab != null)
        {
            Quaternion rot = hit.normal.sqrMagnitude > 0.001f ? Quaternion.LookRotation(hit.normal) : Quaternion.identity;
            GameObject fx = Instantiate(deathVfxPrefab, hit.point, rot);
            fx.transform.localScale = Vector3.one * deathVfxScale;

            Destroy(fx, Mathf.Max(vfxLifetime, 3f));
        }

        // 2. Ölüm Patlama Sesi (SFX) <-- YENİ EKLENEN KISIM
        if (deathSfx != null)
        {
            AudioSource.PlayClipAtPoint(deathSfx, hit.point, deathSfxVolume);
        }
    }
}