using System;
using System.Collections.Generic;
using UnityEngine;

namespace Scrunch
{
    /// <summary>Every sound is synthesized at startup, so the game ships with no third-party audio.</summary>
    public class Sfx : MonoBehaviour
    {
        const int SR = 32000;
        static readonly Dictionary<string, AudioClip> clips = new();
        readonly AudioSource[] pool = new AudioSource[16];
        AudioSource music, suck; int next; float suckVol, suckPitch = 1, duck = 1;

        public void Build(float musicPitch)
        {
            if (clips.Count == 0 || !clips["pop"]) MakeAll();
            for (int i = 0; i < pool.Length; i++) pool[i] = Src(false);
            music = Src(true); music.clip = clips["music"]; music.pitch = musicPitch; music.volume = 0; music.Play();
            suck = Src(true); suck.clip = clips["suction"]; suck.volume = 0; suck.Play();
        }
        AudioSource Src(bool loop) { var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0; return s; }

        public void Play(string n, float vol = 1, float pitch = 1)
        {
            if (Save.D.sfx <= 0 || !clips.TryGetValue(n, out var c)) return;
            var s = pool[next++ % pool.Length];
            s.clip = c; s.volume = vol * Save.D.sfx; s.pitch = pitch; s.Play();
        }
        public void Suction(float level, float pitch) { suckVol = level * .16f; suckPitch = pitch; }
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool quiet = Game.I.State == State.Paused || Game.I.State == State.Lost;
            duck = Mathf.MoveTowards(duck, quiet ? .4f : 1, dt * 3);
            music.volume = Save.D.music * .3f * duck;
            suck.volume = Mathf.MoveTowards(suck.volume, quiet || Game.I.State == State.Title ? 0 : suckVol * Save.D.sfx, dt);
            suck.pitch = Mathf.Lerp(suck.pitch, suckPitch, dt * 6);
        }

        static void Add(string n, float len, Func<float, float> f, bool loop = false)
        {
            int c = (int)(len * SR); var d = new float[c];
            for (int i = 0; i < c; i++)
            {
                float t = i / (float)SR;
                d[i] = Mathf.Clamp(f(t), -1, 1) * (loop ? 1 : Mathf.Clamp01(t / .004f) * Mathf.Clamp01((len - t) / .01f));
            }
            var clip = AudioClip.Create(n, c, 1, SR, false); clip.SetData(d, 0); clips[n] = clip;
        }
        static float Sin(float p) => Mathf.Sin(p * 2 * Mathf.PI);
        static float Sweep(float t, float a, float b, float len) => Sin(a * t + (b - a) * t * t / (2 * len));
        static float Exp(float t, float k) => Mathf.Exp(-t * k);

