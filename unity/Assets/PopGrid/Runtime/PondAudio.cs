using UnityEngine;
using System.Collections.Generic;

namespace PopGrid
{
    // 소리 합성기: design/sound-lab.html(소리 고르기 페이지)의 WebAudio 합성을 그대로 옮겨 시작할 때 한 번 클립으로 구움.
    public sealed class Synth
    {
        public const int Hz = 44100;
        public const int Sine = 0, Tri = 1, Square = 2, Low = 0, High = 1, Band = 2;
        readonly float[] d; readonly bool wrap; readonly System.Random rng = new System.Random(7);
        public Synth(float seconds, bool wrap = false) { d = new float[(int)(Hz * seconds)]; this.wrap = wrap; }
        public float Rand() => (float)rng.NextDouble();
        void Add(int i, float x) { if (i < d.Length) d[i] += x; else if (wrap) d[i % d.Length] += x; }
        static float Env(float tau, float att, float dur, float v)
        {
            v = Mathf.Max(v, 2e-4f);
            return tau < att ? 1e-4f * Mathf.Pow(v / 1e-4f, tau / att) : v * Mathf.Pow(1e-4f / v, (tau - att) / dur);
        }
        public void Osc(float t, int type, float f0, float f1, float dur, float vol, float att = .005f)
        {
            int n = (int)((att + dur) * Hz), s = (int)(t * Hz); float ph = 0, total = att + dur;
            bool slide = f1 > 0 && f1 != f0;
            for (int i = 0; i < n; i++)
            {
                float tau = i / (float)Hz;
                ph += (slide ? f0 * Mathf.Pow(f1 / f0, tau / total) : f0) / Hz;
                float p = ph - Mathf.Floor(ph);
                float w = type == Sine ? Mathf.Sin(6.2831853f * p) : type == Tri ? 4 * Mathf.Abs(p - .5f) - 1 : p < .5f ? 1 : -1;
                Add(s + i, w * Env(tau, att, dur, vol));
            }
        }
        public void Noise(float t, float dur, float vol, int type, float f0, float f1 = 0, float q = 1)
        {
            int n = (int)((.003f + dur) * Hz), s = (int)(t * Hz);
            float x1 = 0, x2 = 0, y1 = 0, y2 = 0, b0 = 0, b1 = 0, b2 = 0, a1 = 0, a2 = 0;
            for (int i = 0; i < n; i++)
            {
                if (i % 32 == 0)
                {   // 필터 계수 (주파수가 미끄러질 수 있어 주기적으로 다시 계산)
                    float f = f1 > 0 ? f0 * Mathf.Pow(f1 / f0, Mathf.Min(1, i / (dur * Hz))) : f0;
                    float w0 = 6.2831853f * Mathf.Min(f, Hz * .45f) / Hz, cs = Mathf.Cos(w0), al = Mathf.Sin(w0) / (2 * q), a0 = 1 + al;
                    if (type == Low) { b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = b0; }
                    else if (type == High) { b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = b0; }
                    else { b0 = al; b1 = 0; b2 = -al; }
                    b0 /= a0; b1 /= a0; b2 /= a0; a1 = -2 * cs / a0; a2 = (1 - al) / a0;
                }
                float x = Rand() * 2 - 1, y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                Add(s + i, y * Env(i / (float)Hz, .003f, dur, vol));
            }
        }
        /// <summary>물방울 하나: 음이 빠르게 올라가며 사라지는 사인파 (물속 공기방울 공명). 클수록 낮은 소리</summary>
        public void Bloop(float t, float f, float v = .5f, float dur = .09f) => Osc(t, Sine, f, f * 1.7f, dur, v, .002f);
        public void Real(float t, float f, float v = .5f, float dur = .2f) { Bloop(t, f * .8f, v, Mathf.Min(dur, .14f)); Osc(t + .01f, Sine, f, f, dur, v * .35f); }
        public void Marimba(float t, float f, float v = .5f, float dur = .32f) { Osc(t, Sine, f, f, dur, v); Osc(t, Sine, f * 4, f * 4, .07f, v * .4f); Noise(t, .02f, v * .25f, Band, 2500, 0, 2); }
        public AudioClip Clip(string name)
        {
            for (int i = 0; i < d.Length; i++) d[i] = (float)System.Math.Tanh(d[i]);   // 겹칠 때 찢어지지 않게
            var clip = AudioClip.Create(name, d.Length, 1, Hz, false);
            clip.SetData(d, 0);
            return clip;
        }
    }

    // 소리: Resources/Pond/Audio 에 녹음 음원이 있으면 그것을 쓰고(사용자가 받아 온 물소리·마림바, sounds/build.sh로 다듬음),
    // 없는 소리는 합성음("진짜 물소리" 세트, design/sound-lab.html)으로 채움.
    public sealed class PondAudio
    {
        readonly AudioSource[] pool = new AudioSource[14];
        readonly AudioSource music;
        readonly List<AudioClip> clips = new List<AudioClip>();
        readonly AudioClip tap, click, ice, clear, win, lose, match, turn, spray, steam, bubbles, rain, drop;
        readonly float[] growPitch = { 1, 1, 1, 1 }; readonly bool popFile;
        static AudioClip File(string name) => Resources.Load<AudioClip>("Pond/Audio/" + name);
        readonly AudioClip[] grow = new AudioClip[4], pop = new AudioClip[6];
        int next;

