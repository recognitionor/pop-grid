// 물방울 보드 화면. 게임 상태(Board)는 탭 즉시 확정되고, 이 뷰는 CellChange 목록을 시간에 따라 재생만 한다.
// Evaluate(now)는 탭 시각과 now만으로 화면이 정해짐 (시간을 앞으로만 진행하면 같은 시각엔 항상 같은 그림 → 스크린샷 검증용).
//
// 탭 연출 (약 0.75초):
//   0.00~      누른 칸부터 바깥으로 차례로 (상하좌우 +0.05초, 대각선 +0.10초)
//   커지는 칸  0.28초 동안 탄성 있게 새 크기로
//   터지는 칸  0~0.14 부풀어 오름 → 0.14~0.30 아래로 늘어남·떨림 → 0.30 떨어져 나감(떨어지는 물방울 생성) → 자리엔 젖은 자국
using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    public sealed class BoardView : MonoBehaviour
    {
        public Material dropMaterial;
        public bool showNumbers;

        const float Swell = 0.14f, StretchEnd = 0.30f, GrowDur = 0.28f, FallDur = 0.55f, RingDelay = 0.05f;

        struct Anim { public bool on; public float start, delay; public int from, to; public bool popped, iceBroken; }
        struct Fall { public bool on; public float start; public Vector3 pos; public float seed; }

        Board model;
        int N;
        MeshRenderer[] cells; TextMesh[] nums;
        Anim[] anims;
        readonly List<Fall> falls = new List<Fall>();
        readonly List<MeshRenderer> fallR = new List<MeshRenderer>();
        MaterialPropertyBlock mpb;
        static Mesh cellMesh;
        HashSet<int> targets = new HashSet<int>(), preview = new HashSet<int>(), previewPop = new HashSet<int>();
        int hintCell = -1;

        static readonly int pLevel = Shader.PropertyToID("_Level"), pStretch = Shader.PropertyToID("_Stretch"), pWobble = Shader.PropertyToID("_Wobble"),
            pIce = Shader.PropertyToID("_Ice"), pWall = Shader.PropertyToID("_Wall"), pPlate = Shader.PropertyToID("_Plate"), pAlpha = Shader.PropertyToID("_Alpha"),
            pSeed = Shader.PropertyToID("_Seed"), pT = Shader.PropertyToID("_T"), pTarget = Shader.PropertyToID("_Target"), pHint = Shader.PropertyToID("_Hint"),
            pPreview = Shader.PropertyToID("_Preview"), pOwn = Shader.PropertyToID("_OwnTint");

        public static readonly Color Pink = new Color(1f, 0.44f, 0.57f, 0.55f), Mint = new Color(0.25f, 0.82f, 0.77f, 0.55f);

        public int Size => N;

        static Mesh CellMesh()
        {
            if (cellMesh) return cellMesh;
            cellMesh = new Mesh { name = "PopGridCell" };
            cellMesh.vertices = new[] { new Vector3(-.5f, -1.1f), new Vector3(.5f, -1.1f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f) };
            cellMesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            cellMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            cellMesh.bounds = new Bounds(new Vector3(0, -.3f), new Vector3(1, 1.6f, .1f));
            return cellMesh;
        }

        public Vector3 CellPos(int i) { int r = i / N, c = i % N; return new Vector3(c - (N - 1) * .5f, (N - 1) * .5f - r, 0); }

        /// <summary>화면 좌표(월드) → 칸 번호. 판 밖이면 -1.</summary>
        public int CellAt(Vector3 world)
        {
            var l = transform.InverseTransformPoint(world);
            int c = Mathf.FloorToInt(l.x + N * .5f), r = Mathf.FloorToInt(N * .5f - l.y);
            return (c < 0 || c >= N || r < 0 || r >= N) ? -1 : r * N + c;
        }

        public void Bind(Board b, int[] T = null)
        {
            for (int k = transform.childCount - 1; k >= 0; k--)
            {
                var ch = transform.GetChild(k).gameObject;
                if (Application.isPlaying) Destroy(ch); else DestroyImmediate(ch);
            }
            falls.Clear(); fallR.Clear();
            model = b; N = b.N; mpb = mpb ?? new MaterialPropertyBlock();
            cells = new MeshRenderer[N * N]; nums = new TextMesh[N * N]; anims = new Anim[N * N];
            targets = new HashSet<int>(T ?? new int[0]);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < N * N; i++)
            {
                var go = new GameObject("cell" + i);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = CellPos(i);
                go.AddComponent<MeshFilter>().sharedMesh = CellMesh();
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = dropMaterial;
                mr.sortingOrder = N - i / N;   // 위 칸이 나중에 그려짐: 늘어난 물방울이 아래 칸을 덮음
                cells[i] = mr;
                var t = new GameObject("num").AddComponent<TextMesh>();
                t.transform.SetParent(go.transform, false); t.transform.localPosition = new Vector3(0.36f, 0.40f, 0); t.transform.localScale = Vector3.one * 0.05f;
                t.font = font; t.fontSize = 48; t.anchor = TextAnchor.UpperRight; t.color = new Color(1, 1, 1, .55f);
                t.GetComponent<MeshRenderer>().sharedMaterial = font.material; t.GetComponent<MeshRenderer>().sortingOrder = 50;
                nums[i] = t;
            }
        }

        /// <summary>탭 결과를 연출 대기열에 넣음. now = 탭한 시각.</summary>
        public void Play(List<CellChange> changes, float now)
        {
            FinishAll(now);   // 이전 연출이 남아 있으면 즉시 끝냄 (빠른 연속 탭)
            foreach (var e in changes)
            {
                anims[e.Cell] = new Anim { on = true, start = now, delay = e.Ring * RingDelay, from = e.From, to = e.To, popped = e.Popped, iceBroken = e.IceBroken };
                if (e.Popped) AddFall(e.Cell, now + e.Ring * RingDelay + StretchEnd);
            }
        }

        /// <summary>되돌리기·처음부터: 연출 없이 바로 현재 상태로.</summary>
        public void Snap() { for (int i = 0; i < anims.Length; i++) anims[i].on = false; for (int k = 0; k < falls.Count; k++) { var f = falls[k]; f.on = false; falls[k] = f; } }

        void FinishAll(float now)
        {
            for (int i = 0; i < anims.Length; i++) if (anims[i].on && now - anims[i].start - anims[i].delay < (anims[i].popped ? StretchEnd : GrowDur)) anims[i].on = false;
        }

        void AddFall(int cell, float start)
        {
            int k = falls.FindIndex(f => !f.on);
            if (k < 0) { falls.Add(default); k = falls.Count - 1; }
            falls[k] = new Fall { on = true, start = start, pos = CellPos(cell) + new Vector3(0, -.32f, 0), seed = cell * .37f };
        }

        public void SetPreview(int cell)
        {
            preview.Clear(); previewPop.Clear();
            if (cell < 0 || model == null || !model.CanTap(cell)) return;
            foreach (var (t, a, _) in model.Targets(cell)) { if (model.Wall[t] != 0) continue; preview.Add(t); if (model.V[t] + a > 3) previewPop.Add(t); }
        }
        public void SetHint(int cell) => hintCell = cell;

        static float EaseOutBack(float u) { const float c1 = 1.70158f, c3 = c1 + 1; float x = u - 1; return 1 + c3 * x * x * x + c1 * x * x; }

        public void Evaluate(float now)
        {
            if (model == null) return;
            for (int i = 0; i < cells.Length; i++)
            {
                float level = model.V[i], stretch = 0, wob = 0; float ice = model.Ice[i];
                var a = anims[i];
                if (a.on)
                {
                    float e = now - a.start - a.delay;
                    if (e < 0) { level = a.from; if (a.iceBroken) ice = 1; }
                    else if (a.popped)
                    {
                        if (e < Swell) { float u = e / Swell; level = Mathf.Lerp(a.from, 3.6f, 1 - (1 - u) * (1 - u)); wob = 1.2f; if (a.iceBroken) ice = 1; }
                        else if (e < StretchEnd) { float u = (e - Swell) / (StretchEnd - Swell); level = 3.6f; stretch = u * u; wob = 1.6f; if (a.iceBroken) ice = 1; }
                        else if (e < StretchEnd + .10f) { float u = (e - StretchEnd) / .10f; level = Mathf.Lerp(.9f, 0f, u); }
                        else { level = 0; a.on = false; }
                    }
                    else
                    {
                        if (e < GrowDur) { level = Mathf.LerpUnclamped(a.from, a.to, EaseOutBack(e / GrowDur)); wob = .5f; }
                        else a.on = false;
                    }
                    anims[i] = a;
                }
                if (!a.on && model.Wall[i] == 0)
                {   // 가만히 있을 때: 3은 계속 파르르, 2는 살짝 출렁
                    wob = model.V[i] == 3 ? .55f + .35f * Mathf.Sin(now * 2.3f + i) : model.V[i] == 2 ? .12f : 0;
                }
                if (previewPop.Contains(i)) wob = Mathf.Max(wob, 1.0f);

                mpb.Clear();
                mpb.SetFloat(pLevel, model.Wall[i] != 0 ? 0 : level);
                mpb.SetFloat(pStretch, stretch); mpb.SetFloat(pWobble, wob);
                mpb.SetFloat(pIce, ice); mpb.SetFloat(pWall, model.Wall[i]); mpb.SetFloat(pPlate, 1); mpb.SetFloat(pAlpha, 1);
                mpb.SetFloat(pSeed, i * .61f); mpb.SetFloat(pT, now);
                mpb.SetFloat(pTarget, targets.Contains(i) ? 1 : 0); mpb.SetFloat(pHint, i == hintCell ? 1 : 0);
                mpb.SetFloat(pPreview, previewPop.Contains(i) ? 2 : preview.Contains(i) ? 1 : 0);
                mpb.SetColor(pOwn, model.Own[i] == 1 ? Pink : model.Own[i] == 2 ? Mint : new Color(0, 0, 0, 0));
                cells[i].SetPropertyBlock(mpb);

                nums[i].gameObject.SetActive(showNumbers && model.Wall[i] == 0);
                if (showNumbers) nums[i].text = ((int)Mathf.Round(Mathf.Clamp(a.on ? level : model.V[i], 0, 3))).ToString();
            }
            // 떨어지는 물방울
            while (fallR.Count < falls.Count)
            {
                var go = new GameObject("fall");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = CellMesh();
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = dropMaterial; mr.sortingOrder = 100;
                fallR.Add(mr);
            }
            for (int k = 0; k < falls.Count; k++)
            {
                var f = falls[k]; float tau = now - f.start;
                bool vis = f.on && tau >= 0 && tau < FallDur;
                fallR[k].enabled = vis;
                if (f.on && tau >= FallDur) { f.on = false; falls[k] = f; }
                if (!vis) continue;
                fallR[k].transform.localPosition = f.pos + new Vector3(0, -(1.2f * tau + 0.5f * 26f * tau * tau), 0);
                fallR[k].transform.localScale = new Vector3(0.62f, 0.62f * (1 + 0.6f * Mathf.Min(1, tau * 6)), 1);
                mpb.Clear();
                mpb.SetFloat(pLevel, 2.6f); mpb.SetFloat(pStretch, .55f); mpb.SetFloat(pWobble, .3f); mpb.SetFloat(pPlate, 0);
                mpb.SetFloat(pAlpha, 1 - tau / FallDur); mpb.SetFloat(pSeed, f.seed); mpb.SetFloat(pT, now);
                mpb.SetFloat(pIce, 0); mpb.SetFloat(pWall, 0); mpb.SetFloat(pTarget, 0); mpb.SetFloat(pHint, 0); mpb.SetFloat(pPreview, 0);
                mpb.SetColor(pOwn, new Color(0, 0, 0, 0));
                fallR[k].SetPropertyBlock(mpb);
            }
        }
    }
}
