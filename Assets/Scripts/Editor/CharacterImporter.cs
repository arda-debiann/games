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
    public static class CharacterImporter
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
            // Mixamo klipleri "mixamo.com" adıyla gelir: dosya adındaki animasyon adını ver ("X Bot@Running.fbx" → "Running")
            string file = Path.GetFileNameWithoutExtension(path);
            string fromFile = file.Contains("@") ? file.Substring(file.IndexOf('@') + 1) : file;
            foreach (var c in clips)
                if (c.name == "mixamo.com" || c.name.StartsWith("Take 0") || c.name == "Armature|mixamo.com|Layer0")
                    c.name = fromFile;
            foreach (var c in clips)
            {
                string n = c.name.ToLowerInvariant();
                bool loop = Is(n, "idle", "run", "walk", "jog", "sprint", "strafe", "flying", "fly_", "hover");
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
            ctrl.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Flying", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Cast", AnimatorControllerParameterType.Int);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Roll", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            var ps = ctrl.parameters;
            foreach (var prm in ps) if (prm.name == "Grounded") prm.defaultBool = true;
            ctrl.parameters = ps;

            string[] noWeapons = { "sword", "gun", "pistol", "rifle", "crouch" };
            var idle = Pick(clips, new[] { "idle_loop", "idle" }, new[] { "crouch", "sword", "gun", "pistol", "sit", "talk", "torch", "spell", "swim" });
            var run = Pick(clips, new[] { "running", "run", "jog_fwd", "jog", "sprint" }, new[] { "back", "bwd", "left", "right", "gun", "pistol", "strafe" });
            var back = Pick(clips, new[] { "jog_bwd", "run_back", "running backward", "walk_bwd", "backward" }, noWeapons);
            var left = Pick(clips, new[] { "left strafe", "strafe_left", "strafe left", "jog_left", "left" }, noWeapons.Concat(new[] { "turn", "hand", "1h" }).ToArray());
            var right = Pick(clips, new[] { "right strafe", "strafe_right", "strafe right", "jog_right", "right" }, noWeapons.Concat(new[] { "turn", "hand", "1h" }).ToArray());
            var jump = Pick(clips, new[] { "jump_loop", "jump_idle", "jump", "fall" }, new[] { "land", "start" });
            var fly = Pick(clips, new[] { "flying", "fly", "hover", "float" });
            var roll = Pick(clips, new[] { "stand to roll", "roll", "dodge" });
            var hit = Pick(clips, new[] { "hit reaction", "hitreact", "hit_head", "hit", "receive", "damage" });
            var death = Pick(clips, new[] { "dying", "death", "die" });
            // Dört büyü animasyonu (yetenek türüne göre seçilir)
            var cast0 = Pick(clips, new[] { "1h magic attack", "spell_simple_shoot", "spell", "cast", "magic", "punch", "attack" }, noWeapons);
            var cast1 = Pick(clips, new[] { "2h magic attack" }, new[] { "area" }) ?? cast0;
            var cast2 = Pick(clips, new[] { "magic area attack", "area" }) ?? cast1;
            var cast3 = Pick(clips, new[] { "cast spell", "spell_simple_enter", "spell" }, new[] { "shoot" }) ?? cast2;
            Debug.Log($"[OYUN] Animasyonlar → idle:{N(idle)} run:{N(run)} back:{N(back)} left:{N(left)} right:{N(right)} jump:{N(jump)} fly:{N(fly)} roll:{N(roll)} " +
                      $"cast:{N(cast0)}/{N(cast1)}/{N(cast2)}/{N(cast3)} hit:{N(hit)} death:{N(death)}");

            var sm = ctrl.layers[0].stateMachine;

            // Hareket: 2B yön karışımı (ileri koşu, yana kayma, geri). MoveX/MoveZ karakterin kendi yönüne göre.
            var loco = ctrl.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendType = BlendTreeType.SimpleDirectional2D;
            tree.blendParameter = "MoveX";
            tree.blendParameterY = "MoveZ";
            if (idle != null) tree.AddChild(idle, Vector2.zero);
            if (run != null) tree.AddChild(run, new Vector2(0, 1));
            if (left != null) tree.AddChild(left, new Vector2(-1, 0));
            if (right != null) tree.AddChild(right, new Vector2(1, 0));
            if (back != null) tree.AddChild(back, new Vector2(0, -1));
            else if (run != null)
            {
                // Geri koşu yoksa ileri koşuyu tersten oynat
                tree.AddChild(run, new Vector2(0, -1));
                var ch = tree.children; ch[ch.Length - 1].timeScale = -1f; tree.children = ch;
            }
            sm.defaultState = loco;

            if (jump != null)
            {
                var j = sm.AddState("Jump"); j.motion = jump;
                var t = loco.AddTransition(j); t.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded"); t.duration = 0.1f; t.hasExitTime = false;
                var b = j.AddTransition(loco); b.AddCondition(AnimatorConditionMode.If, 0, "Grounded"); b.duration = 0.15f; b.hasExitTime = false;
            }
            if (fly != null)
            {
                var f = sm.AddState("Fly"); f.motion = fly;
                var t = sm.AddAnyStateTransition(f); t.AddCondition(AnimatorConditionMode.If, 0, "Flying"); t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                t.duration = 0.2f; t.canTransitionToSelf = false;
                var b = f.AddTransition(loco); b.AddCondition(AnimatorConditionMode.IfNot, 0, "Flying"); b.duration = 0.2f; b.hasExitTime = false;
            }
            if (roll != null)
            {
                var r = sm.AddState("Roll"); r.motion = roll; r.speed = 1.8f;
                var t = sm.AddAnyStateTransition(r); t.AddCondition(AnimatorConditionMode.If, 0, "Roll"); t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                t.duration = 0.05f;
                var b = r.AddTransition(loco); b.hasExitTime = true; b.exitTime = 0.75f; b.duration = 0.15f;
            }

            // Büyüler: Attack tetiklenince Cast sayısına göre biri oynar
            var casts = new[] { cast0, cast1, cast2, cast3 };
            for (int i = 0; i < casts.Length; i++)
            {
                if (casts[i] == null) continue;
                var a = sm.AddState("Cast" + i); a.motion = casts[i]; a.speed = i == 0 ? 1.8f : 1.4f;
                var t = sm.AddAnyStateTransition(a);
                t.AddCondition(AnimatorConditionMode.If, 0, "Attack");
                t.AddCondition(AnimatorConditionMode.Equals, i, "Cast");
                t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                t.duration = 0.05f; t.canTransitionToSelf = true;
                var b = a.AddTransition(loco); b.hasExitTime = true; b.exitTime = i == 0 ? 0.55f : 0.7f; b.duration = 0.15f;
            }
            if (hit != null)
            {
                var h = sm.AddState("Hit"); h.motion = hit; h.speed = 1.6f;
                var t = sm.AddAnyStateTransition(h); t.AddCondition(AnimatorConditionMode.If, 0, "Hit"); t.duration = 0.05f;
                t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                t.AddCondition(AnimatorConditionMode.IfNot, 0, "Flying");
                var b = h.AddTransition(loco); b.hasExitTime = true; b.exitTime = 0.6f; b.duration = 0.15f;
            }
            if (death != null)
            {
                var d = sm.AddState("Death"); d.motion = death;
                var t = sm.AddAnyStateTransition(d); t.AddCondition(AnimatorConditionMode.If, 0, "Dead"); t.duration = 0.1f; t.canTransitionToSelf = false;
                var b = d.AddTransition(loco); b.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead"); b.duration = 0.1f; b.hasExitTime = false;
            }
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        /// <summary>Unity açılmadan çalıştırmak için: Unity.exe -batchmode -quit -projectPath ... -executeMethod Oyun.EditorTools.CharacterImporter.Batch</summary>
        /// <summary>Komut satırından: kurulum + efekt mesh yükseltme + karakter hazırlama (delayCall -quit ile çalışmaz).</summary>
        public static void Batch()
        {
            OyunProjectSetup.Run();
            OyunProjectSetup.UpgradeOldVfxMeshes();
            Run();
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
