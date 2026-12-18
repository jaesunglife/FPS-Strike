using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FpsStrike.EditorTools
{
    /// <summary>
    /// Mixamo에서 받은 FBX(Assets/FpsStrike/Art/Mixamo)로 적 프리팹을 만듭니다.
    /// 메뉴: FPS Strike > Mixamo 적 모델 설정
    /// 배치: Unity -batchmode -quit -projectPath . -executeMethod FpsStrike.EditorTools.MixamoSetup.Run
    ///
    /// - 모든 FBX를 Humanoid로 가져오고, 캐릭터 파일의 아바타를 나머지가 복사해 씁니다.
    /// - 클립 이름은 '@' 뒤 이름(예: "X Bot@Strafing.fbx" -> "Strafing"). 루트 움직임은 모두 포즈에 굽습니다(제자리).
    /// - Enemy.controller: Speed(float), Die(trigger), 웅크림 클립이 있으면 Crouch(bool).
    ///   Idle(이름에 Idle, 없으면 Stop 클립의 마지막 자세) <-> Walk(Walk/Run/Strafing 순), Any State -> Die.
    /// - Resources/FpsStrike/Models/Enemy.prefab: 발이 원점, 앞이 +Z, 키 1.8m, 콜라이더 없음,
    ///   오른손에 소총(총구에 "Muzzle"), 머리에 "Helmet".
    /// </summary>
    public static class MixamoSetup
    {
        const string Dir = "Assets/FpsStrike/Art/Mixamo";
        const string ModelsDir = "Assets/FpsStrike/Resources/FpsStrike/Models";
        const string ControllerPath = Dir + "/Enemy.controller";
        const string PrefabPath = ModelsDir + "/Enemy.prefab";
        const float Height = 1.8f;

        [MenuItem("FPS Strike/Mixamo 적 모델 설정", priority = 5)]
        public static void Menu()
        {
            string msg = Run();
            EditorUtility.DisplayDialog("FPS Strike", msg, "확인");
        }

        public static string Run()
        {
            var fbx = Directory.Exists(Dir)
                ? Directory.GetFiles(Dir, "*.fbx").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToList()
                : new List<string>();
            if (fbx.Count == 0) { string m = "[FPS Strike] " + Dir + " 에 FBX가 없습니다."; Debug.LogWarning(m); return m; }

            // 1) 캐릭터 파일: '@'가 없는 파일(캐릭터만 받은 것), 없으면 Idle, 없으면 첫 파일
            string charPath = fbx.FirstOrDefault(p => !Path.GetFileName(p).Contains("@"))
                              ?? fbx.FirstOrDefault(p => ClipName(p).ToLower().Contains("idle")) ?? fbx[0];
            var ci = (ModelImporter)AssetImporter.GetAtPath(charPath);
            ci.animationType = ModelImporterAnimationType.Human;
            ci.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            SetupClips(ci, charPath);
            ci.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(charPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isHuman) { string m = "[FPS Strike] Humanoid 아바타를 만들지 못했습니다: " + charPath; Debug.LogError(m); return m; }

            foreach (var p in fbx)
            {
                if (p == charPath) continue;
                var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = avatar;
                SetupClips(mi, p);
                mi.SaveAndReimport();
            }

            // 2) 클립 모으기
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var p in fbx)
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                    if (!c.name.StartsWith("__preview__")) clips[c.name] = c;
            AnimationClip Find(params string[] keys)
            {
                foreach (var k in keys)
                {
                    var hit = clips.Values.FirstOrDefault(c => c.name.ToLower() == k);
                    if (hit != null) return hit;
                    hit = clips.Values.FirstOrDefault(c => c.name.ToLower().Contains(k));
                    if (hit != null) return hit;
                }
                return null;
            }
            var walk = Find("walk", "run", "strafing", "strafe");
            var idle = Find("idle") ?? Find("stop") ?? walk;
            var die = Find("dying", "death", "die");
            var crouch = Find("crouch");
            if (walk == null) walk = idle ?? clips.Values.FirstOrDefault();

            // 3) 애니메이터 컨트롤러
            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            if (crouch != null) ctrl.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            var sm = ctrl.layers[0].stateMachine;
            var sIdle = sm.AddState("Idle"); sIdle.motion = idle;
            if (idle == walk) sIdle.speed = 0f; // 대기 클립이 없으면 걷기 첫 자세로 멈춤
            var sWalk = sm.AddState("Walk"); sWalk.motion = walk;
            sm.defaultState = sIdle;
            Tr(sIdle, sWalk, AnimatorConditionMode.Greater, "Speed", 0.3f);
            Tr(sWalk, sIdle, AnimatorConditionMode.Less, "Speed", 0.3f);
            if (crouch != null)
            {
                var sCrouch = sm.AddState("Crouch"); sCrouch.motion = crouch;
                foreach (var s in new[] { sIdle, sWalk })
                {
                    var t = s.AddTransition(sCrouch); t.hasExitTime = false; t.duration = 0.2f;
                    t.AddCondition(AnimatorConditionMode.If, 0, "Crouch");
                }
                var back = sCrouch.AddTransition(sIdle); back.hasExitTime = false; back.duration = 0.2f;
                back.AddCondition(AnimatorConditionMode.IfNot, 0, "Crouch");
            }
            if (die != null)
            {
                var sDie = sm.AddState("Die"); sDie.motion = die;
                var t = sm.AddAnyStateTransition(sDie);
                t.hasExitTime = false; t.duration = 0.1f; t.canTransitionToSelf = false;
                t.AddCondition(AnimatorConditionMode.If, 0, "Die");
            }
            EditorUtility.SetDirty(ctrl);

            // 4) 프리팹
            EnsureFolder(ModelsDir);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(charPath);
            var root = new GameObject("Enemy");
            var model = Object.Instantiate(src, root.transform, false);
            model.name = "Model";
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.avatar = avatar; anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var b = Bounds(model);
            float scale = b.size.y > 0.01f ? Height / b.size.y : 1f;
            model.transform.localScale *= scale;
            b = Bounds(model);
            model.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);

            // 총과 헬멧은 T자세가 아니라 걷기 첫 자세에 맞춰 붙입니다 (손이 앞을 향한 자세)
            PoseWith(anim, walk);
            b = Bounds(model);
            model.transform.localPosition -= new Vector3(0, b.min.y, 0);
            var gunMat = Mat("EnemyGun", new Color(0.1f, 0.1f, 0.11f), 0.45f);
            var helmetMat = Mat("EnemyHelmet", new Color(0.26f, 0.28f, 0.2f), 0.15f);
            var hand = FindBone(model.transform, "RightHand");
            if (hand != null) AttachRifle(hand, root.transform, gunMat);
            var head = FindBone(model.transform, "Head");
            if (head != null) AttachHelmet(head, helmetMat);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();

            string msg = "[FPS Strike] Mixamo 적 모델을 만들었습니다: " + PrefabPath +
                         $" (캐릭터 {Path.GetFileName(charPath)}, 대기 {idle?.name}, 걷기 {walk?.name}, 사망 {die?.name ?? "없음"}, 웅크림 {crouch?.name ?? "없음"}, 배율 {scale:0.###})";
            Debug.Log(msg);
            return msg;
        }

        static void PoseWith(Animator anim, AnimationClip clip)
        {
            if (clip == null) return;
            var g = PlayableGraph.Create("pose");
            var output = AnimationPlayableOutput.Create(g, "out", anim);
            output.SetSourcePlayable(AnimationClipPlayable.Create(g, clip));
            g.Evaluate(0f);
            g.Destroy();
        }

        static string ClipName(string path)
        {
            string n = Path.GetFileNameWithoutExtension(path);
            int at = n.IndexOf('@');
            return at >= 0 ? n.Substring(at + 1) : n;
        }

        static void SetupClips(ModelImporter mi, string path)
        {
            var defs = mi.defaultClipAnimations;
            if (defs == null || defs.Length == 0) { mi.importAnimation = false; return; }
            mi.importAnimation = true;
            string name = ClipName(path), low = name.ToLower();
            bool once = low.Contains("dying") || low.Contains("death") || low.Contains("die") || low.Contains("stop") || low.Contains("jump");
            for (int i = 0; i < defs.Length; i++)
            {
                var c = defs[i];
                c.name = defs.Length == 1 ? name : name + "_" + i;
                c.loopTime = !once;
                // 루트 움직임을 모두 포즈에 굽고(제자리), 원래 방향·높이를 유지
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                c.lockRootHeightY = true; c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = defs;
        }

        static void Tr(AnimatorState a, AnimatorState b, AnimatorConditionMode mode, string p, float v)
        {
            var t = a.AddTransition(b); t.hasExitTime = false; t.duration = 0.15f;
            t.AddCondition(mode, v, p);
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static Transform FindBone(Transform t, string suffix)
        {
            if (t.name.EndsWith(":" + suffix) || t.name == suffix) return t;
            foreach (Transform c in t) { var r = FindBone(c, suffix); if (r != null) return r; }
            return null;
        }

        static Material Mat(string name, Color c, float gloss)
        {
            string path = Dir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
            m.color = c; m.SetFloat("_Glossiness", gloss);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>world 크기 size로 부모 밑에 기본 도형을 붙입니다(콜라이더 없음).</summary>
        static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 size, Material m, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            var ps = parent.lossyScale;
            go.transform.localScale = new Vector3(size.x / ps.x, size.y / ps.y, size.z / ps.z);
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }

        static void AttachRifle(Transform hand, Transform prefabRoot, Material m)
        {
            // 손 위치에서, 캐릭터 앞(+Z)을 향하도록 월드 기준으로 맞춘 뒤 손에 붙입니다.
            var gun = new GameObject("Gun").transform;
            gun.SetParent(hand, false);
            gun.position = hand.position;
            gun.rotation = prefabRoot.rotation; // 앞 = +Z, 위 = +Y
            var inv = hand.lossyScale;
            gun.localScale = new Vector3(1f / inv.x, 1f / inv.y, 1f / inv.z); // gun 아래는 미터 단위
            Part(PrimitiveType.Cube, "Body", gun, new Vector3(0, 0.02f, 0.12f), new Vector3(0.06f, 0.1f, 0.42f), m);
            Part(PrimitiveType.Cube, "Stock", gun, new Vector3(0, 0.0f, -0.18f), new Vector3(0.05f, 0.09f, 0.2f), m);
            Part(PrimitiveType.Cube, "Mag", gun, new Vector3(0, -0.08f, 0.16f), new Vector3(0.04f, 0.13f, 0.07f), m);
            Part(PrimitiveType.Cylinder, "Barrel", gun, new Vector3(0, 0.04f, 0.46f), new Vector3(0.025f, 0.13f, 0.025f), m, Quaternion.Euler(90, 0, 0));
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(gun, false); muzzle.localPosition = new Vector3(0, 0.04f, 0.6f);
        }

        static void AttachHelmet(Transform head, Material m)
        {
            var ps = head.lossyScale;
            var holder = new GameObject("HelmetHolder").transform;
            holder.SetParent(head, false);
            holder.position = head.position + Vector3.up * 0.12f;
            holder.rotation = Quaternion.identity;
            holder.localScale = new Vector3(1f / ps.x, 1f / ps.y, 1f / ps.z);
            var h = Part(PrimitiveType.Sphere, "Helmet", holder, Vector3.zero, new Vector3(0.27f, 0.2f, 0.29f), m);
            h.localPosition = new Vector3(0, 0.02f, -0.01f);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
