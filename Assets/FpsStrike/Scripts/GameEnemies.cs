using System.Collections.Generic;
using UnityEngine;

namespace FpsStrike
{
    public class EType
    {
        public string id, name;
        public float hp, speed, range, dmg, acc, interval, scale, minPref, maxPref, cdMin, cdMax;
        public int burst, pellets = 1, score;
        public Color color;
    }

    public class Enemy
    {
        public EType T; public string type;
        public GameObject go; public Transform root, legL, legR;
        public Material[] mats; public Color[] baseCols;
        public LineRenderer laser;
        public float x, z, yaw, hp, maxHp, s;
        public bool alive = true, los, seen;
        public float cd, burstT, aimT = -1, losT, react = 0.6f, strafe, strafeT, avoidSide = 1, avoidT, stuckT, wander, wx, wz, walk, flash, deathT;
        public int burstN;
        // 길찾기
        public readonly List<Vector2> path = new List<Vector2>(); public int pathIdx; public float pathT; public Vector2 pathGoal;
        // 엄폐
        public bool hasCover; public Vector2 cover; public int coverState, peeks; public float coverT, coverCd, crouchK, cDrop = 0.42f; public int dieType = -1; public bool crouchMoving;
        public Vector2 lastSeen; public float sinceSeen = 99, recentDmg, nadeCd = 4;
        // 피격 반응
        public float hitReact; public Vector3 hitDirLocal = Vector3.back, fallDirLocal = Vector3.back; public Vector2 knock;
        public Transform helmet, armR, kneeL, kneeR; public float armThrow; public Quaternion armBase = Quaternion.identity;
        public Game.Rig rig;
    }

    /// <summary>붉은 전갈단: 돌격병, 산탄병, 저격수, 중장갑병. 시야 판정, 엄폐물 회피, 사격.</summary>
    public partial class Game
    {
        static readonly Dictionary<string, EType> TYPES = new Dictionary<string, EType> {
            { "assault", new EType { id = "assault", name = "돌격병", hp = 100, speed = 3.4f, range = 32, dmg = 7, acc = 0.5f, interval = 0.11f, burst = 4, cdMin = 1f, cdMax = 1.8f, minPref = 9, maxPref = 20, color = new Color(0.54f, 0.16f, 0.13f), scale = 1, score = 100 } },
            { "shotgun", new EType { id = "shotgun", name = "산탄병", hp = 120, speed = 4.7f, range = 12, dmg = 5, pellets = 6, acc = 0.55f, interval = 0.9f, burst = 1, cdMin = 0.9f, cdMax = 1.3f, minPref = 2, maxPref = 6, color = new Color(0.75f, 0.4f, 0.12f), scale = 1, score = 150 } },
            { "sniper", new EType { id = "sniper", name = "저격수", hp = 80, speed = 3f, range = 80, dmg = 45, acc = 0.92f, interval = 0, burst = 1, cdMin = 2.4f, cdMax = 3.4f, minPref = 20, maxPref = 45, color = new Color(0.34f, 0.38f, 0.25f), scale = 1, score = 200 } },
            { "heavy", new EType { id = "heavy", name = "중장갑병", hp = 420, speed = 2.2f, range = 28, dmg = 4, acc = 0.32f, interval = 0.12f, burst = 14, cdMin = 1.4f, cdMax = 2f, minPref = 5, maxPref = 16, color = new Color(0.16f, 0.17f, 0.19f), scale = 1.25f, score = 400 } },
        };

        public readonly List<Enemy> enemies = new List<Enemy>();
        Material laserMat;

