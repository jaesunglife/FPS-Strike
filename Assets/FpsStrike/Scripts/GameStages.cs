using System.Collections.Generic;
using UnityEngine;

namespace FpsStrike
{
    /// <summary>
    /// 스테이지 3개: 붉은 정유소(사막), 안개 숲, 폐허 도심. 스테이지마다 웨이브 3개를 버티면 다음 맵으로 넘어갑니다.
    /// 세 번째 스테이지 뒤에는 다시 정유소부터, 적은 계속 강해집니다.
    /// </summary>
    public partial class Game
    {
        public const int WAVES_PER_STAGE = 3;
        public static readonly string[] StageNames = { "붉은 정유소", "안개 숲", "폐허 도심" };
        static readonly string[] stageHints = { "기지를 사수하라", "나무 뒤의 적을 조심하라", "거리를 장악하라" };
        static readonly string[] stageDesc = {
            "해 질 녘, 사막 끝의 버려진 정유 기지. 컨테이너 위로 뛰어올라 높은 곳을 차지하고, 저격수의 붉은 조준선을 조심하라.",
            "아침 안개가 깔린 깊은 숲. 나무와 쓰러진 통나무, 바위 뒤에 적이 숨는다. 오두막과 감시탑을 차지하라.",
            "버려진 도시의 교차로. 부서진 차와 버스, 바리케이드 사이로 시가전이 벌어진다. 건물 모퉁이를 조심하라." };

        public int stage;           // 지금 맵
        int builtStage = -1;        // 실제로 만들어진 맵
        int menuStage;              // 메뉴에서 고른 시작 스테이지
        int pendingStage = -1;      // 웨이브 사이 대기 후 넘어갈 맵
        public int StageWave => wave <= 0 ? 0 : (wave - 1) % WAVES_PER_STAGE + 1;

        /// <summary>맵을 지우고 다시 만듭니다. 길찾기 격자와 보급품 위치도 새 맵에 맞춥니다.</summary>
        void LoadStage(int s)
        {
            s = ((s % StageNames.Length) + StageNames.Length) % StageNames.Length;
            stage = s;
            if (builtStage == s) return;
            ClearWorld();
            if (worldRoot != null) Destroy(worldRoot.gameObject);
            boxes.Clear(); flames.Clear(); coverPoints.Clear();
            BuildWorld(s);
            FixPickupSpots();
            BuildNav();
            builtStage = s;
        }

        /// <summary>보급품 위치가 장애물 안에 있으면 가장 가까운 빈 곳으로 옮깁니다.</summary>
        void FixPickupSpots()
        {
            var fixedSpots = new Vector2[pickupSpots.Length];
            for (int i = 0; i < pickupSpots.Length; i++) fixedSpots[i] = FreeSpot(pickupSpots[i], 0.9f);
            pickupSpots = fixedSpots;
        }

        Vector2 FreeSpot(Vector2 p, float r)
        {
            if (!BlockedAt(p.x, p.y, r)) return p;
            for (float d = 1; d < 12; d += 1)
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8;
                    var q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                    if (!BlockedAt(q.x, q.y, r)) return q;
                }
            return p;
        }

        // =====================================================================
        // 안개 숲
        // =====================================================================
        Material mBark, mPine, mLeaf, mPlank, mRock, mFGround;

