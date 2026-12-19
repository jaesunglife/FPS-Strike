using System.Collections.Generic;
using UnityEngine;

namespace FpsStrike
{
    public enum PickType { Health, Ammo, Nade }

    /// <summary>파티클(불꽃, 먼지), 총알 궤적, 폭발, 보급품.</summary>
    public partial class Game
    {
        ParticleSystem sparks, dust;
        ParticleSystem.EmitParams ep;
        class Trace { public LineRenderer lr; public float t, max; public Color c; }
        readonly List<Trace> traces = new List<Trace>();
        int traceIdx;
        class BlastFx { public GameObject go; public Material m; public Light l; public float t, r; }
        readonly List<BlastFx> blasts = new List<BlastFx>();

        void BuildFx()
        {
            var dot = Gfx.SoftDot();
            sparks = MakePS("Sparks", Gfx.Additive(dot, Color.white), 1f, 0.09f);
            dust = MakePS("Dust", Gfx.Sprite(Color.white, dot), 0.25f, 0.35f);
            var trMat = Gfx.Sprite(Color.white);
            for (int i = 0; i < 40; i++)
            {
                var go = new GameObject("Tracer");
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = trMat; lr.positionCount = 2; lr.widthMultiplier = 0.018f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
                lr.enabled = false;
                traces.Add(new Trace { lr = lr });
            }
        }

        ParticleSystem MakePS(string name, Material mat, float gravity, float size)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            main.gravityModifier = gravity;
            main.startSize = size;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                       new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = gr;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>n개의 파티클을 뿌립니다. hot = 빛나는 불꽃(가산 합성), 아니면 먼지.</summary>
        void Emit(Vector3 p, int n, Color c, float spd, float up, float life, bool hot)
        {
            var ps = hot ? sparks : dust;
            for (int i = 0; i < n; i++)
            {
                ep = new ParticleSystem.EmitParams
                {
                    position = p,
                    velocity = new Vector3(Random.Range(-1f, 1f) * spd, Random.Range(-0.3f, 1f) * spd + up, Random.Range(-1f, 1f) * spd),
                    startLifetime = life * Random.Range(0.5f, 1.2f),
                    startSize = (hot ? 0.09f : 0.35f) * Random.Range(0.6f, 1.3f),
                    startColor = c * Random.Range(0.8f, 1.15f)
                };
                var sc = ep.startColor; sc.a = 255; ep.startColor = sc;
                ps.Emit(ep, 1);
            }
        }

        void Tracer(Vector3 a, Vector3 b, Color c, float dur)
        {
            var T = traces[traceIdx]; traceIdx = (traceIdx + 1) % traces.Count;
            T.lr.SetPosition(0, a); T.lr.SetPosition(1, b);
            T.t = T.max = dur; T.c = c; T.lr.enabled = true;
            T.lr.startColor = T.lr.endColor = c;
        }

        void Blast(Vector3 p, float r)
        {
            var m = Gfx.Sprite(new Color(1f, 0.7f, 0.3f, 0.9f));
            var go = Gfx.Obj("Blast", Gfx.Sphere, m, null, p, Vector3.one * r * 0.6f, false);
            var lgo = new GameObject("BlastLight"); lgo.transform.position = p + Vector3.up;
            var l = lgo.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.25f); l.range = r * 4; l.intensity = 6;
            blasts.Add(new BlastFx { go = go, m = m, l = l, r = r });
        }

        void UpdateFx()
        {
            foreach (var T in traces)
            {
                if (T.t <= 0) continue;
                T.t -= dt;
                if (T.t <= 0) { T.lr.enabled = false; continue; }
                var c = T.c; c.a = T.t / T.max; T.lr.startColor = c; c.a *= 0.4f; T.lr.endColor = c;
            }
            for (int i = blasts.Count - 1; i >= 0; i--)
            {
                var b = blasts[i]; b.t += dt; float k = b.t / 0.45f;
                b.go.transform.localScale = Vector3.one * b.r * 2 * (0.3f + k * 0.9f);
                b.m.color = new Color(1f, Mathf.Lerp(0.75f, 0.3f, k), Mathf.Lerp(0.35f, 0.1f, k), Mathf.Max(0, 0.9f * (1 - k)));
                b.l.intensity = Mathf.Max(0, 6 * (1 - k));
                if (k >= 1) { Destroy(b.go); Destroy(b.m); Destroy(b.l.gameObject); blasts.RemoveAt(i); }
            }
            UpdateDebris();
            for (int i = 0; i < flames.Count; i++)
            {
                float f = 1 + Mathf.Sin(Time.time * 9 + i * 1.7f) * 0.12f;
                flames[i].localScale = new Vector3(1.1f, 2.4f * f, 1.1f);
            }
        }