        public bool Enabled
        {
            get => !pool[0].mute;
            set { foreach (var s in pool) s.mute = !value; PlayerPrefs.SetInt("pg.sound", value ? 1 : 0); }
        }
        public bool MusicEnabled
        {
            get => !music.mute;
            set { music.mute = !value; PlayerPrefs.SetInt("pg.music", value ? 1 : 0); }
        }

        static float N(float n) => 523.25f * Mathf.Pow(2, n / 12);
        static float C4(float n) => 261.63f * Mathf.Pow(2, n / 12);
        AudioClip Make(string name, float seconds, System.Action<Synth> draw, bool wrap = false)
        {
            var s = new Synth(seconds, wrap); draw(s);
            var c = s.Clip(name); clips.Add(c); return c;
        }

        public PondAudio(GameObject host)
        {
            bool mute = PlayerPrefs.GetInt("pg.sound", 1) == 0;
            for (int i = 0; i < pool.Length; i++) { pool[i] = host.AddComponent<AudioSource>(); pool[i].playOnAwake = false; pool[i].mute = mute; }

            // ── 진짜 물소리 ──
            tap = Make("Tap", .08f, s => { s.Bloop(0, 1500, .4f, .035f); s.Noise(0, .012f, .12f, Synth.Band, 3500, 0, 2); });
            float[] gf = { 0, 980, 640, 430 };   // 맺힘: 클수록 낮고 묵직하게
            for (int v = 1; v <= 3; v++) { int k = v; grow[v] = Make("Grow" + v, .22f, s => { s.Bloop(0, gf[k], .45f, .06f + k * .02f); s.Bloop(.045f + k * .01f, gf[k] * 1.9f, .14f, .04f); }); }
            for (int i = 0; i < pop.Length; i++)
            {   // 떨어짐: 수면에 닿는 '퐁' + 큰 방울 공명 + 잔방울 + 물 튀는 소리. 여러 개가 터지면 음이 조금씩 올라감
                float up = Mathf.Pow(2, i * 2 / 12f);
                pop[i] = Make("Pop" + i, .42f, s =>
                {
                    s.Noise(0, .025f, .5f, Synth.Low, 1400, 300); s.Bloop(.025f, 300 * up, .7f, .13f);
                    for (int j = 0; j < 3; j++) s.Bloop(.08f + j * .045f + s.Rand() * .02f, (1100 + s.Rand() * 1500) * up, .2f - j * .04f, .04f);
                    s.Noise(.03f, .22f, .16f, Synth.Band, 2600, 900, .7f);
                });
            }
            ice = Make("Ice", .35f, s =>
            {
                s.Noise(0, .18f, .45f, Synth.High, 4500); s.Noise(.03f, .1f, .3f, Synth.Band, 2600, 5200, 3);
                int[] n = { 0, 7, 4, 11 }; for (int k = 0; k < 4; k++) s.Real(.02f + k * .028f, N(24 + n[k]), .22f, .12f);
            });
            click = Make("Click", .12f, s => s.Real(0, N(12), .35f, .06f));
            clear = Make("Clear", 1.6f, s =>
            {
                int[] a = { 0, 4, 7, 12, 16 }; for (int k = 0; k < 5; k++) s.Real(k * .085f, N(a[k]), .45f, .3f);
                foreach (int n in new[] { 12, 16, 19 }) s.Real(.46f, N(n), .35f, .9f);
            });
            win = Make("Win", 2f, s =>
            {
                s.Real(0, N(0), .5f, .28f); s.Real(.11f, N(4), .5f, .28f); s.Real(.22f, N(7), .5f, .28f); s.Real(.36f, N(12), .5f, .28f);
                foreach (int n in new[] { 4, 7, 12, 16 }) s.Real(.6f, N(n), .38f, 1.1f);
            });
            lose = Make("Lose", 1.3f, s => { s.Real(0, N(-5), .45f, .45f); s.Real(.2f, N(-8), .45f, .45f); s.Real(.4f, N(-9), .45f, .45f); s.Real(.64f, N(-17), .45f, .45f); });
            match = Make("Match", 1f, s => { s.Real(0, N(7), .5f, .4f); s.Real(.16f, N(12), .5f, .7f); });
            turn = Make("Turn", .4f, s => { s.Real(0, N(12), .4f, .1f); s.Real(.1f, N(12), .4f, .16f); });

            // 스킨 도구 소리 (분무기·스팀·비눗방울·비구름·스포이트)
            spray = Make("Spritz", .24f, s => s.Noise(0, .2f, .35f, Synth.High, 3800));
            steam = Make("Steam", .45f, s => s.Noise(0, .4f, .22f, Synth.Band, 1800, 900, .6f));
            bubbles = Make("Bubbles", .4f, s => { float[] f = { 780, 980, 1240, 1560 }; for (int k = 0; k < 4; k++) s.Bloop(k * .06f, f[k], .3f, .06f); });
            rain = Make("Rain", .4f, s => { for (int k = 0; k < 7; k++) s.Bloop(k * .04f + s.Rand() * .02f, 900 + s.Rand() * 900, .2f, .03f); });
            drop = Make("Drop", .3f, s => { s.Bloop(.12f, 1130, .4f, .06f); });

            // ── 배경음악: 통통 마림바 (112bpm, 4마디 반복. 꼬리가 처음으로 이어지게 구움) ──
            const float step = 60f / 112 / 2;
            AudioClip bgm = Make("Marimba", step * 32, s =>
            {
                int[][] ch = { new[] { 0, 4, 7, 12 }, new[] { 5, 9, 12, 17 }, new[] { -3, 0, 4, 9 }, new[] { -5, -1, 2, 7 } };
                int[] arp = { 0, 2, 1, 2, 3, 2, 1, 2 };
                int[] mel = { -1, -1, 24, -1, 28, -1, 24, -1, -1, -1, 29, -1, 24, -1, 21, -1, -1, -1, 24, -1, 28, -1, 31, -1, 26, -1, 23, -1, 19, -1, -1, -1 };
                for (int i = 0; i < 32; i++)
                {
                    float t = i * step; var c = ch[i >> 3]; int k = i % 8;
                    s.Marimba(t, C4(c[arp[k]]), .2f, .25f);
                    if (k == 0 || k == 3 || k == 6) s.Marimba(t, C4(c[0] - 12), .34f, .3f);
                    if (k % 2 == 1) s.Noise(t, .04f, .05f, Synth.High, 6000);
                    if (mel[i] >= 0) s.Marimba(t, C4(mel[i]), .2f, .3f);
                }
            }, true);
            // 녹음 음원으로 덮어쓰기
            tap = File("tap") ?? tap; ice = File("ice") ?? ice; click = File("click") ?? click; clear = File("clear") ?? clear; lose = File("lose") ?? lose;
            var g = File("grow");
            if (g) { grow[1] = grow[2] = grow[3] = g; growPitch[1] = 1.32f; growPitch[2] = 1f; growPitch[3] = .74f; }   // 클수록 낮게
            var pf = File("pop"); popFile = pf;
            if (pf) for (int i = 0; i < pop.Length; i++) pop[i] = pf;
            bgm = File("music") ?? bgm;
            music = host.AddComponent<AudioSource>();
            music.clip = bgm; music.loop = true; music.volume = .3f; music.playOnAwake = false;
            music.mute = PlayerPrefs.GetInt("pg.music", 1) == 0;
            music.Play();
        }