        void BuildForest()
        {
            Atmos(new Color(0.45f, 0.55f, 0.5f), new Color(0.25f, 0.3f, 0.22f), 1.1f, 0.9f, new Color(0.56f, 0.62f, 0.58f), 14, 95,
                  new Color(0.55f, 0.62f, 0.66f), new Color(0.42f, 0.5f, 0.4f), new Color(0.2f, 0.24f, 0.16f),
                  new Color(1f, 0.93f, 0.8f), 1.05f, new Vector3(38f, -40f, 0f));
            if (mBark == null)
            {
                mBark = Gfx.Lit(Color.white, Gfx.Bark(), 0.05f);
                mPine = Gfx.Lit(Color.white, Gfx.Leaves(0x23381c, 0x3d5a26), 0.05f);
                mLeaf = Gfx.Lit(Color.white, Gfx.Leaves(0x3a5a22, 0x6a8a34), 0.05f);
                mPlank = Gfx.Lit(Color.white, Gfx.Planks(), 0.1f);
                mRock = Gfx.Lit(Color.white, Gfx.Rock(), 0.15f);
                mFGround = Gfx.Lit(Color.white, Gfx.ForestGround(), 0.02f);
            }
            var g = Gfx.Obj("Ground", Gfx.BoxMesh(400, 0.2f, 400, 6f), mFGround, worldRoot, new Vector3(0, -0.1f, 0), Vector3.one);
            g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 외곽: 통나무 울타리
            float L = ARENA * 2 + 4;
            AddBox(0, -ARENA - 1, L, 1.2f, 3.2f, mPlank, 0, true, 2.5f); AddBox(0, ARENA + 1, L, 1.2f, 3.2f, mPlank, 0, true, 2.5f);
            AddBox(-ARENA - 1, 0, 1.2f, L, 3.2f, mPlank, 0, true, 2.5f); AddBox(ARENA + 1, 0, 1.2f, L, 3.2f, mPlank, 0, true, 2.5f);
            for (float t = -ARENA; t <= ARENA; t += 6)
                foreach (var p in new[] { new Vector2(t, -ARENA - 1.7f), new Vector2(t, ARENA + 1.7f), new Vector2(-ARENA - 1.7f, t), new Vector2(ARENA + 1.7f, t) })
                    Gfx.Obj("Post", Gfx.Cylinder, mBark, worldRoot, new Vector3(p.x, 1.9f, p.y), new Vector3(0.45f, 1.9f, 0.45f));

            // 가운데: 지붕이 무너진 사냥꾼 오두막 (문과 창이 뚫린 벽)
            float wh = 2.8f, th = 0.35f;
            AddBox(-3.25f, 4, 3.5f, th, wh, mPlank); AddBox(3.25f, 4, 3.5f, th, wh, mPlank);          // 앞벽 (가운데 문)
            AddBox(-3.25f, -4, 3.5f, th, wh, mPlank); AddBox(3.25f, -4, 3.5f, th, wh, mPlank);        // 뒷벽 (가운데 문)
            AddBox(0, 4, 3, th, 0.6f, mPlank, wh - 0.6f); AddBox(0, -4, 3, th, 0.6f, mPlank, wh - 0.6f);  // 문 위
            AddBox(-5, 2.3f, th, 3.4f, wh, mPlank); AddBox(-5, -2.3f, th, 3.4f, wh, mPlank);         // 옆벽
            AddBox(5, 0, th, 8.35f, 1.0f, mPlank); AddBox(5, 0, th, 8.35f, 0.7f, mPlank, wh - 0.7f); // 창이 길게 뚫린 벽
            AddBox(5, 3.6f, th, 1.1f, wh - 1.7f, mPlank, 1.0f); AddBox(5, -3.6f, th, 1.1f, wh - 1.7f, mPlank, 1.0f);
            for (int i = -2; i <= 2; i++)   // 남은 지붕 서까래
            {
                var beam = Gfx.Obj("Beam", Gfx.Cube, mBark, worldRoot, new Vector3(i * 2.2f, wh + 0.4f, 0), new Vector3(0.2f, 0.2f, 9f));
                beam.transform.rotation = Quaternion.Euler(i == 1 ? 12 : 0, 0, i == -1 ? 8 : 0);
            }
            Crate(-3.5f, -2.5f); Crate(3.6f, 2.4f); Crate(3.6f, 2.4f, 1.2f);

            // 감시탑 2개: 상자를 밟고 올라감
            Tower(-27, -27); Tower(27, 27);

            // 바위
            RockAt(-14, 8, 3.2f, 2.4f, 1.6f); RockAt(15, -9, 2.8f, 3.4f, 1.8f); RockAt(-30, 12, 4f, 3f, 2.4f); RockAt(30, -14, 3.6f, 3f, 2.2f);
            RockAt(-9, -24, 3f, 2.2f, 1.3f); RockAt(10, 25, 3f, 2.4f, 1.4f); RockAt(-36, -8, 2.4f, 4f, 2.6f); RockAt(36, 6, 2.6f, 3.6f, 2.6f);
            RockAt(-20, 33, 3.4f, 2.6f, 1.7f); RockAt(21, -33, 3.2f, 2.8f, 1.7f);

            // 쓰러진 통나무 (낮은 엄폐물)
            Log(-12, -10, 6, true); Log(12, 11, 6, true); Log(-22, -2, 5, false); Log(22, 2, 5, false);
            Log(0, -16, 7, true); Log(-4, 24, 6, true); Log(-33, 26, 5, false); Log(33, -26, 5, false); Log(18, -20, 5, true); Log(-18, 20, 5, true);

            // 모래주머니 진지
            Bags(-8, 14, 4, 0.9f); Bags(8, -14, 4, 0.9f); Bags(-26, -16, 0.9f, 4); Bags(26, 16, 0.9f, 4);

            // 나무: 가운데, 시작 지점, 외곽 띠는 비워 둠
            var rnd = new System.Random(11);
            var placed = new List<Vector2>();
            int tries = 0;
            while (placed.Count < 55 && tries++ < 4000)
            {
                var p = new Vector2((float)rnd.NextDouble() * 76 - 38, (float)rnd.NextDouble() * 76 - 38);
                if (Mathf.Abs(p.x) < 8 && Mathf.Abs(p.y) < 7) continue;              // 오두막
                if (Mathf.Abs(p.x) < 5 && p.y > 28) continue;                         // 시작 지점
                if (BlockedAt(p.x, p.y, 1.6f)) continue;
                bool near = false;
                foreach (var q in placed) if ((q - p).sqrMagnitude < 4.2f * 4.2f) { near = true; break; }
                if (near) continue;
                placed.Add(p);
                Tree(p.x, p.y, rnd.NextDouble() < 0.6, 7 + (float)rnd.NextDouble() * 6, true);
            }
            // 덤불 (몸을 숨길 수 있지만 총알은 막지 못함)
            for (int i = 0; i < 30; i++)
            {
                var p = new Vector2((float)rnd.NextDouble() * 80 - 40, (float)rnd.NextDouble() * 80 - 40);
                if (BlockedAt(p.x, p.y, 1f) || (Mathf.Abs(p.x) < 5 && p.y > 28)) continue;
                for (int k = 0; k < 3; k++)
                    Gfx.Obj("Bush", Gfx.Sphere, mLeaf, worldRoot, new Vector3(p.x + (k - 1) * 0.5f, 0.45f, p.y + (k % 2) * 0.4f), new Vector3(1.3f, 0.9f, 1.2f) * (0.8f + k * 0.15f));
            }
            // 울타리 밖의 빽빽한 숲 (배경)
            for (int i = 0; i < 160; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2, r = 50 + (float)rnd.NextDouble() * 70;
                Tree(Mathf.Cos(a) * r, Mathf.Sin(a) * r, rnd.NextDouble() < 0.75, 12 + (float)rnd.NextDouble() * 10, false);
            }

            pickupSpots = new[] {
                new Vector2(0, -1), new Vector2(0, 9), new Vector2(-24, 0), new Vector2(24, 0), new Vector2(-34, -36),
                new Vector2(34, 36), new Vector2(36, -36), new Vector2(-36, 36), new Vector2(-16, -16), new Vector2(16, 16) };
        }