        // ---------------- 보급품 ----------------
        class Pickup { public PickType type; public GameObject go, ring, icon; public float x, z, y, t, life; }
        readonly List<Pickup> pickups = new List<Pickup>();
        Material pkHealth, pkAmmo, pkNade, pkCross, pkBand, pkBrass, pkCopper, pkSteel, pkBlack;
        Material[] pkIcons;
        Material[] ringMats;

        void DropPickup(float x, float z, PickType type)
        {
            if (pkHealth == null)
            {
                pkHealth = Gfx.Lit(new Color(0.92f, 0.9f, 0.86f), null, 0.35f); pkAmmo = Gfx.Lit(new Color(0.33f, 0.37f, 0.2f), null, 0.2f); pkNade = Gfx.Lit(new Color(0.27f, 0.32f, 0.18f), null, 0.25f);
                pkCross = Gfx.Unlit(new Color(0.88f, 0.16f, 0.13f)); pkBand = Gfx.Unlit(new Color(1f, 0.75f, 0.25f));
                pkBrass = Gfx.Metal(new Color(0.78f, 0.6f, 0.25f), 0.85f, 0.6f); pkCopper = Gfx.Metal(new Color(0.72f, 0.4f, 0.24f), 0.85f, 0.55f);
                pkSteel = Gfx.Metal(new Color(0.45f, 0.46f, 0.48f), 0.8f, 0.5f); pkBlack = Gfx.Lit(new Color(0.08f, 0.08f, 0.08f), null, 0.2f);
                ringMats = new[] { Gfx.Sprite(new Color(1f, 0.31f, 0.25f, 0.7f)), Gfx.Sprite(new Color(1f, 0.75f, 0.25f, 0.7f)), Gfx.Sprite(new Color(0.56f, 1f, 0.38f, 0.7f)) };
                pkIcons = new Material[3];
                for (int k = 0; k < 3; k++) pkIcons[k] = Gfx.Sprite(Color.white, Gfx.PickupIcon(k));
            }
            var go = new GameObject("Pickup_" + type); var t = go.transform;
            GameObject B(string n, Material m, Vector3 p, Vector3 sc, float rx = 0, float rz = 0) { var o = Gfx.Obj(n, Gfx.Cube, m, t, p, sc); o.transform.localRotation = Quaternion.Euler(rx, 0, rz); return o; }
            GameObject C(string n, Material m, Vector3 p, float r, float h, float rx = 0, float rz = 0) { var o = Gfx.Obj(n, Gfx.Cylinder, m, t, p, new Vector3(r * 2, h / 2, r * 2)); o.transform.localRotation = Quaternion.Euler(rx, 0, rz); return o; }
            if (type == PickType.Health)
            {
                // 구급상자: 몸통, 뚜껑 이음선, 손잡이, 잠금쇠, 앞뒤·위 빨간 십자
                B("box", pkHealth, Vector3.zero, new Vector3(0.5f, 0.3f, 0.2f));
                B("seam", pkBlack, new Vector3(0, 0.06f, 0), new Vector3(0.505f, 0.012f, 0.205f));
                B("hL", pkBlack, new Vector3(-0.08f, 0.18f, 0), new Vector3(0.025f, 0.06f, 0.04f));
                B("hR", pkBlack, new Vector3(0.08f, 0.18f, 0), new Vector3(0.025f, 0.06f, 0.04f));
                B("hT", pkBlack, new Vector3(0, 0.21f, 0), new Vector3(0.19f, 0.025f, 0.045f));
                B("l1", pkSteel, new Vector3(-0.17f, 0.06f, 0.105f), new Vector3(0.04f, 0.05f, 0.012f));
                B("l2", pkSteel, new Vector3(0.17f, 0.06f, 0.105f), new Vector3(0.04f, 0.05f, 0.012f));
                foreach (float zz in new[] { 0.102f, -0.102f })
                {
                    Gfx.Obj("c1", Gfx.Cube, pkCross, t, new Vector3(0, -0.03f, zz), new Vector3(0.05f, 0.15f, 0.004f), false);
                    Gfx.Obj("c2", Gfx.Cube, pkCross, t, new Vector3(0, -0.03f, zz), new Vector3(0.15f, 0.05f, 0.004f), false);
                }
            }
            else if (type == PickType.Ammo)
            {
                // 탄약통: 국방색 통, 뚜껑, 손잡이, 노란 표시 띠, 위로 삐져나온 탄약
                B("box", pkAmmo, Vector3.zero, new Vector3(0.46f, 0.26f, 0.2f));
                B("lid", pkAmmo, new Vector3(-0.03f, 0.145f, 0), new Vector3(0.4f, 0.03f, 0.21f));
                B("hinge", pkBlack, new Vector3(0.2f, 0.145f, 0), new Vector3(0.03f, 0.04f, 0.22f));
                B("grip", pkBlack, new Vector3(-0.03f, 0.175f, 0), new Vector3(0.2f, 0.02f, 0.04f));
                B("band", pkBand, new Vector3(0, -0.02f, 0.101f), new Vector3(0.3f, 0.05f, 0.004f));
                B("band2", pkBand, new Vector3(0, -0.02f, -0.101f), new Vector3(0.3f, 0.05f, 0.004f));
                for (int i = 0; i < 5; i++)
                {
                    float bx = 0.13f + (i - 2) * 0.03f;
                    C("case", pkBrass, new Vector3(bx - 0.13f, 0.2f, 0.11f), 0.011f, 0.09f, -25, 0);
                    C("tip", pkCopper, new Vector3(bx - 0.13f, 0.253f, 0.135f), 0.008f, 0.035f, -25, 0);
                }
            }
            else
            {
                // 세열 수류탄: 홈 파인 몸통, 신관, 안전손잡이, 안전핀 고리
                var body = Gfx.Obj("body", Gfx.Sphere, pkNade, t, Vector3.zero, new Vector3(0.22f, 0.28f, 0.22f));
                for (int i = -1; i <= 1; i++) Gfx.Obj("groove", Gfx.Cylinder, pkBlack, t, new Vector3(0, i * 0.07f, 0), new Vector3(0.225f - Mathf.Abs(i) * 0.03f, 0.004f, 0.225f - Mathf.Abs(i) * 0.03f));
                C("fuse", pkSteel, new Vector3(0, 0.15f, 0), 0.035f, 0.06f);
                B("spoon", pkSteel, new Vector3(0.05f, 0.08f, 0), new Vector3(0.025f, 0.17f, 0.04f), 0, 12);
                B("spoonTop", pkSteel, new Vector3(0.03f, 0.175f, 0), new Vector3(0.06f, 0.015f, 0.04f));
                var pin = C("pin", pkSteel, new Vector3(-0.06f, 0.17f, 0), 0.03f, 0.006f, 90, 0);
                C("pinIn", pkNade, new Vector3(-0.06f, 0.17f, 0), 0.022f, 0.008f, 90, 0);
            }
            float gy = GroundAt(x, z, 0.2f, 10, 0);
            go.transform.position = new Vector3(x, gy + 0.5f, z);
            var ring = Gfx.Obj("Ring", Gfx.Cylinder, ringMats[(int)type], null, new Vector3(x, gy + 0.02f, z), new Vector3(1.1f, 0.005f, 1.1f), false);
            // 머리 위에 떠 있는 아이콘: 멀리서도 무엇인지 알 수 있게
            var icon = Gfx.Obj("Icon", Gfx.Quad, pkIcons[(int)type], null, new Vector3(x, gy + 1.25f, z), Vector3.one * 0.42f, false);
            pickups.Add(new Pickup { type = type, go = go, ring = ring, icon = icon, x = x, z = z, y = gy, t = Random.Range(0f, 6f), life = 40 });
        }

