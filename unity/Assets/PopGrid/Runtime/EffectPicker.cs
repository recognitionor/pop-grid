using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    public struct EffectChoice
    {
        public ShotFx Shot;
        public ClearFx Clear;

        public static EffectChoice Load() => FromIds(
            PlayerPrefs.GetInt("pg.shotfx", (int)ShotFx.Ripple),
            PlayerPrefs.GetInt("pg.clearfx", (int)ClearFx.Bloom));

        public static EffectChoice FromIds(int shot, int clear) => new EffectChoice
        {
            Shot = shot >= 0 && shot < FxView.ShotNames.Length ? (ShotFx)shot : ShotFx.Ripple,
            Clear = clear >= 0 && clear < FxView.ClearNames.Length ? (ClearFx)clear : ClearFx.Bloom
        };

        public void Save()
        {
            PlayerPrefs.SetInt("pg.shotfx", (int)Shot);
            PlayerPrefs.SetInt("pg.clearfx", (int)Clear);
            PlayerPrefs.Save();
        }
    }

    public sealed partial class GameController
    {
        const float DemoSide = 282;
        static readonly ShotFx[] ShotOrder = {
            ShotFx.Ripple, ShotFx.Spray, ShotFx.Steam,
            ShotFx.Cloud, ShotFx.Dropper, ShotFx.Bubbles
        };
        static readonly int[] Sample = { 1,2,0, 0,2,1, 3,1,2 };
        readonly Board demo = new Board(3);
        EffectChoice effects, draft;
        bool demoClear;
        int demoCell;
        float replayAt, resetAt;

        // 실제 플레이와 미리보기 모두 도구가 닿는 순간에 물방울이 반응한다.
        float PlayTap(int cell, List<CellChange> changes, ShotFx kind, bool audible)
        {
            bool animate = panel == Panel.Effects || !Quiet;
            float lead = animate ? fx.PlayShot(cell, Time.time, kind) : 0;
            float impact = Time.time + lead;
            view.Play(changes, impact, panel == Panel.Effects);
            if (audible) sound.Splash(changes, animate ? kind : ShotFx.Ripple, lead);
            return impact;
        }

        void BeginDemo()
        {
            draft = effects;
            demoClear = false;
            sound.Stop();
            view.Bind(demo);
            Fit();
            ResetDemo();
            if (!Quiet)
            {
                demoCell = 4;
                replayAt = Time.time + .4f;
            }
        }

        void ResetDemo()
        {
            fx.StopAll();
            view.Snap();
            if (demoClear) System.Array.Clear(demo.V, 0, demo.Count);
            else Sample.CopyTo(demo.V, 0);
            resetAt = replayAt = float.PositiveInfinity;
        }

        void PlayDemo(int cell, bool audible)
        {
            ResetDemo();
            demoCell = cell;
            if (demoClear)
            {
                fx.PlayClear(Time.time, draft.Clear, 3);
                if (audible) sound.Finish(.05f);
                resetAt = Time.time + FxView.ClearDuration(draft.Clear) + .44f;
            }
            else
            {
                // 움직임 줄이기가 켜져 있으면 사용자가 직접 요청한 한 번만 재생한다.
                resetAt = PlayTap(cell, demo.Tap(cell), draft.Shot, audible) + 1.02f;
            }
        }

        void UpdateDemo(float now)
        {
            if (now >= resetAt)
            {
                ResetDemo();
                if (!Quiet) replayAt = now + .54f;
            }
            if (now >= replayAt && pressCell < 0) PlayDemo(demoCell, false);
        }

        void EndDemo()
        {
            sound.Stop();
            fx.StopAll();
            view.Bind(board, def?.T);
            if (hint != null) view.SetHint(hint[hintStep]);
            Fit();
        }

        void EffectPicker()
        {
            float y = boardY;
            Title("효과 스킨",Center,y-278-(H-746)*.20f,33);
            Pill(Action.EffectTab,"탭 효과",128,y-225,148,demoClear ? Paper : Gold,0);
            Pill(Action.EffectTab,"완료 효과",292,y-225,148,demoClear ? Gold : Paper,1);
            Fill(Center,y-177,270,32,Ink);
            Text("연습판을 눌러 미리 보세요",Center,y-177,17,White);

            int count = demoClear ? FxView.ClearNames.Length : ShotOrder.Length;
            for (int i=0; i<count; i++)
            {
                int id = demoClear ? i : (int)ShotOrder[i];
                string name = demoClear ? FxView.ClearNames[id] : FxView.ShotNames[id];
                bool chosen = id == (demoClear ? (int)draft.Clear : (int)draft.Shot);
                bool locked = !Skins.Unlocked(demoClear, id, Progress.Total());
                float x = 90 + (i%3)*120;
                float row = y+202+(demoClear ? 27 : (i/3)*58);
                Pill(Action.ChooseFx,name,x,row,108,chosen ? Gold : locked ? C(0xc6d3cd) : Paper,id,19);
                if (locked)
                {   // 잠금: 필요한 별 개수
                    Fill(x+42,row-18,46,22,Ink,11);
                    Pic(star,x+30,row-18,15,White);
                    Text(Skins.Need(demoClear,id).ToString(),x+49,row-18,13,White);
                }
            }

            string summary = Quiet ? "움직임 줄이기 사용 중  /  게임 연출은 꺼져요" :
                $"탭   {FxView.ShotNames[(int)draft.Shot]}     /     완료   {FxView.ClearNames[(int)draft.Clear]}";
            Fill(Center,y+312,337,34,Ink);
            bool toast = Time.time - lockMsgAt < 2.2f;   // 잠긴 스킨 안내는 요약 줄 자리에 잠깐 (버튼과 겹치지 않게)
            if (toast) Fill(Center,y+312,337,34,Coral);
            Text(toast ? lockMsg : summary,Center,y+312,16,toast ? Ink : White);
            Pill(Action.Settings,"취소",116,y+365,117,Paper);
            Pill(Action.ApplyFx,"적용하고 계속",277,y+365,175,Lime);
        }
    }
}
