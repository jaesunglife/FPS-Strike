using System.Collections.Generic;
using UnityEngine;

namespace FpsStrike
{
    /// <summary>충돌용 상자 (축 정렬).</summary>
    public struct Box
    {
        public float x0, x1, y0, y1, z0, z1;
    }

    /// <summary>
    /// 맵 "붉은 정유소": 해 질 녘 사막의 정유 기지. 벽, 벙커, 컨테이너, 상자, 모래주머니, 연료 탱크.
    /// 물리 엔진 없이 축 정렬 상자로 충돌과 사격 판정을 직접 계산합니다.
    /// </summary>
    public partial class Game
    {
        public const float ARENA = 45f;
        public readonly List<Box> boxes = new List<Box>();
        Transform worldRoot;
        Material mConc, mCrate, mSand, mMetal, mDark, mStripe, mGround;
        Material[] mCont;
        readonly List<Transform> flames = new List<Transform>();

        Vector2[] pickupSpots;
        static readonly Vector2[] refinerySpots = {
            new Vector2(0, -7), new Vector2(0, 7), new Vector2(-24, 0), new Vector2(24, 0), new Vector2(-36, -38),
            new Vector2(36, 38), new Vector2(38, -38), new Vector2(-38, 38), new Vector2(-16, -16), new Vector2(16, 16) };

        Light sunLight;
        bool worldMatsReady;

        /// <summary>하늘, 안개, 주변광, 해를 한 번에 설정합니다.</summary>
        void Atmos(Color skyTint, Color skyGround, float exposure, float atmo, Color fogCol, float fogStart, float fogEnd,
                   Color ambSky, Color ambEq, Color ambGround, Color sunCol, float sunInt, Vector3 sunEuler)
        {
            var skyShader = Shader.Find("Skybox/Procedural");
            var skyMat = Resources.Load<Material>("FpsStrike/Sky");
            if (skyMat == null && skyShader != null) skyMat = new Material(skyShader);
            if (skyMat != null)
            {
                skyMat = new Material(skyMat);
                if (skyMat.HasProperty("_SunSize")) skyMat.SetFloat("_SunSize", 0.05f);
                if (skyMat.HasProperty("_AtmosphereThickness")) skyMat.SetFloat("_AtmosphereThickness", atmo);
                if (skyMat.HasProperty("_SkyTint")) skyMat.SetColor("_SkyTint", skyTint);
                if (skyMat.HasProperty("_GroundColor")) skyMat.SetColor("_GroundColor", skyGround);
                if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", exposure);
                RenderSettings.skybox = skyMat;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.fogColor = fogCol;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGround;

            if (sunLight == null)
            {
                var sunGo = new GameObject("Sun");
                sunLight = sunGo.AddComponent<Light>();
                sunLight.type = LightType.Directional;
                sunLight.shadows = LightShadows.Soft;
                sunLight.shadowStrength = 0.8f;
                RenderSettings.sun = sunLight;
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l != sunLight && l.type == LightType.Directional) l.enabled = false;
            }
            sunLight.color = sunCol;
            sunLight.intensity = sunInt;
            sunLight.transform.rotation = Quaternion.Euler(sunEuler);
            DynamicGI.UpdateEnvironment();
        }

        void InitWorldMats()
        {
            if (worldMatsReady) return;
            worldMatsReady = true;
            mGround = Gfx.Lit(Color.white, Gfx.Ground());
            mConc = Gfx.Lit(Color.white, Gfx.Concrete());
            mCrate = Gfx.Lit(Color.white, Gfx.Crate());
            mSand = Gfx.Lit(Color.white, Gfx.Sandbag());
            mMetal = Gfx.Lit(Color.white, Gfx.Metal(), 0.25f);
            mDark = Gfx.Lit(new Color(0.16f, 0.17f, 0.18f));
            mStripe = Gfx.Lit(new Color(0.85f, 0.65f, 0.12f));
            var ct = Gfx.Container();
            int[] cc = { 0x2f6e8c, 0xa8432a, 0x4f7a3a, 0xc98a2a, 0x6b6f75 };
            mCont = new Material[cc.Length];
            for (int i = 0; i < cc.Length; i++)
                mCont[i] = Gfx.Lit(new Color(((cc[i] >> 16) & 255) / 255f, ((cc[i] >> 8) & 255) / 255f, (cc[i] & 255) / 255f), ct, 0.2f);
        }

