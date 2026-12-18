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
            for (int i = 0; i < flames.Count; i++)
            {
                float f = 1 + Mathf.Sin(Time.time * 9 + i * 1.7f) * 0.12f;
                flames[i].localScale = new Vector3(1.1f, 2.4f * f, 1.1f);
            }
        }

        // ---------------- 보급품 ----------------
        class Pickup { public PickType type; public GameObject go, ring; public float x, z, y, t, life; }
        readonly List<Pickup> pickups = new List<Pickup>();
        Material pkHealth, pkAmmo, pkNade, pkCross, pkBand;
        Material[] ringMats;

        void DropPickup(float x, float z, PickType type)
        {
            if (pkHealth == null)
            {
                pkHealth = Gfx.Lit(new Color(0.91f, 0.89f, 0.85f)); pkAmmo = Gfx.Lit(new Color(0.37f, 0.42f, 0.23f)); pkNade = Gfx.Lit(new Color(0.24f, 0.29f, 0.16f));
                pkCross = Gfx.Unlit(new Color(0.88f, 0.16f, 0.13f)); pkBand = Gfx.Unlit(new Color(1f, 0.75f, 0.25f));
                ringMats = new[] { Gfx.Sprite(new Color(1f, 0.31f, 0.25f, 0.7f)), Gfx.Sprite(new Color(1f, 0.75f, 0.25f, 0.7f)), Gfx.Sprite(new Color(0.56f, 1f, 0.38f, 0.7f)) };
            }
            var go = new GameObject("Pickup_" + type); var t = go.transform;
            if (type == PickType.Health)
            {
                Gfx.Obj("box", Gfx.Cube, pkHealth, t, Vector3.zero, new Vector3(0.5f, 0.32f, 0.36f));
                Gfx.Obj("c1", Gfx.Cube, pkCross, t, Vector3.zero, new Vector3(0.06f, 0.18f, 0.37f), false);
                Gfx.Obj("c2", Gfx.Cube, pkCross, t, Vector3.zero, new Vector3(0.18f, 0.06f, 0.37f), false);
            }
            else if (type == PickType.Ammo)
            {
                Gfx.Obj("box", Gfx.Cube, pkAmmo, t, Vector3.zero, new Vector3(0.55f, 0.3f, 0.3f));
                Gfx.Obj("band", Gfx.Cube, pkBand, t, Vector3.zero, new Vector3(0.56f, 0.05f, 0.31f), false);
            }
            else
            {
                Gfx.Obj("ball", Gfx.Sphere, pkNade, t, Vector3.zero, Vector3.one * 0.32f);
                Gfx.Obj("lever", Gfx.Cube, mDark, t, new Vector3(0, 0.18f, 0), new Vector3(0.06f, 0.1f, 0.06f));
            }
            float gy = GroundAt(x, z, 0.2f, 10, 0);
            go.transform.position = new Vector3(x, gy + 0.5f, z);
            var ring = Gfx.Obj("Ring", Gfx.Cylinder, ringMats[(int)type], null, new Vector3(x, gy + 0.02f, z), new Vector3(1.1f, 0.005f, 1.1f), false);
            pickups.Add(new Pickup { type = type, go = go, ring = ring, x = x, z = z, y = gy, t = Random.Range(0f, 6f), life = 40 });
        }

        void UpdatePickups()
        {
            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                var p = pickups[i]; p.t += dt; p.life -= dt;
                p.go.transform.position = new Vector3(p.x, p.y + 0.55f + Mathf.Sin(p.t * 3) * 0.1f, p.z);
                p.go.transform.rotation = Quaternion.Euler(0, p.t * 92, 0);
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
                if (take || p.life <= 0) { Destroy(p.go); Destroy(p.ring); pickups.RemoveAt(i); }
            }
        }
    }
}