        void Tree(float x, float z, bool pine, float h, bool solid)
        {
            float tr = pine ? 0.28f : 0.36f;
            Gfx.Obj("Trunk", Gfx.Cylinder, mBark, worldRoot, new Vector3(x, h * 0.35f, z), new Vector3(tr * 2, h * 0.35f, tr * 2));
            if (pine)
            {
                for (int i = 0; i < 4; i++)
                {
                    float y = h * (0.3f + i * 0.17f), w = (4.2f - i * 0.9f) * h / 10f;
                    Gfx.Obj("Needles", Gfx.Cone, mPine, worldRoot, new Vector3(x, y, z), new Vector3(w, h * 0.3f, w));
                }
            }
            else
            {
                float c = h * 0.7f;
                Gfx.Obj("Crown", Gfx.Sphere, mLeaf, worldRoot, new Vector3(x, c, z), new Vector3(4.2f, 3.4f, 4.2f) * h / 10f);
                Gfx.Obj("Crown", Gfx.Sphere, mLeaf, worldRoot, new Vector3(x + 1, c - 0.6f, z + 0.5f), new Vector3(3f, 2.6f, 3f) * h / 10f);
                Gfx.Obj("Crown", Gfx.Sphere, mLeaf, worldRoot, new Vector3(x - 0.9f, c - 0.4f, z - 0.7f), new Vector3(3f, 2.4f, 3f) * h / 10f);
            }
            if (solid) boxes.Add(new Box { x0 = x - tr, x1 = x + tr, y0 = 0, y1 = h * 0.7f, z0 = z - tr, z1 = z + tr });
        }

