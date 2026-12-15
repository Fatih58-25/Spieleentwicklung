#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class KampfEinrichten
{
    const string Ual1Pfad = "Assets/#Animation/Universal Animation Library[Standard]/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx";
    const string Ual2Pfad = "Assets/#Animation/Universal Animation Library 2[Standard]/Universal Animation Library 2[Standard]/Unity/UAL2_Standard.fbx";
    const string ControllerPfad = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller";
    const string MaskePfad = "Assets/Animators/Oberkoerper.mask";
    const string Ordner = "Assets/Spiel/Roboter";

    [MenuItem("Spiel/15 Kampf, Animationen und Roboter einrichten")]
    public static void Alles()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var szene = EditorSceneManager.OpenScene("Assets/Scenes/TEST SCENE.unity", OpenSceneMode.Single);
        Ausrichten(Ual1Pfad);
        Ausrichten(Ual2Pfad);
        Spieler();
        EditorSceneManager.SaveScene(szene);
        AssetDatabase.SaveAssets();
        SlumBauen.BewohnerNeu();
        var stadt = EditorSceneManager.OpenScene("Assets/Scenes/Labyrinth.unity", OpenSceneMode.Single);
        RoboterStadt(stadt.GetRootGameObjects().First(g => g.name == "Labyrinth").transform);
        EditorSceneManager.SaveScene(stadt);
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: Kampf eingerichtet.");
    }

    public static bool OhneDrehung(string clip)
    {
        var n = clip.Substring(clip.IndexOf('|') + 1);
        return n.StartsWith("NinjaJump") || n == "Sword_Attack" || n == "Sword_Dash" || n == "Sword_Heavy_Combo" || n.StartsWith("Sword_Regular");
    }

    static void Ausrichten(string pfad)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(pfad);
        var clips = imp.clipAnimations;
        if (clips.Length == 0) clips = imp.defaultClipAnimations;
        if (clips.All(k => !k.keepOriginalOrientation && k.lockRootRotation != OhneDrehung(k.name))) return;
        foreach (var k in clips)
        {
            k.lockRootRotation = !OhneDrehung(k.name);
            k.keepOriginalOrientation = false;
        }
        imp.clipAnimations = clips;
        imp.SaveAndReimport();
    }

    public static AnimationClip Ual1(string name) => Aus(Ual1Pfad, name);
    public static AnimationClip Ual2(string name) => Aus(Ual2Pfad, name);

    static AnimationClip Aus(string pfad, string name)
    {
        var clip = AssetDatabase.LoadAllAssetsAtPath(pfad).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__") && (c.name == name || c.name.EndsWith("|" + name)));
        if (clip == null) throw new System.Exception("Clip fehlt: " + name + " in " + pfad);
        return clip;
    }

    static Dictionary<string, string> dateien;

    static string Suche(string name)
    {
        if (dateien == null)
        {
            dateien = new Dictionary<string, string>();
            foreach (var wurzel in new[] { "Assets/#Animation", "Assets/VanillaLoopStudio" })
            {
                if (!Directory.Exists(wurzel)) continue;
                foreach (var f in Directory.GetFiles(wurzel, "*.fbx", SearchOption.AllDirectories))
                {
                    var p = f.Replace('\\', '/');
                    var n = Path.GetFileNameWithoutExtension(p);
                    if (!dateien.ContainsKey(n)) dateien[n] = p;
                }
            }
        }
        return dateien.TryGetValue(name, out var pfad) ? pfad : null;
    }

    public static AnimationClip Datei(string name, bool schleife)
    {
        var pfad = Suche(name);
        if (pfad == null) { Debug.LogWarning("Spiel: Animation fehlt: " + name); return null; }
        var imp = (ModelImporter)AssetImporter.GetAtPath(pfad);
        bool passt = imp.animationType == ModelImporterAnimationType.Human && imp.clipAnimations.Length > 0 && imp.clipAnimations.All(c => c.loopTime == schleife && !c.lockRootPositionXZ);
        if (!passt)
        {
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.SaveAndReimport();
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.loopTime = schleife;
                c.lockRootRotation = true;
                c.keepOriginalOrientation = true;
                c.lockRootHeightY = true;
                c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = false;
                c.keepOriginalPositionXZ = false;
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
        }
        var avatar = AssetDatabase.LoadAllAssetsAtPath(pfad).OfType<Avatar>().FirstOrDefault();
        var clip = AssetDatabase.LoadAllAssetsAtPath(pfad).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).OrderByDescending(c => c.length).FirstOrDefault();
        if (clip == null || avatar == null || !avatar.isValid || !avatar.isHuman || !clip.isHumanMotion)
        {
            Debug.LogWarning("Spiel: Animation nicht als Humanoid nutzbar: " + name);
            return null;
        }
        return clip;
    }

    public static void SprungStraffen()
    {
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPfad);
        SprungStraffen(c.layers[0].stateMachine);
        EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
    }

    static void SprungStraffen(AnimatorStateMachine sm)
    {
        AnimatorState Finde(string n) => sm.states.Select(x => x.state).FirstOrDefault(x => x.name == n);
        var start = Finde("JumpStart");
        var luft = Finde("InAir");
        var land = Finde("JumpLand");
        var lauf = Finde("Idle Walk Run Blend");
        if (start == null || luft == null || land == null || lauf == null) return;
        start.speed = 2.6f;
        land.speed = 3.2f;
        foreach (var t in start.transitions.ToArray()) start.RemoveTransition(t);
        foreach (var t in land.transitions.ToArray()) land.RemoveTransition(t);
        foreach (var t in luft.transitions.ToArray()) luft.RemoveTransition(t);

        var zuLuft = start.AddTransition(luft);
        zuLuft.hasExitTime = true;
        zuLuft.exitTime = 0.7f;
        zuLuft.hasFixedDuration = true;
        zuLuft.duration = 0.08f;

        var startLandet = start.AddTransition(land);
        startLandet.hasExitTime = true;
        startLandet.exitTime = 0.45f;
        startLandet.hasFixedDuration = true;
        startLandet.duration = 0.05f;
        startLandet.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");

        var landet = luft.AddTransition(land);
        landet.hasExitTime = false;
        landet.hasFixedDuration = true;
        landet.duration = 0.05f;
        landet.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");

        var laeuft = land.AddTransition(lauf);
        laeuft.hasExitTime = false;
        laeuft.hasFixedDuration = true;
        laeuft.duration = 0.1f;
        laeuft.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        var steht = land.AddTransition(lauf);
        steht.hasExitTime = true;
        steht.exitTime = 0.35f;
        steht.hasFixedDuration = true;
        steht.duration = 0.15f;
    }

    static AnimatorState Zustand(AnimatorStateMachine sm, string name, AnimationClip clip, float tempo = 1f)
    {
        var s = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == name);
        if (s == null) s = sm.AddState(name);
        s.motion = clip;
        s.speed = tempo;
        return s;
    }

    static readonly List<SpielerAnimationen.Geste> gesten = new List<SpielerAnimationen.Geste>();
    static int nummer;

    static void Geste(AnimatorStateMachine sm, string gruppe, string titel, AnimationClip clip, bool schleife = false, bool beimGehen = false)
    {
        if (clip == null) return;
        string name = "G_" + (nummer++);
        Zustand(sm, name, clip);
        gesten.Add(new SpielerAnimationen.Geste { gruppe = gruppe, titel = titel, zustand = name, dauer = clip.length, schleife = schleife, beimGehen = beimGehen });
    }

    static void Kontext(AnimatorStateMachine sm, string name, AnimationClip clip, float tempo = 1f)
    {
        if (clip == null) return;
        Zustand(sm, name, clip, tempo);
        gesten.Add(new SpielerAnimationen.Geste { gruppe = "", titel = name, zustand = name, dauer = clip.length / tempo });
    }

    static void Steuerung()
    {
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPfad);
        var basis = c.layers[0].stateMachine;
        foreach (var s in basis.states.Select(x => x.state).Where(x => x.name.StartsWith("G_")).ToArray()) basis.RemoveState(s);
        gesten.Clear();
        nummer = 0;

        Zustand(basis, "Attack1", Ual1("Sword_Attack"), 1.8f);
        Zustand(basis, "Attack2", Ual2("Sword_Regular_A"), 1.7f);
        Zustand(basis, "Attack3", Ual2("Sword_Regular_B"), 1.7f);
        Zustand(basis, "Attack4", Ual2("Sword_Regular_C"), 1.7f);
        Zustand(basis, "Attack5", Ual2("Sword_Heavy_Combo"), 1.8f);
        Zustand(basis, "SchwerSchlag", Ual2("Sword_Dash"), 1.3f);
        Zustand(basis, "JumpStart", Ual2("NinjaJump_Start"), 2.6f);
        Zustand(basis, "InAir", Ual2("NinjaJump_Idle_Loop"));
        Zustand(basis, "JumpLand", Ual2("NinjaJump_Land"), 3.2f);
        SprungStraffen(basis);

        Kontext(basis, "S_Tod", Ual1("Death01"));
        Kontext(basis, "S_AufstehenTod", Datei("Rise_01_mixamo", false));
        Kontext(basis, "S_Truhe", Ual2("Chest_Open"));
        Kontext(basis, "S_Spind", Datei("A_LockerSingleKnob_100cm_Open_R", false));
        Kontext(basis, "S_Aufheben", Datei("A_ItemPickup_fromIdle_RH_100cm", false));
        Kontext(basis, "S_Tritt", Datei("RoundHouseKick_mixamo", false), 1.8f);
        Kontext(basis, "S_HinSetzen", Datei("stand-to-sit-378988", false), 1.5f);
        Kontext(basis, "S_Sitzen", Ual1("Sitting_Idle_Loop"));
        Kontext(basis, "S_SitzReden", Datei("sit-talk-378944", true));
        Kontext(basis, "S_Aufstehen", Ual1("Sitting_Exit"));
        Kontext(basis, "S_Treppe", Datei("A_Stairs_WalkFwd_Up_Loop", true), 1.6f);
        Kontext(basis, "Leiter", Datei("A_Ladder_Up_Loop", true), 1.5f);
        Kontext(basis, "S_Spalte", Datei("A_NarrowPassage_01_a_Loop_R", true));
        Kontext(basis, "S_Kriechen", Datei("A_DBNO_02_Fwd_Loop", true));
        Kontext(basis, "S_Deckung", Datei("A_CoverHi_Walk_L_Loop", true), 1.4f);
        Kontext(basis, "S_DeckungRuhe", Datei("e07_low_hide_wall_reload", true));
        Kontext(basis, "S_Ruhe", Datei("relax-378947", true));

        const string schwert = "Schwert und Schild (UAL 1 + 2)";
        Geste(basis, schwert, "Schwert bereit", Ual1("Sword_Idle"), true);
        Geste(basis, schwert, "Schwerthieb", Ual1("Sword_Attack"));
        Geste(basis, schwert, "Grosse Kombo", Ual2("Sword_Regular_Combo"));
        Geste(basis, schwert, "Parieren", Ual2("Sword_Block"));
        Geste(basis, schwert, "Schild bricht", Ual2("Idle_Shield_Break"));
        Geste(basis, schwert, "Treffer Brust", Ual1("Hit_Chest"));
        Geste(basis, schwert, "Treffer Kopf", Ual1("Hit_Head"));
        Geste(basis, schwert, "Umfallen", Ual1("Death01"));
        const string aktion = "Aktionen (UAL 2)";
        Geste(basis, aktion, "Kiste öffnen", Ual2("Chest_Open"));
        Geste(basis, aktion, "Tragen", Ual2("Walk_Carry_Loop"), true, true);
        Geste(basis, aktion, "Ninja-Sprung", Ual2("NinjaJump_Start"));
        Geste(basis, aktion, "Klettern", Ual2("ClimbUp_1m"));
        Geste(basis, aktion, "Werfen", Ual2("OverhandThrow"));
        Geste(basis, aktion, "Holz hacken", Ual2("TreeChopping_Loop"), true);
        Geste(basis, aktion, "Ja", Ual2("Yes"));
        Geste(basis, aktion, "Tanzen", Ual1("Dance_Loop"), true);
        const string stehen = "Stehen und Aufstehen (Rokoko)";
        for (int i = 1; i <= 3; i++) Geste(basis, stehen, "Aufstehen " + i, Datei("Rise_0" + i + "_mixamo", false));
        Geste(basis, stehen, "Locker stehen", Datei("Regular_Light_mixamo", true), true);
        Geste(basis, stehen, "Kampfhaltung", Datei("FightingIdle_mixamo", true), true);
        Geste(basis, stehen, "Gewehrhaltung", Datei("Rifle_Medium_mixamo", true), true);
        Geste(basis, stehen, "Pistolenhaltung", Datei("Pistol_Medium_mixamo", true), true);
        Geste(basis, stehen, "Schritt vor", Datei("StepForward_mixamo", false));
        Geste(basis, stehen, "Drehungen", Datei("Turns_mixamo", false));
        const string kampf = "Kampf (Rokoko)";
        Geste(basis, kampf, "Boxen", Datei("Boxing_mixamo", false));
        Geste(basis, kampf, "Schattenboxen", Datei("ShadowBoxing_mixamo", false));
        Geste(basis, kampf, "Frontkick", Datei("BigFrontKick_mixamo", false));
        Geste(basis, kampf, "Messerkampf", Datei("KnifeFight_mixamo", false));
        Geste(basis, kampf, "Schwertkampf", Datei("SwordFight_mixamo", false));
        Geste(basis, kampf, "Siegerpose", Datei("KnockOut_Winner_mixamo", false));
        const string waffen = "Waffen (Rokoko)";
        Geste(basis, waffen, "Pistole", Datei("Pistol_Light_mixamo", false));
        Geste(basis, waffen, "Gewehr", Datei("RifleFight_mixamo", false));
        Geste(basis, waffen, "Schrotflinte", Datei("ShotgunFight_mixamo", false));
        Geste(basis, waffen, "Raketenwerfer", Datei("RPGLauncher_mixamo", false));
        Geste(basis, waffen, "Gun-Fu", Datei("GunFu_JohnWick_mixamo", false));
        const string actor = "Laufen und Deckung (Actorcore)";
        Geste(basis, actor, "Laufen mit Waffe", Datei("hold_gun_fastrun_forward_loop_279387", true), true, true);
        Geste(basis, actor, "Gemütlich gehen", Datei("walk-2loop-379004", true), true, true);
        Geste(basis, actor, "Nachdenklich gehen", Datei("walk-think-378989", true), true, true);
        Geste(basis, actor, "Losstürmen", Datei("b083-runtoblastb", false));
        Geste(basis, actor, "Schwer heben", Datei("23-midheight-heavyshoulderlift-tohighshelf", false));
        Geste(basis, actor, "Deckung nachladen", Datei("e07_low_hide_wall_reload", false));
        Geste(basis, actor, "Deckung umdrehen", Datei("c08_low_hold_gun_turn180_l", false));
        Geste(basis, actor, "Zur Seite drehen", Datei("b09_hold_gun_turn90_r", false));
        Geste(basis, actor, "Seitlich schiessen", Datei("cc02_sideshoot", false));
        Geste(basis, actor, "Tür aufbrechen", Datei("hold_gun_break_door_279385", false));
        Geste(basis, actor, "Haltung wechseln", Datei("change-pose-379001", false));
        const string frei = "Klettern und Arbeiten (Free Sample)";
        Geste(basis, frei, "Treppe steigen", Datei("A_Stairs_WalkFwd_Up_Loop", true), true, true);
        Geste(basis, frei, "Leiter", Datei("A_Ladder_Up_Loop", true), true);
        Geste(basis, frei, "Enge Spalte", Datei("A_NarrowPassage_01_a_Loop_R", true), true, true);
        Geste(basis, frei, "Verletzt kriechen", Datei("A_DBNO_02_Fwd_Loop", true), true, true);
        Geste(basis, frei, "Anheben", Datei("A_Lift_Light_PickUp_0cm_02_R", false));
        Geste(basis, frei, "Spind öffnen", Datei("A_LockerSingleKnob_100cm_Open_R", false));
        Geste(basis, frei, "Spitzhacke", Datei("A_Mining_PickAxe_2H_01_Loop_01", true), true);
        Geste(basis, frei, "Schwer schieben", Datei("A_Push_Heavy_01_Loop", true), true, true);
        Geste(basis, frei, "Rolle", Datei("A_Roll_IdleFwd", false));
        Geste(basis, frei, "Joggen", Datei("A_JogFwd_Loop", true), true, true);

        var maske = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskePfad);
        if (!c.layers.Any(l => l.name == SpielerAnimationen.Ebene)) c.AddLayer(SpielerAnimationen.Ebene);
        var ebenen = c.layers;
        int nr = System.Array.FindIndex(ebenen, l => l.name == SpielerAnimationen.Ebene);
        ebenen[nr].avatarMask = maske;
        ebenen[nr].defaultWeight = 0f;
        c.layers = ebenen;
        var oben = c.layers[nr].stateMachine;
        var leer = oben.states.Select(x => x.state).FirstOrDefault(x => x.name == "Leer") ?? oben.AddState("Leer");
        oben.defaultState = leer;
        Zustand(oben, "S_TrefferBrust", Ual1("Hit_Chest"), 1.4f);
        Zustand(oben, "S_TrefferKopf", Ual1("Hit_Head"), 1.4f);
        var lampe = Datei("A_Flashlight_Idle_01_R", true);
        Zustand(oben, "S_Lampe", lampe != null ? lampe : Ual2("Idle_Lantern_Loop"));
        EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
    }

    static PlayerMovement.AttackStep Hieb(string name, float schaden, float wucht, float rueckstoss, float vor, float stopp)
    {
        return new PlayerMovement.AttackStep
        {
            stateName = name, comboWindowStart = 0.45f, endTime = 0.9f, crossFadeIn = 0.07f, hitWindowStart = 0.15f, hitWindowEnd = 0.75f,
            damage = schaden, poiseDamage = wucht, knockbackDistance = rueckstoss, forwardImpulse = vor, hitStopTime = stopp, cameraShake = 0.2f
        };
    }

    static void Spieler()
    {
        Steuerung();
        var spieler = GameObject.FindGameObjectWithTag("Player");
        var bewegung = spieler.GetComponent<PlayerMovement>();
        bewegung.moveSpeed = 7.5f;
        bewegung.renntempo = 1.8f;
        bewegung.gehAnimWert = 6f;
        bewegung.gehAnimTempo = 1.25f;
        bewegung.laufAnimTempo = 1.9f;
        bewegung.rotationSpeed = 18f;
        bewegung.jumpHeight = 2.4f;
        bewegung.attacks = new[]
        {
            Hieb("Attack1", 150f, 60f, 1f, 2.5f, 0.05f),
            Hieb("Attack2", 170f, 60f, 1f, 2.5f, 0.05f),
            Hieb("Attack3", 190f, 70f, 1.2f, 2.5f, 0.06f),
            Hieb("Attack4", 220f, 80f, 1.5f, 3f, 0.07f),
            Hieb("Attack5", 350f, 160f, 3.5f, 2f, 0.12f)
        };
        bewegung.schwererSchlag = Hieb("SchwerSchlag", 450f, 200f, 4f, 7f, 0.12f);
        bewegung.schwererSchlag.comboWindowStart = 1f;
        foreach (var h in spieler.GetComponentsInChildren<SwordHitbox>(true)) { h.radius = 0.4f; h.substeps = 8; EditorUtility.SetDirty(h); }

        var kamera = Object.FindFirstObjectByType<TPSCamera>();
        kamera.distance = 3.3f;
        kamera.height = 1.6f;
        kamera.cameraXOffset = 0.45f;
        EditorUtility.SetDirty(kamera);

        var alt = spieler.transform.Find("Taschenlampe");
        if (alt != null) Object.DestroyImmediate(alt.gameObject);
        var lampe = new GameObject("Taschenlampe").AddComponent<Light>();
        lampe.transform.SetParent(spieler.transform, false);
        lampe.transform.position = spieler.transform.position + Vector3.up * 1.35f + spieler.transform.forward * 0.45f;
        lampe.transform.rotation = spieler.transform.rotation * Quaternion.Euler(6f, 0f, 0f);
        var s = spieler.transform.lossyScale;
        lampe.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        lampe.type = LightType.Spot;
        lampe.range = 30f;
        lampe.spotAngle = 65f;
        lampe.intensity = 40f;
        lampe.color = new Color(1f, 0.95f, 0.85f);
        lampe.enabled = false;

        var animationen = spieler.GetComponent<SpielerAnimationen>();
        if (animationen == null) animationen = spieler.AddComponent<SpielerAnimationen>();
        animationen.gesten = gesten.ToArray();
        animationen.lampe = lampe;
        if (spieler.GetComponent<SpielerLeben>() == null) spieler.AddComponent<SpielerLeben>();
        EditorUtility.SetDirty(bewegung);
        EditorUtility.SetDirty(animationen);
        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log("Spiel: Spieler eingerichtet, Animationen im Menue " + gesten.Count(g => g.gruppe != "") + ", Kontext " + gesten.Count(g => g.gruppe == "") + ".");
    }

    static AnimatorController RoboterSteuerung(string name, params (string zustand, AnimationClip clip)[] zustaende)
    {
        SlumBauen.OrdnerSicherstellen(Ordner);
        string pfad = Ordner + "/" + name + ".controller";
        AssetDatabase.DeleteAsset(pfad);
        var c = AnimatorController.CreateAnimatorControllerAtPath(pfad);
        foreach (var z in zustaende) c.layers[0].stateMachine.AddState(z.zustand).motion = z.clip;
        return c;
    }

    class Art
    {
        public GameObject vorlage;
        public AnimatorController steuerung;
        public System.Action<GameObject> anziehen;
        public float hoehe, leben, laufTempo, gehTempo, nahBereich, waffenHoehe, radius;
    }

    static Art Trooper()
    {
        SlumBauen.OrdnerSicherstellen(Ordner);
        const string quelle = "Assets/Sci-FI_Trooper_Man_v.3/Meshes/SK_SciFiTrooperManV3.fbx";
        const string kopie = Ordner + "/Trooper.fbx";
        if (!File.Exists(kopie)) AssetDatabase.CopyAsset(quelle, kopie);
        var imp = (ModelImporter)AssetImporter.GetAtPath(kopie);
        if (imp.animationType != ModelImporterAnimationType.Human)
        {
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.SaveAndReimport();
        }
        var avatar = AssetDatabase.LoadAllAssetsAtPath(kopie).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman) throw new System.Exception("Trooper hat keinen Humanoid-Avatar.");
        var muster = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Sci-FI_Trooper_Man_v.3/Prefabs/SK_SciFiTrooperManV3 Variant.prefab");
        var stoffe = new Dictionary<string, Material[]>();
        foreach (var r in muster.GetComponentsInChildren<SkinnedMeshRenderer>(true)) stoffe[r.name] = r.sharedMaterials;
        return new Art
        {
            vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(kopie),
            steuerung = RoboterSteuerung("Trooper",
                ("Stehen", Datei("Rifle_Light_mixamo", true)), ("Gehen", Datei("walk-2loop-379004", true)), ("Laufen", Datei("hold_gun_fastrun_forward_loop_279387", true)),
                ("Schlag", Ual1("Punch_Cross")), ("Schuss", Datei("hold_gun_shooting_279354", false)), ("Treffer", Ual1("Hit_Chest")), ("Tod", Ual1("Death01"))),
            anziehen = go =>
            {
                foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (stoffe.TryGetValue(r.name, out var m)) r.sharedMaterials = m;
            },
            hoehe = 2f, leben = 450f, laufTempo = 6.5f, gehTempo = 1.8f, nahBereich = 2.4f, waffenHoehe = 1.35f, radius = 0.45f
        };
    }

    static AnimationClip Bestie(string name, bool schleife)
    {
        string pfad = "Assets/SciFi Beast06 Bull/Animations/SciFi_Beast06@" + name + ".fbx";
        var imp = (ModelImporter)AssetImporter.GetAtPath(pfad);
        if (imp == null) return null;
        var clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
        if (schleife && clips.Any(c => !c.loopTime))
        {
            foreach (var c in clips) c.loopTime = true;
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAllAssetsAtPath(pfad).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
    }

    static Art Beast()
    {
        var vorlage = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/SciFi Beast06 Bull/Prefab" })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<GameObject>).First();
        return new Art
        {
            vorlage = vorlage,
            steuerung = RoboterSteuerung("Beast",
                ("Stehen", Bestie("Idle1", true)), ("Gehen", Bestie("WalkF", true)), ("Laufen", Bestie("Run", true)),
                ("Schlag", Bestie("Attack1", false)), ("Schuss", Bestie("Attack6", false)), ("Treffer", Bestie("GetHitF", false)), ("Tod", Bestie("Death1", false))),
            anziehen = go => { },
            hoehe = 2.8f, leben = 1100f, laufTempo = 5.5f, gehTempo = 1.6f, nahBereich = 3.2f, waffenHoehe = 1.9f, radius = 0.9f
        };
    }

    static Material StrahlStoff()
    {
        string pfad = Ordner + "/Strahl.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", new Color(3f, 0.35f, 0.2f));
        AssetDatabase.CreateAsset(mat, pfad);
        return mat;
    }

    static Waechter Bauen(Art art, Transform eltern, Vector3 ort, float drehung, string name)
    {
        var huelle = new GameObject(name);
        huelle.transform.SetParent(eltern, false);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(art.vorlage, eltern.gameObject.scene);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (var k in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(k);
        foreach (var k in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(k);
        foreach (var k in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(k);
        art.anziehen(go);
        go.transform.SetParent(huelle.transform, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        if (b.size.y > 0.01f) go.transform.localScale *= art.hoehe / b.size.y;
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = false;

        var animator = go.GetComponentInChildren<Animator>();
        if (animator == null) animator = go.AddComponent<Animator>();
        if (animator.avatar == null) animator.avatar = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(art.vorlage)).OfType<Avatar>().FirstOrDefault();
        animator.runtimeAnimatorController = art.steuerung;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        var kapsel = huelle.AddComponent<CapsuleCollider>();
        kapsel.radius = art.radius;
        kapsel.height = art.hoehe;
        kapsel.center = new Vector3(0f, art.hoehe / 2f, 0f);

        var linie = new GameObject("Strahl").AddComponent<LineRenderer>();
        linie.transform.SetParent(huelle.transform, false);
        linie.positionCount = 2;
        linie.useWorldSpace = true;
        linie.widthMultiplier = 0.09f;
        linie.sharedMaterial = StrahlStoff();
        linie.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        linie.enabled = false;

        var leben = huelle.AddComponent<EnemyHitReceiver>();
        leben.maxHealth = art.leben;
        leben.maxPoise = art.leben * 0.4f;
        leben.knockbackResistance = 0.55f;
        leben.visualRoot = go.transform;
        leben.slowMoOnKill = false;
        RoboterEinrichten.Effekte(leben);

        var w = huelle.AddComponent<Waechter>();
        w.animator = animator;
        w.leben = leben;
        w.strahl = linie;
        w.laufTempo = art.laufTempo;
        w.gehTempo = art.gehTempo;
        w.nahBereich = art.nahBereich;
        w.waffenHoehe = art.waffenHoehe;
        var schlag = art.steuerung.layers[0].stateMachine.states.First(x => x.state.name == "Schlag").state.motion as AnimationClip;
        if (schlag != null) w.schlagDauer = Mathf.Clamp(schlag.length, 0.7f, 2f);
        RoboterEinrichten.Bewaffnen(w);
        huelle.transform.SetPositionAndRotation(ort, Quaternion.Euler(0f, drehung, 0f));
        return w;
    }

    public static void Roboter(Transform halter, WegNetz netz, bool immerFeindlich, Rebell[] rebellen)
    {
        var alt = halter.Find("Roboter");
        if (alt != null) Object.DestroyImmediate(alt.gameObject);
        var wurzel = new GameObject("Roboter").transform;
        wurzel.SetParent(halter, false);
        var trooper = Trooper();
        var beast = Beast();
        var zufall = new System.Random(immerFeindlich ? 41 : 17);
        int anzahl = 24;
        var liste = new List<Waechter>();
        for (int i = 0; i < anzahl; i++)
        {
            float grad = (i + 0.5f) * 360f / anzahl * Mathf.Deg2Rad;
            float r = immerFeindlich ? 250f + (float)zufall.NextDouble() * 600f : 980f + (float)zufall.NextDouble() * 380f;
            var wunsch = SlumBauen.Mitte + new Vector3(Mathf.Sin(grad) * r, 0f, Mathf.Cos(grad) * r);
            var ort = netz.punkte[netz.Naechster(wunsch)];
            liste.Add(Bauen(i % 4 == 3 ? beast : trooper, wurzel, ort, zufall.Next(360), (i % 4 == 3 ? "Kampfbestie_" : "Trooper_") + (i + 1)));
        }
        var v = wurzel.gameObject.AddComponent<WaechterVerwaltung>();
        v.netz = netz;
        v.waechter = liste.ToArray();
        v.rebellen = rebellen;
        v.immerFeindlich = immerFeindlich;
        Debug.Log("Spiel: " + liste.Count + " Roboter gesetzt" + (immerFeindlich ? " (moderne Stadt)" : " (Slum), " + (rebellen?.Length ?? 0) + " Angreifer") + ".");
    }

    [System.Serializable]
    class Strasse
    {
        public float[] a;
        public float[] b;
    }

    [System.Serializable]
    class Plan
    {
        public Strasse[] strassen;
    }

    public static void RoboterStadt(Transform wurzel)
    {
        foreach (var name in new[] { "Roboter", "Wegenetz" })
        {
            var alt = wurzel.Find(name);
            if (alt != null) Object.DestroyImmediate(alt.gameObject);
        }
        Physics.SyncTransforms();
        var plan = JsonUtility.FromJson<Plan>(File.ReadAllText("Assets/Spiel/Labyrinth/Plan.json"));
        var punkte = new List<Vector3>();
        var kanten = new List<HashSet<int>>();
        var raster = new Dictionary<Vector2Int, int>();

        int Knoten(Vector2 p)
        {
            var zelle = new Vector2Int(Mathf.RoundToInt(p.x / 2f), Mathf.RoundToInt(p.y / 2f));
            if (raster.TryGetValue(zelle, out int k)) return k;
            var ort = SlumBauen.Mitte + new Vector3(p.x, 0.1f, p.y);
            if (Physics.Raycast(ort + Vector3.up * 2.5f, Vector3.down, out var boden, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) ort.y = boden.point.y;
            raster[zelle] = punkte.Count;
            punkte.Add(ort);
            kanten.Add(new HashSet<int>());
            return punkte.Count - 1;
        }
        bool Offen(Vector3 a, Vector3 b)
        {
            var d = b - a;
            float weite = d.magnitude;
            if (weite < 0.01f) return true;
            return !Physics.SphereCast(a + Vector3.up * 1.2f, 0.35f, d / weite, out _, weite, ~(1 << 2), QueryTriggerInteraction.Ignore);
        }

        foreach (var w in plan.strassen)
        {
            var a = new Vector2(w.a[0], w.a[1]);
            var b = new Vector2(w.b[0], w.b[1]);
            int teile = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 6f));
            int davor = Knoten(a);
            for (int i = 1; i <= teile; i++)
            {
                int neu = Knoten(Vector2.Lerp(a, b, i / (float)teile));
                if (neu != davor && Offen(punkte[davor], punkte[neu]))
                {
                    kanten[davor].Add(neu);
                    kanten[neu].Add(davor);
                }
                davor = neu;
            }
        }

        var gruppe = Enumerable.Repeat(-1, punkte.Count).ToArray();
        var groessen = new List<int>();
        var stapel = new Stack<int>();
        for (int i = 0; i < punkte.Count; i++)
        {
            if (gruppe[i] >= 0) continue;
            int g = groessen.Count, n = 0;
            stapel.Push(i);
            gruppe[i] = g;
            while (stapel.Count > 0)
            {
                int k = stapel.Pop();
                n++;
                foreach (int j in kanten[k])
                    if (gruppe[j] < 0) { gruppe[j] = g; stapel.Push(j); }
            }
            groessen.Add(n);
        }
        int haupt = groessen.IndexOf(groessen.Max());
        var nummern = Enumerable.Repeat(-1, punkte.Count).ToArray();
        var behalten = new List<int>();
        for (int i = 0; i < punkte.Count; i++)
            if (gruppe[i] == haupt) { nummern[i] = behalten.Count; behalten.Add(i); }

        var go = new GameObject("Wegenetz");
        go.transform.SetParent(wurzel, false);
        var netz = go.AddComponent<WegNetz>();
        netz.punkte = behalten.Select(i => punkte[i]).ToArray();
        netz.anfang = new int[behalten.Count + 1];
        var nachbarn = new List<int>();
        for (int i = 0; i < behalten.Count; i++)
        {
            netz.anfang[i] = nachbarn.Count;
            nachbarn.AddRange(kanten[behalten[i]].Select(j => nummern[j]).OrderBy(j => j));
        }
        netz.anfang[behalten.Count] = nachbarn.Count;
        netz.nachbarn = nachbarn.ToArray();
        Debug.Log("Spiel: Wegenetz moderne Stadt " + behalten.Count + " von " + punkte.Count + " Punkten.");
        Roboter(wurzel, netz, true, null);
    }
}
#endif
