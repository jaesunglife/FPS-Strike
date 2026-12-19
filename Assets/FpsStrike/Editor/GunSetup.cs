using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FpsStrike.EditorTools
{
    /// <summary>
    /// Asset Store "Low Poly Weapon Series V 1"(CASTLE BRAVO)의 총으로 1인칭 총 프리팹을 만듭니다.
    /// 메뉴: FPS Strike > 에셋 스토어 총 모델 설정
    /// 배치: Unity -batchmode -quit -projectPath . -executeMethod FpsStrike.EditorTools.GunSetup.Run
    ///
    /// Resources/FpsStrike/Models/Rifle|Pistol|Shotgun.prefab 을 만듭니다 (코드가 자동으로 불러 씀).
    /// - 총구 +Z, 손잡이(Grip) 중심을 코드의 오른손 위치에 맞춤, 크기 조정
    /// - 총구 끝에 "Muzzle", 조준선 위치에 "Sight" (도트 조준경이면 렌즈 가운데, 아니면 가늠자 위)
    /// - 렌즈의 흰 반투명 재질을 거의 투명한 유리로 바꾸고, 렌즈 가운데에 빨간 점을 넣음
    /// 원하는 총을 바꾸려면 아래 Guns 표의 프리팹 이름을 고치면 됩니다.
    /// </summary>
    public static class GunSetup
    {
        const string Pack = "Assets/Low Poly Weapon Series V 1";
        const string OutDir = "Assets/FpsStrike/Resources/FpsStrike/Models";
        const string MatDir = "Assets/FpsStrike/Art/Guns";

        struct Spec
        {
            public string name, prefab; public float scale; public Vector3 hand;
            public Spec(string n, string p, float s, Vector3 h) { name = n; prefab = p; scale = s; hand = h; }
        }

        // 코드(GameModels.cs)의 오른손 위치에 손잡이를 맞춥니다.
        static readonly Spec[] Guns =
        {
            new Spec("Rifle", "AR_X_PreSet", 0.75f, new Vector3(0f, -0.07f, -0.06f)),
            new Spec("Pistol", "Pistol_R", 0.62f, new Vector3(0f, -0.06f, -0.01f)),
            new Spec("Shotgun", "ShotGun_P_PreSet", 0.72f, new Vector3(0f, -0.07f, -0.08f)),
        };

        [MenuItem("FPS Strike/에셋 스토어 총 모델 설정", priority = 6)]
        public static void Menu() => EditorUtility.DisplayDialog("FPS Strike", Run(), "확인");

        public static string Run()
        {
            if (!AssetDatabase.IsValidFolder(Pack))
            {
                string m = "[FPS Strike] " + Pack + " 가 없습니다. Package Manager > My Assets 에서 Low Poly Weapon Series V 1 을 Import 하세요.";
                Debug.LogWarning(m); return m;
            }
            EnsureFolder(OutDir); EnsureFolder(MatDir);
            var lens = Mat("GunLens", "Standard", new Color(0.6f, 0.8f, 0.85f, 0.1f), true);
            var dot = Mat("GunRedDot", "Unlit/Color", new Color(1f, 0.08f, 0.05f, 1f), false);

            var log = new System.Text.StringBuilder("[FPS Strike] 총 프리팹:");
            foreach (var g in Guns)
            {
                string src = AssetDatabase.FindAssets(g.prefab + " t:Prefab", new[] { Pack })
                    .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == g.prefab);
                if (src == null) { log.Append(" " + g.name + "=없음(" + g.prefab + ")"); continue; }

                var root = new GameObject(g.name);
                var model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(src), root.transform, false);
                model.name = g.prefab;
                model.transform.localScale = Vector3.one * g.scale;
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var c in model.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c);

                // 손잡이 중심을 오른손 위치로
                var grip = model.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name.EndsWith("_Grip"));
                var trig = model.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name.EndsWith("_Trigger"));
                Vector3 gc = grip != null ? grip.bounds.center
                           : trig != null ? trig.bounds.center + new Vector3(0, -0.04f, -0.06f) * g.scale   // 손잡이가 따로 없으면 방아쇠 뒤 아래
                           : Vector3.zero;
                model.transform.localPosition = g.hand - gc;

                var all = Bounds(model);
                // 총구: 가장 앞(최대 z), 높이는 총열(또는 소염기/소음기) 중심
                var barrel = model.GetComponentsInChildren<Renderer>()
                    .Where(r => r.name.Contains("Muzzle") || r.name.EndsWith("_Barrel"))
                    .OrderByDescending(r => r.bounds.max.z).FirstOrDefault();
                var mz = new GameObject("Muzzle").transform; mz.SetParent(root.transform, false);
                mz.localPosition = new Vector3(0, barrel != null ? barrel.bounds.center.y : all.center.y, all.max.z);

                // 조준점: 렌즈가 있으면 렌즈 가운데, 없으면 총 위쪽(가늠자 높이)
                var sight = new GameObject("Sight").transform; sight.SetParent(root.transform, false);
                var lensR = model.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.sharedMaterials.Any(m => m != null && m.name.Contains("Lens")));
                if (lensR != null)
                {
                    var lc = lensR.bounds.center;
                    sight.localPosition = new Vector3(0, lc.y, lc.z);
                    lensR.sharedMaterials = lensR.sharedMaterials.Select(m => m != null && m.name.Contains("Lens") ? lens : m).ToArray();
                    var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(d.GetComponent<Collider>());
                    d.name = "RedDot"; d.transform.SetParent(sight, false);
                    d.transform.localPosition = new Vector3(0, 0, 0.004f);
                    d.transform.localScale = Vector3.one * 0.0022f;
                    d.GetComponent<Renderer>().sharedMaterial = dot;
                }
                else sight.localPosition = new Vector3(0, all.max.y + 0.002f, all.center.z);

                string outPath = OutDir + "/" + g.name + ".prefab";
                log.Append($" {g.name}={g.prefab}(x{g.scale}, 길이 {all.size.z:0.00}m, 총구 z{mz.localPosition.z:0.00}, 조준점 y{sight.localPosition.y:0.000} z{sight.localPosition.z:0.000})");
                PrefabUtility.SaveAsPrefabAsset(root, outPath);
                Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
            // 커밋에 필요한 파일 목록
            var deps = AssetDatabase.GetDependencies(Guns.Select(g => OutDir + "/" + g.name + ".prefab").Where(File.Exists).ToArray(), true)
                .Where(p => p.StartsWith(Pack)).OrderBy(p => p);
            Debug.Log("[FPS Strike] 총 프리팹이 쓰는 패키지 파일:\n" + string.Join("\n", deps));
            string msg = log.ToString();
            Debug.Log(msg);
            return msg;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        static Material Mat(string name, string shader, Color c, bool transparent)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            m.color = c;
            if (transparent)
            {
                // Standard 셰이더 Fade 모드
                m.SetFloat("_Mode", 2); m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0); m.EnableKeyword("_ALPHABLEND_ON");
                m.DisableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.SetFloat("_Glossiness", 0.9f);
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(m);
            return m;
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