        Enemy MakeEnemy(string type, float x, float z)
        {
            var T = TYPES[type]; float s = T.scale;
            var go = new GameObject("Enemy_" + type);
            var root = new GameObject("root").transform; root.SetParent(go.transform, false);
            var rig = BuildHuman(type, T, root);
            go.transform.localScale = Vector3.one * s;
            go.transform.position = new Vector3(x, 0, z);
            float hpMul = 1 + 0.1f * Mathf.Max(0, wave - 1);
            var e = new Enemy
            {
                T = T, type = type, go = go, root = root, legL = rig.hipL, legR = rig.hipR, kneeL = rig.kneeL, kneeR = rig.kneeR, rig = rig,
                mats = rig.mats, baseCols = rig.cols, armBase = rig.shRBase,
                helmet = rig.helmet, armR = rig.shR, cDrop = rig.crouchDrop, x = x, z = z, hp = T.hp * hpMul, maxHp = T.hp * hpMul, s = s,
                cd = Random.Range(1f, 2f), strafe = Random.value < 0.5f ? 1 : -1, strafeT = Random.Range(1f, 3f)
            };
            if (type == "sniper")
            {
                if (laserMat == null) laserMat = Gfx.Sprite(new Color(1f, 0.13f, 0.13f, 0.8f));
                var lg = new GameObject("Laser");
                e.laser = lg.AddComponent<LineRenderer>();
                e.laser.sharedMaterial = laserMat; e.laser.positionCount = 2; e.laser.widthMultiplier = 0.025f;
                e.laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; e.laser.receiveShadows = false;
                e.laser.enabled = false;
            }
            enemies.Add(e);
            return e;
        }

        int AliveCount(string type)
        {
            int n = 0;
            foreach (var e in enemies) if (e.alive && (type == null || e.type == type)) n++;
            return n;
        }

        string PickEnemyType(int n)
        {
            float r = Random.value;
            if (n >= 4 && r < 0.12f && AliveCount("heavy") < (n >= 7 ? 2 : 1)) return "heavy";
            if (n >= 3 && r < 0.32f && AliveCount("sniper") < 2) return "sniper";
            if (n >= 2 && r < 0.55f) return "shotgun";
            return "assault";
        }

        void SpawnEnemy()
        {
            var cands = new List<Vector2>();
            var all = new List<Vector2>();
            for (int i = -40; i <= 40; i += 8)
            {
                all.Add(new Vector2(i, -42)); all.Add(new Vector2(i, 42)); all.Add(new Vector2(-42, i)); all.Add(new Vector2(42, i));
            }
            foreach (var p in all) if (Vector2.Distance(p, new Vector2(px, pz)) > 26 && !BlockedAt(p.x, p.y, 0.6f)) cands.Add(p);
            var list = cands.Count > 0 ? cands : all;
            var sp = list[Random.Range(0, list.Count)];
            MakeEnemy(PickEnemyType(wave), sp.x + Random.Range(-1.5f, 1.5f), sp.y + Random.Range(-1.5f, 1.5f));
        }

        Vector2 Steer(Enemy e, float dx, float dz)
        {
            const float look = 1.3f; float r = 0.45f * e.s;
            if (!BlockedAt(e.x + dx * look, e.z + dz * look, r) && e.avoidT <= 0) return new Vector2(dx, dz);
            float[] angs = { 0.45f, 0.9f, 1.35f, 1.8f, 2.4f };
            foreach (var a in angs)
                foreach (var sg in new[] { e.avoidSide, -e.avoidSide })
                {
                    float c = Mathf.Cos(a * sg), sn = Mathf.Sin(a * sg);
                    float nx = dx * c - dz * sn, nz = dx * sn + dz * c;
                    if (!BlockedAt(e.x + nx * look, e.z + nz * look, r))
                    {
                        if (sg != e.avoidSide || e.avoidT <= 0) { e.avoidSide = sg; e.avoidT = 0.6f; }
                        return new Vector2(nx, nz);
                    }
                }
            return new Vector2(dx, dz);
        }

        int coverGiveUps;   // 웅크렸는데도 보여서 엄폐를 포기한 횟수 (자동 점검 로그용)

        float EnemyEye(Enemy e) => (1.55f - e.cDrop * e.crouchK) * e.s;

        Vector3 EnemyMuzzle(Enemy e)
        {
            if (e.alive && e.rig != null && e.rig.muzzle != null) return e.rig.muzzle.position;
            float c = Mathf.Cos(e.yaw), sn = Mathf.Sin(e.yaw), s = e.s;
            float lx = 0.05f * s, lz = (e.type == "sniper" ? 1.0f : e.type == "heavy" ? 0.92f : 0.82f) * s;
            // 오른쪽 = (cos, -sin), 앞 = (sin, cos)
            return new Vector3(e.x + lx * c + lz * sn, (1.22f - e.cDrop * e.crouchK) * s, e.z - lx * sn + lz * c);
        }

