// 물방울 보드 화면. 게임 상태(Board)는 탭 즉시 확정되고, 이 뷰는 CellChange 목록을 시간에 따라 재생만 한다.
// Evaluate(now)는 탭 시각과 now만으로 화면이 정해짐 (시간을 앞으로만 진행하면 같은 시각엔 같은 그림 → 스크린샷 검증용).
//
// 그리기 구조 (메타볼):
//   칸 받침(Pad)은 메인 카메라가 그림.
//   물은 "덩어리(Blob)" 여러 개를 물 전용 카메라가 렌더 텍스처에 더해서 쌓고(밀도장),
//   Liquid 셰이더가 화면 전체 사각형에서 기준값으로 잘라 하나의 매끈한 물로 합성 (테두리·하이라이트 포함).
//   덩어리가 가까워지면 저절로 이어지고 멀어지면 끊어져서, 흘러가고 떨어지는 물이 자연스럽게 보임.
//
// 가운데에서 이웃으로 퍼진 뒤 부풀고 각 칸 안에서 터지는 연출.
using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    // 탭을 실제로 적용하지 않고 보여 줄 정보. 드래그 중 같은 칸에서는 재계산하지 않는다.
    public sealed class TapPreview
    {
        public int Cell { get; private set; } = -1;
        readonly int[] adds = new int[25];
        public int this[int i] => adds[i];
        public bool WillPop(Board board, int i) => adds[i] > 0 && board.V[i] + adds[i] > 3;

        public void Set(Board board, int cell)
        {
            if (cell == Cell) return;
            System.Array.Clear(adds, 0, adds.Length);
            Cell = board != null && board.CanTap(cell) ? cell : -1;
            if (Cell < 0) return;
            foreach (var (t, add, _) in board.Targets(cell))
                if (board.Wall[t] == 0) adds[t] = add;
        }
    }

    public sealed class BoardView : MonoBehaviour
    {
        public Material padMaterial, blobMaterial, liquidMaterial;
        public Camera mainCamera;

        public const int LiquidLayer = 8;
        const float Swell = .15f, GrowDur = .32f, RingDelay = .047f;
        // 보이는 반지름 → 덩어리 지지 반지름 (밀도 (1-r²)³, 기준값 0.45일 때 보이는 경계는 지지 반지름의 0.483배)
        const float VisToSupport = 1f / 0.483f;

        struct Anim { public bool on; public float start, delay; public int from, to, tapCell; public bool popped, iceBroken; }
        Board model; int N;
        MeshRenderer[] pads;
        Anim[] anims;
        public bool reducedMotion;
        public readonly TapPreview Preview = new TapPreview();
        readonly List<MeshRenderer> blobs = new List<MeshRenderer>();
        int blobUsed;
        MaterialPropertyBlock mpb;
        static Mesh quad;
        HashSet<int> targets;
        int hintCell = -1;

        Camera liquidCam; RenderTexture rt; MeshRenderer composite; Transform blobRoot;

        static readonly int pW = Shader.PropertyToID("_W"), pRadius = Shader.PropertyToID("_Radius"), pFace = Shader.PropertyToID("_Face"), pIce = Shader.PropertyToID("_Ice"), pWall = Shader.PropertyToID("_Wall"),
            pTarget = Shader.PropertyToID("_Target"), pHint = Shader.PropertyToID("_Hint"), pPreview = Shader.PropertyToID("_Preview"), pSeed = Shader.PropertyToID("_Seed"),
            pT = Shader.PropertyToID("_T"), pOwn = Shader.PropertyToID("_OwnTint");

        public static readonly Color Pink = new Color(1f, 0.44f, 0.57f, 1f), Mint = new Color(0.07f, 0.76f, 0.68f, 1f);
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

        static void Kill(Object g) { if (Application.isPlaying) Destroy(g); else DestroyImmediate(g); }

        public void Bind(Board b, int[] T = null)
        {
            for (int k = transform.childCount - 1; k >= 0; k--) Kill(transform.GetChild(k).gameObject);
            SetPreview(-1); hintCell = -1; blobs.Clear(); composite = null; blobRoot = null; liquidCam = null;
            model = b; N = b.N; mpb = mpb ?? new MaterialPropertyBlock();
            pads = new MeshRenderer[N * N]; anims = new Anim[N * N];
            targets = new HashSet<int>(T ?? new int[0]);
            for (int i = 0; i < N * N; i++)
            {
                var go = new GameObject("pad" + i);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = CellPos(i);
                go.transform.localScale = Vector3.one * 1.04f;
                go.AddComponent<MeshFilter>().sharedMesh = Quad();
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = padMaterial; mr.sortingOrder = 0;
                pads[i] = mr;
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
                if (rt) { liquidCam.targetTexture = null; rt.Release(); if (Application.isPlaying) Destroy(rt); else DestroyImmediate(rt); }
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
        public void Play(List<CellChange> changes, float now, bool previewEffect = false)
        {
            Snap();
            if (reducedMotion && !previewEffect) return;
            int tapCell = -1; foreach (var e in changes) if (e.Ring == 0) tapCell = e.Cell;
            foreach (var e in changes)
            {
                anims[e.Cell] = new Anim { on = true, start = now, delay = e.Ring * RingDelay, from = e.From, to = e.To, popped = e.Popped, iceBroken = e.IceBroken, tapCell = tapCell < 0 ? e.Cell : tapCell };
            }
        }

        public int DisplayValue(int i, float now)
        {
            var a = anims[i];
            return a.on && now < a.start+a.delay ? a.from : model.V[i];
        }

        public void Snap() => System.Array.Clear(anims, 0, anims.Length);

        public void SetPreview(int cell) => Preview.Set(model,cell);

        public void SetHint(int cell) => hintCell = cell;

        static float EaseOutBack(float u) { float x = u - 1; return 1 + 2.7f * x * x * x + 1.7f * x * x; }
        static float VisR(float level) => level <= 1 ? .189f * Mathf.Max(0, level) : .189f + .072f * (level - 1);

        void Blob(Vector2 c, float vis, float face = 0f)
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
            mpb.Clear(); mpb.SetFloat(pW, 1); mpb.SetFloat(pFace, face); r.SetPropertyBlock(mpb);
        }

        void Burst(Vector2 c, int seed, float age)
        {
            float u = age / .32f;
            for (int k = 0; k < 5; k++)
            {
                float angle = seed + k * 1.25664f;
                var v = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Blob(c + v * (.13f + .52f*u) + Vector2.up * (u*.33f - u*u*.54f), .085f*(1-u));
            }
        }

        public void Evaluate(float now)
        {
            if (model == null) return;
            blobUsed = 0;
            for (int i = 0; i < pads.Length; i++)
            {
                Vector2 c = CellPos(i);
                float level = model.V[i], ice = model.Ice[i], bounce = 0;
                var a = anims[i];
                if (a.on)
                {
                    float age = now - a.start;
                    float e = age - a.delay;
                    if (e < 0)
                    {
                        level = a.from;
                        if (age >= 0 && a.delay > 0)
                            Blob(Vector2.Lerp(CellPos(a.tapCell), c, age / a.delay), .09f);
                    }
                    else if (a.popped)
                    {
                        if (e < Swell) level = Mathf.Lerp(a.from, 3.83f, EaseOutBack(e / Swell));
                        else if (e < Swell + .32f) Burst(c, i, e - Swell);
                        else a.on = false;
                    }
                    else if (e < GrowDur) level = Mathf.LerpUnclamped(a.from, a.to, EaseOutBack(e / GrowDur));
                    else a.on = false;
                    if (e < Swell && a.iceBroken) ice = 1;
                    if (e >= 0 && e < .26f) bounce = .052f*Mathf.Sin(e*24)*(1-e/.26f);
                    anims[i] = a;
                }
                bool pop = Preview.WillPop(model,i);
                float press = i == Preview.Cell ? .065f : 0;
                float radius = VisR(level) * (1-press);
                if (!reducedMotion)
                {
                    radius *= 1 + (.006f * level) * Mathf.Sin(now*3 + i);
                    if (pop) c.x += .018f * Mathf.Sin(now*38+i);
                }
                if (model.Wall[i] == 0)
                    Blob(c, radius, level >= 2.8f ? 1 : level >= 1.8f ? .65f : .32f);
                pads[i].transform.localScale = Vector3.one * (1.04f - bounce - press);
                mpb.Clear();
                mpb.SetFloat(pRadius, radius * 2); mpb.SetFloat(pIce, ice); mpb.SetFloat(pWall, model.Wall[i]);
                mpb.SetFloat(pTarget, targets.Contains(i) ? 1 : 0); mpb.SetFloat(pHint, i == hintCell ? 1 : 0);
                mpb.SetFloat(pPreview, pop ? 2 : Preview[i] > 0 ? 1 : 0);
                mpb.SetFloat(pSeed, i * .61f); mpb.SetFloat(pT, reducedMotion ? 0 : now);
                mpb.SetColor(pOwn, model.Own[i] == 1 ? Pink : model.Own[i] == 2 ? Mint : new Color(0, 0, 0, 0));
                pads[i].SetPropertyBlock(mpb);
            }
            ExtraLiquid?.Invoke(now);
            for (int k = blobUsed; k < blobs.Count; k++) blobs[k].enabled = false;
            SyncLiquidCamera();
        }

        void OnDestroy() { if (rt) { rt.Release(); Kill(rt); } }
    }
}