        void Log(float x, float z, float len, bool alongX)
        {
            var o = Gfx.Obj("Log", Gfx.Cylinder, mBark, worldRoot, new Vector3(x, 0.42f, z), new Vector3(0.84f, len / 2, 0.84f));
            o.transform.rotation = alongX ? Quaternion.Euler(0, 0, 90) : Quaternion.Euler(90, 0, 0);
            float w = alongX ? len : 0.84f, d = alongX ? 0.84f : len;
            boxes.Add(new Box { x0 = x - w / 2, x1 = x + w / 2, y0 = 0, y1 = 0.84f, z0 = z - d / 2, z1 = z + d / 2 });
        }

        void RockAt(float x, float z, float w, float d, float h)
        {
            AddBox(x, z, w, d, h, mRock, 0, true, 2f);
            // 겉모양만 울퉁불퉁하게 (판정은 상자 그대로)
            var a = Gfx.Obj("RockTop", Gfx.Cube, mRock, worldRoot, new Vector3(x + w * 0.1f, h + 0.15f, z - d * 0.1f), new Vector3(w * 0.7f, 0.5f, d * 0.6f));
            a.transform.rotation = Quaternion.Euler(6, 20, -5);
            var b = Gfx.Obj("RockSide", Gfx.Cube, mRock, worldRoot, new Vector3(x - w * 0.45f, h * 0.35f, z + d * 0.3f), new Vector3(w * 0.4f, h * 0.7f, d * 0.5f));
            b.transform.rotation = Quaternion.Euler(0, 35, 8);
        }

