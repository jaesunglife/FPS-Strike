using System.Collections.Generic;
using UnityEngine;

namespace FpsStrike
{
    /// <summary>
    /// 효과음을 시작할 때 코드로 합성해 AudioClip으로 만들어 둡니다 (외부 소리 파일 없음, WebGL에서도 동작).
    /// </summary>
    public static class Sound
    {
        const int SR = 22050;
        static readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        static AudioSource[] pool;
        static int next;
        static System.Random rng = new System.Random(11);
        public static float Volume = 0.7f;

        // ---------- 합성 도구 ----------
        class Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;
            public Biquad(bool band, float f, float q)
            {
                float w = 2 * Mathf.PI * Mathf.Min(f, SR * 0.45f) / SR, cs = Mathf.Cos(w), al = Mathf.Sin(w) / (2 * q), a0 = 1 + al;
                if (band) { b0 = al; b1 = 0; b2 = -al; }
                else { b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = (1 - cs) / 2; }
                b0 /= a0; b1 /= a0; b2 /= a0; a1 = -2 * cs / a0; a2 = (1 - al) / a0;
            }
            public float Run(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y; return y;
            }
        }

        static float[] Buf(float dur) => new float[Mathf.Max(1, (int)(dur * SR))];

        static float Env(float t, float vol, float decay) => vol * Mathf.Pow(0.001f, Mathf.Clamp01(t / decay));

        static void Noise(float[] o, float delay, float dur, float freq, float q, float vol, bool band = false, float decay = -1)
        {
            if (decay < 0) decay = dur;
            var f = new Biquad(band, freq, q);
            int s0 = (int)(delay * SR);
            for (int i = 0; i < (int)(dur * SR) && s0 + i < o.Length; i++)
            {
                float t = i / (float)SR;
                o[s0 + i] += f.Run((float)rng.NextDouble() * 2 - 1) * Env(t, vol, decay);
            }
        }

        static void Tone(float[] o, float delay, float f0, float f1, float dur, float vol, char wave = 's')
        {
            int s0 = (int)(delay * SR); double ph = 0;
            for (int i = 0; i < (int)(dur * SR) && s0 + i < o.Length; i++)
            {
                float t = i / (float)SR;
                float f = f0 * Mathf.Pow(Mathf.Max(f1, 1) / f0, t / dur);
                ph += f / SR; float p = (float)(ph - System.Math.Floor(ph));
                float v;
                switch (wave)
                {
                    case 'q': v = p < 0.5f ? 1 : -1; break;
                    case 't': v = 4 * Mathf.Abs(p - 0.5f) - 1; break;
                    case 'w': v = 2 * p - 1; break;
                    default: v = Mathf.Sin(p * 2 * Mathf.PI); break;
                }
                o[s0 + i] += v * Env(t, vol, dur);
            }
        }