        void UpdateEnemy(Enemy e)
        {
            var T = e.T;
            if (!e.alive)
            {
                e.deathT += dt;
                float k = Mathf.Min(1, e.deathT / 0.45f);
                k = 1 - (1 - k) * (1 - k);
                // 맞은 방향으로 밀려나며 쓰러집니다
                var axis = Vector3.Cross(Vector3.up, e.fallDirLocal);
                if (axis.sqrMagnitude < 0.01f) axis = Vector3.right;
                if (e.rig == null || !e.rig.animDie) e.root.localRotation = Quaternion.AngleAxis(86f * k, axis.normalized);
                e.root.localPosition = new Vector3(0, k * 0.15f, 0);
                ApplyKnock(e, true);
                if (e.deathT > 3) e.go.transform.position += Vector3.down * dt * 0.6f;
                if (e.deathT > 4.5f)
                {
                    Destroy(e.go);
                    foreach (var m in e.mats) Destroy(m);
                    enemies.Remove(e);
                }
                return;
            }
            float dx = px - e.x, dz = pz - e.z, dist = Mathf.Max(0.001f, Mathf.Sqrt(dx * dx + dz * dz));
            dx /= dist; dz /= dist;

            e.losT -= dt; e.pathT -= dt; e.coverCd -= dt; e.nadeCd -= dt;
            if (e.losT <= 0)
            {
                bool was = e.los;
                var eyeP = new Vector3(e.x, EnemyEye(e), e.z);
                e.los = ClearLine(eyeP, new Vector3(px, ChestY, pz)) || ClearLine(eyeP, new Vector3(px, EyeY - 0.05f, pz));
                e.losT = Random.Range(0.12f, 0.22f);
                if (e.los && !was) e.react = Mathf.Max(e.react, e.type == "sniper" ? 0.6f : e.type == "heavy" ? 0.8f : Random.Range(0.45f, 0.75f));
                if (e.los) e.seen = true;
            }
            if (e.los) { e.lastSeen = new Vector2(px, pz); e.sinceSeen = 0; } else e.sinceSeen += dt;
            e.recentDmg = Mathf.Max(0, e.recentDmg - dt * 25);

            // ---- 엄폐 결정: 많이 다치면(또는 연속으로 맞으면) 가까운 엄폐물 뒤로 ----
            bool canCover = e.type != "heavy" && e.type != "shotgun";
            if (!e.hasCover && canCover && e.coverCd <= 0 && e.seen && (e.hp < e.maxHp * 0.6f || e.recentDmg > 30))
            {
                if (FindCover(e, out var cp)) { e.hasCover = true; e.cover = cp; e.coverState = 0; e.coverT = Random.Range(1.4f, 2.6f); e.peeks = 0; e.pathT = 0; }
                else e.coverCd = 2f;
            }
            bool atCover = e.hasCover && Vector2.Distance(new Vector2(e.x, e.z), e.cover) < 0.7f;
            bool wantCrouch = false;
            if (atCover)
            {
                e.coverT -= dt;
                if (e.coverState == 0) { wantCrouch = true; if (e.coverT <= 0) { e.coverState = 1; e.coverT = Random.Range(1.2f, 2.2f); } }
                else if (e.coverT <= 0)
                {
                    e.peeks++;
                    if (e.peeks >= 2 || !e.seen) { e.hasCover = false; e.coverCd = Random.Range(5f, 9f); }
                    else { e.coverState = 0; e.coverT = Random.Range(1.2f, 2.4f); }
                }
            }
            // 엄폐 중인데 엄폐 지점이 플레이어에게 노출되면 포기
            if (atCover && e.coverState == 0 && e.crouchK > 0.9f && e.los) { e.hasCover = false; e.coverCd = 3f; coverGiveUps++; }
            e.crouchK = Mathf.MoveTowards(e.crouchK, wantCrouch ? 1 : 0, dt * 5);
            if (e.rig != null && e.rig.model && !e.rig.animCrouch) e.crouchK = 0; // 웅크림 애니가 없는 모델은 서서 엄폐(땅에 파묻히지 않게)

            // ---- 이동 의도 ----
            float mx = 0, mz = 0, spd = T.speed * (1 + 0.03f * (wave - 1));
            bool viaPath = false;
            e.strafeT -= dt; if (e.strafeT <= 0) { e.strafe *= -1; e.strafeT = Random.Range(1.2f, 3f); }
            e.avoidT -= dt;
            if (e.wander > 0) { e.wander -= dt; mx = e.wx; mz = e.wz; }
            else if (e.hasCover && !atCover) { var d = PathDir(e, e.cover.x, e.cover.y); mx = d.x; mz = d.y; viaPath = true; spd *= 1.15f; }
            else if (atCover) { mx = mz = 0; }
            else if (!e.los)
            {
                // 보이지 않으면 길찾기로 엄폐물을 돌아서 마지막으로 본 곳(또는 플레이어)으로
                var goal = e.seen && e.sinceSeen < 8 ? e.lastSeen : new Vector2(px, pz);
                if (Vector2.Distance(goal, new Vector2(e.x, e.z)) < 1.5f) goal = new Vector2(px, pz);
                var d = PathDir(e, goal.x, goal.y); mx = d.x; mz = d.y; viaPath = true;
            }
            else if (dist > T.maxPref) { var d = PathDir(e, px, pz); mx = d.x; mz = d.y; viaPath = true; }
            else if (dist < T.minPref) { mx = -dx; mz = -dz; spd *= 0.8f; }
            else if (e.type == "sniper") { mx = mz = 0; }
            else
            {
                mx = -dz * e.strafe; mz = dx * e.strafe; spd *= e.type == "heavy" ? 0.4f : 0.6f;
                if (e.type == "heavy") { mx += dx * 0.6f; mz += dz * 0.6f; }
            }
            if (e.type == "sniper" && e.aimT >= 0) { mx = mz = 0; }
            // 엄폐물 6m 안으로 다가갈 때는 웅크려 걷기 (그 동작이 있는 모델만, 조금 느리게)
            bool crouchMove = e.rig != null && e.rig.animCrouchMove && e.hasCover && !atCover
                              && Vector2.Distance(new Vector2(e.x, e.z), e.cover) < 6f;
            if (crouchMove) spd = Mathf.Min(spd, 2.6f);
            if (e.hitReact > 0) spd *= 0.35f; // 맞는 순간 잠깐 멈칫
            foreach (var o in enemies)
            {
                if (o == e || !o.alive) continue;
                float sx = e.x - o.x, sz = e.z - o.z, d = Mathf.Sqrt(sx * sx + sz * sz);
                if (d < 1.2f && d > 0.001f) { mx += sx / d * 0.6f; mz += sz / d * 0.6f; }
            }
            float ml = Mathf.Sqrt(mx * mx + mz * mz);
            bool moving = false;
            float vwx = 0, vwz = 0;   // 실제로 움직인 속도(월드, m/s): 애니메이션 방향 블렌드용
            if (ml > 0.05f)
            {
                mx /= ml; mz /= ml;
                if (!viaPath) { var st = Steer(e, mx, mz); mx = st.x; mz = st.y; }
                float nx = e.x + mx * spd * dt, nz = e.z + mz * spd * dt;
                PushOut(ref nx, ref nz, 0.42f * e.s, 0, 1.8f * e.s, 0.3f);
                float moved = Mathf.Sqrt((nx - e.x) * (nx - e.x) + (nz - e.z) * (nz - e.z));
                if (dt > 0) { vwx = (nx - e.x) / dt; vwz = (nz - e.z) / dt; }
                e.x = nx; e.z = nz;
                moving = moved > 0.2f * spd * dt;
                e.stuckT = moved < 0.25f * spd * dt ? e.stuckT + dt : Mathf.Max(0, e.stuckT - dt);
                if (e.stuckT > 0.8f) { e.stuckT = 0; float a = Random.Range(0, Mathf.PI * 2); e.wx = Mathf.Cos(a); e.wz = Mathf.Sin(a); e.wander = Random.Range(0.4f, 0.8f); e.pathT = 0; }
            }
            ApplyKnock(e, false);

            // ---- 방향과 자세 ----
            float fy = (e.los || (e.seen && dist < 12) || atCover) ? Mathf.Atan2(dx, dz) : (ml > 0.05f ? Mathf.Atan2(mx, mz) : e.yaw);
            e.yaw += Mathf.DeltaAngle(e.yaw * Mathf.Rad2Deg, fy * Mathf.Rad2Deg) * Mathf.Deg2Rad * Mathf.Min(1, dt * 8);
            e.go.transform.position = new Vector3(e.x, 0, e.z);
            e.go.transform.rotation = Quaternion.Euler(0, e.yaw * Mathf.Rad2Deg, 0);
            if (moving) e.walk += dt * spd * 2.4f; else e.walk *= 0.85f;
            float amp = (moving ? 1 : 0.1f) * (1 - e.crouchK);
            float sw = Mathf.Sin(e.walk) * 30f * amp;
            // 걷기: 엉덩이 흔들기 + 다리를 앞으로 낼 때 무릎 굽힘. 웅크리기: 한쪽 무릎을 땅에 댐
            float bendL = (0.5f + 0.5f * Mathf.Sin(e.walk + 1.9f)) * 50f * amp, bendR = (0.5f + 0.5f * Mathf.Sin(e.walk + 1.9f + Mathf.PI)) * 50f * amp;
            e.legL.localRotation = Quaternion.Euler(-sw - 82f * e.crouchK, 0, 0); e.legR.localRotation = Quaternion.Euler(sw - 18f * e.crouchK, 0, 0);
            if (e.kneeL != null) { e.kneeL.localRotation = Quaternion.Euler(bendL + 84f * e.crouchK, 0, 0); e.kneeR.localRotation = Quaternion.Euler(bendR + 106f * e.crouchK, 0, 0); }
            var an = e.rig != null ? e.rig.anim : null;
            if (an != null)
            {
                if (e.rig.animSpeed) an.SetFloat("Speed", moving ? spd : 0);
                if (e.rig.animCrouch) an.SetBool("Crouch", e.crouchK > 0.5f);
                bool cm = crouchMove && moving; e.crouchMoving = cm;
                if (e.rig.animCrouchMove) an.SetBool("CrouchMove", cm);
                if (e.rig.animMove)
                {
                    // 몸 기준 속도: 앞 = (sin yaw, cos yaw), 오른쪽 = (cos yaw, -sin yaw)
                    float sy = Mathf.Sin(e.yaw), cy = Mathf.Cos(e.yaw);
                    float lx = vwx * cy - vwz * sy, lz = vwx * sy + vwz * cy, sp = Mathf.Sqrt(lx * lx + lz * lz);
                    if (cm && sp > 0.01f)
                    {
                        // 웅크려 걷기: 방향은 블렌드로, 빠르기는 재생 속도로 맞춤
                        float k = e.rig.crouchWalkSpeed / sp; lx *= k; lz *= k;
                        an.SetFloat("MoveAnim", Mathf.Clamp(sp / e.rig.crouchWalkSpeed, 0.7f, 2.5f));
                    }
                    an.SetFloat("MoveX", moving ? lx : 0, 0.12f, dt);
                    an.SetFloat("MoveZ", moving ? lz : 0, 0.12f, dt);
                }
            }
            // 맞으면 몸이 뒤로 젖혀짐
            if (e.hitReact > 0) e.hitReact -= dt;
            float hr = Mathf.Max(0, e.hitReact / 0.2f);
            var tiltAxis = Vector3.Cross(Vector3.up, e.hitDirLocal); if (tiltAxis.sqrMagnitude < 0.01f) tiltAxis = Vector3.right;
            e.root.localRotation = Quaternion.AngleAxis(16f * hr * hr, tiltAxis.normalized);
            // 코드 모델은 몸을 내려 웅크림, 웅크림 애니메이션이 있는 모델은 애니메이션이 자세를 맡음
            bool animCrouch = e.rig != null && e.rig.model && e.rig.animCrouch;
            e.root.localPosition = new Vector3(0, animCrouch ? 0 : -0.42f * e.crouchK, 0);

            if (e.armThrow > 0) e.armThrow -= dt;
            e.armR.localRotation = Quaternion.Euler(-150f * Mathf.Max(0, e.armThrow / 0.4f), 0, 0) * e.armBase;

            if (e.flash > 0)
            {
                e.flash -= dt; float v = Mathf.Max(0, e.flash / 0.1f);
                for (int i = 0; i < e.mats.Length; i++) e.mats[i].color = Color.Lerp(e.baseCols[i], Color.white, v * 0.8f);
            }

            // ---- 수류탄: 플레이어가 숨어 있으면 마지막으로 본 곳에 던짐 ----
            if (e.type == "assault" && wave >= 2 && !e.los && e.seen && e.sinceSeen > 0.8f && e.sinceSeen < 6 && e.nadeCd <= 0 && EnemyNadeCount() < 2)
            {
                float dn = Vector2.Distance(e.lastSeen, new Vector2(e.x, e.z));
                if (dn > 7 && dn < 22) { EnemyThrowNade(e); e.nadeCd = Random.Range(9f, 15f); }
                else e.nadeCd = 1.5f;
            }

            // ---- 사격 ----
            if (e.react > 0) e.react -= dt;
            e.cd -= dt;
            bool canShoot = e.crouchK < 0.3f;
            if (e.type == "sniper")
            {
                if (e.aimT >= 0)
                {
                    e.aimT -= dt;
                    var m = EnemyMuzzle(e);
                    e.laser.SetPosition(0, m);
                    e.laser.SetPosition(1, new Vector3(px + Mathf.Sin(gameTime * 13) * 0.15f, ChestY + 0.2f, pz));
                    e.laser.enabled = true;
                    var c = laserMat.color; c.a = 0.35f + 0.5f * (1 - e.aimT / 1.4f); laserMat.color = c;
                    if (!e.los || !canShoot) { e.aimT = -1; e.laser.enabled = false; e.cd = 1; }
                    else if (e.aimT < 0) { e.laser.enabled = false; EnemyFire(e, dist); e.cd = Random.Range(T.cdMin, T.cdMax); }
                }
                else if (e.los && canShoot && dist <= T.range && e.cd <= 0 && e.react <= 0) { e.aimT = 1.4f; Sound.Play("pin", 0.6f, RelPan(e.x, e.z)); }
                return;
            }
            if (e.burstN > 0)
            {
                e.burstT -= dt;
                if (e.burstT <= 0) { e.burstN--; e.burstT = T.interval; if (e.los && canShoot) EnemyFire(e, dist); else e.burstN = 0; }
            }
            else if (e.los && canShoot && dist <= T.range && e.cd <= 0 && e.react <= 0)
            {
                e.burstN = T.burst; e.burstT = 0;
                e.cd = Random.Range(T.cdMin, T.cdMax) * (1 - Mathf.Min(0.35f, 0.03f * (wave - 1)));
            }
        }