        void UpdatePickups()
        {
            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                var p = pickups[i]; p.t += dt; p.life -= dt;
                p.go.transform.position = new Vector3(p.x, p.y + 0.55f + Mathf.Sin(p.t * 3) * 0.1f, p.z);
                p.go.transform.rotation = Quaternion.Euler(0, p.t * 92, 0);
                if (p.icon != null)
                {
                    p.icon.transform.position = new Vector3(p.x, p.y + 1.25f + Mathf.Sin(p.t * 3) * 0.05f, p.z);
                    p.icon.transform.rotation = camT.rotation;   // 항상 카메라를 향함
                    if (p.life < 5) p.icon.SetActive(Mathf.Sin(p.life * 12) > 0);   // 곧 사라지면 깜빡임
                }
                float d = Mathf.Sqrt((p.x - px) * (p.x - px) + (p.z - pz) * (p.z - pz));
                bool take = d < 1.3f && Mathf.Abs(py - p.y) < 1.5f;
                if (take)
                {
                    if (p.type == PickType.Health)
                    {
                        if (hp >= 100) take = false; else { hp = Mathf.Min(100, hp + 45); Feed("체력 +45"); }
                    }
                    else if (p.type == PickType.Ammo)
                    {
                        bool any = false;
                        int[][] adds = { new[] { 0, 90 }, new[] { 2, 12 } };
                        foreach (var a in adds)
                        {
                            int wi = a[0];
                            if (resAmmo[wi] >= 0 && resAmmo[wi] < weapons[wi].maxRes) { resAmmo[wi] = Mathf.Min(weapons[wi].maxRes, resAmmo[wi] + a[1]); any = true; }
                        }
                        if (!any) take = false; else Feed("탄약 보급");
                    }
                    else
                    {
                        if (nades >= 4) take = false; else { nades++; Feed("수류탄 +1"); }
                    }
                }
                if (take) Sound.Play("pickup", 0.7f);
                if (take || p.life <= 0) { Destroy(p.go); Destroy(p.ring); if (p.icon != null) Destroy(p.icon); pickups.RemoveAt(i); }
            }
        }
    }
}

