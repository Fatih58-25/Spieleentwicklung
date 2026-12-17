#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoboterEinrichten
{
    const string Knall = "Assets/Sherbbs Particle Collection/Particles/Normal/CosmicReversal.prefab";
    const string Funken = "Assets/Sherbbs Particle Collection/Particles/Normal/BasicSpark.prefab";
    const string Explosionston = "Assets/SFX/Sci-Fi Explosion(MP3_160K).mp3";
    const string TrooperModell = "Assets/Spiel/Roboter/Trooper.fbx";
    const string TrooperSteuerung = "Assets/Spiel/Roboter/Trooper.controller";
    const string Waffenordner = "Assets/Spiel/Waffen";
    const string Schwertordner = Waffenordner + "/Lichtschwert";

    static readonly string[] GehNamen = { "WalkF", "Walk_F", "Gehen" };
    static readonly string[] StehNamen = { "Idle1", "Idle2", "Stehen" };

    [MenuItem("Spiel/Roboter reparieren (Laufen, Sound, Explosion)")]
    public static void Menue()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Alle();
    }

    public static void Alle()
    {
        foreach (var eintrag in EditorBuildSettings.scenes.Where(s => s.enabled))
        {
            var szene = EditorSceneManager.OpenScene(eintrag.path, OpenSceneMode.Single);
            int gang = 0, effekte = 0, waffen = 0;
            foreach (var w in Object.FindObjectsByType<Waechter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (w.leben == null) continue;
                Effekte(w.leben);
                Bewaffnen(w);
                effekte++;
                waffen++;
            }
            foreach (var p in Object.FindObjectsByType<MaschinenPatrouille>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Groesse(p);
                if (p.name.Contains("Props")) continue;
                if (Gang(p.gameObject)) gang++;
                Effekte(Treffbar(p.gameObject));
                effekte++;
                if (Schuetze(p.gameObject)) waffen++;
            }
            if (gang + effekte > 0)
            {
                EditorSceneManager.MarkSceneDirty(szene);
                EditorSceneManager.SaveScene(szene);
            }
            Debug.Log("Spiel: " + szene.name + ": " + gang + " Roboter auf normalen Gang umgestellt, " + effekte + " mit Sound und Explosion, " + waffen + " mit Waffe.");
        }
        Nachruesten();
    }

    [MenuItem("Spiel/Roboter nachruesten (Gegenwehr, Lebensbalken, ein Schwert)")]
    public static void Nachruesten()
    {
        foreach (var eintrag in EditorBuildSettings.scenes.Where(s => s.enabled))
        {
            var szene = EditorSceneManager.OpenScene(eintrag.path, OpenSceneMode.Single);
            int wehr = 0, doppelt = 0, klinge = 0;
            foreach (var t in Object.FindObjectsByType<Lichtschwert>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var kind in t.transform.Cast<Transform>().Where(k => k.name == "Lichtschwert" && k != t.schwert).ToArray())
                {
                    Object.DestroyImmediate(kind.gameObject);
                    doppelt++;
                }
            var ziele = Object.FindObjectsByType<MaschinenPatrouille>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(p => p.gameObject)
                .Concat(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(t => t.name.StartsWith("2022_11_11_Robot") || t.name.StartsWith("mech_robotic_police"))
                    .Where(t => t.parent == null || !t.parent.name.StartsWith(t.name))
                    .Select(t => t.gameObject))
                .Distinct().ToArray();
            foreach (var go in ziele)
            {
                if (go.GetComponentInChildren<Waechter>(true) != null || go.GetComponentInParent<Waechter>(true) != null) continue;
                var vorhanden = go.GetComponent<RoboterWaffe>();
                if (vorhanden != null && vorhanden.muendung != null) continue;
                Effekte(Treffbar(go));
                Wehrhaft(go);
                wehr++;
                Debug.Log("Spiel: Wehrhaft " + szene.name + "/" + go.name);
            }
            foreach (var l in Object.FindObjectsByType<EnemyHitReceiver>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                bool roboter = l.GetComponentInParent<Waechter>(true) != null || l.GetComponent<MaschinenPatrouille>() != null || l.GetComponent<RoboterWaffe>() != null
                    || l.name.StartsWith("2022_11_11_Robot") || l.name.StartsWith("mech_robotic_police");
                if (!roboter || l.nurKlinge) continue;
                l.nurKlinge = true;
                EditorUtility.SetDirty(l);
                klinge++;
            }
            if (wehr + doppelt + klinge > 0)
            {
                EditorSceneManager.MarkSceneDirty(szene);
                EditorSceneManager.SaveScene(szene);
            }
            Debug.Log("Spiel: " + szene.name + ": " + wehr + " Roboter wehren sich jetzt, " + doppelt + " doppelte Schwerter entfernt, " + klinge + " nur noch durch das Schwert zu besiegen.");
        }
        AssetDatabase.SaveAssets();
    }

    static void Wehrhaft(GameObject go)
    {
        var teile = go.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
        if (teile.Length == 0) return;
        var b = teile[0].bounds;
        foreach (var r in teile) b.Encapsulate(r.bounds);
        var waffe = Waffe(go);
        waffe.selbststaendig = true;
        waffe.rundum = go.GetComponent<CityDronePatrol>() != null;
        waffe.reichweite = waffe.rundum ? 90f : 30f;
        var vorn = Vector3.ProjectOnPlane(go.transform.forward, Vector3.up).normalized;
        waffe.muendung = Punkt(go.transform, "Muendung", new Vector3(b.center.x, b.min.y + b.size.y * 0.7f, b.center.z) + vorn * Mathf.Min(b.extents.x, b.extents.z));
        EditorUtility.SetDirty(waffe);
    }

    public static void Bewaffnen(Waechter w)
    {
        var animator = w.animator;
        bool mensch = animator != null && animator.avatar != null && animator.avatar.isHuman;
        int.TryParse(w.name.Substring(w.name.LastIndexOf('_') + 1), out int nummer);
        w.transform.localScale = Vector3.one * (mensch ? 1.65f : 1.55f);
        w.gehTempo = mensch ? 2.8f : 2.4f;
        w.laufTempo = mensch ? 8.5f : 7f;
        w.nahBereich = mensch ? 3.6f : 4.7f;
        EditorUtility.SetDirty(w.transform);
        if (mensch && nummer % 4 == 2)
        {
            SchwertGeben(w, nummer);
            return;
        }
        var waffe = Waffe(w.gameObject);
        waffe.selbststaendig = false;
        if (mensch)
        {
            waffe.gewehr = Gewehr(w.transform, out waffe.muendung);
        }
        else
        {
            var alt = w.transform.Find("Muendung");
            if (alt != null) Object.DestroyImmediate(alt.gameObject);
            var hand = animator.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_r");
            waffe.muendung = Punkt(hand, "Muendung", hand.position + w.transform.forward * 0.4f - w.transform.up * 0.1f);
        }
        w.waffe = waffe;
        EditorUtility.SetDirty(w);
        EditorUtility.SetDirty(waffe);
    }

    static void SchwertGeben(Waechter w, int nummer)
    {
        var waffe = w.GetComponent<RoboterWaffe>();
        if (waffe != null) Object.DestroyImmediate(waffe);
        foreach (var name in new[] { "Gewehr", "Muendung" })
        {
            var alt = w.transform.Find(name);
            if (alt != null) Object.DestroyImmediate(alt.gameObject);
        }
        Transform schwert;
        while ((schwert = w.transform.Find("Lichtschwert")) != null) Object.DestroyImmediate(schwert.gameObject);
        schwert = ((GameObject)PrefabUtility.InstantiatePrefab(SchwertVorlage(), w.gameObject.scene)).transform;
        schwert.SetParent(w.transform, false);
        schwert.localPosition = new Vector3(0.3f, 1f, 0.2f);
        schwert.localScale = Vector3.one * 1.35f;
        var traeger = w.GetComponent<Lichtschwert>();
        if (traeger == null) traeger = w.gameObject.AddComponent<Lichtschwert>();
        traeger.schwert = schwert;
        traeger.klinge = schwert.Find("Klinge").GetComponent<Renderer>();
        traeger.spur = schwert.GetComponentInChildren<TrailRenderer>(true);
        traeger.summen = AssetDatabase.LoadAssetAtPath<AudioClip>(Schwertordner + "/Klang/Summen.wav");
        traeger.schwung = Enumerable.Range(1, 3).Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>(Schwertordner + "/Klang/Schwung_" + i + ".wav")).ToArray();

        w.name = "Schwertkaempfer_" + nummer;
        w.waffe = null;
        w.lichtschwert = traeger;
        w.animator.runtimeAnimatorController = Schwertsteuerung();
        w.schiesst = false;
        w.nahBereich = 4.2f;
        w.laufTempo = 9.5f;
        w.schlagDauer = 1.1f;
        w.schlagVarianten = 3;
        w.schlagPause = new Vector2(0.15f, 0.6f);
        EditorUtility.SetDirty(w);
        EditorUtility.SetDirty(w.gameObject);
        EditorUtility.SetDirty(w.animator);
        EditorUtility.SetDirty(traeger);
    }

    static AnimatorController Schwertsteuerung()
    {
        const string pfad = "Assets/Spiel/Roboter/Schwertkaempfer.controller";
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(pfad);
        if (c != null) return c;
        c = AnimatorController.CreateAnimatorControllerAtPath(pfad);
        var zustaende = c.layers[0].stateMachine;
        foreach (var (name, clip) in new[]
        {
            ("Stehen", Schleife(KampfEinrichten.Ual1("Sword_Idle"), "Assets/Spiel/Roboter/Schwert_Stehen.anim")), ("Gehen", KampfEinrichten.Ual1("Walk_Loop")), ("Laufen", KampfEinrichten.Ual1("Sprint_Loop")),
            ("Schlag1", KampfEinrichten.Ual1("Sword_Attack")), ("Schlag2", KampfEinrichten.Ual2("Sword_Regular_A")), ("Schlag3", KampfEinrichten.Ual2("Sword_Regular_B")),
            ("Treffer", KampfEinrichten.Ual1("Hit_Chest")), ("Tod", KampfEinrichten.Ual1("Death01"))
        })
        {
            var zustand = zustaende.AddState(name);
            zustand.motion = clip;
            if (name.StartsWith("Schlag")) zustand.speed = Mathf.Max(0.8f, clip.length / 1.1f);
            Debug.Log("Spiel: Schwert " + name + " Laenge " + clip.length.ToString("F2") + " Schleife " + clip.isLooping);
        }
        return c;
    }

    static AnimationClip Schleife(AnimationClip quelle, string pfad)
    {
        var vorhanden = AssetDatabase.LoadAssetAtPath<AnimationClip>(pfad);
        if (vorhanden != null) return vorhanden;
        var kopie = Object.Instantiate(quelle);
        kopie.name = System.IO.Path.GetFileNameWithoutExtension(pfad);
        var einstellung = AnimationUtility.GetAnimationClipSettings(kopie);
        einstellung.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(kopie, einstellung);
        AssetDatabase.CreateAsset(kopie, pfad);
        return kopie;
    }

    static Material Stoff(string name, string shader, System.Action<Material> einstellen)
    {
        string pfad = Schwertordner + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (m != null) return m;
        m = new Material(Shader.Find(shader));
        einstellen(m);
        AssetDatabase.CreateAsset(m, pfad);
        return m;
    }

    static Material Leuchtend(string name, Color farbe, bool durchsichtig) => Stoff(name, "Universal Render Pipeline/Unlit", m =>
    {
        m.SetColor("_BaseColor", farbe);
        if (!durchsichtig) return;
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetShaderPassEnabled("DepthOnly", false);
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
    });

    static Renderer Stange(Transform eltern, string name, float anfang, float laenge, float radius, Material stoff)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(eltern, false);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localPosition = new Vector3(0f, 0f, anfang + laenge / 2f);
        go.transform.localScale = new Vector3(radius * 2f, laenge / 2f, radius * 2f);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = stoff;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }

    static GameObject SchwertVorlage()
    {
        const string pfad = Schwertordner + "/Lichtschwert.prefab";
        var vorhanden = AssetDatabase.LoadAssetAtPath<GameObject>(pfad);
        if (vorhanden != null) return vorhanden;

        var normale = (TextureImporter)AssetImporter.GetAtPath(Schwertordner + "/Griff_Normal.png");
        normale.textureType = TextureImporterType.NormalMap;
        normale.SaveAndReimport();
        Texture2D Bild(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(Schwertordner + "/" + n);
        var metall = Stoff("Griff", "Universal Render Pipeline/Lit", m =>
        {
            m.SetTexture("_BaseMap", Bild("Griff_Farbe.jpg"));
            m.SetTexture("_BumpMap", Bild("Griff_Normal.png"));
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_EmissionMap", Bild("Griff_Licht.jpg"));
            m.SetColor("_EmissionColor", Color.white);
            m.EnableKeyword("_EMISSION");
            m.SetFloat("_Metallic", 0.7f);
            m.SetFloat("_Smoothness", 0.55f);
        });
        var kappe = Stoff("Kappe", "Universal Render Pipeline/Lit", m =>
        {
            m.SetColor("_BaseColor", new Color(0.08f, 0.08f, 0.09f));
            m.SetFloat("_Metallic", 0.8f);
            m.SetFloat("_Smoothness", 0.5f);
        });

        var wurzel = new GameObject("Lichtschwert");
        var griff = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Schwertordner + "/Griff.fbx"));
        griff.name = "Griff";
        griff.transform.SetParent(wurzel.transform, false);
        foreach (var r in griff.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(m => m != null && m.name.StartsWith("cap") ? kappe : metall).ToArray();
        var rs = griff.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        Debug.Log("Spiel: Schwertgriff Masse " + b.size.ToString("F3") + " Mitte " + b.center.ToString("F3"));
        float anfang = b.max.z - 0.01f;

        Stange(wurzel.transform, "Klinge", anfang, 0.95f, 0.016f, Leuchtend("Klinge", new Color(2.4f, 1.3f, 1.2f), false));
        Stange(wurzel.transform, "Schein", anfang, 0.97f, 0.036f, Leuchtend("Schein", new Color(1f, 0.05f, 0.03f, 0.55f), true));

        var spur = new GameObject("Spur").AddComponent<TrailRenderer>();
        spur.transform.SetParent(wurzel.transform, false);
        spur.transform.localPosition = new Vector3(0f, 0f, anfang + 0.6f);
        spur.time = 0.09f;
        spur.minVertexDistance = 0.02f;
        spur.numCornerVertices = 3;
        spur.startWidth = 0.14f;
        spur.endWidth = 0.02f;
        spur.startColor = Color.white;
        spur.endColor = new Color(1f, 1f, 1f, 0f);
        spur.sharedMaterial = Leuchtend("Spur", new Color(1f, 0.06f, 0.03f, 0.2f), true);
        spur.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        spur.emitting = false;

        var prefab = PrefabUtility.SaveAsPrefabAsset(wurzel, pfad);
        Object.DestroyImmediate(wurzel);
        return prefab;
    }

    static bool Schuetze(GameObject go)
    {
        bool spinne = go.name.StartsWith("robot-spider");
        bool mech = go.name.Contains("ToiletMech");
        bool trooper = go.name.Contains("Trooper");
        if (!spinne && !mech && !trooper) return false;
        var waffe = Waffe(go);
        waffe.selbststaendig = true;
        if (spinne)
        {
            waffe.muendung = Punkt(go.transform, "Muendung", go.transform.TransformPoint(new Vector3(0f, 4.38f, 3.16f)));
        }
        else if (mech)
        {
            var teile = go.GetComponentsInChildren<Transform>(true);
            var hand = teile.First(t => t.name == "weapon_r");
            var lauf = teile.First(t => t.name == "polySurface789").GetComponent<SkinnedMeshRenderer>();
            var netz = new Mesh();
            lauf.BakeMesh(netz, true);
            var welt = Matrix4x4.TRS(lauf.transform.position, lauf.transform.rotation, Vector3.one);
            var spitze = netz.vertices.Select(welt.MultiplyPoint3x4).OrderByDescending(v => (v - hand.position).sqrMagnitude).First();
            Object.DestroyImmediate(netz);
            waffe.muendung = Punkt(hand, "Muendung", spitze);
        }
        else
        {
            waffe.gewehr = Gewehr(go.transform, out waffe.muendung);
        }
        EditorUtility.SetDirty(waffe);
        return true;
    }

    static void Groesse(MaschinenPatrouille p)
    {
        var go = p.gameObject;
        float ziel = go.name.StartsWith("robot-spider") ? 2.8f
            : go.name.StartsWith("RedEye") ? 3f
            : go.name.Contains("Trooper") ? 3.3f
            : go.name.Contains("Beast") ? 4.6f
            : go.name.StartsWith("flyin") ? 9.5f
            : go.name.Contains("Props") ? 1.9f
            : go.name.Contains("ToiletMech") ? 4f : 0f;
        if (ziel <= 0f) return;
        var b = new Bounds();
        bool erst = true;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            bool waffe = false;
            for (var k = r.transform; k != go.transform; k = k.parent) waffe |= k.name == "Gewehr" || k.name == "Lichtschwert";
            if (waffe) continue;
            if (erst) { b = r.bounds; erst = false; } else b.Encapsulate(r.bounds);
        }
        if (erst || b.size.y < 0.05f) return;
        float f = ziel / b.size.y;
        Debug.Log("Spiel: Groesse " + go.name + " " + b.size.y.ToString("F2") + " -> " + ziel);
        p.stufenHoehe = Mathf.Max(p.stufenHoehe, ziel * 0.45f);
        EditorUtility.SetDirty(p);
        if (Mathf.Abs(f - 1f) < 0.03f) return;
        go.transform.localScale *= f;
        p.koerperRadius *= f;
        p.koerperHoehe *= f;
        p.bodenAbstand *= f;
        var lauf = go.GetComponent<MaschinenLaufanimation>();
        if (lauf != null)
        {
            lauf.schrittLaenge *= f;
            EditorUtility.SetDirty(lauf);
        }
        EditorUtility.SetDirty(go.transform);
        EditorUtility.SetDirty(p);
    }

    public static RoboterWaffe Waffe(GameObject go)
    {
        var waffe = go.GetComponent<RoboterWaffe>();
        if (waffe == null) waffe = go.AddComponent<RoboterWaffe>();
        waffe.schussKlang = Enumerable.Range(1, 6).Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>(Waffenordner + "/Klang/salve_" + i + ".wav")).ToArray();
        waffe.schlagKlang = Enumerable.Range(1, 9).Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/sfx" + i + ".mp3")).ToArray();
        waffe.muendungsfeuer = AssetDatabase.LoadAssetAtPath<GameObject>(Waffenordner + "/Effekte/Muzzle_Flash.prefab");
        waffe.leuchtspur = AssetDatabase.LoadAssetAtPath<GameObject>(Waffenordner + "/Effekte/BulletTracer.prefab");
        waffe.einschlag = AssetDatabase.LoadAssetAtPath<GameObject>(Waffenordner + "/Effekte/BulletImpact.prefab");
        return waffe;
    }

    static Transform Punkt(Transform eltern, string name, Vector3 welt)
    {
        var punkt = eltern.Find(name);
        if (punkt == null)
        {
            punkt = new GameObject(name).transform;
            punkt.SetParent(eltern, false);
        }
        punkt.position = welt;
        return punkt;
    }

    static Transform Gewehr(Transform eltern, out Transform muendung)
    {
        var gewehr = eltern.Find("Gewehr");
        if (gewehr == null)
        {
            var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(Waffenordner + "/Modelle/M4.prefab");
            gewehr = Object.Instantiate(vorlage).transform;
            gewehr.name = "Gewehr";
            if (gewehr.gameObject.scene != eltern.gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gewehr.gameObject, eltern.gameObject.scene);
            gewehr.SetParent(eltern, false);
            gewehr.localPosition = new Vector3(0.25f, 1.1f, 0.2f);
            gewehr.localRotation = Quaternion.identity;
        }
        muendung = gewehr.Find("Muendung");
        if (muendung == null)
        {
            muendung = new GameObject("Muendung").transform;
            muendung.SetParent(gewehr, false);
        }
        muendung.localPosition = new Vector3(0f, 0.088f, 0.555f);
        return gewehr;
    }

    public static void Effekte(EnemyHitReceiver leben)
    {
        leben.hitSfxList = Enumerable.Range(1, 9).Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/sfx" + i + ".mp3")).ToArray();
        leben.sfxVolume = 0.2f;
        leben.deathSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(Explosionston);
        leben.deathSfxVolume = 0.8f;
        leben.deathVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Knall);
        leben.deathVfxScale = 0.1f;
        leben.destroyDelayAfterDeath = 0.1f;
        if (leben.hitVfxEntries == null || leben.hitVfxEntries.Length == 0)
            leben.hitVfxEntries = new[] { new EnemyHitReceiver.HitVfxEntry { prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Funken), scale = 0.1f } };
        EditorUtility.SetDirty(leben);
    }

    static EnemyHitReceiver Treffbar(GameObject go)
    {
        var leben = go.GetComponent<EnemyHitReceiver>();
        if (leben == null)
        {
            leben = go.AddComponent<EnemyHitReceiver>();
            leben.maxHealth = 300f;
            leben.maxPoise = 120f;
            leben.knockbackResistance = 0.6f;
            leben.slowMoOnKill = false;
        }
        if (go.GetComponentsInChildren<Collider>(true).Any(Fest)) return leben;
        var teile = go.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
        if (teile.Length == 0) return leben;
        var b = teile[0].bounds;
        foreach (var r in teile) b.Encapsulate(r.bounds);
        var mass = go.transform.lossyScale;
        var kapsel = go.AddComponent<CapsuleCollider>();
        kapsel.center = go.transform.InverseTransformPoint(b.center);
        kapsel.height = b.size.y / Mathf.Abs(mass.y);
        kapsel.radius = Mathf.Max(b.size.z, Mathf.Min(b.size.x, b.size.y * 0.5f)) * 0.45f / Mathf.Abs(mass.x);
        return leben;
    }

    static bool Fest(Collider c)
    {
        var netz = c as MeshCollider;
        return !c.isTrigger && (netz == null || netz.sharedMesh != null);
    }

    static bool Gang(GameObject go)
    {
        var animator = go.GetComponentInChildren<Animator>(true);
        var steuerung = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
        AnimationClip gehen = null, stehen = null;
        if (steuerung != null && SpieltAllesAb(steuerung))
        {
            gehen = Clip(steuerung, GehNamen);
            stehen = Clip(steuerung, StehNamen);
        }
        else if (animator == null && go.name.Contains("Trooper"))
        {
            var ersatz = AssetDatabase.LoadAssetAtPath<AnimatorController>(TrooperSteuerung);
            gehen = Clip(ersatz, GehNamen);
            stehen = Clip(ersatz, StehNamen);
            animator = go.AddComponent<Animator>();
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(TrooperModell).OfType<Avatar>().First();
        }
        if (gehen == null) return false;

        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = false;
        var lauf = go.GetComponent<MaschinenLaufanimation>();
        if (lauf == null) lauf = go.AddComponent<MaschinenLaufanimation>();
        lauf.modus = MaschinenLaufanimation.Modus.Clip;
        lauf.laufClip = gehen;
        lauf.stehClip = stehen;
        lauf.animationsWurzel = animator.transform;
        lauf.schrittLaenge = Mathf.Clamp(gehen.length * 2.5f, 2f, 4f);
        EditorUtility.SetDirty(animator);
        EditorUtility.SetDirty(lauf);
        return true;
    }

    static bool SpieltAllesAb(AnimatorController steuerung)
    {
        return steuerung.layers[0].stateMachine.states.Any(s => s.state.transitions.Any(t =>
            t.hasExitTime && t.conditions.Length == 0 && t.destinationState != null && t.destinationState.name.Contains("Death")));
    }

    static AnimationClip Clip(AnimatorController steuerung, IEnumerable<string> namen)
    {
        var zustaende = steuerung.layers[0].stateMachine.states;
        foreach (var name in namen)
            foreach (var z in zustaende)
                if (z.state.name == name && z.state.motion is AnimationClip clip) return clip;
        return null;
    }
}
#endif