        Vector2 PathDir(Enemy e, float tx, float tz)
        {
            var here = new Vector2(e.x, e.z);
            if (e.pathT <= 0 || e.path.Count == 0 || Vector2.Distance(e.pathGoal, new Vector2(tx, tz)) > 2.5f)
            {
                if (!FindPath(e.x, e.z, tx, tz, e.path)) { e.path.Clear(); }
                e.pathIdx = 0; e.pathT = Random.Range(0.6f, 1.1f); e.pathGoal = new Vector2(tx, tz);
            }
            while (e.pathIdx < e.path.Count && Vector2.Distance(here, e.path[e.pathIdx]) < 0.6f) e.pathIdx++;
            Vector2 tgt = e.pathIdx < e.path.Count ? e.path[e.pathIdx] : new Vector2(tx, tz);
            var d = tgt - here;
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.zero;
        }

        void ApplyKnock(Enemy e, bool dead)
        {
            if (e.knock.sqrMagnitude < 0.0004f) return;
            float nx = e.x + e.knock.x * dt, nz = e.z + e.knock.y * dt;
            PushOut(ref nx, ref nz, 0.42f * e.s, 0, 1.8f * e.s, 0.3f);
            e.x = nx; e.z = nz;
            e.knock *= Mathf.Max(0, 1 - dt * (dead ? 4f : 9f));
            if (dead) e.go.transform.position = new Vector3(e.x, e.go.transform.position.y, e.z);
        }

