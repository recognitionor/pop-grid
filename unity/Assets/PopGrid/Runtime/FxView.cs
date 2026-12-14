// 탭·클리어 연출. 그림은 Fx 셰이더 도형, 물은 BoardView의 물(메타볼)로 그려서 기존 물방울과 합쳐짐.
// 모든 위치는 보드 로컬 좌표(칸 간격 1). Evaluate(now)는 시작 시각과 now만으로 그림이 정해짐 (스크린샷 검증용).
using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    public enum ShotFx { Spray = 0, Dropper = 1, Cloud = 2, Steam = 3, Ripple = 4, Bubbles = 5 }
    public enum ClearFx { Bloom = 0, Fireworks = 1, Rainbow = 2 }

    public sealed class FxView : MonoBehaviour
    {
        public BoardView view;
        public Material fxMaterial;

        public static readonly string[] ShotNames = { "분무기", "스포이트", "비구름", "스팀", "물결", "비눗방울" };
        public static readonly string[] ClearNames = { "꽃 피우기", "불꽃놀이", "무지개" };

        enum Shape { Puff = 0, Cloud = 1, Star = 2, Flower = 3, Ring = 4, Bottle = 5, Dropper = 6, Rainbow = 7, Sparkle = 8, Bubble = 9, Vapor = 10, Lotus = 11 }

        bool shotOn; ShotFx shotKind; int shotCell; float shotStart;
        bool clearOn; ClearFx clearKind; float clearStart; int clearStars;
        int[] bossTargets;
        float bossStart;
        List<CellChange> nineCells;
        const float NineDuration = 1.1f;
        Material lotus;
        readonly List<MeshRenderer> quads = new List<MeshRenderer>(); int used;
        MaterialPropertyBlock mpb; Transform root;

        static readonly int pShape = Shader.PropertyToID("_Shape"), pColor = Shader.PropertyToID("_Color"), pColor2 = Shader.PropertyToID("_Color2"),
            pAlpha = Shader.PropertyToID("_Alpha"), pP = Shader.PropertyToID("_P");

        /// <summary>물 쏘기 연출 시작. 반환값 = 물이 칸에 닿는 시각까지 걸리는 시간(이만큼 늦게 BoardView.Play).</summary>
        public float PlayShot(int cell, float now, ShotFx kind)
        {
            StopBossIntro();
            Hook(); shotOn = true; shotKind = kind; shotCell = cell; shotStart = now;
            return Lead(kind);
        }
        public static float Lead(ShotFx k) => k switch
        {
            ShotFx.Spray => .22f,
            ShotFx.Dropper => .30f,
            ShotFx.Cloud => .23f,
            ShotFx.Steam => .16f,
            ShotFx.Bubbles => .12f,
            _ => 0f
        };

        // 결과창이 연출의 절정을 가리지 않게 한다.
        public static float ClearDuration(ClearFx kind) => kind switch
        {
            ClearFx.Fireworks => 1.88f,
            ClearFx.Rainbow => 1.30f,
            _ => .85f
        };

        // HUD의 개구리, 문구, 목표 별과 보드의 고리를 한 시계로 맞춘다.
        public void PlayBossIntro(float start, int[] targets) { bossStart = start; bossTargets = targets; }
        public void StopBossIntro() => bossTargets = null;
        public float BossProgress(float now) => bossTargets == null ? 1 : Mathf.Clamp01((now - bossStart) / .8f);

        // 완료 효과는 결과창을 열 시각을 돌려준다.
        public float PlayClear(float start, ClearFx kind, int stars)
        {
            Hook(); nineCells = null; clearOn = true; clearKind = kind; clearStart = start; clearStars = stars;
            return start + ClearDuration(kind);
        }

        public float PlayNineFinish(float impact, List<CellChange> changes)
        {
            clearOn = false;
            nineCells = changes;
            clearStart = impact + .25f;   // 대각선 칸까지 터진 직후
            return clearStart + NineDuration;
        }

        public void StopAll() { shotOn = false; clearOn = false; nineCells = null; StopBossIntro(); }

        bool hooked;
        void Hook() { if (!hooked && view) { view.ExtraLiquid += Liquid; hooked = true; } }
        void OnDestroy()
        {
            if (hooked && view) view.ExtraLiquid -= Liquid;
            if (root) Destroy(root.gameObject);
            if (lotus) Destroy(lotus);
        }

        // 스테이지 목록은 보드보다 앞에 그리는 IMGUI이므로 같은 셰이더를 화면 좌표로 사용한다.
        public void DrawLotus(Rect rect)
        {
            if (!lotus)
            {
                lotus = new Material(fxMaterial);
                lotus.SetFloat(pShape, (float)Shape.Lotus);
            }
            Graphics.DrawTexture(rect, Texture2D.whiteTexture, lotus);
        }

        // ---------- 도우미 ----------
        static float EaseOutBack(float u) { u = Mathf.Clamp01(u); const float c1 = 1.70158f, c3 = c1 + 1; float x = u - 1; return 1 + c3 * x * x * x + c1 * x * x; }
        static float H(float x) => Mathf.Repeat(Mathf.Sin(x * 127.1f) * 43758.5453f, 1f);   // 결정적 난수 0..1
        Vector2 Cell(int i) => view.CellPos(i);

        void Draw(Shape s, Vector2 pos, float size, Color c, Color c2, float alpha = 1, float p = 0, float rotDeg = 0, float sx = 1, int order = 120)
        {
            if (alpha <= 0.003f || size <= 0.001f) return;
            if (!root) { root = new GameObject("fx").transform; }
            root.SetPositionAndRotation(view.transform.position, view.transform.rotation);
            if (used == quads.Count)
            {
                var go = new GameObject("q"); go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = BoardView.SharedQuad;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = fxMaterial; quads.Add(mr);
            }
            var r = quads[used++]; r.enabled = true; r.sortingOrder = order;
            r.transform.localPosition = new Vector3(pos.x, pos.y, -1.5f);
            r.transform.localRotation = Quaternion.Euler(0, 0, rotDeg);
            r.transform.localScale = new Vector3(size * sx, size, 1);
            mpb = mpb ?? new MaterialPropertyBlock(); mpb.Clear();
            mpb.SetFloat(pShape, (float)s); mpb.SetColor(pColor, c); mpb.SetColor(pColor2, c2); mpb.SetFloat(pAlpha, alpha); mpb.SetFloat(pP, p);
            r.SetPropertyBlock(mpb);
        }

        const float DropperSize = 1.26f, DropperRest = 1.06f;
        bool TopRow => shotCell < view.Size;
        // 맨 위 줄에서는 도구를 판 안쪽으로 기울여 목표 안내와 겹치지 않게 한다.
        float DropperAngle(Vector2 c) => -Side(c) * (TopRow ? 74f : 26f);
        Vector2 DropperAxis(Vector2 c) => Quaternion.Euler(0,0,DropperAngle(c)) * Vector3.up;
        Vector2 CloudOffset(Vector2 c) => TopRow ? new Vector2(.72f*Side(c),.30f) : new Vector2(0,1.04f);
        // 분무기: 누른 칸 바로 옆(위쪽)에서 노즐이 칸을 향함. 누른 칸이 판 오른쪽 절반이면 왼쪽에서 뒤집어 나옴.
        const float BottleSize = 1.3f, BottleRot = 53f;
        float Side(Vector2 c) => c.x > 0.01f ? -1f : 1f;                      // +1 = 칸 오른쪽에 분무기, -1 = 왼쪽
        Vector2 BottlePos(Vector2 c) => c + new Vector2(Side(c) * 0.78f, 0.62f);
        Vector2 NozzleTip(Vector2 c)
        {
            float sd = Side(c);
            var local = new Vector2(-0.44f * sd, 0.38f) * BottleSize * 0.5f;
            return BottlePos(c) + (Vector2)(Quaternion.Euler(0, 0, BottleRot * sd) * local);
        }

        // ---------- 그림 (Fx 도형) ----------
        public void Evaluate(float now)
        {
            used = 0;
            if (view && view.Size > 0)
            {
                if (bossTargets != null) DrawBossIntro(BossProgress(now));
                if (shotOn) DrawShot(now);
                if (clearOn) DrawClear(now);
                if (nineCells != null) DrawNineFinish(now - clearStart);
            }
            for (int k = used; k < quads.Count; k++) quads[k].enabled = false;
        }

        void DrawBossIntro(float u)
        {
            if (u >= 1) { StopBossIntro(); return; }
            float ring = 1 - (1-u)*(1-u);
            foreach (int i in bossTargets)
                Draw(Shape.Ring, Cell(i), .48f + .64f*ring, Gold, Color.white, 1-u*u, 1.4f-u);
        }

        void DrawShot(float now)
        {
            float t = now - shotStart; Vector2 c = Cell(shotCell);
            switch (shotKind)
            {
                case ShotFx.Ripple:
                {
                    if (t > .34f) { shotOn = false; return; }
                    float u = t / .34f;
                    Draw(Shape.Ring, c, .38f + 2.3f*u, Color.white, Color.white, 1-u, 1-u);
                    for (int j = 0; j < 6; j++)
                    {
                        float angle = j * Mathf.PI / 3 + .3f;
                        var p = c + new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)) * (.16f + u*.72f);
                        Draw(Shape.Sparkle, p, .32f*Mathf.Sin(u*Mathf.PI), j%2==0 ? Gold : Color.white, Color.white, 1-u*u);
                    }
                    break;
                }
                case ShotFx.Spray:
                {
                    if (t > 0.65f) { shotOn = false; return; }
                    float appear = EaseOutBack(t / 0.09f), leave = Mathf.Clamp01((t - 0.42f) / 0.2f);
                    float squeeze = t < 0.09f ? 0 : t < 0.15f ? (t - 0.09f) / 0.06f : t < 0.30f ? 1 : Mathf.Clamp01(1 - (t - 0.30f) / 0.1f);
                    float sd = Side(c);
                    Vector2 bp = BottlePos(c) + new Vector2(0.4f * sd, 0.3f) * leave * leave;
                    Draw(Shape.Bottle, bp, BottleSize * appear, new Color(1f, 0.43f, 0.48f), new Color(0.09f, 0.77f, 0.81f), 1 - leave, squeeze, BottleRot * sd, sd);
                    // 조준 고리: 어느 칸에 뿌리는지
                    if (t < 0.30f) { float u = t / 0.30f; Draw(Shape.Ring, c, 1.15f - 0.25f * u, new Color(1f, 0.85f, 0.4f), Color.white, 0.9f * (1 - u * u), 1.2f, 0, 1, 112); }
                    // 물안개 (흰 김)
                    Vector2 tip = NozzleTip(c);
                    for (int i = 0; i < 6; i++)
                    {
                        float ti = t - 0.10f - i * 0.012f; if (ti < 0 || ti > 0.35f) continue;
                        float u = ti / 0.35f;
                        Vector2 dir = (c - tip).normalized; Vector2 side = new Vector2(-dir.y, dir.x);
                        Vector2 pos = tip + dir * (0.2f + 1.0f * u) + side * (H(i + 3) - 0.5f) * 0.6f * u;
                        Draw(Shape.Puff, pos, 0.30f + 0.65f * u, Steam, Color.white, 0.75f * (1 - u), 0, 0, 1, 115);
                    }
                    break;
                }
                case ShotFx.Dropper:
                {
                    if (t > 0.70f) { shotOn = false; return; }
                    float down = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / 0.13f), 3), up = Mathf.Clamp01((t - 0.38f) / 0.25f);
                    var pos = c + DropperAxis(c)*(DropperRest+.18f*(1-down+up));
                    float squeeze = t < 0.13f ? 0 : t < 0.20f ? (t - 0.13f) / 0.07f : Mathf.Clamp01(1 - (t - 0.24f) / 0.1f);
                    Draw(Shape.Dropper, pos, DropperSize*down, new Color(1f, 0.42f, 0.45f), Color.white, 1 - up, squeeze, DropperAngle(c));
                    // 물결
                    float rt = t - Lead(ShotFx.Dropper);
                    if (rt > 0 && rt < 0.35f) { float u = rt / 0.35f; Draw(Shape.Ring, c, 0.6f + 2.6f * u, new Color(0.85f, 0.95f, 1f), Color.white, (1 - u) * 0.9f, 1 - u, 0, 1, 118); }
                    break;
                }
                case ShotFx.Cloud:
                {
                    if (t > 0.85f) { shotOn = false; return; }
                    float pop = EaseOutBack(t / 0.12f), fade = Mathf.Clamp01((t - 0.55f) / 0.3f);
                    float bob = Mathf.Sin(t * 18f) * 0.03f;
                    Draw(Shape.Cloud, c + CloudOffset(c) + Vector2.up*(bob + fade * .14f), (TopRow ? 1.02f : 1.25f) * pop, new Color(0.86f, 0.92f, 1f), Color.white, 1 - fade, 0, 0, 1.25f);
                    break;
                }
                case ShotFx.Steam:
                {
                    if (t > .72f) { shotOn = false; return; }
                    for (int k = -1; k <= 1; k++)
                    {
                        float u = Mathf.Clamp01((t - .065f*Mathf.Abs(k))/.61f);
                        float fade = Mathf.Sin(u*Mathf.PI);
                        Vector2 p = c + new Vector2(k*(.22f+.24f*u), .14f+u*.87f);
                        Draw(Shape.Vapor, p, .74f+.68f*u, Steam, Color.white, fade, u*6+k, -k*11, .36f, 128);
                    }
                    for (int i = 0; i < 9; i++)
                    {
                        float u = Mathf.Clamp01((t - i*.012f)/.48f);
                        float angle = i * 2.4f;
                        var d = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)*.58f);
                        Vector2 p = c + d*(.13f+u*.71f) + Vector2.up*(u*u*.63f);
                        Draw(Shape.Puff,p,.28f+.72f*u,Steam,Color.white,.92f*(1-u*u));
                    }
                    break;
                }
                case ShotFx.Bubbles:
                {
                    if (t > .84f) { shotOn = false; return; }
                    for (int k = 0; k < 9; k++)
                    {
                        float u = (t-.018f*k)/(.49f+.18f*H(k+1));
                        if (u < 0 || u >= 1) continue;
                        float angle = k*2.4f;
                        var dir = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                        var pos = c + dir*(.14f+u*(1.54f-.75f*u)) +
                            new Vector2(.07f*Mathf.Sin(u*9+k),.93f*u*u);
                        float size = (.23f+.29f*H(k+10))*EaseOutBack(u*4);
                        if (u<.82f) Draw(Shape.Bubble,pos,size,Color.white,Color.white,1,angle);
                        else
                        {
                            float v = (u-.82f)/.18f;
                            Draw(Shape.Ring,pos,size*(1+v),Color.white,Color.white,1-v,.6f);
                            Draw(Shape.Sparkle,pos,size*(1-v),Gold,Color.white);
                        }
                    }
                    break;
                }
            }
        }

        // ---------- 물 (BoardView 물 렌더링으로 그림) ----------
        void Liquid(float now)
        {
            if (!view) return;
            if (clearOn && clearKind == ClearFx.Fireworks) FireworkWater(now);
            if (!shotOn) return;
            float t = now - shotStart; Vector2 c = Cell(shotCell);
            switch (shotKind)
            {
                case ShotFx.Spray:
                {   // 고운 물방울 16개: 노즐 → 3×3 범위 (가운데 쪽으로 더 많이)
                    Vector2 tip = NozzleTip(c);
                    for (int i = 0; i < 16; i++)
                    {
                        float t0 = 0.10f + i * 0.005f, ti = t - t0, dur = 0.12f; if (ti < 0 || ti > dur) continue;
                        float u = ti / dur;
                        float rr = Mathf.Pow(H(i * 1.3f), 1.6f) * 0.95f, aa = H(i * 2.7f) * 6.283f;
                        Vector2 end = c + new Vector2(Mathf.Cos(aa), Mathf.Sin(aa)) * rr;
                        view.AddBlob(Vector2.Lerp(tip, end, u), Mathf.Lerp(0.035f, 0.06f, u));
                    }
                    break;
                }
                case ShotFx.Dropper:
                {
                    Vector2 axis = DropperAxis(c);
                    Vector2 tip = c + axis*(DropperRest-.41f*DropperSize);
                    if (t > .13f && t < .22f)
                        view.AddBlob(tip, Mathf.Lerp(.02f,.11f,(t-.13f)/.09f));
                    else if (t >= .22f && t < Lead(ShotFx.Dropper))
                    {
                        float u = (t-.22f)/(Lead(ShotFx.Dropper)-.22f);
                        var p = Vector2.Lerp(tip,c,u*u);
                        view.AddBlob(p,.11f);
                        view.AddBlob(p+axis*.09f,.06f);
                    }
                    break;
                }
                case ShotFx.Cloud:
                {   // 빗방울 16개
                    for (int i = 0; i < 16; i++)
                    {
                        float t0 = 0.10f + i * 0.014f, ti = t - t0; if (ti < 0) continue;
                        float u = ti / .15f;
                        if (u > 1) continue;
                        Vector2 from = c + CloudOffset(c) - Vector2.up*.21f;
                        Vector2 dest = c + Vector2.down*(H(i*5.3f)-.3f)*.87f;
                        Vector2 p = Vector2.Lerp(from,dest,u);
                        p.x += (H(i*3.1f)-.5f)*(TopRow ? .56f : 1.04f);
                        view.AddBlob(p,.045f);
                        view.AddBlob(p+(from-dest).normalized*.063f,.025f);
                    }
                    break;
                }
                case ShotFx.Steam:
                {   // 김이 식으며 맺히는 작은 물방울
                    for (int i = 0; i < 8; i++)
                    {
                        float ti = t - 0.10f - i * 0.01f; if (ti < 0 || ti > 0.12f) continue;
                        float ang = i * 45f * Mathf.Deg2Rad;
                        view.AddBlob(c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 0.75f, 0.05f * (ti / 0.12f));
                    }
                    break;
                }
            }
        }

        // ---------- 클리어 ----------
        static readonly Color Steam = new Color(0.80f, 0.88f, 0.98f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.20f), Gold2 = new Color(1f, 0.62f, 0.10f);
        static readonly Color[] Petals = { new Color(1f, 0.55f, 0.70f), new Color(1f, 0.85f, 0.35f), new Color(1f, 1f, 1f), new Color(0.75f, 0.62f, 1f), new Color(1f, 0.62f, 0.45f) };

        void DrawNineFinish(float t)
        {
            if (t < 0) return;
            if (t >= NineDuration) { nineCells = null; return; }
            float wave = Mathf.Clamp01(t / .48f);
            float flash = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .31f));
            float bloom = Mathf.SmoothStep(0, 1, (t - .13f) / .31f);
            float jump = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - .44f) / .42f));
            float fade = Mathf.SmoothStep(0, 1, (NineDuration - t) / .18f);
            foreach (var change in nineCells)
            {
                Vector2 c = Cell(change.Cell);
                bool center = change.Ring == 0;
                Draw(Shape.Ring, c, .24f + .91f*wave*(2-wave), Gold, Gold, 1-wave*wave, 1.4f-wave);
                Draw(Shape.Sparkle, c, .82f*flash, Color.white, Color.white, order: 126);
                float lift = center ? jump : 0;
                Draw(Shape.Flower, c + Vector2.up*(.14f*lift), (.86f + .43f*lift)*bloom,
                    Gold2, new Color(1f,.91f,.34f), fade, bloom, 18, order: center ? 125 : 122);
                float glint = Mathf.Sin(Mathf.PI * bloom);
                Draw(Shape.Sparkle, c + new Vector2(.30f,.31f), .38f*glint, Color.white, Color.white, order: 126);
            }
        }

        void DrawClear(float now)
        {
            float t = now - clearStart; if (t < 0) return;
            int N = view.Size; float top = N * 0.5f + 0.95f;
            // 공통: 별 개수만큼 금별이 하나씩 퐁퐁
            for (int k = 0; k < 3 && !Application.isPlaying; k++)
            {
                float tk = t - 0.25f - k * 0.28f; if (tk < 0) continue;
                bool earned = k < clearStars;
                float s = EaseOutBack(tk / 0.25f) * (k == 1 ? 1.05f : 0.85f);
                Draw(Shape.Star, new Vector2((k - 1) * 1.0f, top + (k == 1 ? 0.15f : 0)), s, earned ? Gold : new Color(0.8f, 0.85f, 0.8f), earned ? Gold2 : new Color(0.65f, 0.7f, 0.65f), 1, 0, Mathf.Sin(t * 3 + k) * 6, 1, 135);
                if (earned && tk < 0.5f)
                    for (int j = 0; j < 5; j++) { float a = j * 72 * Mathf.Deg2Rad; float u = tk / 0.5f; Draw(Shape.Sparkle, new Vector2((k - 1) * 1.0f, top) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.3f + 0.6f * u), 0.35f * (1 - u), Color.white, Color.white, 1 - u, 0, 0, 1, 136); }
            }
            switch (clearKind)
            {
                case ClearFx.Bloom:
                    for (int i = 0; i < N * N; i++)
                    {
                        Vector2 c = Cell(i);
                        float dist = c.magnitude, ti = t - 0.15f - dist * 0.14f; if (ti < 0) continue;
                        float grow = EaseOutBack(ti / 0.35f), bloom = Mathf.Clamp01(ti / 0.45f);
                        var col = Petals[(i * 7 + 3) % Petals.Length];
                        Draw(Shape.Flower, c + new Vector2(0, Mathf.Sin(t * 2.5f + i) * 0.02f), 0.78f * grow, col, Color.Lerp(col, Color.white, 0.5f), 1, bloom, Mathf.Sin(t * 1.5f + i) * 8);
                        if (ti < 0.4f) { float u = ti / 0.4f; Draw(Shape.Sparkle, c + new Vector2(0.32f, 0.32f) * (1 + u), 0.3f * (1 - u), Color.white, Color.white, 1 - u); }
                    }
                    break;
                case ClearFx.Fireworks:
                    for (int j = 0; j < 3; j++)
                    {
                        float tb = t - 0.1f - j * 0.45f - 0.35f; if (tb < 0 || tb > 0.6f) continue;
                        Vector2 apex = FireApex(j, N); float u = tb / 0.6f;
                        for (int k = 0; k < 10; k++) { float a = (k * 36 + j * 20) * Mathf.Deg2Rad; Draw(Shape.Sparkle, apex + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.4f + 1.8f * u), 0.6f * (1 - u), k % 2 == 0 ? Gold : Color.white, Color.white, 1 - u, 0, 0, 1, 125); }
                        if (tb < 0.15f) Draw(Shape.Puff, apex, 1.6f * (tb / 0.15f), new Color(1f, 0.95f, 0.7f), Color.white, 1 - tb / 0.15f, 0, 0, 1, 124);   // 터지는 빛
                    }
                    break;
                case ClearFx.Rainbow:
                {
                    float rev = Mathf.Clamp01(t / 0.7f);
                    Draw(Shape.Rainbow, new Vector2(0, N*.18f), N*.92f, Color.white, Color.white, 1, rev, 0, 1, 110);
                    for (int j=0; j<2; j++)
                    {
                        float u = EaseOutBack((t-.52f*j)/.28f);
                        Vector2 end = new Vector2((j==0 ? -1 : 1)*N*.33f, -N*.20f+.03f*Mathf.Sin(t*6+j));
                        Draw(Shape.Cloud, end, N*.38f*u, Steam, Color.white);
                    }
                    for (int j = 0; j < 14; j++)
                    {
                        float tj = t - 0.3f - j * 0.08f; if (tj < 0) continue;
                        float tw = 0.5f + 0.5f * Mathf.Sin(tj * 9f + j);
                        Vector2 pos = new Vector2((H(j * 2.1f) - 0.5f) * (N + 1.5f), (H(j * 4.3f) - 0.5f) * (N + 1.0f) + Mathf.Sin(tj * 2 + j) * 0.1f - tj * 0.15f);
                        Draw(Shape.Sparkle, pos, 0.35f * tw, j % 3 == 0 ? Gold : Color.white, Color.white, Mathf.Clamp01(1.8f - tj * 0.6f));
                    }
                    break;
                }
            }
        }

        Vector2 FireApex(int j, int N) => new Vector2((j - 1) * N * 0.32f, N * 0.25f + (j % 2) * 0.6f);

        void FireworkWater(float now)
        {
            float t = now - clearStart; if (t < 0) return;
            int N = view.Size; float bottom = view.BottomY;
            for (int j = 0; j < 3; j++)
            {
                float tj = t - 0.1f - j * 0.45f; if (tj < 0) continue;
                Vector2 apex = FireApex(j, N);
                if (tj < 0.35f)
                {   // 솟아오르는 물줄기
                    float u = tj / 0.35f; float y = Mathf.Lerp(bottom, apex.y, 1 - (1 - u) * (1 - u));
                    view.AddBlob(new Vector2(apex.x, y), 0.15f); view.AddBlob(new Vector2(apex.x, y - 0.18f), 0.10f); view.AddBlob(new Vector2(apex.x, y - 0.34f), 0.06f);
                    continue;
                }
                float s = tj - 0.35f; if (s > 0.9f) continue;
                for (int k = 0; k < 18; k++)
                {
                    float a = (k * (360f / 18) + j * 13) * Mathf.Deg2Rad, sp = 2.6f + 0.9f * H(k + j * 9);
                    var p = apex + new Vector2(Mathf.Cos(a) * sp * s, Mathf.Sin(a) * sp * s - 3.5f * s * s);
                    float r = 0.14f * (1 - s / 0.9f);
                    view.AddBlob(p, r); view.AddBlob(p - new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.12f, r * 0.6f);   // 꼬리
                }
            }
        }
    }
}