namespace FpsStrike
{
    /// <summary>타격감 효과: 총알 자국, 탄피, 날아가는 헬멧, 피해 숫자.</summary>
    public partial class Game
    {
        // ---------- 총알 자국 ----------
        GameObject[] holes; int holeIdx; Material holeMat;

        void BulletHole(Vector3 p, Vector3 dir, int hitKind)
        {
            if (holes == null)
            {
                holes = new GameObject[120];
                holeMat = Gfx.Sprite(new Color(0.08f, 0.07f, 0.06f, 0.85f), Gfx.Circle(32, Color.white, false));
            }
            Vector3 n = Vector3.up;
            if (hitKind == 1)
            {
                // 맞은 상자의 어느 면인지: 맞은 점에 가장 가까운 면
                float best = float.MaxValue;
                foreach (var b in boxes)
                {
                    if (p.x < b.x0 - 0.02f || p.x > b.x1 + 0.02f || p.y < b.y0 - 0.02f || p.y > b.y1 + 0.02f || p.z < b.z0 - 0.02f || p.z > b.z1 + 0.02f) continue;
                    void Try(float d, Vector3 nn) { d = Mathf.Abs(d); if (d < best) { best = d; n = nn; } }
                    Try(p.x - b.x0, Vector3.left); Try(b.x1 - p.x, Vector3.right);
                    Try(p.y - b.y0, Vector3.down); Try(b.y1 - p.y, Vector3.up);
                    Try(p.z - b.z0, Vector3.back); Try(b.z1 - p.z, Vector3.forward);
                }
                if (Vector3.Dot(n, dir) > 0) n = -n;
            }
            var go = holes[holeIdx];
            if (go == null) { go = Gfx.Obj("Hole", Gfx.Quad, holeMat, null, Vector3.zero, Vector3.one, false); holes[holeIdx] = go; }
            holeIdx = (holeIdx + 1) % holes.Length;
            go.transform.position = p + n * 0.012f;
            go.transform.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            go.transform.localScale = Vector3.one * Random.Range(0.08f, 0.13f);
        }

        // ---------- 탄피, 헬멧 같은 튕기는 조각 ----------
        class Debris { public Transform t; public Vector3 v, spin; public float life; public bool shell, tinked; }
        readonly List<Debris> debris = new List<Debris>();
        Material brassMat, redShellMat;