        int EnemyNadeCount() { int n = 0; foreach (var g in grenades) if (g.enemy) n++; return n; }

        void EnemyFire(Enemy e, float dist)
        {
            var T = e.T; var mp = EnemyMuzzle(e); float pan = RelPan(e.x, e.z);
            float vol = Mathf.Clamp(1.2f / (1 + dist * 0.08f), 0.08f, 0.8f);
            Sound.Play(e.type == "heavy" || e.type == "sniper" ? "eheavy" : "eshot", vol, pan);
            Emit(mp, 3, new Color(1f, 0.82f, 0.5f), 1.5f, 0, 0.08f, false);
            float pspeed = hSpeed;
            float chance = T.acc * (1 - Mathf.Clamp01(dist / T.range) * 0.55f);
            if (pspeed > 3) chance *= 0.7f; if (pspeed > 6) chance *= 0.8f; if (crouch) chance *= 0.8f; if (!onGround) chance *= 0.8f;
            chance *= 1 + Mathf.Min(0.3f, 0.03f * (wave - 1));
            float dmg = 0;
            for (int i = 0; i < T.pellets; i++) if (Random.value < chance) dmg += T.dmg;
            var tgt = new Vector3(px, ChestY + Random.Range(-0.3f, 0.3f), pz);
            if (dmg > 0)
            {
                Tracer(mp, tgt, e.type == "sniper" ? new Color(1f, 0.44f, 0.38f) : new Color(1f, 0.75f, 0.44f), e.type == "sniper" ? 0.18f : 0.06f);
                DamagePlayer(dmg, e.x, e.z);
            }
            else
            {
                tgt += Random.onUnitSphere * Random.Range(0.6f, 1.4f);
                if (tgt.y < 0.1f) tgt.y = 0.1f;
                var dir = (tgt - mp).normalized;
                float t = WorldRay(mp, dir, dist + 15, out int hit);
                var end = mp + dir * t;
                Tracer(mp, end, new Color(1f, 0.75f, 0.44f), 0.06f);
                if (hit != 0) Emit(end, 4, new Color(0.79f, 0.63f, 0.44f), 2, 1, 0.3f, false);
                if (dist < 40 && Random.value < 0.5f) Sound.Play("whiz", 0.35f, pan);
            }
        }