        /// <summary>스테이지 번호에 맞는 맵을 만듭니다. 0 붉은 정유소, 1 안개 숲, 2 폐허 도심.</summary>
        void BuildWorld(int stageIdx = 0)
        {
            worldRoot = new GameObject("World").transform;
            InitWorldMats();
            if (stageIdx == 1) { BuildForest(); return; }
            if (stageIdx == 2) { BuildCity(); return; }

            // 해 질 녘 사막
            Atmos(new Color(0.55f, 0.45f, 0.5f), new Color(0.35f, 0.24f, 0.2f), 1.25f, 1.6f, new Color(0.66f, 0.45f, 0.36f), 35, 170,
                  new Color(0.52f, 0.58f, 0.72f), new Color(0.62f, 0.45f, 0.36f), new Color(0.32f, 0.22f, 0.16f),
                  new Color(1f, 0.77f, 0.55f), 1.25f, new Vector3(14f, 35f, 0f));
            pickupSpots = refinerySpots;

            // 바닥
            var g = Gfx.Obj("Ground", Gfx.BoxMesh(400, 0.2f, 400, 5f), mGround, worldRoot, new Vector3(0, -0.1f, 0), Vector3.one);
            g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 외곽 벽
            const float WH = 4.5f;
            float L = ARENA * 2 + 4;
            Wall(0, -ARENA - 1, L, 2); Wall(0, ARENA + 1, L, 2); Wall(-ARENA - 1, 0, 2, L); Wall(ARENA + 1, 0, 2, L);
            void Wall(float x, float z, float w, float d)
            {
                AddBox(x, z, w, d, WH, mConc, 0, true, 4.5f);
                AddBox(x, z, w + 0.3f, d + 0.3f, 0.35f, mStripe, WH, false);
            }

            // 중앙 통제 벙커
            AddBox(0, 0, 10, 8, 4.2f, mConc, 0, true, 4.2f);
            AddBox(0, 0, 10.6f, 8.6f, 0.4f, mDark, 4.2f, false);
            AddBox(2.5f, 2, 1.2f, 1.2f, 1.4f, mMetal, 4.6f, false);
            AddBox(-3, -2, 2, 1, 0.8f, mMetal, 4.6f, false);

            // 컨테이너 (2단으로 쌓인 것도 있음)
            Cont(-16, -12, false, 0); Cont(-16, -9.4f, false, 1); Cont(-16, -12, false, 2, CH);
            Cont(16, 12, false, 3); Cont(16, 9.4f, false, 4); Cont(16, 12, false, 0, CH);
            Cont(-23, 20, true, 1); Cont(23, -20, true, 2); Cont(-31, -31, false, 3); Cont(31, 31, false, 4);
            Cont(9, -29, true, 0); Cont(-9, 29, true, 2); Cont(30, -36, false, 1); Cont(-30, 36, false, 0);

            // 나무 상자 (컨테이너에 오르는 발판)
            Crate(-12.3f, -12); Crate(-12.3f, -10.6f); Crate(-12.3f, -12, 1.2f);
            Crate(12.3f, 12); Crate(12.3f, 10.6f); Crate(12.3f, 12, 1.2f);
            Crate(-20.9f, 17.5f); Crate(20.9f, -17.5f); Crate(-26.8f, -31); Crate(26.8f, 31);
            Crate(11.1f, -26.5f); Crate(-11.1f, 26.5f); Crate(5, -14); Crate(6.3f, -14); Crate(5, -14, 1.2f);
            Crate(-5, 14); Crate(-6.3f, 14); Crate(-38, 5); Crate(38, -5); Crate(-38, 6.3f); Crate(38, -6.3f);

            // 모래주머니
            Bags(0, -10, 6, 0.9f); Bags(0, 10, 6, 0.9f); Bags(-10, 0, 0.9f, 5); Bags(10, 0, 0.9f, 5);
            Bags(-28, 8, 4, 0.9f); Bags(28, -8, 4, 0.9f); Bags(-6, -34, 5, 0.9f); Bags(6, 34, 5, 0.9f); Bags(-38, -18, 0.9f, 4); Bags(38, 18, 0.9f, 4);

            // 낮은 콘크리트 벽
            Low(-22, -24, 8, 0.6f); Low(22, 24, 8, 0.6f); Low(-36, 26, 0.6f, 8); Low(36, -26, 0.6f, 8); Low(0, -22, 10, 0.6f); Low(0, 22, 10, 0.6f);

            // 연료 탱크
            Tank(-32, -8); Tank(32, 8); Tank(-36, -2); Tank(36, 2);

            // 장식: 조명탑, 먼 바위, 정유탑과 불꽃
            var glowMat = Gfx.Unlit(new Color(1f, 0.89f, 0.66f));
            foreach (var p in new[] { new Vector2(-44, -44), new Vector2(44, -44), new Vector2(-44, 44), new Vector2(44, 44), new Vector2(0, -44), new Vector2(0, 44) })
            {
                AddBox(p.x, p.y, 0.3f, 0.3f, 9, mDark, 0, false);
                AddBox(p.x, p.y, 1.2f, 0.5f, 0.4f, mDark, 9, false);
                Gfx.Obj("Lamp", Gfx.Cube, glowMat, worldRoot, new Vector3(p.x, 8.98f, p.y), new Vector3(1f, 0.05f, 0.35f), false);
            }
            var rockMat = Gfx.Lit(new Color(0.48f, 0.3f, 0.2f));
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2 + Gfx.R(-0.05f, 0.05f), r = Gfx.R(85, 150), s = Gfx.R(10, 30);
                var rk = Gfx.Obj("Rock", Gfx.Cube, rockMat, worldRoot, new Vector3(Mathf.Cos(a) * r, s * 0.1f, Mathf.Sin(a) * r), new Vector3(s, s * Gfx.R(0.4f, 0.9f), s * Gfx.R(0.6f, 1.1f)), false);
                rk.transform.rotation = Quaternion.Euler(Gfx.R(-15, 15), Gfx.R(0, 360), Gfx.R(-15, 15));
            }
            var flameMat = Gfx.Unlit(new Color(1f, 0.6f, 0.22f));
            foreach (var t in new[] { new Vector3(-60, 28, -20), new Vector3(-64, 22, -6), new Vector3(60, 30, 25), new Vector3(-20, 24, -62) })
            {
                Gfx.Obj("Tower", Gfx.Cylinder, mMetal, worldRoot, new Vector3(t.x, t.y / 2, t.z), new Vector3(3.6f, t.y / 2, 3.6f), true);
                var f = Gfx.Obj("Flame", Gfx.Sphere, flameMat, worldRoot, new Vector3(t.x, t.y + 1.2f, t.z), new Vector3(1.1f, 2.4f, 1.1f), false);
                flames.Add(f.transform);
            }
        }

