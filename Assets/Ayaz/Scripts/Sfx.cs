using System.Collections.Generic;
using UnityEngine;

namespace Ayaz
{
    // All sounds are synthesised at startup (no external audio files): shots, hits, footsteps, slow-motion, ambience.
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        const int SR = 44100;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource one, amb, drone;
        System.Random rng = new System.Random(7);

        float N() => (float)(rng.NextDouble() * 2 - 1);

        AudioClip Make(string name, float len, System.Func<float, float, float> f)
        {
            int n = (int)(SR * len); var d = new float[n]; float prev = 0;
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Mathf.Clamp(f(t, prev), -1f, 1f); prev = d[i]; }
            var c = AudioClip.Create(name, n, 1, SR, false); c.SetData(d, 0); clips[name] = c; return c;
        }

        void Awake()
        {
            I = this;
            // pistol: sharp crack + low body + tail
            float lp = 0;
            Make("shot", 0.55f, (t, p) => { float e = Mathf.Exp(-t * 18f); lp += (N() - lp) * 0.35f; return (N() * Mathf.Exp(-t * 60f) * 0.9f + lp * e * 1.2f + Mathf.Sin(t * 2 * Mathf.PI * 70f) * Mathf.Exp(-t * 14f) * 0.8f) * 0.9f; });
            float lp2 = 0;
            Make("eshot", 0.5f, (t, p) => { lp2 += (N() - lp2) * 0.2f; return (lp2 * Mathf.Exp(-t * 16f) * 1.4f + Mathf.Sin(t * 2 * Mathf.PI * 60f) * Mathf.Exp(-t * 12f) * 0.6f) * 0.7f; });
            Make("hit", 0.18f, (t, p) => (N() * 0.5f + Mathf.Sin(t * 2 * Mathf.PI * 140f)) * Mathf.Exp(-t * 30f) * 0.6f);
            Make("ric", 0.35f, (t, p) => Mathf.Sin(t * 2 * Mathf.PI * (2400f - t * 3000f)) * Mathf.Exp(-t * 12f) * 0.25f + N() * Mathf.Exp(-t * 80f) * 0.3f);
            float lp3 = 0;
            Make("step", 0.12f, (t, p) => { lp3 += (N() - lp3) * 0.15f; return lp3 * Mathf.Exp(-t * 45f) * 1.4f; });
            Make("click", 0.06f, (t, p) => N() * Mathf.Exp(-t * 120f) * 0.5f);
            Make("reload", 0.9f, (t, p) => (t < 0.08f ? N() * Mathf.Exp(-t * 90f) : 0f) + (t > 0.6f && t < 0.68f ? N() * Mathf.Exp(-(t - 0.6f) * 90f) : 0f) * 0.8f);
            Make("whoosh", 1.2f, (t, p) => { float f = Mathf.Lerp(600f, 60f, t / 1.2f); return (Mathf.Sin(t * 2 * Mathf.PI * f) * 0.4f + N() * 0.15f) * Mathf.Sin(Mathf.PI * t / 1.2f); });
            Make("gate", 1.6f, (t, p) => (Mathf.Sin(t * 2 * Mathf.PI * 45f) * 0.5f + N() * 0.25f) * Mathf.Sin(Mathf.PI * t / 1.6f) * 0.6f);
            Make("tea", 0.5f, (t, p) => Mathf.Sin(t * 2 * Mathf.PI * (900f + Mathf.Sin(t * 40f) * 40f)) * Mathf.Exp(-t * 8f) * 0.25f);
            Make("thud", 0.4f, (t, p) => (Mathf.Sin(t * 2 * Mathf.PI * 55f) + N() * 0.3f) * Mathf.Exp(-t * 10f) * 0.7f);
            // ambience: fluorescent hum + distant wind (looping)
            float wl = 0;
            Make("amb", 8f, (t, p) => { wl += (N() - wl) * 0.004f; float hum = Mathf.Sin(t * 2 * Mathf.PI * 100f) * 0.04f + Mathf.Sin(t * 2 * Mathf.PI * 200f) * 0.015f; return hum + wl * 3f * (0.6f + 0.4f * Mathf.Sin(t * 0.8f)); });
            // noir drone: low minor chord swelling slowly (looping)
            Make("drone", 16f, (t, p) =>
            {
                float sw = 0.55f + 0.45f * Mathf.Sin(t * 2 * Mathf.PI / 16f);
                float a = Mathf.Sin(t * 2 * Mathf.PI * 55f) + 0.6f * Mathf.Sin(t * 2 * Mathf.PI * 65.4f) + 0.5f * Mathf.Sin(t * 2 * Mathf.PI * 82.4f) + 0.25f * Mathf.Sin(t * 2 * Mathf.PI * 110f * (1 + 0.002f * Mathf.Sin(t * 3f)));
                return a * 0.09f * sw;
            });
            one = gameObject.AddComponent<AudioSource>(); one.playOnAwake = false;
            amb = gameObject.AddComponent<AudioSource>(); amb.clip = clips["amb"]; amb.loop = true; amb.volume = 0.5f;
            drone = gameObject.AddComponent<AudioSource>(); drone.clip = clips["drone"]; drone.loop = true; drone.volume = 0.55f;
        }

        public void StartAmbience() { if (!amb.isPlaying) amb.Play(); if (!drone.isPlaying) drone.Play(); }

        public void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (!clips.TryGetValue(name, out var c)) return;
            one.pitch = pitch * (Time.timeScale < 0.6f ? 0.6f : 1f);
            one.PlayOneShot(c, vol);
        }

        public void At(string name, Vector3 pos, float vol = 1f)
        {
            if (!clips.TryGetValue(name, out var c)) return;
            var go = new GameObject("sfx"); go.transform.position = pos;
            var s = go.AddComponent<AudioSource>(); s.clip = c; s.volume = vol; s.spatialBlend = 0.85f; s.minDistance = 3f; s.maxDistance = 40f;
            s.pitch = (Time.timeScale < 0.6f ? 0.6f : 1f) * Random.Range(0.92f, 1.08f);
            s.Play(); Destroy(go, c.length / Mathf.Max(0.3f, s.pitch) + 0.1f);
        }

        public void SlowMo(bool on)
        {
            if (on) Play("whoosh", 0.8f);
            amb.pitch = on ? 0.55f : 1f; drone.pitch = on ? 0.7f : 1f;
        }
    }
}