        static void MakeAll()
        {
            clips.Clear();
            var r = new System.Random(3);
            float lp = 0, lp2 = 0;
            float N() => (float)r.NextDouble() * 2 - 1;
            float LP(float k) { lp += (N() - lp) * k; return lp; }
            float LP2(float k) { lp2 += (N() - lp2) * k; return lp2; }
            Add("pop", .09f, t => Sweep(t, 420, 900, .09f) * Exp(t, 38) * .9f + N() * Exp(t, 190) * .25f);
            Add("tink", .16f, t => (Sin(t * 1180) * .5f + Sin(t * 2730) * .32f + Sin(t * 4310) * .16f) * Exp(t, 34) * .7f + N() * Exp(t, 260) * .3f);
            Add("slurp", .13f, t => Sweep(t, 220, 760, .13f) * Exp(t, 20) * .8f + LP(.3f) * Exp(t, 30) * .6f);
            Add("crunch", .24f, t => { float g = Mathf.Max(0, Sin(t * 55)) * .6f + .4f; return LP(.45f) * Exp(t, 14) * g * 1.8f + Sweep(t, 190, 55, .24f) * Exp(t, 13) * .9f; });
            Add("hiss", .3f, t => LP(.75f) * Exp(t, 9) * .5f + Sweep(t, 90, 170, .3f) * Exp(t, 6) * .4f);
            Add("clack", .06f, t => (Sin(t * 1250) * .5f + Sin(t * 1900) * .3f) * Exp(t, 75));
            Add("coin", .26f, t => (t < .06f ? Sin(t * 988) : Sin(t * 1319)) * Exp(Mathf.Max(0, t - .06f), 13) * .45f + Sin(t * 2637) * Exp(t, 26) * .12f);
            Add("break", .5f, t => LP(.6f) * Exp(t, 8) * 1.1f + Sweep(t, 240, 40, .5f) * Exp(t, 7) + Sin(t * 1730) * Exp(t, 18) * .2f);
            Add("laser", .14f, t => Mathf.Sign(Sweep(t, 1500, 380, .14f)) * Exp(t, 22) * .32f);
            Add("zap", .25f, t => (Mathf.Sign(Sweep(t, 320, 700, .25f)) * .3f + LP(.7f) * .3f) * Exp(t, 11));
            Add("clank", .2f, t => (Sin(t * 620) + Sin(t * 1370) * .6f + Sin(t * 2210) * .4f) * Exp(t, 26) * .4f);
            Add("hurt", .28f, t => Mathf.Sign(Sweep(t, 330, 110, .28f)) * Exp(t, 11) * .4f + LP(.3f) * Exp(t, 20) * .6f);
            Add("thud", .4f, t => Sweep(t, 130, 38, .4f) * Exp(t, 9) + LP(.12f) * Exp(t, 13) * 1.6f);
            Add("boom", .9f, t => LP(.16f * Exp(t, 2) + .02f) * Exp(t, 4.2f) * 3f + Sweep(t, 110, 28, .9f) * Exp(t, 5));
            Add("alarm", 1.4f, t => Mathf.Sign(Sin(t * (t % .7f < .35f ? 587 : 440))) * .2f * Mathf.Min(1, (1.4f - t) * 5));
            Add("deny", .18f, t => Mathf.Sign(Sin(t * 165)) * .22f);
            Add("click", .05f, t => Sin(t * 720) * Exp(t, 85) * .7f);
            Add("buy", .34f, t => (Sin(t * (t < .08f ? 659 : t < .16f ? 880 : 1175))) * .4f * Exp(t % .08f + (t > .16f ? t - .16f : 0), 10));
            float Note(float t, float at, float hz, float k) => t < at ? 0 : (Sin((t - at) * hz) + Sin((t - at) * hz * 2) * .35f) * Exp(t - at, k) * .32f;
            Add("sting", 1f, t => Note(t, 0, 523, 7) + Note(t, .11f, 659, 7) + Note(t, .22f, 784, 6) + Note(t, .33f, 1047, 4.5f));
            Add("lose", 1.1f, t => Note(t, 0, 440, 6) + Note(t, .2f, 392, 6) + Note(t, .4f, 311, 3.5f));
            // Suction: airy noise with a hum; the ends are cross-faded so it loops cleanly.
            {
                int n = SR * 2; var d = new float[n + SR / 4]; float a = 0, b = 0;
                for (int i = 0; i < d.Length; i++) { float x = N(); a += (x - a) * .24f; b += (a - b) * .06f; float t = i / (float)SR; d[i] = (a - b) * 1.5f + Sin(t * 92) * .16f + Sin(t * 184) * .07f; }
                var o = new float[n]; for (int i = 0; i < n; i++) o[i] = i < SR / 4 ? Mathf.Lerp(d[n + i], d[i], i / (SR / 4f)) : d[i];
                var c = AudioClip.Create("suction", n, 1, SR, false); c.SetData(o, 0); clips["suction"] = c;
            }
            // Music: sixteen seconds of soft plucks over a four-chord loop.
            {
                float beat = .25f; int steps = 64, n = (int)(beat * steps * SR); var d = new float[n];
                int[][] ch = { new[] { 0, 4, 7, 11 }, new[] { 9, 12, 16, 19 }, new[] { 5, 9, 12, 16 }, new[] { 7, 11, 14, 17 } };
                int[] pat = { 0, 2, 1, 3, 2, 1, 3, 2 };
                void Pluck(float at, float hz, float vol, float k, float len)
                {
                    int s = (int)(at * SR), e = (int)(len * SR);
                    for (int i = 0; i < e; i++) { float t = i / (float)SR; d[(s + i) % n] += (Sin(t * hz) + .3f * Sin(t * hz * 2) + .12f * Sin(t * hz * 3)) * Exp(t, k) * vol * Mathf.Clamp01(t / .005f) * Mathf.Clamp01((len - t) / .05f); }
                }
                for (int i = 0; i < steps; i++)
                {
                    var c = ch[i / 16 % 4]; int b = i % 16;
                    if (r.NextDouble() < .82) Pluck(i * beat, 261.6f * Mathf.Pow(2, c[pat[i % 8]] / 12f), .17f, 6, .9f);
                    if (b % 8 == 0 || b == 6 || b == 14) Pluck(i * beat, 65.4f * Mathf.Pow(2, c[0] / 12f), .34f, 3.2f, 1f);
                    if (b == 4 || b == 12 || (b == 10 && i > 32)) Pluck(i * beat, 1046.5f * Mathf.Pow(2, c[(i / 4) % 4] / 12f), .05f, 5, 1f);
                    if (i % 2 == 1) { int s = (int)(i * beat * SR); for (int j = 0; j < 1400; j++) d[(s + j) % n] += N() * Exp(j / 1400f, 7) * .035f; }
                    if (b % 4 == 0) { int s = (int)(i * beat * SR); for (int j = 0; j < 5000; j++) { float t = j / (float)SR; d[(s + j) % n] += Sweep(t, 120, 45, .16f) * Exp(t, 24) * .34f; } }
                }
                for (int i = 0; i < n; i++) d[i] = (float)Math.Tanh(d[i]);
                var clip = AudioClip.Create("music", n, 1, SR, false); clip.SetData(d, 0); clips["music"] = clip;
            }
        }
    }
}