        const float CH = 2.6f;

        void AddBox(float x, float z, float w, float d, float h, Material mat, float y0 = 0, bool col = true, float texM = 2.5f)
        {
            var go = Gfx.Obj("Box", Gfx.BoxMesh(w, h, d, texM), mat, worldRoot, new Vector3(x, y0 + h / 2, z), Vector3.one);
            if (col) boxes.Add(new Box { x0 = x - w / 2, x1 = x + w / 2, y0 = y0, y1 = y0 + h, z0 = z - d / 2, z1 = z + d / 2 });
        }
        void Cont(float x, float z, bool rot, int ci, float y0 = 0) => AddBox(x, z, rot ? 2.5f : 6, rot ? 6 : 2.5f, CH, mCont[ci % mCont.Length], y0, true, 2.6f);
        void Crate(float x, float z, float y0 = 0) => AddBox(x, z, 1.2f, 1.2f, 1.2f, mCrate, y0, true, 1.2f);
        void Bags(float x, float z, float w, float d) => AddBox(x, z, w, d, 0.95f, mSand, 0, true, 1.9f);
        void Low(float x, float z, float w, float d) => AddBox(x, z, w, d, 1.3f, mConc, 0, true, 4f);
        void Tank(float x, float z)
        {
            Gfx.Obj("Tank", Gfx.Cylinder, mMetal, worldRoot, new Vector3(x, 1.8f, z), new Vector3(4f, 1.8f, 4f));
            Gfx.Obj("TankStripe", Gfx.Cylinder, mStripe, worldRoot, new Vector3(x, 2.6f, z), new Vector3(4.1f, 0.12f, 4.1f));
            boxes.Add(new Box { x0 = x - 1.8f, x1 = x + 1.8f, y0 = 0, y1 = 3.6f, z0 = z - 1.8f, z1 = z + 1.8f });
        }