        void Voice(AudioClip clip, float delay = 0, float volume = 1, float pitch = 1)
        {
            var s = pool[next++ % pool.Length];
            s.Stop(); s.clip = clip; s.volume = volume; s.pitch = pitch;
            if (delay <= 0) s.Play(); else s.PlayDelayed(delay);
        }

        public void Dispose() { foreach (var c in clips) { if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c); } }
        public void Click() => Voice(click, 0, .8f);
        public void Stop() { foreach (var s in pool) s.Stop(); }

        /// <summary>탭 한 번: 도구 소리 → 물이 닿으면 칸마다 맺히는 소리(값이 클수록 낮게), 터지는 칸은 차례로 떨어지는 소리</summary>
        public void Splash(List<CellChange> changes, ShotFx kind, float lead)
        {
            Voice(kind switch
            {
                ShotFx.Spray => spray,
                ShotFx.Steam => steam,
                ShotFx.Cloud => rain,
                ShotFx.Dropper => drop,
                ShotFx.Bubbles => bubbles,
                _ => tap
            });
            int k = 0; bool iceHit = false;
            foreach (var c in changes)
            {
                if (c.Popped) { Voice(pop[Mathf.Min(k, pop.Length - 1)], lead + .12f + .07f * k, .9f, popFile ? Mathf.Pow(2, Mathf.Min(k, 5) * 2 / 12f) : 1); k++; iceHit |= c.IceBroken; }
                else if (c.To > 0) Voice(grow[Mathf.Clamp(c.To, 1, 3)], lead + .03f + c.Ring * .05f, .5f, growPitch[Mathf.Clamp(c.To, 1, 3)]);
            }
            if (iceHit) Voice(ice, lead + .12f, .8f);
        }
        public void Finish(float delay) => Voice(clear, delay);
        public void Outcome(string result, float delay) => Voice(result == "win" ? win : result == "lose" ? lose : clear, delay);
        public void Match() => Voice(match);
        public void Turn() => Voice(turn, 0, .7f);
    }
}