        void Tower(float x, float z)
        {
            const float top = 2.4f, sz = 3.6f;
            foreach (var o in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            {
                AddBox(x + o.x * (sz / 2 - 0.15f), z + o.y * (sz / 2 - 0.15f), 0.3f, 0.3f, top, mBark);
                Gfx.Obj("RoofPost", Gfx.Cube, mBark, worldRoot, new Vector3(x + o.x * (sz / 2 - 0.15f), top + 1.3f, z + o.y * (sz / 2 - 0.15f)), new Vector3(0.18f, 2.6f, 0.18f));
            }
            AddBox(x, z, sz, sz, 0.25f, mPlank, top - 0.25f);
            // 난간 (가운데를 향한 쪽은 비워 둠)
            float sx = -Mathf.Sign(x), sz2 = -Mathf.Sign(z);
            AddBox(x - sx * sz / 2, z, 0.15f, sz, 1.0f, mPlank, top);
            AddBox(x, z - sz2 * sz / 2, sz, 0.15f, 1.0f, mPlank, top);
            var roof = Gfx.Obj("Roof", Gfx.Cube, mPlank, worldRoot, new Vector3(x, top + 2.65f, z), new Vector3(sz + 0.6f, 0.15f, sz + 0.6f));
            roof.transform.rotation = Quaternion.Euler(6, 0, 0);
            // 오르는 상자
            float cx = x + sx * (sz / 2 + 0.7f);
            Crate(cx, z); Crate(cx, z, 1.2f); Crate(cx + sx * 1.3f, z);
        }

        // =====================================================================
        // 폐허 도심
        // =====================================================================
        Material mAsphalt, mWalk, mPaint, mYellow, mGlass2, mTire;
        Material[] mFacades, mCars;

        void BuildCity()
        {
            Atmos(new Color(0.42f, 0.46f, 0.55f), new Color(0.22f, 0.22f, 0.25f), 1.0f, 1.3f, new Color(0.5f, 0.52f, 0.58f), 30, 160,
                  new Color(0.5f, 0.55f, 0.65f), new Color(0.48f, 0.45f, 0.44f), new Color(0.2f, 0.2f, 0.22f),
                  new Color(1f, 0.82f, 0.62f), 1.1f, new Vector3(22f, 120f, 0f));
            if (mAsphalt == null)
            {
                mAsphalt = Gfx.Lit(Color.white, Gfx.Asphalt(), 0.12f);
                mWalk = Gfx.Lit(Color.white, Gfx.Sidewalk(), 0.05f);
                mPaint = Gfx.Lit(new Color(0.85f, 0.85f, 0.8f), null, 0.1f);
                mYellow = Gfx.Lit(new Color(0.9f, 0.7f, 0.15f), null, 0.15f);
                mGlass2 = Gfx.Lit(new Color(0.12f, 0.15f, 0.18f), null, 0.8f);
                mTire = Gfx.Lit(new Color(0.06f, 0.06f, 0.06f), null, 0.1f);
                int[] fc = { 0x8a7a68, 0x6d6a66, 0x9a5a44, 0x7a8288, 0xa89878, 0x5e6468 };
                mFacades = new Material[fc.Length];
                for (int i = 0; i < fc.Length; i++) mFacades[i] = Gfx.Lit(Color.white, Gfx.Facade(fc[i], i % 3 == 2), 0.08f);
                int[] cc = { 0x7a1e1a, 0x1f3e66, 0xc8c4bc, 0x2e2e30, 0x3e5a3a, 0x9a8a3a };
                mCars = new Material[cc.Length];
                for (int i = 0; i < cc.Length; i++) mCars[i] = Gfx.Metal(new Color(((cc[i] >> 16) & 255) / 255f, ((cc[i] >> 8) & 255) / 255f, (cc[i] & 255) / 255f) * 0.8f, 0.4f, 0.45f);
            }
            var g = Gfx.Obj("Ground", Gfx.BoxMesh(400, 0.2f, 400, 8f), mAsphalt, worldRoot, new Vector3(0, -0.1f, 0), Vector3.one);
            g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 외곽: 높은 건물들이 막고 있음 (판정이 있는 건물 + 먼 배경 건물)
            var rnd = new System.Random(23);
            for (int side = 0; side < 4; side++)
            {
                for (float t = -ARENA - 6; t < ARENA + 6; )
                {
                    float w = 10 + (float)rnd.NextDouble() * 10, h = 12 + (float)rnd.NextDouble() * 18;
                    float c = t + w / 2, off = ARENA + 7;
                    var mat = mFacades[rnd.Next(mFacades.Length)];
                    if (side == 0) AddBox(c, -off, w, 12, h, mat, 0, true, 4);
                    else if (side == 1) AddBox(c, off, w, 12, h, mat, 0, true, 4);
                    else if (side == 2) AddBox(-off, c, 12, w, h, mat, 0, true, 4);
                    else AddBox(off, c, 12, w, h, mat, 0, true, 4);
                    t += w + 0.3f;
                }
            }
            for (int i = 0; i < 60; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2, r = 75 + (float)rnd.NextDouble() * 90, w = 12 + (float)rnd.NextDouble() * 16, h = 25 + (float)rnd.NextDouble() * 55;
                Gfx.Obj("Skyline", Gfx.BoxMesh(w, h, w, 4), mFacades[rnd.Next(mFacades.Length)], worldRoot, new Vector3(Mathf.Cos(a) * r, h / 2, Mathf.Sin(a) * r), Vector3.one, false);
            }

            // 네 귀퉁이 블록: 인도 위의 건물
            foreach (var q in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            {
                float cx = q.x * 26, cz = q.y * 26;
                AddBox(cx, cz, 20, 20, 0.15f, mWalk, 0, true, 2);
                var mat = mFacades[rnd.Next(mFacades.Length)];
                float h = 9 + (float)rnd.NextDouble() * 8;
                AddBox(cx + q.x * 1.5f, cz + q.y * 1.5f, 13, 13, h, mat, 0.15f, true, 4);
                AddBox(cx + q.x * 1.5f, cz + q.y * 1.5f, 13.6f, 13.6f, 0.4f, mConc, h + 0.15f, false);   // 옥상 턱
                // 길 쪽으로 튀어나온 가게 차양
                var aw = Gfx.Obj("Awning", Gfx.Cube, mCars[rnd.Next(mCars.Length)], worldRoot, new Vector3(cx - q.x * 5.6f, 3.2f, cz + q.y * 1.5f), new Vector3(1.6f, 0.1f, 9f));
                aw.transform.rotation = Quaternion.Euler(0, 0, q.x * 12);
                // 무너진 잔해
                for (int k = 0; k < 6; k++)
                {
                    var rb = Gfx.Obj("Rubble", Gfx.Cube, mConc, worldRoot, new Vector3(cx - q.x * (7.5f + (float)rnd.NextDouble() * 2), 0.25f, cz - q.y * (3 + k * 1.1f)), Vector3.one * (0.4f + (float)rnd.NextDouble() * 0.6f));
                    rb.transform.rotation = Quaternion.Euler(rnd.Next(360), rnd.Next(360), rnd.Next(360));
                }
                AddBox(cx - q.x * 8.2f, cz - q.y * 6.5f, 1.6f, 2.4f, 1.1f, mConc);   // 무너진 벽 조각 (엄폐물)
            }

            // 도로 표시: 가운데 노란 실선, 차선 흰 점선, 횡단보도
            for (float t = -44; t < 44; t += 1)
            {
                if (Mathf.Abs(t) < 9) continue;
                Gfx.Obj("Line", Gfx.Cube, mYellow, worldRoot, new Vector3(-0.12f, 0.005f, t + 0.5f), new Vector3(0.1f, 0.01f, 1f), false);
                Gfx.Obj("Line", Gfx.Cube, mYellow, worldRoot, new Vector3(0.12f, 0.005f, t + 0.5f), new Vector3(0.1f, 0.01f, 1f), false);
                Gfx.Obj("Line", Gfx.Cube, mYellow, worldRoot, new Vector3(t + 0.5f, 0.005f, -0.12f), new Vector3(1f, 0.01f, 0.1f), false);
                Gfx.Obj("Line", Gfx.Cube, mYellow, worldRoot, new Vector3(t + 0.5f, 0.005f, 0.12f), new Vector3(1f, 0.01f, 0.1f), false);
            }
            for (float t = -42; t < 42; t += 4)
            {
                if (Mathf.Abs(t) < 10) continue;
                foreach (float lane in new[] { -4.5f, 4.5f })
                {
                    Gfx.Obj("Dash", Gfx.Cube, mPaint, worldRoot, new Vector3(lane, 0.005f, t), new Vector3(0.12f, 0.01f, 2f), false);
                    Gfx.Obj("Dash", Gfx.Cube, mPaint, worldRoot, new Vector3(t, 0.005f, lane), new Vector3(2f, 0.01f, 0.12f), false);
                }
            }
            foreach (var cw in new[] { new Vector3(0, 0, 11), new Vector3(0, 0, -11), new Vector3(11, 0, 0), new Vector3(-11, 0, 0) })
                for (int k = -4; k <= 4; k++)
                {
                    bool alongZ = Mathf.Abs(cw.z) > 0;
                    var pos = alongZ ? new Vector3(k * 1.6f, 0.006f, cw.z) : new Vector3(cw.x, 0.006f, k * 1.6f);
                    Gfx.Obj("Zebra", Gfx.Cube, mPaint, worldRoot, pos, alongZ ? new Vector3(0.8f, 0.01f, 3f) : new Vector3(3f, 0.01f, 0.8f), false);
                }

            // 교차로 가운데: 검문소 (모래주머니와 방호벽)
            Bags(0, -4.5f, 5, 0.9f); Bags(0, 4.5f, 5, 0.9f); Bags(-4.5f, 0, 0.9f, 3); Bags(4.5f, 0, 0.9f, 3);
            AddBox(0, 0, 1.4f, 1.4f, 3.5f, mConc);   // 신호등 기둥 받침
            Gfx.Obj("Pole", Gfx.Cylinder, mDark, worldRoot, new Vector3(0, 5, 0), new Vector3(0.25f, 1.6f, 0.25f));

            // 버려진 차와 버스
            Car(-5, 24, false, 0); Car(5, 30, false, 1, 8); Car(-6, -26, false, 2, -10); Car(5.5f, -19, false, 3);
            Car(22, -5, true, 4); Car(30, 5.5f, true, 5, 6); Car(-24, 5, true, 1, -8); Car(-33, -5.5f, true, 3);
            Car(14, -3, true, 2, 25); Car(-15, 3, true, 0, -20);
            Bus(-5, -38, false); Bus(37, -5, true);
            // 콘크리트 방호벽
            Jersey(-3, 16, true); Jersey(3, -16, true); Jersey(16, 3, false); Jersey(-16, -3, false);
            Jersey(-7, 36, true); Jersey(38, 7, false); Jersey(-38, -7, false); Jersey(7, -40, true);
            Crate(-8, 12); Crate(-9.3f, 12); Crate(-8, 12, 1.2f); Crate(8, -12); Crate(9.3f, -12); Crate(8, -12, 1.2f);

            // 가로등
            var glow = Gfx.Unlit(new Color(1f, 0.85f, 0.55f));
            foreach (var p in new[] { new Vector2(-9.5f, 20), new Vector2(9.5f, -20), new Vector2(-9.5f, -32), new Vector2(9.5f, 32),
                                      new Vector2(20, 9.5f), new Vector2(-20, -9.5f), new Vector2(-32, 9.5f), new Vector2(32, -9.5f) })
            {
                AddBox(p.x, p.y, 0.25f, 0.25f, 6f, mDark, 0, true);
                float dir = Mathf.Abs(p.x) > Mathf.Abs(p.y) ? 0 : 1;
                var arm = Gfx.Obj("Arm", Gfx.Cube, mDark, worldRoot, new Vector3(p.x - (dir > 0 ? Mathf.Sign(p.x) * 1.2f : 0), 6f, p.y - (dir > 0 ? 0 : Mathf.Sign(p.y) * 1.2f)), dir > 0 ? new Vector3(2.4f, 0.12f, 0.12f) : new Vector3(0.12f, 0.12f, 2.4f));
                Gfx.Obj("Lamp", Gfx.Cube, glow, worldRoot, arm.transform.position + new Vector3(dir > 0 ? -Mathf.Sign(p.x) * 1.1f : 0, -0.1f, dir > 0 ? 0 : -Mathf.Sign(p.y) * 1.1f), new Vector3(0.5f, 0.08f, 0.5f), false);
            }

            pickupSpots = new[] {
                new Vector2(0, -7), new Vector2(0, 7), new Vector2(-24, 0), new Vector2(24, 0), new Vector2(-38, -38),
                new Vector2(38, 38), new Vector2(38, -38), new Vector2(-38, 38), new Vector2(-12, -12), new Vector2(12, 12) };
        }

        /// <summary>버려진 승용차. 판정은 상자 하나(높이 1.35m), 겉모양은 차체, 지붕, 유리, 바퀴.</summary>
        void Car(float x, float z, bool alongX, int ci, float yawJitter = 0)
        {
            float len = 4.3f, wid = 1.85f;
            var car = new GameObject("Car").transform; car.SetParent(worldRoot, false);
            car.position = new Vector3(x, 0, z);
            car.rotation = Quaternion.Euler(0, (alongX ? 90 : 0) + yawJitter * 0.3f, 0);
            var m = mCars[ci % mCars.Length];
            Gfx.Obj("Body", Gfx.Cube, m, car, new Vector3(0, 0.65f, 0), new Vector3(wid, 0.65f, len));
            Gfx.Obj("Cabin", Gfx.Cube, m, car, new Vector3(0, 1.17f, -0.2f), new Vector3(wid * 0.9f, 0.45f, 2.2f));
            Gfx.Obj("Glass", Gfx.Cube, mGlass2, car, new Vector3(0, 1.17f, -0.2f), new Vector3(wid * 0.92f, 0.36f, 2.0f));
            Gfx.Obj("Bumper", Gfx.Cube, mDark, car, new Vector3(0, 0.42f, len / 2), new Vector3(wid, 0.18f, 0.12f));
            Gfx.Obj("Bumper", Gfx.Cube, mDark, car, new Vector3(0, 0.42f, -len / 2), new Vector3(wid, 0.18f, 0.12f));
            foreach (var w in new[] { new Vector2(-1, 1.35f), new Vector2(1, 1.35f), new Vector2(-1, -1.35f), new Vector2(1, -1.35f) })
            {
                var wh = Gfx.Obj("Wheel", Gfx.Cylinder, mTire, car, new Vector3(w.x * (wid / 2 - 0.05f), 0.33f, w.y), new Vector3(0.66f, 0.12f, 0.66f));
                wh.transform.localRotation = Quaternion.Euler(0, 0, 90);
            }
            float bw = alongX ? len : wid, bd = alongX ? wid : len;
            boxes.Add(new Box { x0 = x - bw / 2, x1 = x + bw / 2, y0 = 0, y1 = 1.35f, z0 = z - bd / 2, z1 = z + bd / 2 });
        }

        void Bus(float x, float z, bool alongX)
        {
            float len = 10, wid = 2.6f, h = 3f;
            var bus = new GameObject("Bus").transform; bus.SetParent(worldRoot, false);
            bus.position = new Vector3(x, 0, z); bus.rotation = Quaternion.Euler(0, alongX ? 90 : 0, 0);
            Gfx.Obj("Body", Gfx.Cube, mYellow, bus, new Vector3(0, h / 2 + 0.3f, 0), new Vector3(wid, h - 0.3f, len));
            Gfx.Obj("Windows", Gfx.Cube, mGlass2, bus, new Vector3(0, h * 0.68f + 0.3f, 0), new Vector3(wid + 0.02f, 0.8f, len - 1.2f));
            Gfx.Obj("Stripe", Gfx.Cube, mDark, bus, new Vector3(0, 1.1f, 0), new Vector3(wid + 0.02f, 0.15f, len));
            foreach (var w in new[] { new Vector2(-1, 3.2f), new Vector2(1, 3.2f), new Vector2(-1, -3.2f), new Vector2(1, -3.2f) })
            {
                var wh = Gfx.Obj("Wheel", Gfx.Cylinder, mTire, bus, new Vector3(w.x * (wid / 2 - 0.1f), 0.5f, w.y), new Vector3(1f, 0.16f, 1f));
                wh.transform.localRotation = Quaternion.Euler(0, 0, 90);
            }
            float bw = alongX ? len : wid, bd = alongX ? wid : len;
            boxes.Add(new Box { x0 = x - bw / 2, x1 = x + bw / 2, y0 = 0, y1 = h + 0.3f, z0 = z - bd / 2, z1 = z + bd / 2 });
        }

        void Jersey(float x, float z, bool alongX)
        {
            AddBox(x, z, alongX ? 3.2f : 0.6f, alongX ? 0.6f : 3.2f, 0.95f, mConc, 0, true, 2);
            AddBox(x, z, alongX ? 3.2f : 0.25f, alongX ? 0.25f : 3.2f, 0.12f, mStripe, 0.95f, false);
        }
    }
}
