#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class GeschichteEinrichten
{
    const string Ordner = "Assets/Spiel/Geschichte";
    const int Boden = ~(1 << 2);

    static Scene szene;
    static Transform wurzel;
    static Bounds[] teile;
    static readonly List<Vector3> belegt = new List<Vector3>();
    static Vector3[] waechter;
    static Vector3 startPunkt;

    [MenuItem("Spiel/Geschichte einrichten")]
    static void Menue()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Bauen();
    }

    public static void Bauen()
    {
        var wege = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        szene = EditorSceneManager.OpenScene(wege.First(p => p.EndsWith("TEST SCENE.unity")), OpenSceneMode.Single);
        var alt = Wurzel("Geschichte");
        if (alt != null) Object.DestroyImmediate(alt);
        foreach (var pfad in wege)
            if (pfad != szene.path) EditorSceneManager.OpenScene(pfad, OpenSceneMode.Additive);
        Physics.SyncTransforms();
        belegt.Clear();

        Klaenge();
        wurzel = new GameObject("Geschichte").transform;
        SceneManager.MoveGameObjectToScene(wurzel.gameObject, szene);
        var g = wurzel.gameObject.AddComponent<Geschichte>();
        var spieler = GameObject.FindGameObjectWithTag("Player");
        var faehigkeiten = spieler.GetComponent<PlayerFaehigkeiten>();
        var steuerung = FigurSteuerung();
        SpielerZustand(spieler);
        RingAnFinger(spieler);
        Eisenstange(spieler, faehigkeiten);

        var haus = Wurzel("Haus");
        var innen = Wurzel("Haus_Innen");
        Tuer(g, haus, innen);
        var freund = Wurzel("Freund").GetComponent<Freund>();
        KaiAustauschen(freund, steuerung);
        var kai = freund.GetComponent<NpcFigur>();
        if (kai == null) kai = freund.gameObject.AddComponent<NpcFigur>();
        kai.rufname = "Kai";
        kai.namensFarbe = new Color(0.55f, 1f, 0.65f);
        kai.animator = freund.animator;
        freund.animator.runtimeAnimatorController = steuerung;
        if (freund.animator.GetComponent<FussEreignis>() == null) freund.animator.gameObject.AddComponent<FussEreignis>();
        g.kai = freund;
        g.kaiFigur = kai;

        teile = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
            .Where(r => (r is MeshRenderer || r is SkinnedMeshRenderer) && r.enabled && r.transform.root.name != "Chest")
            .Select(r => r.bounds)
            .Where(b => Mathf.Max(b.size.x, b.size.z) < 80f)
            .ToArray();
        waechter = Object.FindObjectsByType<Waechter>(FindObjectsSortMode.None).Select(w => w.transform.position).ToArray();
        NavNetz();

        var bewohner = Object.FindObjectsByType<Bewohner>(FindObjectsSortMode.None)
            .Where(b => b.animator != null && b.GetComponent<Rebell>() == null)
            .OrderBy(b => b.name, StringComparer.Ordinal)
            .ToList();
        var vergeben = new List<string> { Aussehen(freund.animator.gameObject) };

        var vorDerTuer = g.vorDerTuer.position + g.vorDerTuer.forward * 1.6f;
        if (!NavMesh.SamplePosition(vorDerTuer, out var anfang, 4f, NavMesh.AllAreas)) throw new Exception("Kein Weg vor der Haustür.");
        startPunkt = anfang.position;
        belegt.Add(g.vorDerTuer.position);

        Rundgang(g, steuerung, bewohner, vergeben);
        Truhe(g, faehigkeiten);
        Lager(g, steuerung, bewohner, vergeben, spieler);
        Schluessel(g);
        Skizze(g);
        Verletzung(g, freund);

        NavMesh.RemoveAllNavMeshData();
        EditorUtility.SetDirty(g);
        EditorUtility.SetDirty(faehigkeiten);
        EditorUtility.SetDirty(kai);
        EditorSceneManager.MarkSceneDirty(szene);
        EditorSceneManager.SaveScene(szene);
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: Geschichte eingerichtet.");
    }

    static GameObject Wurzel(string name)
    {
        return szene.GetRootGameObjects().FirstOrDefault(o => o.name == name);
    }

    static Transform Punkt(string name, Vector3 ort, Quaternion dreh, Transform eltern = null)
    {
        var t = new GameObject(name).transform;
        if (eltern == null) eltern = wurzel;
        t.SetParent(eltern, false);
        t.SetPositionAndRotation(ort, dreh);
        return t;
    }

    static StoryZone Zone(string name, Vector3 ort, float radius, string aufforderung)
    {
        var t = Punkt(name, ort, Quaternion.identity);
        t.gameObject.layer = 2;
        var k = t.gameObject.AddComponent<SphereCollider>();
        k.isTrigger = true;
        k.radius = radius;
        var z = t.gameObject.AddComponent<StoryZone>();
        z.aufforderung = aufforderung;
        return z;
    }

    static KartenZiel Ziel(string titel, Vector3 ort, Color farbe, bool kreuz)
    {
        var z = Punkt("Ziel_" + titel, ort, Quaternion.identity).gameObject.AddComponent<KartenZiel>();
        z.titel = titel;
        z.farbe = farbe;
        z.kreuz = kreuz;
        return z;
    }

    static Material Stoff(string name, Color farbe, float glatt = 0.1f, Color? leuchten = null, string shader = "Universal Render Pipeline/Lit")
    {
        string pfad = Ordner + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (m == null)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, pfad);
        }
        m.SetColor("_BaseColor", farbe);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", glatt);
        if (leuchten.HasValue)
        {
            m.SetColor("_EmissionColor", leuchten.Value);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Block(Transform eltern, string name, Vector3 lokal, Vector3 mass, Material stoff, bool fest = true, PrimitiveType art = PrimitiveType.Cube)
    {
        var o = GameObject.CreatePrimitive(art);
        o.name = name;
        o.transform.SetParent(eltern, false);
        o.transform.localPosition = lokal;
        o.transform.localScale = mass;
        o.GetComponent<Renderer>().sharedMaterial = stoff;
        if (!fest) Object.DestroyImmediate(o.GetComponent<Collider>());
        return o;
    }

    static void Licht(Transform eltern, Vector3 lokal, Color farbe, float staerke, float weite)
    {
        var l = new GameObject("Licht").AddComponent<Light>();
        l.transform.SetParent(eltern, false);
        l.transform.localPosition = lokal;
        l.type = LightType.Point;
        l.color = farbe;
        l.intensity = staerke;
        l.range = weite;
        l.shadows = LightShadows.None;
    }

    static void Klaenge()
    {
        Directory.CreateDirectory(Ordner + "/Resources");
        AssetDatabase.Refresh();
        string pfad = Ordner + "/Resources/Klaenge.asset";
        var k = AssetDatabase.LoadAssetAtPath<Klang>(pfad);
        if (k == null)
        {
            k = ScriptableObject.CreateInstance<Klang>();
            AssetDatabase.CreateAsset(k, pfad);
        }
        Func<string, AudioClip> ton = n =>
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/" + n + ".mp3");
            if (c == null) Debug.LogWarning("Spiel: Sound fehlt: " + n);
            return c;
        };
        k.klopfen = ton("Door_knock_sound");
        k.tuer = ton("door_open");
        k.schritt = ton("footstep");
        k.schwertSummen = ton("lightsaber_idle");
        k.schwertKampf = ton("lightsaber_fight");
        k.motorradStart = ton("motorcyle_start");
        k.motorradLeerlauf = ton("motorcyle_idle");
        k.motorradSchnell = ton("motorcyle_fast");
        EditorUtility.SetDirty(k);
        AssetDatabase.SaveAssets();
    }

    static AnimationClip SpielerClip(string name)
    {
        string pfad = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/" + name + ".anim.fbx";
        var clip = AssetDatabase.LoadAllAssetsAtPath(pfad).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null) throw new Exception("Animation fehlt: " + pfad);
        return clip;
    }

    static AnimatorController FigurSteuerung()
    {
        string pfad = Ordner + "/Figur.controller";
        AssetDatabase.DeleteAsset(pfad);
        var c = AnimatorController.CreateAnimatorControllerAtPath(pfad);
        c.AddParameter("Tempo", AnimatorControllerParameterType.Float);
        c.AddParameter("Reden", AnimatorControllerParameterType.Bool);
        var laufen = c.CreateBlendTreeInController("Laufen", out BlendTree baum, 0);
        baum.blendType = BlendTreeType.Simple1D;
        baum.blendParameter = "Tempo";
        baum.useAutomaticThresholds = false;
        baum.AddChild(SpielerClip("Stand--Idle"), 0f);
        baum.AddChild(SpielerClip("Locomotion--Walk_N"), 1.8f);
        baum.AddChild(SpielerClip("Locomotion--Run_N"), 5.5f);
        baum.AddChild(SpielerClip("Locomotion--Run_N"), 10f);
        var kinder = baum.children;
        kinder[3].timeScale = 1.35f;
        baum.children = kinder;
        var automat = c.layers[0].stateMachine;
        automat.defaultState = laufen;
        var reden = automat.AddState("Reden");
        reden.motion = KampfEinrichten.Ual1("Idle_Talking_Loop");
        var hin = laufen.AddTransition(reden);
        hin.hasExitTime = false;
        hin.duration = 0.2f;
        hin.AddCondition(AnimatorConditionMode.If, 0f, "Reden");
        hin.AddCondition(AnimatorConditionMode.Less, 0.3f, "Tempo");
        var zurueck = reden.AddTransition(laufen);
        zurueck.hasExitTime = false;
        zurueck.duration = 0.2f;
        zurueck.AddCondition(AnimatorConditionMode.IfNot, 0f, "Reden");
        var los = reden.AddTransition(laufen);
        los.hasExitTime = false;
        los.duration = 0.2f;
        los.AddCondition(AnimatorConditionMode.Greater, 0.3f, "Tempo");

        automat.AddState("Tod").motion = KampfEinrichten.Ual1("Death01");
        automat.AddState("Knien").motion = KampfEinrichten.Ual1("Crouch_Idle_Loop");
        foreach (var (name, clip) in new[]
        {
            ("Treffer", KampfEinrichten.Ual1("Hit_Chest")),
            ("Schlag", KampfEinrichten.Ual1("Punch_Jab")),
            ("Schlag2", KampfEinrichten.Ual1("Punch_Cross")),
            ("Haken", KampfEinrichten.Ual2("Melee_Hook")),
            ("Hieb1", KampfEinrichten.Ual1("Sword_Attack")),
            ("Hieb2", KampfEinrichten.Ual2("Sword_Regular_A")),
            ("Hieb3", KampfEinrichten.Ual2("Sword_Regular_B"))
        })
        {
            var z = automat.AddState(name);
            z.motion = clip;
            var fertig = z.AddTransition(laufen);
            fertig.hasExitTime = true;
            fertig.exitTime = 0.85f;
            fertig.duration = 0.15f;
        }
        return c;
    }

    static void SpielerZustand(GameObject spieler)
    {
        var laufzeit = spieler.GetComponent<Animator>().runtimeAnimatorController;
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(AssetDatabase.GetAssetPath(laufzeit));
        var automat = c.layers[0].stateMachine;
        var zustand = automat.states.Select(s => s.state).FirstOrDefault(s => s.name == Motorrad.SitzZustand);
        if (zustand == null) zustand = automat.AddState(Motorrad.SitzZustand);
        zustand.motion = KampfEinrichten.Ual1("Driving_Loop");
        EditorUtility.SetDirty(c);
    }

    static void RingAnFinger(GameObject spieler)
    {
        var traeger = spieler.GetComponent<RingTraeger>();
        var animator = spieler.GetComponent<Animator>();
        if (traeger == null || traeger.ringAnzeige == null) return;
        var unten = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        var mitte = animator.GetBoneTransform(HumanBodyBones.RightIndexIntermediate);
        if (unten == null || mitte == null) return;
        var ring = traeger.ringAnzeige.transform;
        bool an = ring.gameObject.activeSelf;
        ring.gameObject.SetActive(true);
        ring.SetParent(unten, true);
        var finger = (mitte.position - unten.position).normalized;
        var b = Lokal(ring, ring.gameObject);
        var achse = b.size.x <= b.size.y && b.size.x <= b.size.z ? Vector3.right : b.size.y <= b.size.z ? Vector3.up : Vector3.forward;
        ring.rotation = Quaternion.FromToRotation(ring.TransformDirection(achse), finger) * ring.rotation;
        float weit = 0f;
        foreach (var f in ring.GetComponentsInChildren<MeshFilter>(true))
            foreach (var v in f.sharedMesh.vertices)
                weit = Mathf.Max(weit, Vector3.ProjectOnPlane(f.transform.TransformPoint(v) - ring.TransformPoint(b.center), finger).magnitude);
        ring.localScale *= 0.019f / Mathf.Max(0.0001f, weit);
        ring.position += Vector3.Lerp(unten.position, mitte.position, 0.5f) - ring.TransformPoint(b.center);
        ring.gameObject.SetActive(an);
        PrefabUtility.RecordPrefabInstancePropertyModifications(ring);
        Debug.Log("Spiel: Ring am Zeigefinger, Halbmesser vorher " + weit.ToString("F4"));
    }

    static Bounds Lokal(Transform raum, GameObject o)
    {
        var b = new Bounds();
        bool erst = true;
        foreach (var f in o.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.sharedMesh == null) continue;
            var m = raum.worldToLocalMatrix * f.transform.localToWorldMatrix;
            foreach (var v in f.sharedMesh.vertices)
            {
                var p = m.MultiplyPoint3x4(v);
                if (erst) { b = new Bounds(p, Vector3.zero); erst = false; }
                else b.Encapsulate(p);
            }
        }
        if (erst) throw new Exception("Modell ohne Netz: " + o.name);
        return b;
    }

    static GameObject Modell(string pfad, Transform eltern)
    {
        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(pfad);
        if (vorlage == null) throw new Exception("Modell fehlt: " + pfad);
        var o = Object.Instantiate(vorlage, eltern, false);
        o.name = "Modell";
        foreach (var c in o.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var t in o.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = eltern.gameObject.layer;
        return o;
    }

    static float Stangenmodell(Transform stange)
    {
        var modell = Modell("Assets/free_iron_rod.glb", stange).transform;
        var b = Lokal(stange, modell.gameObject);
        var achse = b.size.x >= b.size.y && b.size.x >= b.size.z ? Vector3.right : b.size.y >= b.size.z ? Vector3.up : Vector3.forward;
        modell.localRotation = Quaternion.FromToRotation(achse, Vector3.up) * modell.localRotation;
        modell.localPosition = Quaternion.FromToRotation(achse, Vector3.up) * modell.localPosition;
        b = Lokal(stange, modell.gameObject);
        float laenge = 1.2f / Mathf.Max(0.0001f, stange.lossyScale.y);
        float mal = laenge / b.size.y;
        modell.localScale *= mal;
        modell.localPosition *= mal;
        b = Lokal(stange, modell.gameObject);
        modell.localPosition += new Vector3(0f, laenge * 0.32f, 0f) - b.center;
        return laenge;
    }

    static GameObject StangeInDerHand(Animator animator)
    {
        var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (hand == null) throw new Exception("Rurik hat keine rechte Hand.");
        var zeige = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        var klein = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
        if (klein == null) klein = animator.GetBoneTransform(HumanBodyBones.RightRingProximal);
        var arm = hand.position - hand.parent.position;
        var griff = hand.position + arm.normalized * 0.08f;
        var achse = Vector3.forward;
        if (zeige != null && klein != null)
        {
            var finger = (zeige.position + klein.position) / 2f;
            achse = (zeige.position - klein.position).normalized;
            griff = finger + Vector3.Cross((finger - hand.position).normalized, achse).normalized * 0.025f;
        }
        var stange = new GameObject("Eisenstange").transform;
        stange.SetPositionAndRotation(griff, Quaternion.FromToRotation(Vector3.up, achse));
        SceneManager.MoveGameObjectToScene(stange.gameObject, hand.gameObject.scene);
        stange.SetParent(hand, true);
        stange.gameObject.layer = hand.gameObject.layer;
        Stangenmodell(stange);
        return stange.gameObject;
    }

    static void Eisenstange(GameObject spieler, PlayerFaehigkeiten f)
    {
        foreach (var halter in new[] { f.rueckenHalter, f.handHalter })
        {
            var rest = halter.Find("Eisenstange");
            if (rest != null) Object.DestroyImmediate(rest.gameObject);
        }
        var schwert = f.schwert;
        var stange = new GameObject("Eisenstange").transform;
        stange.SetParent(f.rueckenHalter, false);
        stange.localScale = schwert.localScale;
        stange.gameObject.layer = schwert.gameObject.layer;
        float laenge = Stangenmodell(stange);

        var unten = Punkt("KlingeUnten", Vector3.zero, Quaternion.identity, stange);
        unten.localPosition = new Vector3(0f, laenge * 0.12f, 0f);
        unten.localRotation = Quaternion.identity;
        var spitze = Punkt("KlingeSpitze", Vector3.zero, Quaternion.identity, stange);
        spitze.localPosition = new Vector3(0f, laenge * 0.82f, 0f);
        spitze.localRotation = Quaternion.identity;
        var treffer = stange.gameObject.AddComponent<SwordHitbox>();
        treffer.player = spieler.GetComponent<PlayerMovement>();
        treffer.bladeBase = unten;
        treffer.bladeTip = spitze;
        var muster = schwert.GetComponent<SwordHitbox>();
        treffer.radius = muster != null ? muster.radius : 0.4f;
        treffer.substeps = muster != null ? muster.substeps : 8;
        if (muster != null) treffer.hitLayers = muster.hitLayers;
        f.eisenstange = stange;
        stange.gameObject.SetActive(false);
    }

    static void Tuer(Geschichte g, GameObject haus, GameObject innen)
    {
        var drinnen = innen.transform.Find("Hinter_der_Tuer");
        var rein = drinnen.forward;
        var netze = innen.GetComponentsInChildren<MeshRenderer>(true);
        var blatt = netze.First(r => r.name == "Tuer_Blatt").bounds;
        var fluegel = netze.Where(r => r.name == "Tuer_Blatt" || r.name == "Tuer_Griff" || r.name == "Tuer_Guckfenster").OrderBy(r => r.name).Select(r => r.transform).ToArray();
        var griff = netze.First(r => r.name == "Tuer_Griff").bounds.center;
        var breit = blatt.size.x > blatt.size.z ? Vector3.right : Vector3.forward;
        float seite = Mathf.Sign(Vector3.Dot(griff - blatt.center, breit));
        float hoehe = drinnen.position.y;
        var mitte = new Vector3(blatt.center.x, hoehe, blatt.center.z);

        g.angel = Punkt("Angel", mitte - breit * seite * Vector3.Dot(blatt.extents, breit), Quaternion.identity);
        g.tuerTeile = fluegel;
        g.tuerPunkt = Punkt("Tuer_Punkt", mitte + rein * 0.4f, Quaternion.LookRotation(rein));
        g.aufstehplatz = innen.transform.Find("Aufstehplatz");
        g.vorDerTuer = haus.transform.Find("Vor_der_Tuer");

        var kissen = netze.First(r => r.name == "Bett_Kissen").bounds;
        var matratze = netze.First(r => r.name == "Bett_Matratze").bounds;
        var laengs = kissen.center - matratze.center;
        laengs = Mathf.Abs(laengs.x) > Mathf.Abs(laengs.z) ? new Vector3(Mathf.Sign(laengs.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(laengs.z));
        g.kopfkissen = Punkt("Kopfkissen", new Vector3(kissen.center.x, kissen.max.y, kissen.center.z), Quaternion.LookRotation(-laengs));

        var tag = Punkt("Tageslicht", new Vector3(blatt.center.x, blatt.center.y, blatt.center.z) - rein * (Mathf.Abs(Vector3.Dot(blatt.extents, rein)) - 0.005f), Quaternion.identity);
        var flaeche = Block(tag, "Himmel", Vector3.zero, new Vector3(Vector3.Dot(blatt.size, breit) * 0.97f, blatt.size.y * 0.98f, 1f), Stoff("Tageslicht", new Color(1.5f, 1.4f, 1.2f), 0f, null, "Universal Render Pipeline/Unlit"), false, PrimitiveType.Quad);
        flaeche.transform.rotation = Quaternion.LookRotation(-rein);
        Licht(tag, rein * 0.9f, new Color(1f, 0.93f, 0.8f), 2.5f, 6f);
        g.tageslicht = tag.gameObject;

        g.tuerZone = Zone("Story_Tuer", mitte + rein * 0.6f + Vector3.up, 1.3f, "Die Tür öffnen");
        g.ausgang = innen.GetComponentsInChildren<Haustuer>(true).First(t => !t.fuehrtHinein);

        var brief = Punkt("Umschlag", mitte + rein * 0.75f + Vector3.up * 0.02f, Quaternion.identity);
        var modell = Modell("Assets/envelope.glb", brief).transform;
        var b = Lokal(brief, modell.gameObject);
        var duenn = b.size.x <= b.size.y && b.size.x <= b.size.z ? Vector3.right : b.size.y <= b.size.z ? Vector3.up : Vector3.forward;
        var dreh = Quaternion.FromToRotation(duenn, Vector3.up);
        modell.localRotation = dreh * modell.localRotation;
        modell.localPosition = dreh * modell.localPosition;
        b = Lokal(brief, modell.gameObject);
        float mal = 0.38f / Mathf.Max(b.size.x, b.size.z);
        modell.localScale *= mal;
        modell.localPosition *= mal;
        b = Lokal(brief, modell.gameObject);
        modell.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        brief.rotation = Quaternion.Euler(0f, 25f, 0f);
        g.umschlag = brief.gameObject;
        g.umschlagZone = Zone("Story_Umschlag", brief.position + Vector3.up * 0.8f, 1.2f, "Umschlag aufheben");
    }

    static void NavNetz()
    {
        var bereich = new Bounds(new Vector3(-235f, 8f, -250f), new Vector3(520f, 30f, 400f));
        var quellen = new List<NavMeshBuildSource>();
        UnityEngine.AI.NavMeshBuilder.CollectSources(bereich, Boden, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), quellen);
        quellen.RemoveAll(q => q.component is CharacterController || q.component is Collider c && c.isTrigger);
        var art = NavMesh.GetSettingsByID(0);
        art.agentRadius = 0.5f;
        art.agentHeight = 1.8f;
        art.agentClimb = 0.4f;
        art.overrideVoxelSize = true;
        art.voxelSize = 0.17f;
        var daten = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(art, quellen, bereich, Vector3.zero, Quaternion.identity);
        NavMesh.RemoveAllNavMeshData();
        NavMesh.AddNavMeshData(daten);
        Debug.Log("Spiel: Wegenetz aus " + quellen.Count + " Teilen.");
    }

    static float Grund(Vector3 p, float ersatz = 0f)
    {
        return Physics.Raycast(new Vector3(p.x, 30f, p.z), Vector3.down, out var h, 60f, Boden, QueryTriggerInteraction.Ignore) ? h.point.y : ersatz;
    }

    static bool Erreichbar(Vector3 p)
    {
        if (!NavMesh.SamplePosition(p, out var h, 1f, NavMesh.AllAreas)) return false;
        var pfad = new NavMeshPath();
        return NavMesh.CalculatePath(startPunkt, h.position, NavMesh.AllAreas, pfad) && pfad.status == NavMeshPathStatus.PathComplete;
    }

    static Vector3 Frei(Vector3 mitte, float suche, Vector3 halb, string wofuer)
    {
        for (float r = 0f; r <= suche; r += 2f)
            for (int w = 0; w < 360; w += r == 0f ? 360 : 15)
            {
                var p = mitte + Quaternion.Euler(0f, w, 0f) * Vector3.forward * r;
                if (!Physics.Raycast(new Vector3(p.x, 30f, p.z), Vector3.down, out var boden, 60f, Boden, QueryTriggerInteraction.Ignore)) continue;
                p.y = boden.point.y;
                if (p.y < -0.6f || p.y > 1f) continue;
                if (belegt.Any(o => Vector2.Distance(new Vector2(o.x, o.z), new Vector2(p.x, p.z)) < 14f)) continue;
                if (waechter.Any(o => Vector3.Distance(o, p) < 22f)) continue;
                var kasten = new Bounds(p + Vector3.up * (halb.y + 0.4f), halb * 2f);
                if (Physics.CheckBox(kasten.center, halb, Quaternion.identity, Boden, QueryTriggerInteraction.Ignore)) continue;
                if (teile.Any(b => b.Intersects(kasten) && b.max.y > p.y + 0.5f)) continue;
                bool eben = true;
                foreach (var ecke in new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) })
                    eben &= Mathf.Abs(Grund(p + Vector3.Scale(ecke, halb), -99f) - p.y) < 0.3f;
                if (!eben || !Erreichbar(p)) continue;
                belegt.Add(p);
                Debug.Log("Spiel: " + wofuer + " bei " + p.ToString("F1"));
                return p;
            }
        throw new Exception("Kein freier Platz für " + wofuer);
    }

    static void Abschnitt(List<Vector3> weg, ref Vector3 von, Vector3 nach, string wohin)
    {
        var pfad = new NavMeshPath();
        bool gefunden = false;
        for (float r = 0f; r <= 40f && !gefunden; r += 1.5f)
            for (int w = 0; w < 360 && !gefunden; w += r == 0f ? 360 : 20)
            {
                var p = nach + Quaternion.Euler(0f, w, 0f) * Vector3.forward * r;
                p.y = 0.3f;
                if (!NavMesh.SamplePosition(p, out var ziel, 1f, NavMesh.AllAreas) || ziel.position.y > 1.2f) continue;
                gefunden = NavMesh.CalculatePath(von, ziel.position, NavMesh.AllAreas, pfad) && pfad.status == NavMeshPathStatus.PathComplete && pfad.corners.Length > 1;
                if (gefunden) Debug.Log("Spiel: Halt " + wohin + " " + ziel.position.ToString("F1") + ", " + r.ToString("F0") + " m neben dem Wunschort.");
            }
        if (!gefunden) throw new Exception("Kein Weg zu " + wohin);
        float laenge = 0f;
        for (int i = 1; i < pfad.corners.Length; i++)
        {
            var a = pfad.corners[i - 1];
            var b = pfad.corners[i];
            float d = Vector3.Distance(a, b);
            laenge += d;
            int n = Mathf.Max(1, Mathf.CeilToInt(d / 6f));
            for (int k = 1; k <= n; k++)
            {
                var p = Vector3.Lerp(a, b, k / (float)n);
                if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var h, 4f, Boden, QueryTriggerInteraction.Ignore)) p.y = h.point.y;
                if (weg.Count == 0 || k == n || Vector3.Distance(weg[weg.Count - 1], p) > 1f) weg.Add(p);
            }
        }
        von = pfad.corners[pfad.corners.Length - 1];
        Debug.Log("Spiel: Weg zu " + wohin + " " + laenge.ToString("F0") + " m, " + pfad.status);
    }

    static string Aussehen(GameObject figur)
    {
        return string.Join(",", figur.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.name).Where(n => n.EndsWith("0")).OrderBy(n => n));
    }

    static NpcFigur Figur(string name, Color farbe, List<Bewohner> bewohner, List<string> vergeben, string[] merkmale, RuntimeAnimatorController steuerung, Transform eltern, Vector3 ort, Vector3 blickZu)
    {
        Func<Bewohner, bool> neu = b => !vergeben.Contains(Aussehen(b.animator.gameObject));
        var quelle = bewohner.FirstOrDefault(b => neu(b) && merkmale.All(m => Aussehen(b.animator.gameObject).Contains(m)));
        if (quelle == null) quelle = bewohner.FirstOrDefault(neu);
        if (quelle == null) quelle = bewohner[0];
        vergeben.Add(Aussehen(quelle.animator.gameObject));

        var d = blickZu - ort;
        d.y = 0f;
        var halter = Punkt(string.IsNullOrEmpty(name) ? "Rebell" : name, ort + Vector3.up * 0.05f, d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d) : Quaternion.identity, eltern);
        halter.gameObject.layer = 2;
        var figur = Object.Instantiate(quelle.animator.gameObject);
        figur.name = "Figur";
        SceneManager.MoveGameObjectToScene(figur, szene);
        figur.transform.SetParent(halter, false);
        figur.transform.localPosition = Vector3.zero;
        figur.transform.localRotation = Quaternion.identity;
        figur.SetActive(true);
        foreach (var r in figur.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        var animator = figur.GetComponent<Animator>();
        figur.AddComponent<FussEreignis>();
        animator.enabled = true;
        animator.runtimeAnimatorController = steuerung;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var koerper = halter.gameObject.AddComponent<CharacterController>();
        koerper.center = new Vector3(0f, 0.92f, 0f);
        koerper.height = 1.8f;
        koerper.radius = 0.28f;
        koerper.stepOffset = 0.45f;
        var n = halter.gameObject.AddComponent<NpcFigur>();
        n.rufname = name;
        n.namensFarbe = farbe;
        n.animator = animator;
        return n;
    }

    const string FrauPfad = "Assets/Spiel/Figuren/Frau/Frau.fbx";
    const string NonnePfad = "Assets/Spiel/Figuren/Nonne/Nonne_rig.fbx";
    const string TerroristPfad = "Assets/Spiel/Figuren/Terrorist/Terrorist.fbx";
    const string RepoPfad = "Assets/neu/r.e.p.o_realistic_character_free_download.glb";
    const string SchmiedPfad = "Assets/neu/the-noble-craftsman/source/522c4a354ac04bef977b09b11f785f9b.fbx.fbx";
    const string SchluesselPfad = "Assets/schluessel_a.fbx";

    static (float tief, float hoch) Sohle(GameObject go)
    {
        float tief = float.MaxValue, hoch = float.MinValue;
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(false))
        {
            if (r.sharedMesh == null) continue;
            var m = new Mesh();
            r.BakeMesh(m, true);
            var t = r.transform;
            foreach (var v in m.vertices)
            {
                float y = (t.position + t.rotation * v).y;
                tief = Mathf.Min(tief, y);
                hoch = Mathf.Max(hoch, y);
            }
            Object.DestroyImmediate(m);
        }
        return (tief, hoch);
    }

    static GameObject VorlageSetzen(string pfad, Transform eltern, string name)
    {
        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(pfad);
        if (vorlage == null) throw new Exception("Modell fehlt: " + pfad);
        var o = (GameObject)PrefabUtility.InstantiatePrefab(vorlage, szene);
        PrefabUtility.UnpackPrefabInstance(o, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        o.name = name;
        o.transform.SetParent(eltern, false);
        o.transform.localPosition = Vector3.zero;
        o.transform.localRotation = Quaternion.identity;
        o.transform.localScale = Vector3.one;
        foreach (var c in o.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var r in o.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        return o;
    }

    static Bounds Sicht(GameObject o)
    {
        var rs = o.GetComponentsInChildren<Renderer>(false);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static Animator ModellEinsetzen(Transform halter, string pfad, float hoehe, RuntimeAnimatorController steuerung)
    {
        var figur = VorlageSetzen(pfad, halter, "Figur");
        var animator = figur.GetComponent<Animator>();
        if (animator == null) animator = figur.AddComponent<Animator>();
        animator.enabled = true;
        animator.runtimeAnimatorController = steuerung;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var links = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        var rechts = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        if (links != null && rechts != null)
        {
            var vor = Vector3.Cross(rechts.position - links.position, Vector3.up);
            vor.y = 0f;
            if (vor.sqrMagnitude > 0.01f) figur.transform.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(vor, halter.forward, Vector3.up), Vector3.up) * figur.transform.rotation;
        }
        var (tief, hoch) = Sohle(figur);
        figur.transform.localScale = Vector3.one * (hoehe / Mathf.Max(0.1f, hoch - tief));
        var (tief2, _) = Sohle(figur);
        figur.transform.position += Vector3.up * (halter.position.y - tief2);
        Debug.Log("Spiel: Figur " + halter.name + " aus " + Path.GetFileName(pfad) + " Skalierung " + figur.transform.localScale.x.ToString("F3") + " Avatar " + (animator.avatar != null && animator.avatar.isHuman));
        return animator;
    }

    static NpcFigur FigurModell(string name, Color farbe, string pfad, float hoehe, RuntimeAnimatorController steuerung, Transform eltern, Vector3 ort, Vector3 blickZu)
    {
        var d = blickZu - ort;
        d.y = 0f;
        var halter = Punkt(name, ort + Vector3.up * 0.05f, d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d) : Quaternion.identity, eltern);
        halter.gameObject.layer = 2;
        var animator = ModellEinsetzen(halter, pfad, hoehe, steuerung);
        animator.gameObject.AddComponent<FussEreignis>();
        var koerper = halter.gameObject.AddComponent<CharacterController>();
        koerper.center = new Vector3(0f, 0.92f, 0f);
        koerper.height = 1.8f;
        koerper.radius = 0.28f;
        koerper.stepOffset = 0.45f;
        var n = halter.gameObject.AddComponent<NpcFigur>();
        n.rufname = name;
        n.namensFarbe = farbe;
        n.animator = animator;
        return n;
    }

    static void KaiAustauschen(Freund freund, RuntimeAnimatorController steuerung)
    {
        var alt = freund.transform.Find("Figur");
        if (alt != null) Object.DestroyImmediate(alt.gameObject);
        var animator = ModellEinsetzen(freund.transform, TerroristPfad, 1.98f, steuerung);
        freund.animator = animator;
        var kai = freund.GetComponent<NpcFigur>();
        if (kai != null) kai.animator = animator;
    }

    static NpcFigur Schmied(Transform eltern, Vector3 ort, Vector3 blickZu)
    {
        var d = blickZu - ort;
        d.y = 0f;
        var halter = Punkt("Schmied", ort, d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d) : Quaternion.identity, eltern);
        halter.gameObject.layer = 2;
        var modell = VorlageSetzen(SchmiedPfad, halter, "Modell");
        foreach (var r in modell.GetComponentsInChildren<Renderer>(true).Where(r => r.name == "Plane001").ToArray()) Object.DestroyImmediate(r.gameObject);
        modell.transform.localScale = Vector3.one * 1.25f;
        var b = Sicht(modell);
        modell.transform.position += new Vector3(ort.x - b.center.x, ort.y - b.min.y, ort.z - b.center.z);
        b = Sicht(modell);
        var kasten = halter.gameObject.AddComponent<BoxCollider>();
        kasten.center = halter.InverseTransformPoint(b.center);
        kasten.size = new Vector3(b.size.x * 0.8f, b.size.y, b.size.z * 0.8f);
        var n = halter.gameObject.AddComponent<NpcFigur>();
        n.rufname = SchmiedNameAnzeige;
        n.namensFarbe = new Color(1f, 0.75f, 0.45f);
        n.drehen = false;
        n.kopfHoehe = Mathf.Max(1.2f, b.max.y - ort.y - 0.25f);
        Licht(halter, halter.InverseTransformPoint(new Vector3(b.center.x, ort.y + 0.8f, b.center.z)), new Color(1f, 0.5f, 0.15f), 5f, 8f);
        Debug.Log("Spiel: Schmied " + b.size.ToString("F2") + " bei " + ort.ToString("F1"));
        return n;
    }

    const string SchmiedNameAnzeige = "Meister Orm";

    static GameObject Repo(Transform eltern, Vector3 ort, Vector3 blickZu)
    {
        var d = blickZu - ort;
        d.y = 0f;
        var halter = Punkt("REPO", ort, d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d) : Quaternion.identity, eltern);
        halter.gameObject.layer = 2;
        var modell = VorlageSetzen(RepoPfad, halter, "Modell");
        var b = Sicht(modell);
        modell.transform.localScale = Vector3.one * (0.85f / b.size.y);
        b = Sicht(modell);
        modell.transform.position += new Vector3(ort.x - b.center.x, ort.y - b.min.y, ort.z - b.center.z);
        b = Sicht(modell);
        var animator = modell.GetComponentInChildren<Animator>(true);
        var clip = AssetDatabase.LoadAllAssetsAtPath(RepoPfad).OfType<AnimationClip>().FirstOrDefault();
        if (animator != null && clip != null)
        {
            string pfad = "Assets/Spiel/Figuren/Repo/Repo.controller";
            if (!AssetDatabase.IsValidFolder("Assets/Spiel/Figuren/Repo")) AssetDatabase.CreateFolder("Assets/Spiel/Figuren", "Repo");
            AssetDatabase.DeleteAsset(pfad);
            var c = AnimatorController.CreateAnimatorControllerAtPath(pfad);
            var zustand = c.layers[0].stateMachine.AddState("Leerlauf");
            zustand.motion = clip;
            c.layers[0].stateMachine.defaultState = zustand;
            animator.runtimeAnimatorController = c;
            animator.applyRootMotion = false;
            animator.enabled = true;
        }
        var kasten = halter.gameObject.AddComponent<BoxCollider>();
        kasten.center = halter.InverseTransformPoint(b.center);
        kasten.size = new Vector3(b.size.x * 0.7f, b.size.y, b.size.z * 0.7f);
        Debug.Log("Spiel: REPO " + b.size.ToString("F2") + " Animator " + (animator != null) + " Clip " + (clip != null ? clip.name : "keiner"));
        return halter.gameObject;
    }

    static GegenstandAufheben SchluesselPlatzieren(string id, Vector3 ort, string meldung)
    {
        var wurzelKnoten = Punkt(id + "_Welt", ort + Vector3.up * 0.5f, Quaternion.identity);
        var modell = VorlageSetzen(SchluesselPfad, wurzelKnoten, "Schluessel");
        var b = Sicht(modell);
        float lang = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        modell.transform.localScale = Vector3.one * (0.32f / lang);
        b = Sicht(modell);
        modell.transform.position += wurzelKnoten.position - b.center;
        modell.AddComponent<SchluesselSchweben>();
        var l = new GameObject("Schein").AddComponent<Light>();
        l.transform.SetParent(modell.transform, false);
        l.transform.localPosition = Vector3.zero;
        l.type = LightType.Point;
        l.color = new Color(1f, 0.85f, 0.5f);
        l.intensity = 3f;
        l.range = 6f;
        l.shadows = LightShadows.None;
        var zone = new GameObject("Zone");
        zone.transform.SetParent(wurzelKnoten, false);
        zone.transform.localPosition = Vector3.zero;
        var k = zone.AddComponent<SphereCollider>();
        k.isTrigger = true;
        k.radius = 1.6f;
        var gs = zone.AddComponent<GegenstandAufheben>();
        gs.objekt = modell;
        gs.gegenstandName = id;
        gs.hinweis = "[E] Schlüssel nehmen";
        gs.meldung = meldung;
        Debug.Log("Spiel: " + id + " liegt bei " + wurzelKnoten.position.ToString("F1"));
        return gs;
    }

    static Vector3 MetroSchluesselOrt()
    {
        var station = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == "Station_Alt");
        if (station == null) throw new Exception("Alte Metrostation nicht gefunden.");
        var rs = station.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        Vector3? beste = null;
        float bestWert = float.MaxValue;
        var ziel = station.TransformPoint(new Vector3(0f, 0f, 3f));
        for (float x = -9f; x <= 9f; x += 1f)
            for (float z = -22f; z <= 22f; z += 1f)
            {
                var p = station.TransformPoint(new Vector3(x, 0f, z));
                p.y = station.position.y + 8f;
                if (!Physics.Raycast(p, Vector3.down, out var h, 14f, Boden, QueryTriggerInteraction.Ignore)) continue;
                if (h.normal.y < 0.95f) continue;
                if (h.point.y < station.position.y - 1f || h.point.y > station.position.y + 3.5f) continue;
                var fuss = h.point + Vector3.up * 0.4f;
                if (Physics.CheckCapsule(fuss, fuss + Vector3.up * 1.3f, 0.4f, Boden, QueryTriggerInteraction.Ignore)) continue;
                float wert = Vector2.Distance(new Vector2(h.point.x, h.point.z), new Vector2(ziel.x, ziel.z));
                if (wert < bestWert)
                {
                    bestWert = wert;
                    beste = h.point;
                }
            }
        if (!beste.HasValue) throw new Exception("Kein Platz fuer den Torschluessel in der Metro, Station bei " + station.position + " Grenzen " + b.size);
        return beste.Value;
    }

    static Vector3 DomSchluesselOrt()
    {
        var dom = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(x => x.name == "fab_genbaku_dome").OrderBy(x => Vector2.Distance(new Vector2(x.position.x, x.position.z), new Vector2(-170f, -220f))).FirstOrDefault();
        if (dom == null) throw new Exception("Kuppelruine nicht gefunden.");
        var rs = dom.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        var zumZentrum = new Vector3(-165f - b.center.x, 0f, -1261f - b.center.z).normalized;
        float rand = Mathf.Max(b.extents.x, b.extents.z) + 4f;
        for (float w = 0f; w < 360f; w += 20f)
            for (float extra = 0f; extra < 14f; extra += 3f)
            {
                var richtung = Quaternion.Euler(0f, w, 0f) * zumZentrum;
                var p = b.center + richtung * (rand + extra);
                if (!Physics.Raycast(new Vector3(p.x, b.max.y + 20f, p.z), Vector3.down, out var h, b.size.y + 60f, Boden, QueryTriggerInteraction.Ignore)) continue;
                if (h.normal.y < 0.9f || Mathf.Abs(h.point.y - b.min.y) > 2.5f) continue;
                var fuss = h.point + Vector3.up * 0.4f;
                if (Physics.CheckCapsule(fuss, fuss + Vector3.up * 1.3f, 0.4f, Boden, QueryTriggerInteraction.Ignore)) continue;
                Debug.Log("Spiel: Kuppelruine " + dom.name + " bei " + b.center.ToString("F1") + " Grenzen " + b.size.ToString("F1"));
                return h.point;
            }
        throw new Exception("Kein Platz neben der Kuppelruine " + dom.name + " bei " + b.center);
    }

    static void Schluessel(Geschichte g)
    {
        SchluesselPlatzieren(Geschichte.TorSchluessel, MetroSchluesselOrt(), "Du nimmst den verrosteten Schlüssel an dich. Er soll die Tore der Stadt öffnen.");
        SchluesselPlatzieren(Geschichte.ComputerSchluessel, DomSchluesselOrt(), "Du nimmst den zweiten Computerschlüssel an dich.");
        var tore = Object.FindObjectsByType<StadtTor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var szenen = new HashSet<Scene>();
        foreach (var t in tore)
        {
            t.benoetigterSchluessel = Geschichte.TorSchluessel;
            t.verschlossenMeldung = "Das Tor ist verschlossen. Du brauchst den Torschlüssel.";
            t.offenMeldung = "Der Torschlüssel dreht sich. Das Tor öffnet sich.";
            EditorUtility.SetDirty(t);
            if (t.gameObject.scene != szene) szenen.Add(t.gameObject.scene);
        }
        foreach (var s in szenen)
        {
            EditorSceneManager.MarkSceneDirty(s);
            EditorSceneManager.SaveScene(s);
        }
        Debug.Log("Spiel: " + tore.Length + " Stadttore verlangen jetzt den Torschlüssel.");
    }

    static void Feuerstelle(Transform eltern, Vector3 ort)
    {
        var t = Punkt("Feuertonne", ort, Quaternion.identity, eltern);
        Block(t, "Tonne", new Vector3(0f, 0.45f, 0f), new Vector3(0.6f, 0.45f, 0.6f), Stoff("Rost", new Color(0.28f, 0.15f, 0.08f), 0.3f), true, PrimitiveType.Cylinder);
        Block(t, "Glut", new Vector3(0f, 0.93f, 0f), new Vector3(0.46f, 0.04f, 0.46f), Stoff("Glut", new Color(1f, 0.45f, 0.1f), 0f, new Color(3f, 1.1f, 0.2f)), false, PrimitiveType.Cylinder);
        Licht(t, new Vector3(0f, 1.5f, 0f), new Color(1f, 0.55f, 0.2f), 4f, 9f);
    }

    static void Kisten(Transform eltern, Vector3 ort, float drehung)
    {
        var t = Punkt("Kisten", ort, Quaternion.Euler(0f, drehung, 0f), eltern);
        var holz = Stoff("Holzkiste", new Color(0.35f, 0.25f, 0.14f));
        Block(t, "A", new Vector3(0f, 0.4f, 0f), new Vector3(0.8f, 0.8f, 0.8f), holz);
        Block(t, "B", new Vector3(0.9f, 0.3f, 0.1f), new Vector3(0.6f, 0.6f, 0.6f), holz);
        Block(t, "C", new Vector3(0.15f, 1.05f, 0f), new Vector3(0.5f, 0.5f, 0.5f), holz);
    }

    static void MetroEingang(Vector3 ort, Vector3 blickZu)
    {
        var d = blickZu - ort;
        d.y = 0f;
        var t = Punkt("Metro_Eingang", ort, Quaternion.LookRotation(d));
        var beton = Stoff("Beton", new Color(0.36f, 0.35f, 0.33f));
        var schwarz = Stoff("Schacht", new Color(0.015f, 0.015f, 0.02f), 0f, null, "Universal Render Pipeline/Unlit");
        var metall = Stoff("Stahl", new Color(0.2f, 0.21f, 0.23f), 0.45f);
        var blau = Stoff("Metroblau", new Color(0.05f, 0.2f, 0.75f), 0.3f, new Color(0.02f, 0.18f, 0.9f));
        var weiss = Stoff("Metroweiss", Color.white, 0.2f, new Color(1.2f, 1.2f, 1.2f));
        Block(t, "Schacht", new Vector3(0f, 0.02f, -0.1f), new Vector3(2f, 0.03f, 2.4f), schwarz, false);
        for (int i = 0; i < 4; i++)
            Block(t, "Stufe" + i, new Vector3(0f, 0.04f, 0.9f - i * 0.38f), new Vector3(1.9f - i * 0.05f, 0.02f, 0.16f - i * 0.02f), beton, false);
        Block(t, "Wand_Hinten", new Vector3(0f, 0.65f, -1.45f), new Vector3(2.5f, 1.3f, 0.25f), beton);
        Block(t, "Wand_Links", new Vector3(-1.15f, 0.55f, -0.1f), new Vector3(0.25f, 1.1f, 2.5f), beton);
        Block(t, "Wand_Rechts", new Vector3(1.15f, 0.55f, -0.1f), new Vector3(0.25f, 1.1f, 2.5f), beton);
        foreach (float x in new[] { -1.15f, 1.15f })
        {
            Block(t, "Pfosten_Vorn", new Vector3(x, 1.45f, 1.1f), new Vector3(0.14f, 2.9f, 0.14f), metall);
            Block(t, "Pfosten_Hinten", new Vector3(x, 1.45f, -1.4f), new Vector3(0.14f, 2.9f, 0.14f), metall);
        }
        Block(t, "Dach", new Vector3(0f, 2.95f, -0.15f), new Vector3(2.8f, 0.12f, 3f), metall);
        Block(t, "Schild", new Vector3(0f, 3.5f, 1.25f), new Vector3(1f, 1f, 0.12f), blau, false);
        foreach (float x in new[] { -0.3f, 0.3f })
            Block(t, "M_Seite", new Vector3(x, 3.5f, 1.33f), new Vector3(0.13f, 0.66f, 0.04f), weiss, false);
        foreach (float s in new[] { -1f, 1f })
            Block(t, "M_Schraege", new Vector3(s * 0.135f, 3.62f, 1.33f), new Vector3(0.12f, 0.46f, 0.04f), weiss, false).transform.localRotation = Quaternion.Euler(0f, 0f, s * 38f);
        Licht(t, new Vector3(0f, 2.6f, 0.8f), new Color(0.5f, 0.7f, 1f), 2f, 7f);

        var station = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == "Station_Alt");
        if (station == null) throw new Exception("Alte Metrostation nicht gefunden.");
        var unten = new Vector3(528.5f, -6.4f, -322.9f) + new Vector3(0.42f, 0f, -0.91f) * 5f;
        if (Physics.Raycast(unten + Vector3.up * 2f, Vector3.down, out var h, 6f, Boden, QueryTriggerInteraction.Ignore)) unten.y = h.point.y;
        var ankunft = Punkt("Metro_Unten", unten + Vector3.up * 0.1f, Quaternion.LookRotation(new Vector3(0.42f, 0f, -0.91f)));
        var oben = Punkt("Metro_Oben", ort + t.forward * 2.6f + Vector3.up * 0.1f, Quaternion.LookRotation(t.forward));
        Durchgang("Metro_Hinein", ort + t.forward * 1f + Vector3.up, ankunft, "[E] Zur alten Metrostation hinuntergehen", "Metro – Alte Station");
        Durchgang("Metro_Hinaus", unten - new Vector3(0.42f, 0f, -0.91f) * 1.8f + Vector3.up, oben, "[E] Hoch zum Eingang bei deinem Haus", "Slum");
    }

    static void Durchgang(string name, Vector3 ort, Transform ziel, string hinweis, string ortsName)
    {
        var t = Punkt(name, ort, Quaternion.identity);
        t.gameObject.layer = 2;
        var k = t.gameObject.AddComponent<SphereCollider>();
        k.isTrigger = true;
        k.radius = 1.4f;
        var tuer = t.gameObject.AddComponent<global::Tuer>();
        tuer.ziel = ziel;
        tuer.hinweis = hinweis;
        tuer.ortsName = ortsName;
    }

    static void Rundgang(Geschichte g, RuntimeAnimatorController steuerung, List<Bewohner> bewohner, List<string> vergeben)
    {
        var metro = Frei(new Vector3(-205f, 0f, -205f), 45f, new Vector3(2.2f, 1.6f, 2.2f), "Metroeingang");
        MetroEingang(metro, startPunkt);
        Physics.SyncTransforms();
        NavNetz();

        var metroVorn = metro + (startPunkt - metro).normalized * 3.4f;

        var ladenZone = Object.FindObjectsByType<global::Tuer>(FindObjectsSortMode.None).First(t => t.transform.parent != null && t.transform.parent.name == "Laden" && t.transform.position.y < 100f);
        var ladenAus = ladenZone.transform.position - ladenZone.transform.parent.position;
        ladenAus.y = 0f;
        var ladenVorn = ladenZone.transform.position + ladenAus.normalized * 2.5f;
        ladenVorn.y = Grund(ladenVorn);

        var wache = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "Stylized Police Station Building" && t.GetComponentInChildren<Renderer>() != null)
            .OrderBy(t => Vector3.Distance(t.position, startPunkt))
            .First();
        var netze = wache.GetComponentsInChildren<Renderer>();
        var umriss = netze[0].bounds;
        foreach (var r in netze) umriss.Encapsulate(r.bounds);
        var rand = umriss.ClosestPoint(new Vector3(ladenVorn.x, umriss.center.y, ladenVorn.z));
        rand.y = 0f;
        var wacheVorn = rand + new Vector3(ladenVorn.x - rand.x, 0f, ladenVorn.z - rand.z).normalized * 5f;

        var tor = new Vector3(-165f, 0f, -336.3f);
        var torVorn = new Vector3(-165f, 0f, -327f);
        torVorn.y = Grund(torVorn);
        g.treffpunkt = Punkt("Treffpunkt", torVorn, Quaternion.identity);
        belegt.Add(torVorn);

        var versteck = Frei(new Vector3(-222f, 0f, -312f), 70f, new Vector3(3.5f, 1.4f, 3.5f), "Versteck der Rebellen");

        var weg = new List<Vector3>();
        var stationen = new List<int>();
        var von = startPunkt;
        Abschnitt(weg, ref von, metroVorn, "Metro");
        stationen.Add(weg.Count - 1);
        Abschnitt(weg, ref von, ladenVorn, "Laden");
        stationen.Add(weg.Count - 1);
        Abschnitt(weg, ref von, wacheVorn, "Polizeistation");
        stationen.Add(weg.Count - 1);
        Abschnitt(weg, ref von, torVorn, "Südtor");
        stationen.Add(weg.Count - 1);
        var zuVersteck = von - versteck;
        zuVersteck.y = 0f;
        zuVersteck.Normalize();
        Abschnitt(weg, ref von, versteck + zuVersteck * 1.7f, "Versteck");
        var ankunft = weg.Count > 3 ? weg[weg.Count - 4] : startPunkt;
        var f = ankunft - versteck;
        f.y = 0f;
        f.Normalize();
        weg[weg.Count - 1] = versteck + f * 1.5f;

        g.weg = weg.ToArray();
        g.stationen = stationen.ToArray();
        g.stationTexte = new[]
        {
            "Hier ist die Metro. Unten liegt die alte Station, von da kommst du unter den Slums durch.",
            "Und das hier ist mein Laden. Komm ruhig rein und sieh dich um, wenn du etwas brauchst.",
            "Die Polizeistation. Da haben die Maschinen das Sagen, also leg dich besser nicht mit ihnen an.",
            "Das Südtor. Dahinter liegt die alte Stadt. Ohne den richtigen Schlüssel kommt da keiner rein."
        };
        g.stationBlicke = new[] { metro, ladenZone.transform.position, umriss.center, tor };
        g.zielMetro = Ziel("Metro", metro, new Color(0.35f, 0.65f, 1f), false);
        g.zielTreffpunkt = Ziel("Treffpunkt", torVorn, new Color(1f, 0.22f, 0.18f), true);

        var gruppe = Punkt("Rebellen_Versteck", versteck, Quaternion.LookRotation(f));
        var quer = Vector3.Cross(Vector3.up, f);
        var schauen = versteck + f * 2f;
        g.mira = Figur("Mira", new Color(1f, 0.75f, 0.45f), bewohner, vergeben, new[] { "hmn_01f", "haircut_e" }, steuerung, gruppe, versteck - f * 0.6f - quer * 0.95f, schauen);
        g.tarek = Figur("Tarek", new Color(1f, 0.75f, 0.45f), bewohner, vergeben, new[] { "helmet" }, steuerung, gruppe, versteck - f * 0.6f + quer * 0.95f, schauen);
        Figur("", Color.white, bewohner, vergeben, new[] { "hmn_01m", "tshirt" }, steuerung, gruppe, versteck - f * 0.2f - quer * 2.5f, versteck);
        Figur("", Color.white, bewohner, vergeben, new[] { "hmn_01f" }, steuerung, gruppe, versteck - f * 0.2f + quer * 2.5f, versteck);
        Feuerstelle(gruppe, versteck - f * 2.1f);
        Kisten(gruppe, versteck - f * 2.6f - quer * 2.2f, 20f);
        g.rebellenGruppe = gruppe.gameObject;
    }

    static void Truhe(Geschichte g, PlayerFaehigkeiten faehigkeiten)
    {
        var truhe = Wurzel("Chest");
        if (truhe == null) throw new Exception("Truhe nicht gefunden.");
        var alterOrt = truhe.transform.position;
        truhe.transform.position = Vector3.down * 200f;
        Physics.SyncTransforms();
        var ort = Lagerhalle(out var nachHinten);
        truhe.transform.SetPositionAndRotation(ort, Quaternion.LookRotation(nachHinten) * Quaternion.Euler(0f, 90f, 0f));
        var haut = truhe.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault();
        if (haut != null)
        {
            var form = new Mesh();
            haut.BakeMesh(form, true);
            float tief = form.vertices.Min(v => (haut.transform.position + haut.transform.rotation * v).y);
            Object.DestroyImmediate(form);
            truhe.transform.position += Vector3.up * (ort.y - tief);
            Debug.Log("Spiel: Truhe lag " + (ort.y - tief).ToString("F3") + " über dem Ursprung, Boden " + ort.y.ToString("F3"));
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(truhe.transform);
        Debug.Log("Spiel: Truhe von " + alterOrt.ToString("F1") + " nach " + truhe.transform.position.ToString("F1"));

        foreach (var c in truhe.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (c == null || c.GetType().Name != "ChestOpen") continue;
            c.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
        Transform inhalt = null;
        foreach (var t in truhe.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Truhe_Inhalt") inhalt = t;
        }
        if (inhalt != null)
        {
            inhalt.gameObject.SetActive(true);
            foreach (Transform kind in inhalt) kind.gameObject.SetActive(true);
            var rest = inhalt.Find("Kisten_Schwert");
            if (rest != null) Object.DestroyImmediate(rest.gameObject);
            var modell = faehigkeiten.schwert.Find("Modell");
            var mesh = truhe.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault();
            if (modell != null && mesh != null)
            {
                var halter = new GameObject("Kisten_Schwert").transform;
                halter.SetParent(inhalt, false);
                var kopie = Object.Instantiate(modell.gameObject, halter, true);
                var kasten = mesh.bounds;
                var laengs = kasten.size.x > kasten.size.z ? Vector3.right : Vector3.forward;
                var netze = kopie.GetComponentsInChildren<Renderer>();
                var b = netze[0].bounds;
                foreach (var r in netze) b.Encapsulate(r.bounds);
                var achse = faehigkeiten.schwert.up;
                kopie.transform.RotateAround(b.center, Vector3.Cross(achse, laengs).normalized, Vector3.Angle(achse, laengs));
                b = netze[0].bounds;
                foreach (var r in netze) b.Encapsulate(r.bounds);
                float mal = Mathf.Max(kasten.size.x, kasten.size.z) * 0.8f / Mathf.Max(b.size.x, b.size.z);
                kopie.transform.localScale *= mal;
                b = netze[0].bounds;
                foreach (var r in netze) b.Encapsulate(r.bounds);
                kopie.transform.position += new Vector3(kasten.center.x, kasten.min.y + kasten.size.y * 0.55f, kasten.center.z) - b.center;
                kopie.SetActive(true);
                var schluessel = inhalt.Find("Paket_Schluessel_A");
                var teile = schluessel != null ? schluessel.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                if (teile.Length > 0)
                {
                    schluessel.gameObject.SetActive(true);
                    var k = teile[0].bounds;
                    foreach (var r in teile) k.Encapsulate(r.bounds);
                    Debug.Log("Spiel: Schlüssel in der Kiste " + k.size.ToString("F3") + " bei " + (k.center - kasten.center).ToString("F3") + " Kiste " + kasten.size.ToString("F3"));
                    schluessel.localScale *= 0.16f / Mathf.Max(0.0001f, Mathf.Max(k.size.x, k.size.y, k.size.z));
                    k = teile[0].bounds;
                    foreach (var r in teile) k.Encapsulate(r.bounds);
                    var platz = new Vector3(kasten.center.x, kasten.min.y + kasten.size.y * 0.55f, kasten.center.z) - laengs * (Mathf.Max(kasten.size.x, kasten.size.z) * 0.25f) + Vector3.Cross(Vector3.up, laengs) * 0.1f;
                    schluessel.position += platz - k.center;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(schluessel);
                }
            }
        }
        foreach (var t in truhe.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.EndsWith("_Zone")) continue;
            t.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
        }
        var altesLicht = truhe.transform.Find("Licht");
        if (altesLicht != null) Object.DestroyImmediate(altesLicht.gameObject);
        Licht(truhe.transform, new Vector3(0f, 1.1f, 0f), new Color(1f, 0.75f, 0.45f), 3f, 4.5f);
        g.truhe = truhe;
        g.truheAnimator = truhe.GetComponent<Animator>();
        g.truheInhalt = inhalt != null ? inhalt.gameObject : null;
        g.truheZone = Zone("Story_Truhe", ort + Vector3.up * 0.8f, 2f, "Kiste öffnen");
        g.zielKreuz = Ziel("Rotes X", ort, new Color(1f, 0.22f, 0.18f), true);
    }

    static Vector3 Lagerhalle(out Vector3 nachHinten)
    {
        const string pfad = "Assets/Leicht/abandoned_warehouse.gltf";
        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(pfad);
        if (vorlage == null) throw new Exception("Modell fehlt: " + pfad);
        var halle = Punkt("Lagerhalle", Vector3.zero, Quaternion.identity);
        var modell = Object.Instantiate(vorlage, halle, false);
        modell.name = "Modell";

        Bounds Kasten(string anfang)
        {
            var alle = modell.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith(anfang)).ToArray();
            if (alle.Length == 0) throw new Exception("Teil der Halle fehlt: " + anfang);
            var b = alle[0].bounds;
            foreach (var r in alle) b.Encapsulate(r.bounds);
            return b;
        }

        var waende = Kasten("Walls");
        var boden = Kasten("Floor");
        var tafel = Kasten("Billboard");
        var wagen = Kasten("Stroller");
        int lang = boden.size.x > boden.size.z ? 0 : 2;
        int kurz = 2 - lang;
        float mal = 29f / boden.size[lang];
        float einheit = boden.size[lang] / 2875f;
        var entlang = Vector3.zero;
        entlang[lang] = Mathf.Sign(tafel.center[lang] - waende.center[lang]);
        var vorn = Vector3.zero;
        vorn[kurz] = -Mathf.Sign(wagen.center[kurz] - waende.center[kurz]);

        foreach (var t in modell.GetComponentsInChildren<Transform>(true).ToArray())
            if (t != null && (t.name.StartsWith("Background") || t.name.StartsWith("GodRays") || t.name.StartsWith("Stroller")))
                Object.DestroyImmediate(t.gameObject);
        foreach (var c in modell.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        var tuerMitte = waende.center + entlang * (602f * einheit);
        var wandTeil = modell.GetComponentsInChildren<MeshFilter>(true).First(f => f.name.StartsWith("Walls"));
        Tueroeffnung(wandTeil, lang, kurz, tuerMitte[lang], 165f * einheit, waende.min.y + 330f * einheit, waende.center[kurz] + vorn[kurz] * (waende.extents[kurz] - 90f * einheit), vorn[kurz]);

        halle.localScale = Vector3.one * mal;
        var mitte = new Vector3(-120f, 0f, -255f);
        Vector3 ort = default;
        float drehung = 0f;
        bool gefunden = false;
        foreach (float grad in new[] { 0f, 90f })
        {
            var mass = Quaternion.Euler(0f, grad, 0f) * (boden.size * mal);
            var halb = new Vector3(Mathf.Abs(mass.x) / 2f + 0.5f, 3f, Mathf.Abs(mass.z) / 2f + 1.5f);
            try { ort = Frei(mitte, 150f, halb, "Lagerhalle"); }
            catch (Exception) { continue; }
            var seite = Quaternion.Euler(0f, grad, 0f) * vorn;
            drehung = Vector3.Dot(seite, startPunkt - ort) >= 0f ? grad : grad + 180f;
            gefunden = true;
            break;
        }
        if (!gefunden) throw new Exception("Kein Platz für die Lagerhalle.");
        var dreh = Quaternion.Euler(0f, drehung, 0f);
        var bodenMitte = new Vector3(boden.center.x, waende.min.y + 5f * einheit, boden.center.z) * mal;
        halle.SetPositionAndRotation(ort + Vector3.up * 0.03f - dreh * bodenMitte, dreh);

        foreach (var f in modell.GetComponentsInChildren<MeshFilter>(true))
            if (f.name.StartsWith("Walls") || f.name.StartsWith("Floor") || f.name.StartsWith("Roof") || f.name.StartsWith("Concrete"))
                f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;

        Vector3 Welt(Vector3 lokal) => halle.TransformPoint(lokal);
        var truhenOrt = waende.center + entlang * (300f * einheit) - vorn * (130f * einheit);
        truhenOrt.y = waende.min.y + 5f * einheit;
        var platz = Welt(truhenOrt);
        Physics.SyncTransforms();
        if (Physics.Raycast(platz + Vector3.up * 2.5f, Vector3.down, out var h, 5f, Boden, QueryTriggerInteraction.Ignore)) platz.y = h.point.y;
        nachHinten = -(dreh * vorn);

        foreach (float stelle in new[] { -600f, 600f })
        {
            var p = Welt(waende.center + entlang * (stelle * einheit));
            var lampe = Punkt("Hallenlicht", new Vector3(p.x, platz.y + 4f, p.z), Quaternion.identity, halle.parent);
            Licht(lampe, Vector3.zero, new Color(1f, 0.85f, 0.65f), 6f, 13f);
        }

        var laengs = dreh * entlang;
        foreach (float weg in new[] { -10f, 0f, 10f }) belegt.Add(ort + laengs * weg);

        NavNetz();
        var tuerWelt = Welt(new Vector3(0f, waende.min.y, 0f) + Vector3.Scale(tuerMitte, new Vector3(1f, 0f, 1f)));
        Debug.Log("Spiel: Lagerhalle bei " + ort.ToString("F1") + ", Drehung " + drehung + ", Tür " + tuerWelt.ToString("F1") + ", Kiste " + platz.ToString("F1") + ", Weg zur Kiste " + (Erreichbar(platz + dreh * vorn * 1.4f) ? "frei" : "VERSPERRT"));
        return platz;
    }

    static void Tueroeffnung(MeshFilter wand, int lang, int kurz, float mitte, float halb, float oben, float grenze, float seite)
    {
        var alt = wand.sharedMesh;
        var wurzelRaum = wurzel.Find("Lagerhalle");
        var m = wurzelRaum.worldToLocalMatrix * wand.transform.localToWorldMatrix;
        var orte = alt.vertices;
        var normalen = alt.normals;
        var uv = alt.uv;
        var tangenten = alt.tangents;
        var raum = orte.Select(v => m.MultiplyPoint3x4(v)).ToArray();

        var neueOrte = new List<Vector3>();
        var neueNormalen = new List<Vector3>();
        var neueUv = new List<Vector2>();
        var neueTangenten = new List<Vector4>();
        var netz = new Mesh { name = "Lagerhalle_Waende", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        var gruppen = new List<List<int>>();
        int geschnitten = 0;

        for (int s = 0; s < alt.subMeshCount; s++)
        {
            var ecken = alt.GetTriangles(s);
            var liste = new List<int>();
            for (int i = 0; i < ecken.Length; i += 3)
            {
                var poly = new List<Vector3> { new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1) };
                int a = ecken[i], b = ecken[i + 1], c = ecken[i + 2];
                Vector3 Lage(Vector3 w) => raum[a] * w.x + raum[b] * w.y + raum[c] * w.z;
                var stuecke = new List<List<Vector3>>();
                bool vorne = (raum[a][kurz] - grenze) * seite > 0f && (raum[b][kurz] - grenze) * seite > 0f && (raum[c][kurz] - grenze) * seite > 0f;
                if (!vorne) stuecke.Add(poly);
                else
                {
                    geschnitten++;
                    stuecke.Add(Schnitt(poly, w => (mitte - halb) - Lage(w)[lang]));
                    stuecke.Add(Schnitt(poly, w => Lage(w)[lang] - (mitte + halb)));
                    var innen = Schnitt(Schnitt(poly, w => Lage(w)[lang] - (mitte - halb)), w => (mitte + halb) - Lage(w)[lang]);
                    stuecke.Add(Schnitt(innen, w => Lage(w).y - oben));
                }
                foreach (var stueck in stuecke)
                {
                    if (stueck.Count < 3) continue;
                    int anfang = neueOrte.Count;
                    foreach (var w in stueck)
                    {
                        neueOrte.Add(orte[a] * w.x + orte[b] * w.y + orte[c] * w.z);
                        if (normalen.Length > 0) neueNormalen.Add((normalen[a] * w.x + normalen[b] * w.y + normalen[c] * w.z).normalized);
                        if (uv.Length > 0) neueUv.Add(uv[a] * w.x + uv[b] * w.y + uv[c] * w.z);
                        if (tangenten.Length > 0) neueTangenten.Add(tangenten[a]);
                    }
                    for (int k = 1; k + 1 < stueck.Count; k++) liste.AddRange(new[] { anfang, anfang + k, anfang + k + 1 });
                }
            }
            gruppen.Add(liste);
        }

        netz.SetVertices(neueOrte);
        if (neueNormalen.Count > 0) netz.SetNormals(neueNormalen);
        if (neueUv.Count > 0) netz.SetUVs(0, neueUv);
        if (neueTangenten.Count > 0) netz.SetTangents(neueTangenten);
        netz.subMeshCount = gruppen.Count;
        for (int s = 0; s < gruppen.Count; s++) netz.SetTriangles(gruppen[s], s);
        netz.RecalculateBounds();
        var ziel = Ordner + "/Lagerhalle_Waende.asset";
        AssetDatabase.DeleteAsset(ziel);
        AssetDatabase.CreateAsset(netz, ziel);
        wand.sharedMesh = netz;
        Debug.Log("Spiel: Tür in die Halle geschnitten, " + geschnitten + " Dreiecke an der Vorderwand.");
    }

    static List<Vector3> Schnitt(List<Vector3> poly, Func<Vector3, float> mass)
    {
        var neu = new List<Vector3>();
        for (int i = 0; i < poly.Count; i++)
        {
            var p = poly[i];
            var q = poly[(i + 1) % poly.Count];
            float a = mass(p), b = mass(q);
            if (a >= 0f) neu.Add(p);
            if (a >= 0f != b >= 0f) neu.Add(Vector3.Lerp(p, q, a / (a - b)));
        }
        return neu;
    }

    static void Lager(Geschichte g, RuntimeAnimatorController steuerung, List<Bewohner> bewohner, List<string> vergeben, GameObject spieler)
    {
        var ort = Frei(new Vector3(-390f, 0f, -135f), 90f, new Vector3(6f, 1.4f, 6f), "Lager der Bukanier");
        var f = startPunkt - ort;
        f.y = 0f;
        f.Normalize();
        var quer = Vector3.Cross(Vector3.up, f);
        var gruppe = Punkt("Bukanier_Lager", ort, Quaternion.LookRotation(f));
        g.rurik = FigurModell("Tenzin", new Color(0.55f, 0.8f, 1f), NonnePfad, 1.62f, steuerung, gruppe, ort, ort + f * 5f);
        g.sela = FigurModell("Sela", new Color(0.55f, 0.8f, 1f), FrauPfad, 1.74f, steuerung, gruppe, ort + quer * 2f - f * 0.3f, ort + f * 5f);
        g.schmied = Schmied(gruppe, ort - f * 5.2f + quer * 0.6f, ort + f * 5f);
        g.repo = Repo(gruppe, ort + quer * 3.1f + f * 2.4f, ort + f * 5f);
        g.sparring = g.rurik.gameObject.AddComponent<Sparring>();
        g.sparring.stange = StangeInDerHand(g.rurik.animator);
        g.sparring.stange.SetActive(false);
        g.sparringZone = Zone("Story_Sparring", ort + Vector3.up, 2.4f, "Sparring beginnen");
        g.redeZone = Zone("Story_Schluessel_Reden", ort + Vector3.up, 2.8f, "Mit Tenzin reden");
        Feuerstelle(gruppe, ort - f * 3.2f);
        Kisten(gruppe, ort - f * 3.8f + quer * 2.4f, -30f);
        Kisten(gruppe, ort - f * 2.8f - quer * 4f, 65f);
        g.bukanierGruppe = gruppe.gameObject;
        g.zielGefuehl = Ziel("Dein Gefühl", ort, new Color(0.55f, 0.8f, 1f), false);

        var staender = Object.FindFirstObjectByType<RuestungsStaender>(FindObjectsInactive.Include);
        if (staender == null) throw new Exception("Rüstungsständer nicht gefunden.");
        var platz = ort - quer * 3.2f - f * 0.5f;
        platz.y = Grund(platz, ort.y) + 0.5f;
        staender.transform.position = platz;
        PrefabUtility.RecordPrefabInstancePropertyModifications(staender.transform);
        g.staender = staender;

        g.motorrad = MotorradBauen(spieler, ort + quer * 4.4f + f * 0.8f, Quaternion.LookRotation(f));
    }

    static Motorrad MotorradBauen(GameObject spieler, Vector3 ort, Quaternion dreh)
    {
        ort.y = Grund(ort, ort.y) + 0.08f;
        var t = Punkt("Motorrad", Vector3.zero, Quaternion.identity);
        t.gameObject.layer = 2;
        var marke = t.gameObject.AddComponent<KartenZiel>();
        marke.titel = "Motorrad";
        marke.farbe = new Color(1f, 0.62f, 0.12f);
        var karosse = Punkt("Karosse", Vector3.zero, Quaternion.identity, t);
        karosse.gameObject.layer = 2;
        var modell = Modell(Ordner + "/motorrad_leicht.glb", karosse).transform;
        foreach (var x in modell.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = 0;

        var punkte = new List<Vector3>();
        foreach (var f in modell.GetComponentsInChildren<MeshFilter>(true))
        {
            var m = karosse.worldToLocalMatrix * f.transform.localToWorldMatrix;
            punkte.AddRange(f.sharedMesh.vertices.Select(v => m.MultiplyPoint3x4(v)));
        }
        var b = Lokal(karosse, modell.gameObject);
        bool laengsX = b.size.x > b.size.z;
        float oben = b.max.y - b.size.y * 0.12f;
        float schwerpunkt = punkte.Where(p => p.y > oben).Average(p => laengsX ? p.x - b.center.x : p.z - b.center.z);
        float winkel = laengsX ? (schwerpunkt > 0f ? -90f : 90f) : (schwerpunkt > 0f ? 0f : 180f);
        var um = Quaternion.Euler(0f, winkel, 0f);
        modell.localRotation = um * modell.localRotation;
        modell.localPosition = um * modell.localPosition;
        b = Lokal(karosse, modell.gameObject);
        float mal = 2.05f / b.size.z;
        modell.localScale *= mal;
        modell.localPosition *= mal;
        b = Lokal(karosse, modell.gameObject);
        modell.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);

        punkte.Clear();
        foreach (var f in modell.GetComponentsInChildren<MeshFilter>(true))
        {
            var m = karosse.worldToLocalMatrix * f.transform.localToWorldMatrix;
            punkte.AddRange(f.sharedMesh.vertices.Select(v => m.MultiplyPoint3x4(v)));
        }
        var rad = punkte.Where(p => p.z < -0.6f && p.y < 0.45f).ToList();
        var scheiben = rad.GroupBy(p => Mathf.FloorToInt(p.y / 0.05f))
            .Select(s => new Vector2(s.Average(p => p.y), (s.Min(p => p.x) + s.Max(p => p.x)) / 2f)).ToList();
        float hoch = scheiben.Average(s => s.x), seit = scheiben.Average(s => s.y);
        float anstieg = scheiben.Sum(s => (s.x - hoch) * (s.y - seit)) / Mathf.Max(0.0001f, scheiben.Sum(s => (s.x - hoch) * (s.x - hoch)));
        float kippe = Mathf.Clamp(Mathf.Atan(anstieg) * Mathf.Rad2Deg, -20f, 20f);
        var gerade = Quaternion.Euler(0f, 0f, kippe);
        var schief = rad.Select(p => gerade * p).ToList();
        var ruecken = new Vector3(-(schief.Min(p => p.x) + schief.Max(p => p.x)) / 2f, -schief.Min(p => p.y), 0f);
        modell.localRotation = gerade * modell.localRotation;
        modell.localPosition = gerade * modell.localPosition + ruecken;
        Vector3 Punktlage(float x, float y, float z) => gerade * new Vector3(x, y, z) + ruecken;

        var netze = modell.GetComponentsInChildren<MeshFilter>(true);
        var zeitweise = netze.Select(f => f.gameObject.AddComponent<MeshCollider>()).ToArray();
        Physics.SyncTransforms();
        float sattel = 0.82f;
        foreach (var c in zeitweise)
            if (c.Raycast(new Ray(new Vector3(0f, 3f, -0.22f), Vector3.down), out var h, 5f)) { sattel = h.point.y; break; }
        foreach (var c in zeitweise) Object.DestroyImmediate(c);

        var koerper = t.gameObject.AddComponent<CharacterController>();
        koerper.center = new Vector3(0f, 0.7f, 0f);
        koerper.height = 1.4f;
        koerper.radius = 0.45f;
        koerper.stepOffset = 0.35f;
        koerper.skinWidth = 0.05f;
        var feld = t.gameObject.AddComponent<SphereCollider>();
        feld.isTrigger = true;
        feld.center = new Vector3(0f, 0.8f, 0f);
        feld.radius = 1.9f;
        var motorrad = t.gameObject.AddComponent<Motorrad>();
        motorrad.karosse = karosse;

        var links = Punktlage(-0.29f, 1.0f, 0.27f);
        var rechts = Punktlage(0.33f, 1.15f, 0.43f);
        var trittLinks = Punktlage(-0.16f, 0.36f, 0.35f);
        var trittRechts = Punktlage(0.4f, 0.455f, 0.35f);
        motorrad.sattel = new Vector3(0f, sattel + 0.11f, -0.22f);
        motorrad.griffLinks = links;
        motorrad.griffRechts = rechts;
        motorrad.fussLinks = trittLinks + Vector3.up * 0.09f;
        motorrad.fussRechts = trittRechts + Vector3.up * 0.09f;
        motorrad.standNeigung = -kippe;
        karosse.localRotation = Quaternion.Euler(0f, 0f, -kippe);
        Debug.Log("Spiel: Motorrad Drehung " + winkel + ", Kippe " + kippe.ToString("F1") + ", Sattel " + sattel.ToString("F2") + ", Griffe " + links.ToString("F2") + " " + rechts.ToString("F2") + ", Tritte " + trittLinks.ToString("F2") + " " + trittRechts.ToString("F2"));
        t.SetPositionAndRotation(ort, dreh);
        return motorrad;
    }

    static Texture2D Lesbar(Texture quelle, int breite, int hoehe, Vector2 mal, Vector2 versatz)
    {
        var rt = RenderTexture.GetTemporary(breite, hoehe, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(quelle, rt, mal, versatz);
        var alt = RenderTexture.active;
        RenderTexture.active = rt;
        var bild = new Texture2D(breite, hoehe, TextureFormat.RGBA32, false);
        bild.ReadPixels(new Rect(0, 0, breite, hoehe), 0, 0);
        bild.Apply();
        RenderTexture.active = alt;
        RenderTexture.ReleaseTemporary(rt);
        return bild;
    }

    static Texture2D Speichern(Texture2D bild, string name, Action<TextureImporter> einstellen = null)
    {
        string pfad = Ordner + "/" + name + ".png";
        File.WriteAllBytes(pfad, bild.EncodeToPNG());
        AssetDatabase.ImportAsset(pfad);
        if (einstellen != null)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(pfad);
            einstellen(imp);
            imp.SaveAndReimport();
        }
        Object.DestroyImmediate(bild);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
    }

    static void Skizze(Geschichte g)
    {
        var daten = Resources.Load<WeltkartenDaten>("Weltkarte");
        if (daten == null || daten.karte == null) throw new Exception("Weltkarte fehlt.");
        var ziel = g.zielKreuz.transform.position;
        var daheim = g.vorDerTuer.parent.position;
        var mitte = (ziel + daheim) * 0.5f;
        float weite = Mathf.Max(260f, Vector3.Distance(ziel, daheim) * 1.8f);
        const int n = 768;
        var mal = Vector2.one * (weite / daten.groesse);
        var versatz = new Vector2((mitte.x - weite / 2f - daten.ursprung.x) / daten.groesse, (mitte.z - weite / 2f - daten.ursprung.y) / daten.groesse);
        var karte = Lesbar(daten.karte, n, n, mal, versatz);
        var roh = karte.GetPixels();
        Object.DestroyImmediate(karte);
        var grau = roh.Select(c => c.grayscale).ToArray();
        var px = new Color[n * n];
        var zufall = new System.Random(7);
        var papier = new Color(0.9f, 0.83f, 0.67f);
        var tinte = new Color(0.24f, 0.17f, 0.11f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x;
                float kante = 0f;
                if (x > 1 && y > 1 && x < n - 2 && y < n - 2)
                    kante = Mathf.Abs(grau[i + 2] - grau[i - 2]) + Mathf.Abs(grau[i + 2 * n] - grau[i - 2 * n]);
                float strich = Mathf.Clamp01((kante - 0.05f) * 4f);
                float schraffur = grau[i] < 0.28f && (x + y) % 9 < 2 ? 0.3f : 0f;
                var farbe = Color.Lerp(papier, tinte, Mathf.Clamp01(strich * 0.8f + schraffur));
                float fleck = Mathf.PerlinNoise(x * 0.012f, y * 0.012f) * 0.14f + (float)zufall.NextDouble() * 0.05f;
                float rand = Mathf.Max(Mathf.Abs(x - n / 2f), Mathf.Abs(y - n / 2f)) / (n / 2f);
                farbe *= 1.04f - fleck - Mathf.Clamp01((rand - 0.82f) * 2.2f);
                farbe.a = 1f;
                px[i] = farbe;
            }

        Action<Vector2, Vector2, float, Color> strichZiehen = (a, b, dicke, c) =>
        {
            int schritte = Mathf.CeilToInt(Vector2.Distance(a, b)) * 2;
            for (int s = 0; s <= schritte; s++)
            {
                var p = Vector2.Lerp(a, b, s / (float)schritte);
                for (int dy = -(int)dicke; dy <= (int)dicke; dy++)
                    for (int dx = -(int)dicke; dx <= (int)dicke; dx++)
                    {
                        int x = (int)p.x + dx, y = (int)p.y + dy;
                        if (dx * dx + dy * dy <= dicke * dicke && x >= 0 && y >= 0 && x < n && y < n) px[y * n + x] = c;
                    }
            }
        };
        Func<Vector3, Vector2> aufBild = p => new Vector2((p.x - mitte.x) / weite + 0.5f, (p.z - mitte.z) / weite + 0.5f) * n;
        var rot = new Color(0.75f, 0.06f, 0.04f);
        var z = aufBild(ziel);
        strichZiehen(z + new Vector2(-30, -28), z + new Vector2(29, 31), 6f, rot);
        strichZiehen(z + new Vector2(-28, 30), z + new Vector2(31, -29), 6f, rot);
        var hs = aufBild(daheim);
        strichZiehen(hs + new Vector2(-16, -12), hs + new Vector2(16, -12), 3f, tinte);
        strichZiehen(hs + new Vector2(-16, -12), hs + new Vector2(-16, 10), 3f, tinte);
        strichZiehen(hs + new Vector2(16, -12), hs + new Vector2(16, 10), 3f, tinte);
        strichZiehen(hs + new Vector2(-21, 8), hs + new Vector2(0, 28), 3f, tinte);
        strichZiehen(hs + new Vector2(21, 8), hs + new Vector2(0, 28), 3f, tinte);

        var bild = new Texture2D(n, n, TextureFormat.RGBA32, false);
        bild.SetPixels(px);
        bild.Apply();
        g.skizze = Speichern(bild, "Skizze", imp =>
        {
            imp.mipmapEnabled = false;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.wrapMode = TextureWrapMode.Clamp;
        });
    }

    static void Verletzung(Geschichte g, Freund freund)
    {
        var normal = new List<Material>();
        var blutig = new List<Material>();
        var alle = freund.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList();
        var zufall = new System.Random(11);
        foreach (var m in alle)
        {
            string feld = new[] { "_BaseMap", "_MainTex", "baseColorTexture", "_BaseColorMap", "_Albedo" }.FirstOrDefault(n => m.HasProperty(n) && m.GetTexture(n) != null);
            if (feld == null) feld = m.GetTexturePropertyNames().FirstOrDefault(n => m.GetTexture(n) != null && (n.ToLower().Contains("albedo") || n.ToLower().Contains("color") || n.ToLower().Contains("diff")));
            if (feld == null) continue;
            var quelle = m.GetTexture(feld);
            int w = Mathf.Min(1024, quelle.width), h = Mathf.Min(1024, quelle.height);
            var bild = Lesbar(quelle, w, h, Vector2.one, Vector2.zero);
            var px = bild.GetPixels();
            var blut = new Color(0.3f, 0.005f, 0.005f);
            for (int k = 0; k < 90; k++)
            {
                float cx = (float)zufall.NextDouble() * w, cy = (float)zufall.NextDouble() * h;
                float radius = w * (0.008f + (float)zufall.NextDouble() * (float)zufall.NextDouble() * 0.07f);
                float tropfen = zufall.NextDouble() < 0.35 ? radius * (2f + (float)zufall.NextDouble() * 5f) : 0f;
                for (int y = Mathf.Max(0, (int)(cy - radius - tropfen)); y < Mathf.Min(h, (int)(cy + radius) + 1); y++)
                    for (int x = Mathf.Max(0, (int)(cx - radius)); x < Mathf.Min(w, (int)(cx + radius) + 1); x++)
                    {
                        float rausch = Mathf.PerlinNoise(x * 0.09f + k, y * 0.09f) * 0.7f + 0.6f;
                        float d = new Vector2(x - cx, y - cy).magnitude / radius;
                        if (y < cy && tropfen > 0f) d = Mathf.Min(d, Mathf.Abs(x - cx) / (radius * 0.25f) + (cy - y) / tropfen * 0.9f);
                        float a = Mathf.Clamp01((rausch - d) * 3f) * 0.92f;
                        if (a <= 0f) continue;
                        int i = y * w + x;
                        float alpha = px[i].a;
                        px[i] = Color.Lerp(px[i], blut, a);
                        px[i].a = alpha;
                    }
            }
            bild.SetPixels(px);
            bild.Apply();
            var textur = Speichern(bild, m.name + "_Blut_Bild", imp => imp.maxTextureSize = 1024);
            string pfad = Ordner + "/" + m.name + "_Blut.mat";
            AssetDatabase.DeleteAsset(pfad);
            var kopie = new Material(m);
            kopie.SetTexture(feld, textur);
            AssetDatabase.CreateAsset(kopie, pfad);
            normal.Add(m);
            blutig.Add(kopie);
        }
        g.kaiNormal = normal.ToArray();
        g.kaiBlutig = blutig.ToArray();
        Debug.Log("Spiel: Blutige Kleidung für " + blutig.Count + " Materialien.");

        var fleck = new Texture2D(256, 256, TextureFormat.RGBA32, false);
        var f = new Color[256 * 256];
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                var v = new Vector2((x - 127.5f) / 127.5f, (y - 127.5f) / 127.5f);
                float rand = 0.62f + Mathf.PerlinNoise(Mathf.Atan2(v.y, v.x) * 2.3f + 9f, 0.5f) * 0.38f + (Mathf.PerlinNoise(x * 0.05f, y * 0.05f) - 0.5f) * 0.18f;
                f[y * 256 + x] = new Color(1f, 1f, 1f, v.magnitude < rand ? 1f : 0f);
            }
        fleck.SetPixels(f);
        fleck.Apply();
        var maske = Speichern(fleck, "Lache_Maske", imp => imp.alphaIsTransparency = true);
        var lache = Stoff("Blutlache", new Color(0.2f, 0.004f, 0.004f), 0.75f);
        lache.SetTexture("_BaseMap", maske);
        lache.SetFloat("_AlphaClip", 1f);
        lache.SetFloat("_Cutoff", 0.5f);
        lache.EnableKeyword("_ALPHATEST_ON");
        lache.renderQueue = 2450;
        g.lache = lache;
        g.stumpf = Stoff("Wunde", new Color(0.28f, 0.01f, 0.01f), 0.55f);

        var blutVorlage = AssetDatabase.LoadAssetAtPath<GameObject>(Ordner + "/Blut/Blut.prefab");
        if (blutVorlage == null) { Debug.LogWarning("Spiel: Blut-Effekt fehlt."); return; }
        var partikel = AssetDatabase.LoadAssetAtPath<Texture2D>(Ordner + "/Blut/BloodParticleFX.png");
        foreach (var r in blutVorlage.GetComponentsInChildren<ParticleSystemRenderer>(true))
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) { Debug.LogWarning("Spiel: Blut-Material fehlt an " + r.name); continue; }
                Debug.Log("Spiel: Blut-Material " + m.name + " Shader " + (m.shader != null ? m.shader.name : "-"));
                if (m.shader != null && m.shader.name != "Hidden/InternalErrorShader" && m.shader.name.StartsWith("Universal")) continue;
                m.shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                m.SetTexture("_BaseMap", partikel);
                m.SetColor("_BaseColor", new Color(0.55f, 0.02f, 0.02f, 1f));
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3000;
                EditorUtility.SetDirty(m);
            }
        g.blut = blutVorlage;
    }
}
#endif