        void EjectShell(bool shotgun)
        {
            if (brassMat == null) { brassMat = Gfx.Lit(new Color(0.85f, 0.65f, 0.25f), null, 0.6f); redShellMat = Gfx.Lit(new Color(0.7f, 0.12f, 0.1f)); }
            var size = shotgun ? new Vector3(0.022f, 0.022f, 0.06f) : new Vector3(0.012f, 0.012f, 0.032f);
            var pos = camT.position + camT.right * 0.2f + camT.forward * 0.35f - camT.up * 0.12f;
            var go = Gfx.Obj("Shell", Gfx.Cube, shotgun ? redShellMat : brassMat, null, pos, size, false);
            var v = camT.right * Random.Range(2f, 3.2f) + camT.up * Random.Range(1.5f, 2.6f) + camT.forward * Random.Range(-0.4f, 0.3f) + new Vector3(vx, 0, vz);
            debris.Add(new Debris { t = go.transform, v = v, spin = Random.insideUnitSphere * 900f, life = 4f, shell = true });
            if (debris.Count > 60) { Destroy(debris[0].t.gameObject); debris.RemoveAt(0); }
        }

        void PopHelmet(Enemy e, Vector3 dir)
        {
            var h = e.helmet; e.helmet = null;
            var wp = h.position; var wr = h.rotation; var ws = h.lossyScale;
            h.SetParent(null, true);
            h.position = wp; h.rotation = wr; h.localScale = ws;
            debris.Add(new Debris { t = h, v = dir * 3.5f + Vector3.up * 4.5f, spin = Random.insideUnitSphere * 720f, life = 5f });
        }

        void UpdateDebris()
        {
            for (int i = debris.Count - 1; i >= 0; i--)
            {
                var d = debris[i];
                if (d.t == null) { debris.RemoveAt(i); continue; }
                d.life -= dt;
                d.v.y -= 20f * dt;
                var p = d.t.position + d.v * dt;
                float gy = GroundAt(p.x, p.z, 0.02f, d.t.position.y, 0.02f);
                if (p.y < gy + 0.02f)
                {
                    p.y = gy + 0.02f;
                    if (d.v.y < -1.5f && d.shell && !d.tinked) { d.tinked = true; float dd = Vector3.Distance(p, camT.position); if (dd < 8) Sound.Play("shell", 0.35f / (1 + dd * 0.3f)); }
                    d.v.y *= -0.35f; d.v.x *= 0.6f; d.v.z *= 0.6f; d.spin *= 0.5f;
                }
                d.t.position = p;
                d.t.Rotate(d.spin * dt, Space.World);
                if (d.life <= 0) { Destroy(d.t.gameObject); debris.RemoveAt(i); }
            }
        }

        // ---------- 피해 숫자 ----------
        class DmgNum { public Vector3 p; public string txt; public float t; public bool head; public float ox; }
        readonly List<DmgNum> dmgNums = new List<DmgNum>();

        void SpawnDamageNumber(Vector3 p, float d, bool head)
        {
            // 같은 적에게 같은 프레임에 들어간 산탄은 하나로 합쳐 보입니다
            dmgNums.Add(new DmgNum { p = p, txt = Mathf.RoundToInt(d).ToString(), t = 0.8f, head = head, ox = Random.Range(-14f, 14f) });
            if (dmgNums.Count > 24) dmgNums.RemoveAt(0);
        }

        void DrawDamageNumbers(float u, float hdt)
        {
            for (int i = dmgNums.Count - 1; i >= 0; i--)
            {
                var n = dmgNums[i]; n.t -= hdt;
                if (n.t <= 0) { dmgNums.RemoveAt(i); continue; }
                var sp = cam.WorldToScreenPoint(n.p + Vector3.up * (0.8f - n.t) * 0.9f);
                if (sp.z < 0.1f) continue;
                float a = Mathf.Clamp01(n.t / 0.35f);
                var r = new Rect(sp.x - 40 * u + n.ox * u, Screen.height - sp.y - 14 * u, 80 * u, 28 * u);
                Txt(r, n.txt, n.head ? stMid : stSmall, TextAnchor.MiddleCenter, n.head ? new Color(1f, 0.35f, 0.25f, a) : new Color(1f, 0.92f, 0.7f, a));
            }
        }
    }
}