        /// <summary>피해를 줍니다. dir = 맞은 방향(월드, 수평), force = 밀려나는 세기.</summary>
        bool DamageEnemy(Enemy e, float d, bool head, Vector3 dir = default, float force = 1.5f)
        {
            if (!e.alive) return false;
            e.hp -= d; e.flash = 0.1f; e.seen = true; e.react = Mathf.Min(e.react, 0.25f);
            e.recentDmg += d;
            dir.y = 0;
            if (dir.sqrMagnitude < 1e-4f) dir = new Vector3(e.x - px, 0, e.z - pz);
            dir.Normalize();
            var local = Quaternion.Euler(0, -e.yaw * Mathf.Rad2Deg, 0) * dir;
            e.hitDirLocal = local; e.hitReact = 0.2f;
            e.knock += new Vector2(dir.x, dir.z) * force / e.s;
            SpawnDamageNumber(new Vector3(e.x, (head ? 1.9f : 1.5f) * e.s, e.z), d, head);
            if (e.hp <= 0)
            {
                e.fallDirLocal = local;
                e.knock += new Vector2(dir.x, dir.z) * force * 1.5f / e.s;
                KillEnemy(e, head);
                if (head && e.helmet != null) PopHelmet(e, dir);
                return true;
            }
            return false;
        }

