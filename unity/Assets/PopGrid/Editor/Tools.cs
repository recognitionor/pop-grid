// 명령줄(batchmode)에서 쓰는 도구:
//   -executeMethod PopGrid.EditorTools.Tools.BuildScene   장면·재질 생성, 빌드 설정(세로 화면, WebGL)
//   -executeMethod PopGrid.EditorTools.Tools.Shots        연출을 시간대별로 찍어 ../Shots/*.png 저장 (화면 확인용)
//   -executeMethod PopGrid.EditorTools.Tools.BuildWebGL   ../Builds/WebGL 로 빌드 (폰 브라우저 확인용)
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopGrid.EditorTools
{
    public static class Tools
    {
        const string Root = "Assets/PopGrid", ScenePath = Root + "/Scenes/Drops.unity";

        static Material Mat(string name, string shader)
        {
            Directory.CreateDirectory(Root + "/Materials");
            var path = $"{Root}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            else m.shader = Shader.Find(shader);
            return m;
        }

        [MenuItem("PopGrid/Build Scene")]
        public static void BuildScene()
        {
            var pad = Mat("Pad", "PopGrid/Pad");
            var blob = Mat("Blob", "PopGrid/Blob");
            var liquid = Mat("Liquid", "PopGrid/Liquid");
            var glass = Mat("Sunny", "PopGrid/Sunny");
            glass.mainTexture = Resources.Load<Texture2D>("Pond/Pond");
            EditorUtility.SetDirty(glass);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.orthographic = true; cam.orthographicSize = 5; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.62f, .86f, .70f); cam.transform.position = new Vector3(0, 0, -10);
            var boardGo = new GameObject("Board");
            var view = boardGo.AddComponent<BoardView>(); view.padMaterial = pad; view.blobMaterial = blob; view.liquidMaterial = liquid; view.mainCamera = cam;
            var fx = new GameObject("Fx").AddComponent<FxView>(); fx.view = view; fx.fxMaterial = Mat("Fx", "PopGrid/Fx");
            var ctl = new GameObject("Game").AddComponent<GameController>();
            ctl.view = view; ctl.glassMaterial = glass; ctl.fx = fx;
            Directory.CreateDirectory(Root + "/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "PopGrid"; PlayerSettings.productName = "Pop Grid Drops";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SplashScreen.show = false;            // 유니티 로고 시작 화면 끔 (Unity 6부터 무료 라이선스도 가능)
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;  // 정적 호스팅에서 헤더 설정 없이 동작
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.template = "PROJECT:Fullscreen";   // 폰 화면을 꽉 채우는 템플릿 (Assets/WebGLTemplates/Fullscreen)
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            // 셰이더가 빌드에서 빠지지 않게 (재질이 장면에서 참조되지만 확실히)
            AssetDatabase.SaveAssets();
            Debug.Log("[PopGrid] scene built: " + ScenePath);
        }

        /// <summary>연출 스냅샷: 4×4 판에서 칸 하나를 누르고 시간대별로 찍음.</summary>
        [MenuItem("PopGrid/Shots")]
        public static void Shots()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var view = Object.FindFirstObjectByType<BoardView>();
            var ctl = Object.FindFirstObjectByType<GameController>();
            var cam = Camera.main;
            var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Shots"));
            Directory.CreateDirectory(outDir);
            int W = 540, H = 1170;
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt;
            cam.orthographic = true;

            // 에디터 캡처에서 재질 에셋에 마지막 프레임이 저장되지 않도록 복사한다.
            ctl.glassMaterial = new Material(ctl.glassMaterial);
            var bg = new GameObject("Background"); bg.AddComponent<MeshFilter>().sharedMesh = BoardView.SharedQuad;
            bg.AddComponent<MeshRenderer>().sharedMaterial = ctl.glassMaterial; bg.transform.position = new Vector3(0, 0, 10);

            void Setup(Board b, int[] T)
            {
                view.Bind(b, T);
                float aspect = (float)W / H;
                cam.orthographicSize = Mathf.Max((b.N + 1f) / aspect * .5f, b.N * .5f + 2.2f);
                view.transform.position = new Vector3(0, cam.orthographicSize * .08f, 0);
                float h = cam.orthographicSize * 2; bg.transform.localScale = new Vector3(h * aspect, h, 1);
                ctl.glassMaterial.SetFloat("_Aspect", aspect);
                ctl.glassMaterial.SetVector("_Tray", new Vector4(.5f, .54f, W*b.N / (b.N+1f) * 1.036f, H));
            }
            void Snap(string name, float t)
            {
                ctl.glassMaterial.SetFloat("_T", t);
                view.Evaluate(t); view.RenderLiquid(); cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }

            // 1) 값 0~3, 얼음, 벽이 모두 보이는 판 + 탭 연출 시간대
            var b1 = new Board(4, new[] { 0, 1, 2, 3, 1, 2, 3, 0, 2, 3, 0, 1, 3, 0, 1, 2 }, new[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, new[] { 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0 });
            Setup(b1, null);
            Snap("00_states", 1f);
            var ch = b1.Tap(5);
            view.Play(ch, 2f);
            foreach (var t in new[] { 0.00f, 0.05f, 0.10f, 0.18f, 0.26f, 0.34f, 0.42f, 0.52f, 0.62f, 0.75f, 1.20f })
                Snap($"01_tap_{(int)(t * 1000):D4}ms", 2f + t);
            // 2) 미리보기 (숫자는 런타임 HUD에서 표시)
            var b2 = new Board(4, new[] { 2, 3, 1, 0, 3, 3, 2, 1, 1, 2, 0, 0, 0, 1, 0, 3 }, null, null);
            Setup(b2, null); view.SetPreview(5); Snap("02_preview", 3f);
            view.SetPreview(-1);
            // 3) 구출: ★ 표시
            var b3 = new Board(4, new[] { 2, 3, 3, 1, 1, 2, 3, 0, 0, 2, 1, 2, 3, 0, 1, 1 }, null, null);
            Setup(b3, new[] { 1, 2, 6 }); Snap("03_rescue", 4f);
            // 4) 5×5 + 대전 땅 색
            var b4 = new Board(5); for (int i = 0; i < 25; i++) { b4.V[i] = (i * 7) % 4; b4.Own[i] = i % 3; }
            Setup(b4, null); Snap("04_5x5_owners", 5f);

            // 5) 물 쏘기 6종 · 클리어 3종 (검토용 프레임)
            var fx = Object.FindFirstObjectByType<FxView>();
            for (int k = 0; k < FxView.ShotNames.Length; k++)
            {
                var bs = new Board(4, new[] { 1, 2, 0, 1, 2, 3, 1, 0, 0, 2, 3, 1, 1, 0, 2, 0 }, null, null);
                Setup(bs, null);
                float t0 = 10f + k * 5f;
                var chs = bs.Tap(5);
                float lead = fx.PlayShot(5, t0, (ShotFx)k);
                view.Play(chs, t0 + lead);
                for (int f = 0; f <= 16; f++) { float t = t0 + f * 0.05f; fx.Evaluate(t); Snap($"fx_shot{k}_{f:D2}", t); }
                fx.StopAll();
            }
            // 분무기: 여러 칸을 차례로 (왼쪽 위 → 오른쪽 → 아래)
            {
                var bs = new Board(4, new[] { 1, 0, 1, 0, 0, 1, 0, 1, 1, 0, 0, 0, 0, 1, 0, 1 }, null, null);
                Setup(bs, null);
                int[] seq = { 0, 7, 13, 10 }; float t0 = 30f; int fno = 0;
                for (int q = 0; q < seq.Length; q++)
                {
                    float tq = t0 + q * 0.8f;
                    var chs = bs.Tap(seq[q]); float lead = fx.PlayShot(seq[q], tq, ShotFx.Spray); view.Play(chs, tq + lead);
                    for (int f = 0; f < 16; f++) { float t = tq + f * 0.05f; fx.Evaluate(t); Snap($"fx_spraywalk_{fno++:D3}", t); }
                }
                fx.StopAll();
            }
            for (int k = 0; k < 3; k++)
            {
                var bc = new Board(4); Setup(bc, null);
                float t0 = 40f + k * 5f; fx.PlayClear(t0, (ClearFx)k, 3);
                for (int f = 0; f <= 20; f++) { float t = t0 + f * 0.1f; fx.Evaluate(t); Snap($"fx_clear{k}_{f:D2}", t); }
                fx.StopAll();
            }

            cam.targetTexture = null; RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(ctl.glassMaterial);
            Debug.Log("[PopGrid] shots saved to " + outDir);
        }

        public static void CheckArt()
        {
            BuildScene();
            Shots();
        }

        /// <summary>iOS: Xcode 프로젝트를 ../Builds/iOS 로 내보냄 (자동 서명, 개인 팀). 그 뒤 xcodebuild로 기기에 설치.</summary>
        public static void BuildIOS()
        {
            PlayerSettings.productName = "물방울 연못";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.jungheelee.pondpop");
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            PlayerSettings.iOS.appleDeveloperTeamID = System.Environment.GetEnvironmentVariable("PG_TEAM") ?? "";
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.locationUsageDescription = "내 동네 랭킹에 참여하려면 지금 있는 지역을 확인해야 해요.";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.bundleVersion = "0.1.0"; PlayerSettings.iOS.buildNumber = "1";
            var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "iOS"));
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = outDir, target = BuildTarget.iOS, options = BuildOptions.None });
            Debug.Log($"[PopGrid] iOS build: {r.summary.result} {r.summary.totalTime}");
            if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Android: ../Builds/Android/pondpop.apk (64비트, 테스트용 디버그 서명)</summary>
        public static void BuildAndroid()
        {
            PlayerSettings.productName = "물방울 연못";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.jungheelee.pondpop");
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.bundleVersion = "0.1.0"; PlayerSettings.Android.bundleVersionCode = 1;
            EditorUserBuildSettings.buildAppBundle = false;
            var outFile = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Android", "pondpop.apk"));
            Directory.CreateDirectory(Path.GetDirectoryName(outFile));
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = outFile, target = BuildTarget.Android, options = BuildOptions.None });
            Debug.Log($"[PopGrid] Android build: {r.summary.result} {r.summary.totalSize / 1024 / 1024}MB {r.summary.totalTime}");
            if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        public static void BuildWebGL()
        {
            var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "WebGL"));
            var opts = new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = outDir, target = BuildTarget.WebGL, options = BuildOptions.None };
            var r = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[PopGrid] WebGL build: {r.summary.result} {r.summary.totalSize / 1024 / 1024}MB {r.summary.totalTime}");
            if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
