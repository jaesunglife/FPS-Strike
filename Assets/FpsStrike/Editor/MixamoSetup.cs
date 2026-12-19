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
    /// - 클립 이름은 '@' 뒤 이름(예: "X Bot@Strafing.fbx" -> "Strafing"), '@'가 없으면 파일 이름. 앞뒤 이동은 버려 제자리로 재생합니다.
    /// - 캐릭터는 메시가 있는 파일(With Skin), 동작은 Without Skin 파일이어도 됩니다 (Mixamo 팩을 통째로 넣어도 됨).
    /// - Enemy.controller: Speed(float), Die(trigger), 웅크림 클립이 있으면 Crouch(bool).
    ///   Idle(Rifle Aiming Idle/Rifle Idle/Idle, 없으면 Stop) <-> Walk(Walking/Walk/Strafing/Run 순), Any State -> Die.
    ///   앞·뒤·옆으로 움직이는 동작이 3개 이상이면 Walk는 MoveX/MoveZ(몸 기준 속도) 2D 블렌드 트리가 됩니다.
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

            // 1) 캐릭터 파일: 메시(스킨)가 있는 파일 중 '@'가 없는 것(캐릭터만 받은 것)을 우선, 그다음 큰 파일
            //    (Mixamo 팩의 "Without Skin" 동작 파일에는 메시가 없습니다)
            var withMesh = fbx.Where(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<Mesh>().Any()).ToList();
            string charPath = withMesh.OrderBy(p => Path.GetFileName(p).Contains("@") ? 1 : 0)
                                      .ThenByDescending(p => new FileInfo(p).Length).FirstOrDefault()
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
                // 동작 파일마다 자기 뼈대로 아바타를 만듭니다(Mixamo 뼈대는 같아서 Humanoid로 그대로 옮겨짐).
                // 캐릭터 파일을 참조하지 않으므로, 커다란 캐릭터 FBX를 저장소에 올리지 않아도 됩니다.
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                SetupClips(mi, p);
                mi.SaveAndReimport();
            }

            // 2) 클립 모으기
            var clips = new Dictionary<string, AnimationClip>();
            var fromPack = new Dictionary<AnimationClip, bool>();
            // '@'가 없는 파일(새 팩)의 클립을 뒤에 넣어, 같은 이름이면 새 팩 것을 씁니다.
            foreach (var p in fbx.OrderBy(p => Path.GetFileName(p).Contains("@") ? 0 : 1))
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                    if (!c.name.StartsWith("__preview__")) { clips[c.name] = c; fromPack[c] = !Path.GetFileName(p).Contains("@"); }
            // 이름이 정확히 같은 것을 먼저, 그다음 포함하는 것(뒤로 걷기·옆걸음 제외)을 고릅니다.
            AnimationClip Find(params string[] keys)
            {
                foreach (var k in keys)
                {
                    var hit = clips.Values.FirstOrDefault(c => c.name.ToLower() == k);
                    if (hit != null) return hit;
                }
                foreach (var k in keys)
                {
                    var hit = clips.Values.Where(c => !c.name.ToLower().Contains("back"))
                        .OrderBy(c => c.name.Length).FirstOrDefault(c => c.name.ToLower().Contains(k));
                    if (hit != null) return hit;
                }
                return null;
            }
            var walk = Find("walking", "rifle walk", "walk", "strafing", "strafe", "run");
            var idle = Find("rifle aiming idle", "rifle idle", "idle") ?? Find("stop") ?? walk;
            var die = Find("rifle death", "death", "dying", "die");
            var crouch = Find("crouch idle", "crouching idle", "rifle crouch idle", "kneel", "crouch");
            if (walk == null) walk = idle ?? clips.Values.FirstOrDefault();

            // 3) 애니메이터 컨트롤러
            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            // 이동 동작 고르기.
            // Mixamo "Pro Rifle Pack"처럼 walk/run/sprint 8방향 세트가 있으면 그것만, 없으면 이동하는 반복 동작 중에서 방향별로 하나씩.
            // 2D 블렌드 트리: MoveX(오른쪽 +), MoveZ(앞 +) 는 몸 기준 속도(m/s), 각 동작은 자기 이동 속도 위치에 놓습니다.
            bool Loc(AnimationClip c) { string n = c.name.ToLower(); return c.isLooping && !n.Contains("jump") && !n.Contains("stop") && !n.Contains("turn"); }
            bool StartsAny(AnimationClip c, params string[] ps) => ps.Any(x => c.name.ToLower().StartsWith(x));
            var proMove = clips.Values.Where(c => Loc(c) && StartsAny(c, "walk ", "run ", "sprint ") && !c.name.ToLower().Contains("crouch")).OrderBy(c => c.name).ToList();
            var dirClips = new List<AnimationClip>();
            if (proMove.Count >= 8) dirClips = proMove;
            else
                foreach (var c in clips.Values.OrderBy(c => fromPack[c] ? 0 : 1).ThenBy(c => c.name))
                {
                    if (!Loc(c) || c.name.ToLower().Contains("crouch")) continue;
                    var v = MoveVec(c);
                    if (v.magnitude < 0.3f) continue;
                    // 같은 방향·비슷한 빠르기의 동작이 이미 있으면 건너뜀
                    if (dirClips.Any(o => { var w = MoveVec(o);
                            return Vector2.Angle(v, w) < 20f && Mathf.Abs(v.magnitude - w.magnitude) < 0.35f * w.magnitude; })) continue;
                    dirClips.Add(c);
                }
            var crouchMove = clips.Values.Where(c => Loc(c) && c.name.ToLower().Contains("crouch") && c.name.ToLower().Contains("walk")).OrderBy(c => c.name).ToList();
            bool blend = dirClips.Count >= 3, cblend = crouchMove.Count >= 3;
            if (blend || cblend)
            {
                ctrl.AddParameter("MoveX", AnimatorControllerParameterType.Float);
                ctrl.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            }
            if (cblend) { ctrl.AddParameter("CrouchMove", AnimatorControllerParameterType.Bool); ctrl.AddParameter("MoveAnim", AnimatorControllerParameterType.Float); }

            // 사망: 맞은 방향·헤드샷별 (DieType 0 앞 1 뒤 2 오른쪽 3 왼쪽 4 앞 헤드샷 5 뒤 헤드샷 6 웅크려 헤드샷)
            var dieFront = Find("death from the front", "death from front", "rifle death") ?? die;
            var dieKinds = new[]
            {
                dieFront,
                Find("death from the back", "death from back"),
                Find("death from right", "death from the right"),
                Find("death from left", "death from the left"),
                Find("death from front headshot", "headshot front"),
                Find("death from back headshot", "headshot back"),
                Find("death crouching headshot front", "crouching death", "crouch death"),
            };
            bool mirrorLeft = dieKinds[3] == null && dieKinds[2] != null;   // 왼쪽이 없으면 오른쪽을 좌우 반전
            if (mirrorLeft) dieKinds[3] = dieKinds[2];
            bool dieVar = dieKinds.Skip(1).Count(c => c != null) >= 2;
            if (die == null) die = dieFront;
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            if (dieVar) ctrl.AddParameter("DieType", AnimatorControllerParameterType.Int);
            if (crouch != null) ctrl.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            var sm = ctrl.layers[0].stateMachine;
            var sIdle = sm.AddState("Idle"); sIdle.motion = idle;
            if (idle == walk) sIdle.speed = 0f; // 대기 클립이 없으면 걷기 첫 자세로 멈춤
            var sWalk = sm.AddState("Walk"); sWalk.motion = walk;
            if (blend) sWalk.motion = Tree(ctrl, "Move", idle, dirClips);
            sm.defaultState = sIdle;
            Tr(sIdle, sWalk, AnimatorConditionMode.Greater, "Speed", 0.3f);
            Tr(sWalk, sIdle, AnimatorConditionMode.Less, "Speed", 0.3f);
            if (cblend)
            {
                // 엄폐물로 다가갈 때 웅크려 걷기. 걸음 빠르기는 MoveAnim(실제 속도 / 동작 속도)으로 맞춥니다.
                var sCW = sm.AddState("CrouchWalk");
                sCW.motion = Tree(ctrl, "CrouchMove", Find("idle crouching aiming", "idle crouching") ?? crouch, crouchMove);
                sCW.speedParameterActive = true; sCW.speedParameter = "MoveAnim";
                foreach (var s in new[] { sIdle, sWalk })
                {
                    var t = s.AddTransition(sCW); t.hasExitTime = false; t.duration = 0.25f;
                    t.AddCondition(AnimatorConditionMode.If, 0, "CrouchMove");
                }
                var b1 = sCW.AddTransition(sWalk); b1.hasExitTime = false; b1.duration = 0.25f;
                b1.AddCondition(AnimatorConditionMode.IfNot, 0, "CrouchMove"); b1.AddCondition(AnimatorConditionMode.Greater, 0.3f, "Speed");
                var b2 = sCW.AddTransition(sIdle); b2.hasExitTime = false; b2.duration = 0.25f;
                b2.AddCondition(AnimatorConditionMode.IfNot, 0, "CrouchMove"); b2.AddCondition(AnimatorConditionMode.Less, 0.3f, "Speed");
            }
            if (crouch != null)
            {
                var sCrouch = sm.AddState("Crouch"); sCrouch.motion = crouch;
                foreach (var s in sm.states.Select(x => x.state).Where(x => x != sCrouch))
                {
                    var t = s.AddTransition(sCrouch); t.hasExitTime = false; t.duration = 0.3f;
                    t.AddCondition(AnimatorConditionMode.If, 0, "Crouch");
                }
                var back = sCrouch.AddTransition(sIdle); back.hasExitTime = false; back.duration = 0.25f;
                back.AddCondition(AnimatorConditionMode.IfNot, 0, "Crouch");
            }
            if (dieVar)
            {
                for (int k = 0; k < dieKinds.Length; k++)
                {
                    var clip = dieKinds[k] ?? (k == 6 ? dieKinds[4] : null) ?? (k == 5 ? dieKinds[1] : null) ?? dieFront;
                    if (clip == null) continue;
                    var sDie = sm.AddState("Die" + k); sDie.motion = clip;
                    if (k == 3 && mirrorLeft) sDie.mirror = true;
                    var t = sm.AddAnyStateTransition(sDie);
                    t.hasExitTime = false; t.duration = 0.1f; t.canTransitionToSelf = false;
                    t.AddCondition(AnimatorConditionMode.If, 0, "Die");
                    t.AddCondition(AnimatorConditionMode.Equals, k, "DieType");
                }
            }
            else if (die != null)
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
            // 캐릭터 FBX가 크면(텍스처가 들어 있는 Mixamo 캐릭터는 100MB가 넘음, GitHub 한도 100MB)
            // 메시·재질·텍스처(2048로 줄임)·아바타를 따로 저장해 프리팹이 FBX를 참조하지 않게 합니다.
            bool baked = new FileInfo(charPath).Length > 40L * 1024 * 1024;
            if (baked) avatar = Bake(model, charPath, avatar);
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.avatar = avatar; anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var b = Bounds(model);
            float scale = b.size.y > 0.01f ? Height / b.size.y : 1f;
            model.transform.localScale *= scale;
            b = Bounds(model);
            model.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);

            // 총과 헬멧은 T자세가 아니라 대기(총 겨눔) 첫 자세에 맞춰 붙입니다 (손이 앞을 향한 자세)
            PoseWith(anim, idle ?? walk);
            b = Bounds(model);
            model.transform.localPosition -= new Vector3(0, b.min.y, 0);
            var gunMat = Mat("EnemyGun", new Color(0.1f, 0.1f, 0.11f), 0.45f);
            var helmetMat = Mat("EnemyHelmet", new Color(0.26f, 0.28f, 0.2f), 0.15f);
            var hand = FindBone(model.transform, "RightHand");
            if (hand != null) AttachRifle(hand, FindBone(model.transform, "LeftHand"), root.transform, gunMat);
            var head = FindBone(model.transform, "Head");
            if (head != null && !baked) AttachHelmet(head, helmetMat);   // 텍스처 캐릭터(군인)는 자기 헬멧이 있음

            // 웅크린 자세의 머리·오른손 높이(게임의 눈높이·피격 판정 확인용)
            if (crouch != null && head != null)
            {
                float hs = head.position.y, gs = hand != null ? hand.position.y : 0;
                var g = PlayableGraph.Create("crouchPose");
                var o = AnimationPlayableOutput.Create(g, "out", anim);
                var cp = AnimationClipPlayable.Create(g, crouch); o.SetSourcePlayable(cp);
                cp.SetTime(crouch.length); g.Evaluate(0f);
                // 게임이 눈높이·총구·피격 판정을 이만큼 내립니다
                var drop = new GameObject("CrouchDrop").transform; drop.SetParent(root.transform, false);
                drop.localPosition = new Vector3(0, Mathf.Max(0, hs - head.position.y), 0);
                Debug.Log($"[FPS Strike] 웅크림 자세 높이: 머리 {hs:0.00} -> {head.position.y:0.00}m, 오른손 {gs:0.00} -> {(hand != null ? hand.position.y : 0):0.00}m");
                g.Destroy();
                PoseWith(anim, idle ?? walk);
            }
            if (cblend)
            {
                // 게임이 웅크려 걷기 동작의 빠르기를 맞출 때 쓰는 기준 속도(앞으로 걷는 동작)
                var fwd = crouchMove.Select(MoveVec).Where(v => v.y > 0.1f && Mathf.Abs(v.x) < 0.1f).Select(v => v.magnitude).DefaultIfEmpty(1.1f).First();
                var m = new GameObject("CrouchWalkSpeed").transform; m.SetParent(root.transform, false);
                m.localPosition = new Vector3(0, fwd, 0);
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            // 1인칭 팔: 저장된 프리팹(대기 자세)에서 떼어 냄. 애니메이터로 막 바꾼 자세는 BakeMesh에 늦게 반영되므로 저장본을 씁니다.
            {
                var inst = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
                BakeArms(inst.transform.Find("Model").gameObject, inst.transform);
                Object.DestroyImmediate(inst);
            }
            if (baked)
            {
                bool refs = AssetDatabase.GetDependencies(PrefabPath, true).Contains(charPath);
                Debug.Log("[FPS Strike] 캐릭터를 " + BakedDir + " 에 따로 저장했습니다. 프리팹이 " + Path.GetFileName(charPath) +
                          (refs ? " 을 아직 참조합니다(확인 필요)." : " 을 참조하지 않으므로 그 FBX는 저장소에 올리지 않아도 됩니다(.gitignore)."));
            }
            AssetDatabase.SaveAssets();

            var moves = string.Join(", ", clips.Values.OrderBy(c => c.name).Select(c => $"{c.name} {c.averageSpeed.magnitude:0.00}m/s"));
            Debug.Log("[FPS Strike] 동작별 루트 이동 속도(0이면 제자리): " + moves);
            string msg = "[FPS Strike] Mixamo 적 모델을 만들었습니다: " + PrefabPath +
                         $" (캐릭터 {Path.GetFileName(charPath)}, 대기 {idle?.name}, 걷기 {(blend ? "방향 블렌드[" + string.Join(", ", dirClips.Select(c => c.name + " " + MoveVec(c).ToString("0.0"))) + "]" : walk?.name)}, " +
                         $"웅크려 걷기 {(cblend ? string.Join(", ", crouchMove.Select(c => c.name + " " + MoveVec(c).ToString("0.0"))) : "없음")}, " +
                         $"사망 종류 {(dieVar ? string.Join(" / ", dieKinds.Select((c, k) => k + ":" + (c?.name ?? "-"))) : "1")}, 사망 {die?.name ?? "없음"}, 웅크림 {crouch?.name ?? "없음"}, 배율 {scale:0.###})";
            Debug.Log(msg);
            return msg;
        }

        const string BakedDir = Dir + "/Baked";
        const string ArmsPath = ModelsDir + "/Arms.prefab";

        /// <summary>
        /// 1인칭 팔: 총을 든 대기 자세의 캐릭터 메시에서 양쪽 아래팔·손 삼각형만 떼어 고정 메시로 저장합니다.
        /// 좌표계: 총 방향(오른손 -> 왼손)이 +Z, 위가 +Y, 원점은 손바닥 가운데.
        /// Arms.prefab: R_Hand, L_Hand(손, 원점 = 손바닥) 와 R_Wrist/L_Wrist(손목 위치, 손바닥 기준) 아래 Forearm.
        /// 게임은 손을 총 손잡이에 두고, 아래팔은 손목을 축으로 돌려 정조준 때 화면 아래로 뺍니다.
        /// </summary>
        static string BakeArms(GameObject model, Transform root)
        {
            Transform B(string n) => FindBone(model.transform, n);
            var rh = B("RightHand"); var lh = B("LeftHand"); var rm = B("RightHandMiddle1"); var lm = B("LeftHandMiddle1");
            var smrs = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null).ToArray();
            if (rh == null || lh == null || rm == null || lm == null || smrs.Length == 0) return "팔: 뼈를 찾지 못함";
            var gunRot = Quaternion.LookRotation((lh.position - rh.position).normalized, root.up);
            var inv = Quaternion.Inverse(gunRot);
            var palmR = (rh.position + rm.position) * 0.5f; var palmL = (lh.position + lm.position) * 0.5f;

            EnsureFolder(BakedDir);
            var go = new GameObject("Arms");
            foreach (var side in new[] { "Right", "Left" })
            {
                string sd = side == "Right" ? "R" : "L";
                var palm = side == "Right" ? palmR : palmL; var wrist = side == "Right" ? rh.position : lh.position;
                // 총 겨눈 자세의 아래팔은 옆으로 벌어져 있어 1인칭에서는 잘린 팔꿈치가 화면에 보입니다.
                // 손목을 축으로 아래팔을 카메라 쪽(뒤·아래)으로 돌려 팔꿈치가 화면 밖으로 나가게 합니다.
                var elbow = B(side + "ForeArm");
                var faDir = inv * (elbow.position - wrist).normalized;
                var faWant = new Vector3(side == "Right" ? 0.28f : -0.32f, -0.5f, -0.82f).normalized;
                var faRot = Quaternion.FromToRotation(faDir, faWant);
                var handGo = new GameObject(sd + "_Hand"); handGo.transform.SetParent(go.transform, false);
                var wristGo = new GameObject(sd + "_Wrist"); wristGo.transform.SetParent(go.transform, false);
                wristGo.transform.localPosition = inv * (wrist - palm);
                var faGo = new GameObject(sd + "_Forearm"); faGo.transform.SetParent(wristGo.transform, false);
                foreach (var smr in smrs)
                {
                    var bm = new Mesh(); smr.BakeMesh(bm, false);
                    var bones = smr.bones; var bw = smr.sharedMesh.boneWeights;
                    int Part(int v)   // 0 없음, 1 손, 2 아래팔
                    {
                        string n = bones[bw[v].boneIndex0] != null ? bones[bw[v].boneIndex0].name : "";
                        int c = n.IndexOf(':'); if (c >= 0) n = n.Substring(c + 1);
                        if (n.StartsWith(side + "Hand")) return 1;
                        if (n == side + "ForeArm") return 2;
                        return 0;
                    }
                    var parts = new int[bw.Length];
                    for (int v = 0; v < bw.Length; v++) parts[v] = Part(v);
                    var vs = bm.vertices; var ns = bm.normals; var uv = bm.uv;
                    var tr = smr.transform;
                    foreach (int want in new[] { 1, 2 })
                    {
                        var origin = want == 1 ? palm : wrist;
                        var map = new Dictionary<int, int>(); var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>();
                        var subs = new List<List<int>>();
                        for (int sub = 0; sub < bm.subMeshCount; sub++)
                        {
                            var tris = bm.GetTriangles(sub); var keep = new List<int>();
                            for (int t = 0; t < tris.Length; t += 3)
                            {
                                int a = parts[tris[t]], b2 = parts[tris[t + 1]], c2 = parts[tris[t + 2]];
                                if (a == 0 || b2 == 0 || c2 == 0) continue;
                                int hands = (a == 1 ? 1 : 0) + (b2 == 1 ? 1 : 0) + (c2 == 1 ? 1 : 0);
                                if ((hands >= 2 ? 1 : 2) != want) continue;
                                for (int k = 0; k < 3; k++)
                                {
                                    int vi = tris[t + k];
                                    if (!map.TryGetValue(vi, out int ni))
                                    {
                                        ni = nv.Count; map[vi] = ni;
                                        var lv = inv * (tr.position + tr.rotation * vs[vi] - origin);
                                        var ln = inv * (tr.rotation * ns[vi]);
                                        if (want == 2) { lv = faRot * lv; ln = faRot * ln; }
                                        nv.Add(lv); nn.Add(ln);
                                        nu.Add(vi < uv.Length ? uv[vi] : Vector2.zero);
                                    }
                                    keep.Add(ni);
                                }
                            }
                            subs.Add(keep);
                        }
                        if (nv.Count == 0) continue;
                        var m = new Mesh { name = sd + (want == 1 ? "_Hand" : "_Forearm") };
                        m.SetVertices(nv); m.SetNormals(nn); m.SetUVs(0, nu);
                        var mats = new List<Material>(); int si = 0;
                        m.subMeshCount = subs.Count(x => x.Count > 0);
                        for (int sub = 0; sub < subs.Count; sub++)
                        {
                            if (subs[sub].Count == 0) continue;
                            m.SetTriangles(subs[sub], si++);
                            mats.Add(smr.sharedMaterials[Mathf.Min(sub, smr.sharedMaterials.Length - 1)]);
                        }
                        m.RecalculateBounds(); m.RecalculateTangents();
                        string mp = BakedDir + "/Arms_" + m.name + "_" + smr.name + ".asset";
                        AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(m, mp);
                        var part = new GameObject(smr.name); part.transform.SetParent(want == 1 ? handGo.transform : faGo.transform, false);
                        part.AddComponent<MeshFilter>().sharedMesh = m;
                        var mr = part.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray();
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                    }
                    Object.DestroyImmediate(bm);
                }
            }
            PrefabUtility.SaveAsPrefabAsset(go, ArmsPath);
            int tri = go.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length / 3);
            Object.DestroyImmediate(go);
            string msg = $"팔 {ArmsPath} (삼각형 {tri}개, 오른손목 {inv * (rh.position - palmR)}, 왼손목 {inv * (lh.position - palmL)})";
            Debug.Log("[FPS Strike] " + msg);
            return msg;
        }

        static Avatar Bake(GameObject model, string charPath, Avatar avatar)
        {
            EnsureFolder(BakedDir);
            string texDir = BakedDir + "/Textures";
            EnsureFolder(texDir);
            var mi = (ModelImporter)AssetImporter.GetAtPath(charPath);
            mi.ExtractTextures(texDir);
            AssetDatabase.Refresh();
            mi.SaveAndReimport();

            var used = new HashSet<string>();
            Texture2D Tex(Material src, string prop, bool normal)
            {
                if (src == null || !src.HasProperty(prop)) return null;
                var t = src.GetTexture(prop) as Texture2D;
                if (t == null) return null;
                string p = AssetDatabase.GetAssetPath(t);
                if (!p.StartsWith(texDir)) return t;
                if (used.Add(p)) Shrink(p, 2048, normal);
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = Object.Instantiate(smr.sharedMesh);
                string mp = BakedDir + "/" + smr.name + "_mesh.asset";
                AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
                smr.sharedMesh = mesh;
                var mats = smr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var o = mats[i]; if (o == null) continue;
                    string matPath = BakedDir + "/" + o.name.Replace("/", "_") + ".mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, matPath); }
                    // Mixamo 군인 텍스처는 아주 어두워(검은 위장복) 게임 조명에서 실루엣만 보이므로 밝게 곱합니다
                    var oc = o.HasProperty("_Color") ? o.color : Color.white;
                    m.color = new Color(oc.r * 1.8f, oc.g * 1.8f, oc.b * 1.8f, 1f);
                    m.mainTexture = Tex(o, "_MainTex", false);
                    var n = Tex(o, "_BumpMap", true);
                    m.SetTexture("_BumpMap", n); if (n != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
                    var em = Tex(o, "_EmissionMap", false);
                    if (em != null) { m.SetTexture("_EmissionMap", em); m.SetColor("_EmissionColor", Color.white); m.EnableKeyword("_EMISSION"); }
                    m.SetFloat("_Metallic", 0f); m.SetFloat("_Glossiness", 0.25f);
                    EditorUtility.SetDirty(m);
                    mats[i] = m;
                }
                smr.sharedMaterials = mats;
            }
            // 쓰지 않는 텍스처(Specular, Glossiness 등)는 지움
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { texDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (!used.Contains(p)) AssetDatabase.DeleteAsset(p);
            }
            var av = Object.Instantiate(avatar); av.name = "EnemyAvatar";
            string ap = BakedDir + "/EnemyAvatar.asset";
            AssetDatabase.DeleteAsset(ap); AssetDatabase.CreateAsset(av, ap);
            AssetDatabase.SaveAssets();
            return av;
        }

        /// <summary>텍스처 파일을 최대 size로 줄여 다시 저장합니다(원본 PNG에서 읽음).</summary>
        static void Shrink(string path, int size, bool normal)
        {
            var src = new Texture2D(2, 2);
            src.LoadImage(File.ReadAllBytes(path));
            if (src.width > size || src.height > size)
            {
                float k = (float)size / Mathf.Max(src.width, src.height);
                int w = Mathf.RoundToInt(src.width * k), h = Mathf.RoundToInt(src.height * k);
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                Graphics.Blit(src, rt);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var dst = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                dst.ReadPixels(new Rect(0, 0, w, h), 0, 0); dst.Apply();
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                File.WriteAllBytes(path, dst.EncodeToPNG());
                Object.DestroyImmediate(dst);
            }
            Object.DestroyImmediate(src);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.maxTextureSize = size;
            if (normal) ti.textureType = TextureImporterType.NormalMap;
            ti.SaveAndReimport();
        }

        /// <summary>몸 기준 이동 속도(x 오른쪽, y 앞). 제자리(In Place)로 받은 동작은 이름(forward/backward/left/right)과 걸음 종류로 정합니다.</summary>
        static Vector2 MoveVec(AnimationClip c)
        {
            var v = new Vector2(c.averageSpeed.x, c.averageSpeed.z);
            if (v.magnitude >= 0.3f) return v;
            string n = c.name.ToLower();
            float x = (n.Contains("right") ? 1 : 0) - (n.Contains("left") ? 1 : 0);
            float z = (n.Contains("forward") ? 1 : 0) - (n.Contains("backward") ? 1 : 0);
            if (x == 0 && z == 0) return v;
            float sp = n.Contains("sprint") ? 5.5f : n.Contains("run") ? 3.5f : n.Contains("crouch") ? 1.1f : 1.5f;
            return new Vector2(x, z).normalized * sp;
        }

        static BlendTree Tree(AnimatorController ctrl, string name, AnimationClip center, List<AnimationClip> list)
        {
            var tree = new BlendTree { name = name, blendType = BlendTreeType.FreeformDirectional2D, blendParameter = "MoveX", blendParameterY = "MoveZ", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, ctrl);
            if (center != null) tree.AddChild(center, Vector2.zero);
            foreach (var c in list) tree.AddChild(c, MoveVec(c));
            return tree;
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
            // 한 번만 재생(마지막 자세 유지): 사망, 멈춤, 점프, "Idle To Crouch" 같은 자세 전환
            bool once = low.Contains("dying") || low.Contains("death") || low.Contains("die") || low.Contains("stop") || low.Contains("jump") || low.Contains(" to ");
            for (int i = 0; i < defs.Length; i++)
            {
                var c = defs[i];
                c.name = defs.Length == 1 ? name : name + "_" + i;
                c.loopTime = !once;
                // 회전·높이는 포즈에 굽고, 앞뒤·좌우 이동은 루트 움직임으로 빼서 버립니다(applyRootMotion=false).
                // 그래서 "In Place"가 아닌 걷기·달리기 동작도 제자리에서 재생됩니다 (게임 코드가 적을 옮김).
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                c.lockRootHeightY = true; c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = false; c.keepOriginalPositionXZ = false;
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

        static void AttachRifle(Transform hand, Transform leftHand, Transform prefabRoot, Material m)
        {
            // 손 위치에서, 총을 든 자세면 오른손 -> 왼손 방향(총열 방향)으로, 아니면 캐릭터 앞(+Z)으로 맞춘 뒤 손에 붙입니다.
            var gun = new GameObject("Gun").transform;
            gun.SetParent(hand, false);
            gun.position = hand.position;
            gun.rotation = prefabRoot.rotation; // 앞 = +Z, 위 = +Y
            if (leftHand != null)
            {
                var d = leftHand.position - hand.position;
                // 두 손이 앞뒤로 15cm 이상 떨어져 있고 앞을 향할 때만(총을 두 손으로 든 자세)
                if (d.magnitude > 0.15f && Vector3.Dot(d.normalized, prefabRoot.forward) > 0.5f)
                    gun.rotation = Quaternion.LookRotation(d.normalized, prefabRoot.up);
            }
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