        /// <summary>맞은 방향(총알이 날아간 방향, 적 기준)과 헤드샷으로 사망 동작을 고릅니다.</summary>
        static int DieType(Enemy e, bool head)
        {
            var d = e.fallDirLocal;   // z<0: 앞에서 맞음, z>0: 뒤에서 맞음, x<0: 오른쪽에서, x>0: 왼쪽에서
            if (head) return e.crouchK > 0.5f ? 6 : d.z > 0.3f ? 5 : 4;
            if (Mathf.Abs(d.x) > Mathf.Abs(d.z) * 1.2f) return d.x < 0 ? 2 : 3;
            return d.z > 0 ? 1 : 0;
        }

        void KillEnemy(Enemy e, bool head)
        {
            e.alive = false;
            if (e.rig != null && e.rig.anim != null && e.rig.animDie)
            {
                e.dieType = DieType(e, head);
                if (e.rig.animDieType) e.rig.anim.SetInteger("DieType", e.dieType);
                e.rig.anim.SetTrigger("Die");
            }
            if (e.laser != null) { Destroy(e.laser.gameObject); e.laser = null; }
            for (int i = 0; i < e.mats.Length; i++) e.mats[i].color = e.baseCols[i] * 0.8f;
            kills++; if (head) heads++;
            int pts = e.T.score + (head ? 50 : 0);
            AddScore(pts);
            Sound.Play("kill", 0.6f);
            Feed(e.T.name + " 제거" + (head ? " - 헤드샷" : "") + " +" + pts);
            if (Random.value < 0.3f)
            {
                float r = Random.value;
                DropPickup(e.x, e.z, r < 0.55f ? PickType.Ammo : r < 0.85f ? PickType.Health : PickType.Nade);
            }
        }
    }
}
