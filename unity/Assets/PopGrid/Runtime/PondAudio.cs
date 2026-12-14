using UnityEngine;
using System.Collections.Generic;

namespace PopGrid
{
    // 짧은 사인파의 피치와 감쇠를 바꿔 만든 물소리. 한 번 생성하고 모든 탭에서 재사용한다.
    sealed class PondAudio
    {
        readonly AudioSource player, impact;
        readonly AudioClip tick, water, ice, chord, spray, steam, bubbles, rain, drop;
        public bool Enabled
        {
            get => !player.mute;
            set { player.mute = impact.mute = !value; PlayerPrefs.SetInt("pg.sound", value ? 1 : 0); }
        }

        public PondAudio(GameObject host)
        {
            player = host.AddComponent<AudioSource>();
            impact = host.AddComponent<AudioSource>();
            player.playOnAwake = impact.playOnAwake = false;
            player.mute = impact.mute = PlayerPrefs.GetInt("pg.sound", 1) == 0;
            tick = Tone("Tap", .09f, .2f, 680);
            water = Tone("Splash", .22f, .7f, 370, 550, 740);
            ice = Tone("Crystal", .32f, .06f, 1175, 1568, 1976);
            spray = Mist("Spritz", .21f, .78f);
            steam = Mist("Steam", .41f, .22f);
            bubbles = Tone("Bubbles", .35f, .46f, 780, 980, 1240, 1560);
            rain = Tone("Rain", .32f, .76f, 890, 620, 1580, 1040, 765);
            drop = Tone("Drop", .23f, .58f, 1130);
            chord = Tone("Clear", .74f, .008f, 523, 659, 784, 1047);
        }

        static AudioClip Mist(string name, float length, float cutoff)
        {
            const int hz = 44100;
            var rng = new System.Random(17);
            var data = new float[(int)(hz*length)];
            float filtered = 0;
            for (int i=0; i<data.Length; i++)
            {
                float u = i/(float)data.Length;
                filtered += cutoff*((float)rng.NextDouble()*2-1-filtered);
                data[i] = .24f*filtered*Mathf.Min(1,u*14)*Mathf.Pow(1-u,1.65f);
            }
            var clip = AudioClip.Create(name, data.Length, 1, hz, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip Tone(string name, float length, float sweep, params float[] notes)
        {
            const int hz = 44100;
            var data = new float[(int)(hz*length)];
            for (int i = 0; i < notes.Length; i++)
            {
                float phase = 0;
                int start = (int)(data.Length * .54f * i / notes.Length);
                for (int j = start; j < data.Length; j++)
                {
                    float t = (j-start)/(float)(data.Length-start);
                    phase += 2*Mathf.PI*notes[i]*(1-sweep*Mathf.Exp(-t*11))/hz;
                    data[j] += .23f*Mathf.Sin(phase)*Mathf.Min(1,t*44)*Mathf.Exp(-6*t);
                }
            }
            var clip = AudioClip.Create(name, data.Length, 1, hz, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Dispose()
        {
            foreach (var clip in new[] { tick, water, ice, chord, spray, steam, bubbles, rain, drop }) Object.Destroy(clip);
        }

        public void Click() => player.PlayOneShot(tick);
        public void Stop() { player.Stop(); impact.Stop(); }
        public void Splash(List<CellChange> changes, ShotFx kind, float lead)
        {
            impact.Stop();
            player.PlayOneShot(kind switch
            {
                ShotFx.Spray => spray,
                ShotFx.Steam => steam,
                ShotFx.Cloud => rain,
                ShotFx.Dropper => drop,
                ShotFx.Bubbles => bubbles,
                _ => tick
            });
            if (!changes.Exists(c => c.Popped)) return;
            impact.clip = changes.Exists(c => c.IceBroken) ? ice : water;
            impact.PlayDelayed(lead + .14f);
        }
        public void Finish(float delay) { player.clip = chord; player.PlayDelayed(delay); }
    }
}
