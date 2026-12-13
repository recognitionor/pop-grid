// 물방울 보드 화면. 게임 상태(Board)는 탭 즉시 확정되고, 이 뷰는 CellChange 목록을 시간에 따라 재생만 한다.
// Evaluate(now)는 탭 시각과 now만으로 화면이 정해짐 (시간을 앞으로만 진행하면 같은 시각엔 같은 그림 → 스크린샷 검증용).
//
// 그리기 구조 (메타볼):
//   칸 받침(Pad)은 메인 카메라가 그림.
//   물은 "덩어리(Blob)" 여러 개를 물 전용 카메라가 렌더 텍스처에 더해서 쌓고(밀도장),
//   Liquid 셰이더가 화면 전체 사각형에서 기준값으로 잘라 하나의 매끈한 물로 합성 (테두리·하이라이트 포함).
//   덩어리가 가까워지면 저절로 이어지고 멀어지면 끊어져서, 흘러가고 떨어지는 물이 자연스럽게 보임.
//
// 탭 연출 (약 0.9초):
//   흘러감    누른 칸에서 이웃 칸으로 작은 물덩이가 날아가 합쳐짐 (상하좌우 0.09초, 대각선 0.14초에 도착)
//   커짐      도착 후 0.28초 탄성
//   터짐      0~0.14 부풀기 → 0.14~0.30 아래 덩어리가 늘어나며 목이 가늘어지다 끊어짐 → 낙하 → 판 아래에서 물 튀김
using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    public sealed class BoardView : MonoBehaviour
    {
        public Material padMaterial, blobMaterial, liquidMaterial;
        public Camera mainCamera;
        public bool showNumbers;

        public const int LiquidLayer = 8;
        const float Swell = 0.14f, StretchEnd = 0.30f, GrowDur = 0.28f, RingDelay = 0.05f;
        const float Gravity = 24f;
        // 보이는 반지름 → 덩어리 지지 반지름 (밀도 (1-r²)³, 기준값 0.45일 때 보이는 경계는 지지 반지름의 0.483배)
        const float VisToSupport = 1f / 0.483f;

        struct Anim { public bool on; public float start, delay; public int from, to, tapCell; public bool popped, iceBroken; }
        struct Fall { public bool on; public float start; public Vector2 pos; public float seed; }

        Board model; int N;
        MeshRenderer[] pads; TextMesh[] nums; Anim[] anims; bool[] wet;
        readonly List<Fall> falls = new List<Fall>();
        readonly List<MeshRenderer> blobs = new List<MeshRenderer>();
        int blobUsed;
        MaterialPropertyBlock mpb;
        static Mesh quad;
        HashSet<int> targets = new HashSet<int>(), preview = new HashSet<int>(), previewPop = new HashSet<int>();
        int hintCell = -1;

        Camera liquidCam; RenderTexture rt; MeshRenderer composite; Transform blobRoot;

        static readonly int pW = Shader.PropertyToID("_W"), pWet = Shader.PropertyToID("_Wet"), pIce = Shader.PropertyToID("_Ice"), pWall = Shader.PropertyToID("_Wall"),
            pTarget = Shader.PropertyToID("_Target"), pHint = Shader.PropertyToID("_Hint"), pPreview = Shader.PropertyToID("_Preview"), pSeed = Shader.PropertyToID("_Seed"),
            pT = Shader.PropertyToID("_T"), pOwn = Shader.PropertyToID("_OwnTint");

        public static readonly Color Pink = new Color(1f, 0.44f, 0.57f, 0.75f), Mint = new Color(0.25f, 0.82f, 0.77f, 0.75f);
        public int Size => N;
        /// <summary>연출(FxView)이 물 덩어리를 더 그릴 때 쓰는 고리: Evaluate 중에 호출됨.</summary>
        public System.Action<float> ExtraLiquid;
        public void AddBlob(Vector2 localPos, float visibleRadius) => Blob(localPos, visibleRadius);
        public float BottomY => -(N * 0.5f) - 0.25f;
        public static Mesh SharedQuad => Quad();

        static Mesh Quad()
        {
            if (quad) return quad;
            quad = new Mesh { name = "PopGridQuad" };
            quad.vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f) };
            quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            return quad;
        }

        public Vector3 CellPos(int i) { int r = i / N, c = i % N; return new Vector3(c - (N - 1) * .5f, (N - 1) * .5f - r, 0); }

        public int CellAt(Vector3 world)
        {
            var l = transform.InverseTransformPoint(world);
            int c = Mathf.FloorToInt(l.x + N * .5f), r = Mathf.FloorToInt(N * .5f - l.y);
            return (c < 0 || c >= N || r < 0 || r >= N) ? -1 : r * N + c;
        }

        static void Kill(GameObject g) { if (Application.isPlaying) Destroy(g); else DestroyImmediate(g); }

        public void Bind(Board b, int[] T = null)
        {
            for (int k = transform.childCount - 1; k >= 0; k--) Kill(transform.GetChild(k).gameObject);
            falls.Clear(); blobs.Clear(); composite = null; blobRoot = null; liquidCam = null;
            model = b; N = b.N; mpb = mpb ?? new MaterialPropertyBlock();
            pads = new MeshRenderer[N * N]; nums = new TextMesh[N * N]; anims = new Anim[N * N]; wet = new bool[N * N];
            targets = new HashSet<int>(T ?? new int[0]);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < N * N; i++)
            {
                var go = new GameObject("pad" + i);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = CellPos(i);
                go.transform.localScale = Vector3.one * 1.04f;
                go.AddComponent<MeshFilter>().sharedMesh = Quad();
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = padMaterial; mr.sortingOrder = 0;
                pads[i] = mr;
                var t = new GameObject("num").AddComponent<TextMesh>();
                t.transform.SetParent(transform, false); t.transform.localPosition = CellPos(i) + new Vector3(0.40f, 0.42f, -2f); t.transform.localScale = Vector3.one * 0.045f;
                t.font = font; t.fontSize = 52; t.fontStyle = FontStyle.Bold; t.anchor = TextAnchor.UpperRight; t.color = new Color(.12f, .22f, .12f, .85f);
                var tr = t.GetComponent<MeshRenderer>(); tr.sharedMaterial = font.material; tr.sortingOrder = 150;
                nums[i] = t;
            }
            blobRoot = new GameObject("blobs").transform; blobRoot.SetParent(transform, false);
            var cgo = new GameObject("liquid");
            cgo.transform.SetParent(transform, false);
            cgo.AddComponent<MeshFilter>().sharedMesh = Quad();
            composite = cgo.AddComponent<MeshRenderer>(); composite.sharedMaterial = liquidMaterial; composite.sortingOrder = 100;
            EnsureLiquidCamera();
        }

        // ---------- 물 카메라 ----------
        Camera Cam => mainCamera ? mainCamera : Camera.main;

        void EnsureLiquidCamera()
        {
            var cam = Cam; if (!cam) return;
            if (!liquidCam)
            {
                var go = new GameObject("LiquidCamera");
                go.transform.SetParent(transform, false);
                liquidCam = go.AddComponent<Camera>();
                liquidCam.clearFlags = CameraClearFlags.SolidColor; liquidCam.backgroundColor = new Color(0, 0, 0, 0);
                liquidCam.cullingMask = 1 << LiquidLayer; liquidCam.orthographic = true; liquidCam.allowHDR = false; liquidCam.allowMSAA = false;
            }
            cam.cullingMask &= ~(1 << LiquidLayer);
            int w = Mathf.Max(64, cam.pixelWidth / 2), h = Mathf.Max(64, cam.pixelHeight / 2);
            if (cam.targetTexture) { w = cam.targetTexture.width / 2; h = cam.targetTexture.height / 2; }
            if (!rt || rt.width != w || rt.height != h)
            {
                if (rt) { rt.Release(); if (Application.isPlaying) Destroy(rt); else DestroyImmediate(rt); }
                var fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf) ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
                rt = new RenderTexture(w, h, 0, fmt) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "LiquidField" };
                rt.Create();
            }
            liquidCam.targetTexture = rt;
            liquidCam.depth = cam.depth - 1;
            liquidMaterial.mainTexture = rt;
        }

        void SyncLiquidCamera()
        {
            var cam = Cam; if (!cam || !composite) return;
            EnsureLiquidCamera();
            liquidCam.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
            liquidCam.orthographicSize = cam.orthographicSize;
            float h = cam.orthographicSize * 2, w = h * cam.aspect;
            composite.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, -1f);
            composite.transform.localScale = new Vector3(w / transform.lossyScale.x, h / transform.lossyScale.y, 1);
        }

        /// <summary>스크린샷 도구용: 물 카메라를 지금 바로 렌더 (플레이 중에는 자동).</summary>
        public void RenderLiquid() { SyncLiquidCamera(); liquidCam.Render(); }

        // ---------- 연출 ----------
        public void Play(List<CellChange> changes, float now)
        {
            FinishAll(now);
            int tapCell = -1; foreach (var e in changes) if (e.Ring == 0) tapCell = e.Cell;
            foreach (var e in changes)
            {
                anims[e.Cell] = new Anim { on = true, start = now, delay = e.Ring * RingDelay, from = e.From, to = e.To, popped = e.Popped, iceBroken = e.IceBroken, tapCell = tapCell < 0 ? e.Cell : tapCell };
                if (e.Popped) { wet[e.Cell] = true; AddFall(e.Cell, now + e.Ring * RingDelay + StretchEnd); }
            }
        }

        public void Snap() { for (int i = 0; i < anims.Length; i++) anims[i].on = false; for (int k = 0; k < falls.Count; k++) { var f = falls[k]; f.on = false; falls[k] = f; } }

        void FinishAll(float now)
        {
            for (int i = 0; i < anims.Length; i++) if (anims[i].on && now - anims[i].start - anims[i].delay < (anims[i].popped ? StretchEnd : GrowDur)) anims[i].on = false;
        }

        void AddFall(int cell, float start)
        {
            int k = falls.FindIndex(f => !f.on);
            if (k < 0) { falls.Add(default); k = falls.Count - 1; }
            var p = CellPos(cell);
            falls[k] = new Fall { on = true, start = start, pos = new Vector2(p.x, p.y - 0.42f), seed = cell * 0.37f + start };
        }

        public void SetPreview(int cell)
        {
            preview.Clear(); previewPop.Clear();
            if (cell < 0 || model == null || !model.CanTap(cell)) return;
            foreach (var (t, a, _) in model.Targets(cell)) { if (model.Wall[t] != 0) continue; preview.Add(t); if (model.V[t] + a > 3) previewPop.Add(t); }
        }
        public void SetHint(int cell) => hintCell = cell;

        static float EaseOutBack(float u) { const float c1 = 1.70158f, c3 = c1 + 1; float x = u - 1; return 1 + c3 * x * x * x + c1 * x * x; }
        static float VisR(float L) => L <= 0.05f ? 0 : L < 1 ? Mathf.Lerp(0.06f, 0.17f, L) : L < 2 ? Mathf.Lerp(0.17f, 0.25f, L - 1) : L < 3 ? Mathf.Lerp(0.25f, 0.29f, L - 2) : 0.29f + 0.07f * Mathf.Clamp01(L - 3);

        /// <summary>덩어리 하나 그리기 (로컬 좌표 중심, 보이는 반지름, 세기)</summary>
        void Blob(Vector2 c, float vis, float w = 1f)
        {
            if (vis <= 0.005f) return;
            if (blobUsed == blobs.Count)
            {
                var go = new GameObject("b"); go.layer = LiquidLayer;
                go.transform.SetParent(blobRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = Quad();
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = blobMaterial;
                blobs.Add(mr);
            }
            var r = blobs[blobUsed++];
            r.enabled = true;
            float s = vis * VisToSupport * 2;
            r.transform.localPosition = new Vector3(c.x, c.y, 0); r.transform.localScale = new Vector3(s, s, 1);
            mpb.Clear(); mpb.SetFloat(pW, w); r.SetPropertyBlock(mpb);
        }

        /// <summary>칸 하나의 물방울 (level 연속값, 늘어남 0..1, 떨림)</summary>
        void Drop(Vector2 c, float L, float stretch, float wob, float now, int seed)
        {
            float vr = VisR(L); if (vr <= 0) return;
            float tear = Mathf.Clamp01(L - 2f);
            float jx = wob * 0.022f * Mathf.Sin(now * 13f + seed * 1.7f), pulse = 1 + wob * 0.04f * Mathf.Sin(now * 17f + seed);
            Blob(c + new Vector2(jx, 0.02f * tear), vr * pulse);
            if (tear > 0 || stretch > 0)
            {   // 아래 덩어리: 처진 눈물 모양 → 늘어나면 점점 멀어져 목이 가늘어짐
                float lowY = -0.13f * tear - 0.36f * stretch * stretch;
                float lowR = (0.15f * tear + 0.04f * stretch) * pulse;
                Blob(c + new Vector2(-jx * 0.6f, lowY), lowR);
                if (stretch > 0.2f) Blob(c + new Vector2(0, lowY * 0.55f), 0.07f * (1 - stretch) + 0.02f);   // 목
            }
        }

        public void Evaluate(float now)
        {
            if (model == null) return;
            blobUsed = 0;
            float bottom = -(N * 0.5f) - 0.25f;   // 판 아래 가장자리 (물 튀김 높이)
            for (int i = 0; i < pads.Length; i++)
            {
                Vector2 c = CellPos(i);
                float level = model.V[i], stretch = 0, wob = 0; float ice = model.Ice[i];
                var a = anims[i];
                if (a.on)
                {
                    float e = now - a.start - a.delay;
                    // 흘러감: 누른 칸 → 이 칸으로 작은 물덩이
                    if (a.tapCell != i)
                    {
                        float te = now - a.start, tEnd = a.delay + 0.04f;
                        if (te >= 0 && te < tEnd)
                        {
                            float u = te / tEnd; u = 1 - (1 - u) * (1 - u);
                            Vector2 from = CellPos(a.tapCell);
                            Blob(Vector2.Lerp(from, c, u), Mathf.Lerp(0.12f, 0.09f, u));
                        }
                    }
                    if (e < 0) { level = a.from; if (a.iceBroken) ice = 1; }
                    else if (a.popped)
                    {
                        if (e < Swell) { float u = e / Swell; level = Mathf.Lerp(Mathf.Max(a.from, 2.2f), 3.7f, 1 - (1 - u) * (1 - u)); wob = 1.2f; if (a.iceBroken) ice = 1; }
                        else if (e < StretchEnd) { float u = (e - Swell) / (StretchEnd - Swell); level = Mathf.Lerp(3.7f, 3.3f, u); stretch = u; wob = 1.0f; if (a.iceBroken) ice = 1; }
                        else if (e < StretchEnd + .12f) { float u = (e - StretchEnd) / .12f; level = Mathf.Lerp(1.0f, 0f, u); }
                        else { level = 0; a.on = false; }
                    }
                    else
                    {
                        if (e < GrowDur) { level = Mathf.LerpUnclamped(a.from, a.to, EaseOutBack(e / GrowDur)); wob = .5f; }
                        else a.on = false;
                    }
                    anims[i] = a;
                }
                if (!a.on && model.Wall[i] == 0) wob = model.V[i] == 3 ? .55f + .35f * Mathf.Sin(now * 2.3f + i) : model.V[i] == 2 ? .15f : 0;
                if (previewPop.Contains(i)) wob = Mathf.Max(wob, 1.0f);
                if (model.Wall[i] == 0) Drop(c, level, stretch, wob, now, i);
                if (model.V[i] > 0) wet[i] = false;

                mpb.Clear();
                mpb.SetFloat(pWet, wet[i] && level < 0.5f ? 1 : 0); mpb.SetFloat(pIce, ice); mpb.SetFloat(pWall, model.Wall[i]);
                mpb.SetFloat(pTarget, targets.Contains(i) ? 1 : 0); mpb.SetFloat(pHint, i == hintCell ? 1 : 0);
                mpb.SetFloat(pPreview, previewPop.Contains(i) ? 2 : preview.Contains(i) ? 1 : 0);
                mpb.SetFloat(pSeed, i * .61f); mpb.SetFloat(pT, now);
                mpb.SetColor(pOwn, model.Own[i] == 1 ? Pink : model.Own[i] == 2 ? Mint : new Color(0, 0, 0, 0));
                pads[i].SetPropertyBlock(mpb);

                nums[i].gameObject.SetActive(showNumbers && model.Wall[i] == 0);
                if (showNumbers) nums[i].text = ((int)Mathf.Round(Mathf.Clamp(a.on ? level : model.V[i], 0, 3))).ToString();
            }

            // 떨어지는 물방울 → 판 아래에서 물 튀김
            for (int k = 0; k < falls.Count; k++)
            {
                var f = falls[k]; if (!f.on) continue;
                float tau = now - f.start; if (tau < 0) continue;
                float v0 = 1.6f;
                float y = f.pos.y - (v0 * tau + 0.5f * Gravity * tau * tau);
                if (y > bottom)
                {
                    Blob(new Vector2(f.pos.x, y), 0.15f);
                    Blob(new Vector2(f.pos.x, y + 0.13f), 0.08f);   // 뒤따르는 꼬리
                    continue;
                }
                float tHit = (-v0 + Mathf.Sqrt(v0 * v0 + 2 * Gravity * (f.pos.y - bottom))) / Gravity;
                float s = tau - tHit, life = 0.45f;
                if (s > life) { f.on = false; falls[k] = f; continue; }
                Blob(new Vector2(f.pos.x, bottom - 0.02f), 0.16f * (1 - s / life) + 0.02f);   // 퍼지는 웅덩이
                for (int j = 0; j < 5; j++)
                {
                    float ang = Mathf.Deg2Rad * (90 + (j - 2) * 32 + Mathf.Sin(f.seed * 9 + j) * 8);
                    float sp = 3.0f + 0.8f * Mathf.Sin(f.seed * 5 + j * 2.1f);
                    var p = new Vector2(f.pos.x + Mathf.Cos(ang) * sp * s, bottom + Mathf.Sin(ang) * sp * s - 0.5f * Gravity * s * s);
                    Blob(p, 0.075f * (1 - s / life));
                }
            }
            ExtraLiquid?.Invoke(now);
            for (int k = blobUsed; k < blobs.Count; k++) blobs[k].enabled = false;
            SyncLiquidCamera();
        }

        void OnDestroy() { if (rt) rt.Release(); }
    }
}