        // ---------------- 충돌 계산 ----------------
        /// <summary>광선(o + d*t)이 상자에 들어가는 t. 안 맞으면 무한대.</summary>
        public static float RayBox(float ox, float oy, float oz, float dx, float dy, float dz, in Box b, float tmax)
        {
            float t0 = 0, t1 = tmax, ta, tb, tmp;
            if (Mathf.Abs(dx) < 1e-9f) { if (ox < b.x0 || ox > b.x1) return float.PositiveInfinity; }
            else { ta = (b.x0 - ox) / dx; tb = (b.x1 - ox) / dx; if (ta > tb) { tmp = ta; ta = tb; tb = tmp; } if (ta > t0) t0 = ta; if (tb < t1) t1 = tb; if (t0 > t1) return float.PositiveInfinity; }
            if (Mathf.Abs(dy) < 1e-9f) { if (oy < b.y0 || oy > b.y1) return float.PositiveInfinity; }
            else { ta = (b.y0 - oy) / dy; tb = (b.y1 - oy) / dy; if (ta > tb) { tmp = ta; ta = tb; tb = tmp; } if (ta > t0) t0 = ta; if (tb < t1) t1 = tb; if (t0 > t1) return float.PositiveInfinity; }
            if (Mathf.Abs(dz) < 1e-9f) { if (oz < b.z0 || oz > b.z1) return float.PositiveInfinity; }
            else { ta = (b.z0 - oz) / dz; tb = (b.z1 - oz) / dz; if (ta > tb) { tmp = ta; ta = tb; tb = tmp; } if (ta > t0) t0 = ta; if (tb < t1) t1 = tb; if (t0 > t1) return float.PositiveInfinity; }
            return t0;
        }

        /// <summary>월드(상자 + 바닥)와 광선의 가장 가까운 충돌. hit: 0 없음, 1 상자, 2 바닥.</summary>
        public float WorldRay(Vector3 o, Vector3 d, float tmax, out int hit)
        {
            float best = tmax; hit = 0;
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                float t = RayBox(o.x, o.y, o.z, d.x, d.y, d.z, b, best);
                if (t < best) { best = t; hit = 1; }
            }
            if (d.y < -1e-6f) { float tg = -o.y / d.y; if (tg >= 0 && tg < best) { best = tg; hit = 2; } }
            return best;
        }

        public bool ClearLine(Vector3 a, Vector3 b)
        {
            float dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z;
            for (int i = 0; i < boxes.Count; i++) { var bx = boxes[i]; if (RayBox(a.x, a.y, a.z, dx, dy, dz, bx, 1) < 1) return false; }
            return true;
        }

        static bool CircleBox(float x, float z, float r, in Box b)
        {
            float cx = Mathf.Clamp(x, b.x0, b.x1), cz = Mathf.Clamp(z, b.z0, b.z1);
            float dx = x - cx, dz = z - cz;
            return dx * dx + dz * dz < r * r;
        }

        /// <summary>원기둥(반지름 r, 발 높이 feet, 키 height)을 상자 밖으로 밀어냅니다. step보다 낮은 상자는 올라설 수 있으니 무시.</summary>
        void PushOut(ref float x, ref float z, float r, float feet, float height, float step)
        {
            for (int it = 0; it < 3; it++)
            {
                for (int i = 0; i < boxes.Count; i++)
                {
                    var b = boxes[i];
                    if (b.y1 <= feet + step || b.y0 >= feet + height) continue;
                    float cx = Mathf.Clamp(x, b.x0, b.x1), cz = Mathf.Clamp(z, b.z0, b.z1);
                    float dx = x - cx, dz = z - cz, d2 = dx * dx + dz * dz;
                    if (d2 >= r * r) continue;
                    if (d2 > 1e-8f) { float d = Mathf.Sqrt(d2); x = cx + dx / d * r; z = cz + dz / d * r; }
                    else
                    {
                        float l = x - b.x0, rr = b.x1 - x, f = z - b.z0, bk = b.z1 - z, m = Mathf.Min(Mathf.Min(l, rr), Mathf.Min(f, bk));
                        if (m == l) x = b.x0 - r; else if (m == rr) x = b.x1 + r; else if (m == f) z = b.z0 - r; else z = b.z1 + r;
                    }
                }
            }
            x = Mathf.Clamp(x, -ARENA + r, ARENA - r);
            z = Mathf.Clamp(z, -ARENA + r, ARENA - r);
        }

        float GroundAt(float x, float z, float r, float feet, float step)
        {
            float g = 0;
            for (int i = 0; i < boxes.Count; i++) { var b = boxes[i]; if (b.y1 <= feet + step && b.y1 > g && CircleBox(x, z, r, b)) g = b.y1; }
            return g;
        }

        bool BlockedAt(float x, float z, float r)
        {
            if (Mathf.Abs(x) > ARENA - r || Mathf.Abs(z) > ARENA - r) return true;
            for (int i = 0; i < boxes.Count; i++) { var b = boxes[i]; if (b.y1 > 0.5f && CircleBox(x, z, r, b)) return true; }
            return false;
        }
    }
}
