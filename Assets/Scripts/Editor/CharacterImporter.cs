#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Oyun.EditorTools
{
    /// <summary>
    /// Ücretsiz (CC0) karakter modellerini oyuna bağlar.
    ///
    /// Kullanım:
    ///  1) Karakter modelini (FBX) Assets/ThirdParty/Characters/ içine koy.
    ///     Dosya adında fire/water/earth/air (veya ates/su/toprak/hava) geçerse o elemente özel olur; yoksa herkes onu kullanır.
    ///  2) Animasyon FBX'lerini (aynı iskelet ya da Humanoid) Assets/ThirdParty/Animations/ içine koy (isteğe bağlı;
    ///     modelin kendi içindeki animasyonlar da bulunur).
    ///  3) Menü: OYUN > Karakter Modellerini Hazırla
    ///
    /// Araç: modelleri Humanoid yapar, animasyonları isimlerinden tanır (idle, run, jump, attack/punch/spell, hit, death),
    /// bir Animator Controller kurar ve Assets/Resources/Oyun/Characters/ altına prefab kaydeder. Oyun bunları otomatik kullanır.
    /// </summary>
    static class CharacterImporter
    {
        const string ModelDir = "Assets/ThirdParty/Characters";
        const string AnimDir = "Assets/ThirdParty/Animations";
        const string OutDir = "Assets/Resources/Oyun/Characters";

        static readonly Dictionary<string, string[]> ElementKeys = new Dictionary<string, string[]>
        {
            { "Fire", new[] { "fire", "ates", "ateş" } },
            { "Water", new[] { "water", "su_", "_su", "su." } },
            { "Earth", new[] { "earth", "toprak", "rock" } },
            { "Air", new[] { "air", "wind", "hava" } },
        };

        [MenuItem("OYUN/Karakter Modellerini Hazırla")]
        public static void Run()
        {
            var models = FindFbx(ModelDir);
            if (models.Count == 0)
            {
                EditorUtility.DisplayDialog("OYUN", "Model bulunamadı. FBX dosyalarını " + ModelDir + " klasörüne koy.", "Tamam");
                return;
            }

            // 1) Hepsini Humanoid yap
            foreach (var p in models.Concat(FindFbx(AnimDir))) MakeHumanoid(p);

            // 2) Animasyon kliplerini topla
            var clips = new List<AnimationClip>();
            foreach (var p in models.Concat(FindFbx(AnimDir)))
                clips.AddRange(AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")));

            Directory.CreateDirectory(OutDir);
            var controller = BuildController(clips);

            // 3) Prefablar
            string common = null;
            foreach (var p in models)
            {
                string lower = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                string element = ElementKeys.FirstOrDefault(kv => kv.Value.Any(k => lower.Contains(k))).Key;
                string outName = element ?? "Hero";
                if (element == null && common != null) continue; // ortak model bir tane yeter
                if (element == null) common = p;
                MakePrefab(p, controller, OutDir + "/" + outName + ".prefab");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[OYUN] {models.Count} model, {clips.Count} animasyon hazırlandı → {OutDir}");
        }

        static List<string> FindFbx(string dir)
        {
            if (!AssetDatabase.IsValidFolder(dir)) return new List<string>();
            return AssetDatabase.FindAssets("t:Model", new[] { dir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || p.EndsWith(".glb") || p.EndsWith(".gltf"))
                .Distinct().ToList();
        }

        static void MakeHumanoid(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) return;
            mi.animationType = ModelImporterAnimationType.Human;

            // Döngü olması gereken klipler
            var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                string n = c.name.ToLowerInvariant();
                bool loop = Is(n, "idle", "run", "walk", "jog", "sprint", "strafe");
                c.loopTime = loop;
                c.lockRootPositionXZ = true; c.lockRootHeightY = true; c.lockRootRotation = true;
                c.keepOriginalPositionY = true; c.keepOriginalOrientation = true;
            }
            mi.clipAnimations = clips;
            mi.SaveAndReimport(); // klip ayarları her seferinde uygulansın
        }

        static bool Is(string n, params string[] keys) => keys.Any(k => n.Contains(k));

        static AnimationClip Pick(List<AnimationClip> clips, string[] prefer, string[] avoid = null)
        {
            foreach (var key in prefer)
            {
                var c = clips.FirstOrDefault(x =>
                {
                    string n = x.name.ToLowerInvariant();
                    return n.Contains(key) && (avoid == null || !avoid.Any(a => n.Contains(a)));
                });
                if (c != null) return c;
            }
            return null;
        }

        static AnimatorController BuildController(List<AnimationClip> clips)
        {
            string path = OutDir + "/HeroAnimator.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var ps = ctrl.parameters;
            foreach (var prm in ps) if (prm.name == "Grounded") prm.defaultBool = true;
            ctrl.parameters = ps;

            var idle = Pick(clips, new[] { "idle_loop", "idle" }, new[] { "crouch", "sword", "gun", "pistol", "sit", "talk" });
            var walk = Pick(clips, new[] { "walk" }, new[] { "back", "left", "right", "crouch", "gun" });
            var run = Pick(clips, new[] { "run", "jog", "sprint" }, new[] { "back", "left", "right", "gun", "pistol" });
            var jump = Pick(clips, new[] { "jump_idle", "jump", "fall" }, new[] { "land", "start" });
            var attack = Pick(clips, new[] { "spell", "cast", "magic", "punch", "attack", "throw" }, new[] { "sword", "gun", "kick" });
            var hit = Pick(clips, new[] { "hitreact", "hit", "recieve", "receive", "damage" });
            var death = Pick(clips, new[] { "death", "die", "dead" });
            Debug.Log($"[OYUN] Animasyonlar → idle:{N(idle)} walk:{N(walk)} run:{N(run)} jump:{N(jump)} attack:{N(attack)} hit:{N(hit)} death:{N(death)}");

            var sm = ctrl.layers[0].stateMachine;

            // Yürüme/koşma karışımı
            var loco = ctrl.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            if (idle != null) tree.AddChild(idle, 0f);
            if (walk != null) tree.AddChild(walk, 0.45f);
            if (run != null) tree.AddChild(run, 1f);
            sm.defaultState = loco;

            if (jump != null)
            {
                var j = sm.AddState("Jump"); j.motion = jump;
                var t = loco.AddTransition(j); t.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded"); t.duration = 0.1f; t.hasExitTime = false;
                var back = j.AddTransition(loco); back.AddCondition(AnimatorConditionMode.If, 0, "Grounded"); back.duration = 0.15f; back.hasExitTime = false;
            }

            // Saldırı ve vurulma: üst gövde katmanı yerine basitçe tüm vücut, kısa
            if (attack != null)
            {
                var a = sm.AddState("Attack"); a.motion = attack; a.speed = 1.6f;
                var t = sm.AddAnyStateTransition(a); t.AddCondition(AnimatorConditionMode.If, 0, "Attack"); t.duration = 0.05f; t.canTransitionToSelf = true;
                t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                var back = a.AddTransition(loco); back.hasExitTime = true; back.exitTime = 0.7f; back.duration = 0.15f;
            }
            if (hit != null)
            {
                var h = sm.AddState("Hit"); h.motion = hit; h.speed = 1.5f;
                var t = sm.AddAnyStateTransition(h); t.AddCondition(AnimatorConditionMode.If, 0, "Hit"); t.duration = 0.05f;
                t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                var back = h.AddTransition(loco); back.hasExitTime = true; back.exitTime = 0.8f; back.duration = 0.15f;
            }
            if (death != null)
            {
                var d = sm.AddState("Death"); d.motion = death;
                var t = sm.AddAnyStateTransition(d); t.AddCondition(AnimatorConditionMode.If, 0, "Dead"); t.duration = 0.1f; t.canTransitionToSelf = false;
                var back = d.AddTransition(loco); back.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead"); back.duration = 0.1f; back.hasExitTime = false;
            }
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static string N(Object o) => o != null ? o.name : "-";

        static void MakePrefab(string modelPath, AnimatorController ctrl, string outPath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            var anim = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
            if (avatar != null) anim.avatar = avatar;
            PrefabUtility.SaveAsPrefabAsset(inst, outPath);
            Object.DestroyImmediate(inst);
        }
    }
}
#endif
