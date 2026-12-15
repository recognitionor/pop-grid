using UnityEngine;
using System.Collections.Generic;

namespace PopGrid
{
    public sealed partial class GameController
    {
        enum Action { None, Stages, Settings, Guide, Retry, Undo, Hint, Next, Close, Tab, Page, Level, Ai, Sound, Numbers, Motion, Effects, EffectTab, ChooseFx, ApplyFx,
            Home, Play, PlayRescue, Together, Online, CancelSearch, Records, Rematch, Music, Rank, RankTab, Goals, StageRank, StageTab, BuyHint, Frog,
            Map, MapBack, MyTown, TownList, Province, TownPage, PickTown, Zoom, TownRank, SaveTown, LocalRank, RetryRank }
        struct HitBox { public Action action; public int value; public Rect rect; }
        readonly List<HitBox> buttons = new List<HitBox>(32);
        HitBox pressed;
        Font font;
        GUIStyle label;
        Texture2D frog, star, grid, gear, undo, reset, bulb, ice;
        Rect safe;
        int width, height;
        float scale, left, top, H, boardY;
        const float Side = 348, Center = 210;
        static readonly Color Ink = C(0x104e5d), Paper = C(0xfffbe5), Teal = C(0x087b7e),
            Lime = C(0x84d544), Gold = C(0xffb623), Blue = C(0x27b9ed), Coral = C(0xff7860),
            Shade = new Color(.01f,.16f,.22f,.32f), White = Color.white;
        static readonly string[] Modes = { "판 비우기", "별 구출", "같이 하기" };
        static readonly string[] Opponents = { "둘이서", "쉬움", "보통", "어려움" };
        static readonly string[] Values = { "0", "1", "2", "3" };
        static readonly string[] Adds = { "", "+1", "+2", "+3" };
        static Color C(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Texture2D Art(string name) => Resources.Load<Texture2D>("Pond/"+name);

        void InitHud()
        {
            font = Resources.Load<Font>("Pond/Jua");
            frog = Art("Frog"); star = Art("Star"); grid = Art("Grid"); gear = Art("Gear");
            undo = Art("Undo"); reset = Art("Reset"); bulb = Art("Hint"); ice = Art("Ice");
        }

        // 420 단위의 세로 레이아웃을 안전 영역에 넣고, 같은 좌표로 카메라와 터치 영역을 맞춘다.
        void Fit()
        {
            safe = Screen.safeArea;
            width = Screen.width;
            height = Screen.height;
            scale = Mathf.Max(.01f, Mathf.Min(safe.width/420, safe.height/746));
            H = Mathf.Min(940, safe.height/scale);
            left = safe.center.x - Center*scale;
            top = height - safe.center.y - H*.5f*scale;
            bool preview = panel == Panel.Effects;
            boardY = H*.5f + (preview ? -48 : 4);
            float span = preview ? DemoSide : Side;
            float pixels = scale * span / view.Size;
            cam.orthographicSize = height / (2*pixels);
            float x = left + Center*scale, y = height - (top + scale*boardY);
            view.transform.position = new Vector3((x-width*.5f)/pixels, (y-height*.5f)/pixels,0);
            bg.localScale = new Vector3(width/pixels,height/pixels,1);
            glassMaterial.SetFloat("_Aspect", (float)width/height);
            glassMaterial.SetVector("_Tray", FullScreenPanel ? new Vector4(.5f,.5f,1,height) : new Vector4(x/width,y/height,span*scale*1.04f,height));
        }

        Rect Box(float x, float y, float w, float h) =>
            new Rect(left + (x-w*.5f)*scale, top + (y-h*.5f)*scale, w*scale, h*scale);

        HitBox Hit(Vector2 p)
        {
            for (int i = buttons.Count-1; i >= 0; i--)
                if (buttons[i].rect.Contains(p)) return buttons[i];
            return default;
        }

        float Button(Action action, float x, float y, float w, float h, int value = 0)
        {
            if (action == Action.None) return 0;
            buttons.Add(new HitBox { action = action, value = value, rect = Box(x,y,w,h) });
            return pressed.action == action && pressed.value == value ? 3 : 0;
        }

        void Fill(float x, float y, float w, float h, Color color, float radius = 999)
        {
            GUI.DrawTexture(Box(x,y,w,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,
                scale * Mathf.Min(radius, Mathf.Min(w,h)*.5f));
        }

        void Pic(Texture2D tex, float x, float y, float size, Color color)
        {
            if (size > 0) GUI.DrawTexture(Box(x,y,size,size),tex,ScaleMode.ScaleToFit,true,0,color,0,0);
        }

        void Text(string str, float x, float y, float size, Color color, float w = 400)
        {
            label.fontSize = Mathf.RoundToInt(size*scale);
            label.normal.textColor = color;
            GUI.Label(Box(x,y,w,size*1.55f),str,label);
        }

        void Title(string str, float x, float y, float size)
        {
            float r = size*.087f;
            Text(str,x,y+r*1.7f,size,Ink);
            for (int k=0;k<8;k++)
                Text(str,x+r*Mathf.Cos(k*.7854f),y+r*Mathf.Sin(k*.7854f),size,Ink);
            Text(str,x,y,size,White);
        }

        void Shell(float x, float y, float w, float h, Color c, float r = 32)
        {
            Fill(x,y+6,w+4,h+4,Shade,r+2);
            Fill(x,y+3,w+4,h+4,Ink,r+2);
            Fill(x,y+2,w,h,Color.Lerp(c,Ink,.29f),r);
            Fill(x,y-2,w,h-2,White,r);
            Fill(x,y,w-4,h-6,c,r-2);
        }

        void Pill(Action a, string text, float x, float y, float w, Color color, int value = 0, float size = 20)
        {
            float dy = Button(a,x,y,w,48,value);
            Shell(x,y+dy,w,42,color,21);
            Text(text,x,y+dy,size,Ink);
        }

        void Round(Action a, Texture2D icon, float x, float y)
        {
            y += Button(a,x,y,58,58);
            Shell(x,y,51,51,Paper,26);
            Pic(icon,x,y,32,White);
        }

        void Tool(Action a, Texture2D icon, string name, float x, float y, Color color)
        {
            y += Button(a,x,y+10,94,105);
            Shell(x,y,75,75,color,38);
            Fill(x,y-12,62,35,new Color(1,1,1,.16f));
            Pic(icon,x,y+2,49,Shade);
            Pic(icon,x,y-1,49,White);
            Title(name,x,y+56,19);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || board == null) return;
            label ??= new GUIStyle { alignment = TextAnchor.MiddleCenter, font = font, richText = false };
            buttons.Clear();
            if (panel == Panel.Home) { HomeScreen(); return; }
            if (panel == Panel.Map) { MapScreen(); return; }
            if (panel == Panel.Matching) { MatchingScreen(); return; }
            if (panel == Panel.Effects) { EffectPicker(); return; }
            if (HomeBehind) HomeScreen();
            else if (panel != Panel.Result)
            {
                float boss = Quiet ? 1 : fx.BossProgress(Time.time);
                Header(boss);
                Badges(boss);
                Footer();
            }
            if (panel != Panel.None)
            {
                buttons.Clear();
                GUI.DrawTexture(new Rect(0,0,width,height), Texture2D.whiteTexture, ScaleMode.StretchToFill,
                    true,0,new Color(.01f,.14f,.21f,.66f),0,0);
                if (panel == Panel.Result) Result();
                else Menu();
            }
        }

        void Header(float boss)
        {
            float extra = H-746;
            float y = 47 + extra*.19f;
            Round(Action.Home,grid,49,y);
            Round(Action.Settings,gear,371,y);
            Title(Online ? "온라인 대전" : Versus ? (ai == 0 ? "둘이서 대전" : "연습 (" + Practice[(int)ai-1] + ")") : StageName(index),Center,y,36);
            if (!Versus && !Online) Button(Action.Stages,Center,y,200,50);   // 제목을 누르면 스테이지 목록
            y = boardY-Side*.5f-67-extra*.1f;
            Shell(223,y,316,78,Paper,26);
            float bob = Quiet ? 0 : Mathf.Sin(Time.time*2.7f)*2 - 8*Mathf.Sin(Mathf.Clamp01((Time.time-tapAt)*3)*Mathf.PI);
            float hop = boss < .6f ? Mathf.Sin(Mathf.PI * boss / .6f) : 0;
            Pic(frog,71+6*hop,y-10+bob-15*hop,111-9*hop,White);
            if (Online) { OnlineCard(y); return; }
            if (Versus)
            {
                Fill(179,y-13,91,31,BoardView.Pink);
                Fill(278,y-13,91,31,BoardView.Mint);
                Text("분홍  "+board.CountOwn(1),179,y-13,19,Ink);
                Text("민트  "+board.CountOwn(2),278,y-13,19,Ink);
                Text($"{match.Left}수",349,y-13,18,Ink);
                Text(done ? "대전 종료" : Cpu ? "컴퓨터가 생각 중이에요" :
                    match.Turn == 1 ? "분홍 차례" : "민트 차례",248,y+17,20,Ink);
                return;
            }
            if (boss < 1) Text("보스 등장! 별을 구해 줘!",212,y-14,17,Ink);
            else Text(def.IsRescue ? $"별 {def.T.Length}칸만 한 번에!" : "물방울을 모두 터뜨려요!",208,y-14,20,Ink);
            for (int k = 0; k < 3; k++) Pic(star,151+k*22,y+13,25,White);
            Text($"목표 {def.par}수",249,y+14,18,Teal);
            Fill(338,y,58,60,C(0xd8f3df),18);
            Text("둔 수",338,y-13,15,Teal);
            Text(hist.Count.ToString(),338,y+10,26,Ink);
        }

        // 힌트 좌표와 순서. 열은 A~E, 행은 1~5로 표시한다.
        static readonly string[] Coordinates = {
            "A1","B1","C1","D1","E1", "A2","B2","C2","D2","E2", "A3","B3","C3","D3","E3",
            "A4","B4","C4","D4","E4", "A5","B5","C5","D5","E5"
        };

        string Coord(int i) => Coordinates[i / board.N * 5 + i % board.N];

        void Badges(float boss)
        {
            float cell = Side / board.N;
            float s = Mathf.Clamp(cell*.23f,17,23);
            // 목표 별 자체를 두 번 튀겨 원래 위치에 놓는다. 숫자 표시 설정과 무관하다.
            float bounce = boss < 1 ? Mathf.Abs(Mathf.Sin(2*Mathf.PI*boss))*(1-boss) : 0;
            for (int i=0; i<board.Count; i++)
            {
                if (!board.CanTap(i)) continue;
                var p = view.CellPos(i);
                float x = Center + p.x*cell, y = boardY - p.y*cell;
                float d = cell*.324f;
                if (def?.T != null && System.Array.IndexOf(def.T,i)>=0)
                    Pic(star,x-d,y-d-cell*.12f*bounce,s*1.55f*(1+.45f*bounce),White);
                if (board.Ice[i]!=0) Pic(ice,x-d,y+d,s*1.35f,White);
                int value = view.DisplayValue(i,Time.time);
                if (showNumbers && value>0)
                {
                    Fill(x+d,y+d,s,s,Ink);
                    Text(Values[value],x+d,y+d,s*.81f,White);
                }
                if (hint != null && view.Preview.Cell<0)
                    Text(Coord(i),x+d-2,y-d,s*.76f,Ink);
                if (view.Preview[i] > 0)
                {
                    Fill(x,y,s*1.9f,s*1.36f,White);
                    Fill(x,y,s*1.9f-3,s*1.36f-3,view.Preview.WillPop(board,i) ? C(0xd24c25) : Teal);
                    Text(Adds[view.Preview[i]],x,y,s*.86f,White);
                }
            }
        }

        string Tip()
        {
            if (view.Preview.Cell >= 0) return "주황은 터져요!  밖으로 밀면 취소";
            if (Online) return done ? "대전이 끝났어요" : onlineLeft == 1 ? "마지막 수! 상대 땅은 중립이 돼요" : onlineTurn == mySeat ? "내 차례!  터뜨린 칸이 내 땅" : "상대 차례예요";
            if (Versus) return match.IsLastMove ? "마지막 수! 상대 땅은 중립이 돼요" : "터뜨린 칸이 내 땅이 돼요";
            if (hint != null) return (restarted && hintStep==0 ? "처음 판에서 다시 시작해요" : $"힌트 {hintStep+1}/{hint.Count}   주황색 칸을 눌러요");
            if (def.IsRescue) return "다른 칸이 함께 터지면 안 돼요";
            if (System.Array.IndexOf(board.Ice,1)>=0) return "얼음 칸도 한 번은 터뜨려야 해요";
            if (def.intro?.Contains("벽") == true) return "나무 벽은 눌러도 변하지 않아요";
            if (index==0 && hist.Count==0) return "4 이상이면 팡!  꾹 눌러 미리 보기";
            return "누른 칸 +3   상하좌우 +2   대각선 +1";
        }

        void Footer()
        {
            float y = boardY + Side*.5f + 48 + (H-746)*.08f;
            bool path = hint != null && view.Preview.Cell < 0;
            Fill(Center,y,332,path ? 61 : 40,new Color(.015f,.28f,.33f,.92f),20);
            Text(Tip(),194,path ? y-12 : y,17,White);
            if (path)
            {
                float gap = Mathf.Min(34,270f/hint.Count);
                for (int k=0; k<hint.Count; k++)
                {
                    float x = 194 + (k-(hint.Count-1)*.5f)*gap;
                    if (k==hintStep) Fill(x,y+11,gap-1,22,Gold);
                    Text(Coord(hint[k]),x,y+11,16,k<hintStep ? C(0x85b2b3) : k==hintStep ? Ink : White);
                }
            }
            Fill(348,y,28,28,Paper);
            Text("?",348,y,21,Ink);
            if (Time.time - lockMsgAt < 2.2f && Online) { Fill(Center,y,336,44,Coral,22); Text(lockMsg,Center,y,16,Ink); }   // 안내 띠 자리에 잠깐 (? 아이콘 위에)
            Button(Action.Guide,Center,y,332,path ? 61 : 44);
            y += 74 + (H-746)*.14f;
            if (Online)
            {
                Pill(Action.Home,"나가기",Center,y,170,Paper);
            }
            else if (Versus)
            {
                Pill(Action.Together,"상대 선택",130,y,139,Paper);
                Pill(Action.Retry,"새 대전",290,y,139,Gold);
            }
            else
            {
                Tool(hist.Count>0 ? Action.Undo : Action.None,undo,"무르기",97,y,hist.Count>0 ? Blue : C(0x67aaba));
                Tool(Action.Retry,reset,"다시 하기",Center,y,Coral);
                Tool(Action.Hint,bulb,hint!=null ? "힌트 끄기" : def != null && hintPaid.Contains(def.id) ? "힌트" : $"힌트 {Wallet.Hints}",323,y,Gold);
            }
        }

        void Menu()
        {
            float y = H*.5f;
            Shell(Center,y,372,panel == Panel.Rank ? 550 : 440,Paper);
            string title = panel==Panel.Settings ? "설정" : panel==Panel.Guide ? "놀이 방법" : panel==Panel.Together ? "같이 하기" : panel==Panel.Records ? "전적" : panel==Panel.Rank ? "랭킹" : panel==Panel.Goals ? "도전 과제" : panel==Panel.StageRank ? StageName(index) + " 랭킹" : panel==Panel.Shop ? "힌트" : "스테이지 선택";
            Text(title,Center,y-(panel == Panel.Rank ? 237 : 178),31,Ink);
            if (panel==Panel.Stages) Stages(y);
            else if (panel==Panel.Together) Together(y);
            else if (panel==Panel.Records) Records(y);
            else if (panel==Panel.Rank) RankPanel(y);
            else if (panel==Panel.Goals) GoalsPanel(y);
            else if (panel==Panel.StageRank) StageRankPanel(y);
            else if (panel==Panel.Shop) ShopPanel(y);
            else if (panel==Panel.Settings)
            {
                Toggle(Action.Sound,"효과음",sound.Enabled,y-122);
                Toggle(Action.Music,"배경음악",sound.MusicEnabled,y-70);
                Toggle(Action.Numbers,"숫자 표시",showNumbers,y-18);
                Toggle(Action.Motion,"움직임 줄이기",Quiet,y+34);
                Pill(Action.Effects,"효과 스킨",128,y+100,146,Gold);
                Pill(Action.Guide,"놀이 방법",292,y+100,146,Blue);
            }
            else Guide(y);
            Pill(panel==Panel.Records ? Action.Together : Action.Close,done && !cameFromHome ? "결과로" : "돌아가기",Center,y+(panel == Panel.Rank ? 220 : 168),208,Lime);
        }

        void Toggle(Action action, string name, bool on, float y)
        {
            Text(name,144,y,22,Ink);
            Pill(action,on ? "켜짐" : "꺼짐",302,y,100,on ? Lime : C(0xd7e6de));
        }

        void Guide(float y)
        {
            for (int i=0;i<9;i++)
            {
                int v = i==4 ? 3 : i%2==1 ? 2 : 1;
                float x = 81+i%3*37, row = y-98+i/3*37;
                Fill(x,row,34,34,v==3 ? Gold : v==2 ? C(0x97dfc9) : C(0xd7eee3),9);
                Text(Adds[v],x,row,19,Ink);
            }
            Text("누른 칸과 주변 칸에",285,y-100,19,Ink);
            Text("숫자가 더해져요.",285,y-73,19,Ink);
            Text("4 이상이면 터져서 0!",285,y-41,19,Teal);
            Text("다른 칸으로 밀면 취소할 수 있어요.",Center,y+16,17,Teal);
            if (Versus)
            {
                Text("각자 10수, 터뜨린 땅을 많이 모으면 승리!",Center,y+57,18,Ink);
                Text("마지막 수에는 상대 땅이 중립이 돼요.",Center,y+92,18,Ink);
            }
            else
            {
                Text(def.IsRescue ? $"별 {def.T.Length}칸만 동시에 터뜨리면 성공!" : "나무는 벽이에요. 얼음도 터뜨려 주세요.",Center,y+55,18,Ink);
                Text($"별 3개는 {def.par}수 이내  /  별 2개는 " + (def.next>0 ? $"{def.next}수 이내" : "그 이상"),Center,y+90,18,Ink);
                Text("수 제한은 없어요.",Center,y+118,16,Teal);
            }
        }

        // 한 쪽 = 한 장: 일반 10판 + 보스 1판
        void Stages(float y)
        {
            var levels = repo.Journey;
            int start = page*11;
            int last = (levels.Count-1)/11;
            if (page>0) Pill(Action.Page,"이전",86,y-112,70,White,-1,17);
            if (page<last) Pill(Action.Page,"다음",334,y-112,70,White,1,17);
            bool perfect = start+11 <= levels.Count;
            for (int k=0; k<11 && start+k<levels.Count; k++)
            {
                int n = start+k;
                bool boss = levels[n].IsRescue;
                float x = boss ? Center : 80+65*(k%5);
                float row = boss ? y+102 : y-44+70*(k/5);
                bool open = Wallet.Unlocked(levels,n,Progress.Stars);
                if (open) row += Button(Action.Level,x,row,boss ? 300 : 61,boss ? 56 : 65,n);
                bool here = mode==Mode.Puzzle && index==n;
                int best = Progress.Stars(levels[n].id);
                perfect &= best == 3 && boss == (k == 10);
                if (!open)
                {   // 잠긴 판: 앞의 판을 깨면 열려요
                    Shell(x,row,boss ? 294 : 54,boss ? 48 : 55,C(0xb9c6c1),boss ? 20 : 15);
                    Text(boss ? StageName(n) : (n-page+1).ToString(),x,row,boss ? 21 : 20,new Color(.06f,.3f,.36f,.45f),boss ? 150 : 60);
                    continue;
                }
                if (boss)
                {
                    Shell(x,row,294,48,here ? Gold : C(0xffd1dc),20);
                    Text(StageName(n),x-50,row,21,Ink,150);
                    for (int j=0;j<3;j++) Pic(star,x+50+j*22,row,20,j<best ? White : new Color(.25f,.4f,.4f,.33f));
                    continue;
                }
                Shell(x,row,54,55,here ? Gold : C(0xdcf5de),15);
                Text((n-page+1).ToString(),x,row-6,20,Ink);
                for (int j=0;j<3;j++) Pic(star,x+(j-1)*14,row+12,15,j<best ? White : new Color(.25f,.4f,.4f,.33f));
            }
            Text($"{page+1}장  /  {last+1}장",perfect ? Center-21 : Center,y-112,20,Ink);
            if (perfect) fx.DrawLotus(Box(Center+60,y-112,38,38));
        }

        void Result()
        {
            float t = Time.time-panelAt, y = H*.5f;
            if (!Quiet && t<2.2f)
            {
                for (int i=0;i<32;i++)
                {
                    float u = t-i*.016f;
                    if (u<0) break;
                    float x = Center + Mathf.Sin(17*i)*(160+u*100);
                    float py = y-115-u*(310+Mathf.Cos(14*i)*210)+u*u*410;
                    Pic(star,x,py,10+8*Mathf.Sin(i+u*5),i%2==0 ? White : C(0xff8fab));
                }
            }
            Shell(Center,y,352,350,Paper);
            Pic(frog,Center,y-191,127,White);
            if (Online) OnlineResult(y);
            else if (Versus)
            {
                int a = board.CountOwn(1), b = board.CountOwn(2);
                Text(a==b ? "무승부!" : a>b ? "분홍 승리!" : "민트 승리!",Center,y-90,36,Ink);
                Text($"분홍  {a}   :   {b}  민트",Center,y-5,27,Teal);
            }
            else
            {
                Text(nineFinish ? "9칸 한 방!" : def.IsRescue ? "보스 격파!" : "스테이지 완료!",Center,y-95,32,Ink);
                for (int k=0;k<3;k++)
                {
                    float u = Quiet ? 1 : Mathf.Clamp01((t-k*.115f)/.29f);
                    float b = 1+2.7f*Mathf.Pow(u-1,3)+1.7f*Mathf.Pow(u-1,2);
                    Pic(star,Center+(k-1)*72,y-(k==1 ? 33 : 21),b*(k==1 ? 88 : 69),
                        k<earned ? White : new Color(.2f,.4f,.5f,.35f));
                }
                Text($"{hist.Count}수로 성공   /   최소 {def.par}수",Center,y+35,20,Teal);
            }
            if (Online)
            {
                Pill(Action.Rematch,"한 판 더",Center,y+90,247,Lime);
                Text("홈으로",Center,y+142,19,Ink);
                Button(Action.Home,Center,y+142,160,44);
                return;
            }
            bool last = !Versus && index+1>=Levels.Count;
            Pill(Versus ? Action.Retry : last ? Action.Home : Action.Next,
                 Versus ? "한 판 더" : last ? "홈으로" : "다음 스테이지",Center,y+90,247,Lime);
            Text(Versus ? "같이 하기" : "다시 하기",Center,y+142,19,Ink);
            Button(Versus ? Action.Together : Action.Retry,Center,y+142,160,44);
            if (!Versus) ResultBanners(y);
        }
    }
}