        static AudioClip Make(string name, float[] d)
        {
            float peak = 0; foreach (var s in d) peak = Mathf.Max(peak, Mathf.Abs(s));
            if (peak > 1) for (int i = 0; i < d.Length; i++) d[i] /= peak;
            var c = AudioClip.Create(name, d.Length, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        static void Add(string name, int variants, System.Func<float[]> gen)
        {
            var arr = new AudioClip[variants];
            for (int i = 0; i < variants; i++) arr[i] = Make(name + i, gen());
            clips[name] = arr;
        }

        public static void Init(GameObject host)
        {
            pool = new AudioSource[20];
            for (int i = 0; i < pool.Length; i++)
            {
                var s = host.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 0;
                pool[i] = s;
            }
            if (Object.FindFirstObjectByType<AudioListener>() == null) host.AddComponent<AudioListener>();

            // 총소리: 날카로운 파열음 + 몸통 + 낮은 울림 + 긴 꼬리(메아리)를 겹쳐 묵직하게
            Add("rifle", 3, () => { var o = Buf(0.6f); Noise(o, 0, 0.05f, 3200, 0.8f, 0.9f, true); Noise(o, 0, 0.2f, 1500, 0.7f, 1f); Tone(o, 0, 120, 38, 0.18f, 0.9f); Noise(o, 0.03f, 0.55f, 450, 0.6f, 0.25f, false, 0.5f); return o; });
            Add("pistol", 2, () => { var o = Buf(0.45f); Noise(o, 0, 0.04f, 3800, 0.9f, 0.8f, true); Noise(o, 0, 0.14f, 2000, 0.8f, 0.8f); Tone(o, 0, 180, 55, 0.12f, 0.6f); Noise(o, 0.02f, 0.4f, 600, 0.6f, 0.18f, false, 0.38f); return o; });
            Add("shotgun", 2, () => { var o = Buf(0.9f); Noise(o, 0, 0.07f, 2400, 0.7f, 1f, true); Noise(o, 0, 0.45f, 900, 0.6f, 1f, false, 0.35f); Tone(o, 0, 85, 28, 0.32f, 1f); Noise(o, 0.05f, 0.85f, 350, 0.6f, 0.35f, false, 0.8f); Tone(o, 0.45f, 700, 500, 0.05f, 0.2f, 'q'); Tone(o, 0.6f, 500, 400, 0.06f, 0.2f, 'q'); return o; });
            Add("empty", 1, () => { var o = Buf(0.05f); Tone(o, 0, 1800, 1500, 0.03f, 0.25f, 'q'); return o; });
            Add("reload", 1, () => { var o = Buf(1f); Tone(o, 0, 900, 700, 0.04f, 0.25f, 'q'); Tone(o, 0.35f, 600, 500, 0.05f, 0.25f, 'q'); Tone(o, 0.9f, 1300, 1200, 0.04f, 0.25f, 'q'); return o; });
            Add("hit", 1, () => { var o = Buf(0.06f); Tone(o, 0, 1600, 1400, 0.05f, 0.3f); return o; });
            Add("head", 1, () => { var o = Buf(0.12f); Tone(o, 0, 2200, 2000, 0.08f, 0.3f); Tone(o, 0.04f, 1400, 1300, 0.06f, 0.2f); return o; });
            Add("kill", 1, () => { var o = Buf(0.14f); Tone(o, 0, 700, 1100, 0.12f, 0.3f, 't'); return o; });
            Add("hurt", 2, () => { var o = Buf(0.22f); Tone(o, 0, 140, 60, 0.2f, 0.6f, 'w'); Noise(o, 0, 0.15f, 600, 1, 0.4f); return o; });
            Add("eshot", 3, () => { var o = Buf(0.18f); Noise(o, 0, 0.16f, 1600, 0.7f, 0.9f); return o; });
            Add("eheavy", 2, () => { var o = Buf(0.32f); Noise(o, 0, 0.3f, 900, 0.7f, 1f); return o; });
            Add("whiz", 2, () => { var o = Buf(0.14f); Noise(o, 0, 0.12f, 3500, 4, 0.6f, true); return o; });
            Add("boom", 2, () => { var o = Buf(1.3f); Noise(o, 0, 1.2f, 500, 0.5f, 1f, false, 1.1f); Tone(o, 0, 80, 25, 0.6f, 0.9f); return o; });
            Add("pickup", 1, () => { var o = Buf(0.2f); Tone(o, 0, 600, 900, 0.08f, 0.3f, 't'); Tone(o, 0.07f, 900, 1300, 0.1f, 0.3f, 't'); return o; });
            Add("wave", 1, () => { var o = Buf(0.6f); Tone(o, 0, 330, 330, 0.25f, 0.3f, 'q'); Tone(o, 0.22f, 495, 495, 0.35f, 0.3f, 'q'); return o; });
            Add("step", 3, () => { var o = Buf(0.07f); Noise(o, 0, 0.06f, 500, 1, 0.5f); return o; });
            Add("shell", 3, () => { var o = Buf(0.12f); Tone(o, 0, 4200 + (float)rng.NextDouble() * 900, 3800, 0.09f, 0.35f); Tone(o, 0.04f, 3100, 3000, 0.06f, 0.2f); return o; });
            Add("pin", 1, () => { var o = Buf(0.05f); Tone(o, 0, 2400, 2600, 0.04f, 0.2f, 'q'); return o; });
        }

        public static void Play(string name, float vol = 1f, float pan = 0f, float pitch = 1f)
        {
            if (pool == null || !clips.TryGetValue(name, out var arr)) return;
            var s = pool[next]; next = (next + 1) % pool.Length;
            s.Stop();
            s.clip = arr[rng.Next(arr.Length)];
            s.volume = Mathf.Clamp01(vol * Volume);
            s.panStereo = Mathf.Clamp(pan, -1, 1);
            s.pitch = pitch * (0.95f + (float)rng.NextDouble() * 0.1f);
            s.Play();
        }
    }
}
