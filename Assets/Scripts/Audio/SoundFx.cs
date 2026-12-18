using System;
using UnityEngine;

namespace MobileFPS
{
    /// <summary>
    /// Procedurally generated placeholder sounds (no audio files needed).
    /// Replace these clips with real assets later.
    /// </summary>
    public static class SoundFx
    {
        public static AudioClip Shot, ShotHeavy, EnemyShot, Reload, Dry, Hit, Kill, Hurt, PickupSound, Switch;

        const int Rate = 22050;
        static AudioSource[] pool;
        static int next;
        static System.Random rng;

        public static void Init(Transform parent)
        {
            if (Shot == null) Generate();
            var go = new GameObject("Audio2D");
            go.transform.SetParent(parent, false);
            pool = new AudioSource[8];
            for (int i = 0; i < pool.Length; i++)
            {
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                pool[i] = s;
            }
        }

        public static void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null || pool == null) return;
            var s = pool[next];
            next = (next + 1) % pool.Length;
            if (s == null) return;
            s.pitch = pitch;
            s.PlayOneShot(clip, volume);
        }

        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (clip != null) AudioSource.PlayClipAtPoint(clip, position, volume);
        }

        static float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);

        static float Click(float t, float start, float amp)
        {
            if (t < start) return 0f;
            return Noise() * Mathf.Exp(-(t - start) * 120f) * amp;
        }

        static float Sine(float freq, float t) => Mathf.Sin(2f * Mathf.PI * freq * t);

        static void Generate()
        {
            rng = new System.Random(42);
            Shot = Make("Shot", 0.35f,
                t => Noise() * Mathf.Exp(-t * 22f) * 0.8f + Sine(110f, t) * Mathf.Exp(-t * 18f) * 0.6f);
            ShotHeavy = Make("ShotHeavy", 0.6f,
                t => Noise() * Mathf.Exp(-t * 10f) * 0.85f + Sine(70f, t) * Mathf.Exp(-t * 8f) * 0.7f);
            EnemyShot = Make("EnemyShot", 0.3f,
                t => Noise() * Mathf.Exp(-t * 28f) * 0.7f + Sine(140f, t) * Mathf.Exp(-t * 20f) * 0.4f);
            Reload = Make("Reload", 0.6f, t => Click(t, 0f, 0.7f) + Click(t, 0.3f, 0.9f));
            Dry = Make("Dry", 0.1f, t => Click(t, 0f, 0.5f));
            Switch = Make("Switch", 0.25f, t => Click(t, 0f, 0.5f) + Click(t, 0.12f, 0.6f));
            Hit = Make("Hit", 0.12f, t => Sine(1400f, t) * Mathf.Exp(-t * 35f) * 0.5f);
            Kill = Make("Kill", 0.3f,
                t => Sine(t < 0.08f ? 900f : 1400f, t) * Mathf.Exp(-t * 10f) * 0.5f);
            Hurt = Make("Hurt", 0.3f,
                t => (Sine(150f, t) * 0.6f + Noise() * 0.3f) * Mathf.Exp(-t * 9f));
            PickupSound = Make("Pickup", 0.3f,
                t => Sine(600f + 2000f * t, t) * Mathf.Exp(-t * 6f) * 0.5f);
        }

        static AudioClip Make(string name, float length, Func<float, float> fn)
        {
            int n = Mathf.Max(1, (int)(Rate * length));
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                data[i] = Mathf.Clamp(fn(t), -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
