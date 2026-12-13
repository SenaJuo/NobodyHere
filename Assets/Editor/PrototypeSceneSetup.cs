using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using NobodyHere.Prototype;

namespace NobodyHere.Editor
{
    /// <summary>
    /// 1페이즈 파츠 쟁탈 아레나 + 2페이즈 웨어하우스(창고) 총싸움 맵이 포함된 프로토타입 씬을 생성한다.
    /// </summary>
    public static class PrototypeSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/PrototypeArena.unity";

        [MenuItem("NobodyHere/Setup Prototype Arena")]
        public static void CreateAndOpenArenaScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. 조명
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            // 2. 메인 카메라
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 200f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 8f, -14f);
            camGo.transform.LookAt(Vector3.zero);

            // 3. 1페이즈 아레나 구성
            var scavengeArena = new GameObject("ScavengeArena");
            BuildScavengeArena(scavengeArena.transform);

            // 4. 2페이즈 웨어하우스(서든어택 스타일 창고) 맵 구성 (시작 시 비활성화)
            var warehouseArena = new GameObject("WarehouseArena");
            Transform[] warehouseSpawns = BuildWarehouseArena(warehouseArena.transform);
            warehouseArena.SetActive(false);

            // 5. 게임 시스템 오브젝트 연결
            var systemsRoot = new GameObject("GameSystems");
            var gm = systemsRoot.AddComponent<GameManager>();
            gm.scavengeArenaRoot = scavengeArena;
            gm.warehouseArenaRoot = warehouseArena;
            gm.warehouseSpawnPoints = warehouseSpawns;

            systemsRoot.AddComponent<SafeZone>();
            systemsRoot.AddComponent<JuiceManager>();
            systemsRoot.AddComponent<GameHUD>();

            // 6. 머티리얼/씬 저장 및 Build Settings 등록
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);

            Debug.Log($"[PrototypeSceneSetup] 1페이즈 아레나 + 2페이즈 웨어하우스 씬 생성 완료: {ScenePath}");
        }

        private enum SurfacePattern { Plain, Concrete, CorrugatedMetal, WoodCrate, WallPanel }

        private static Material GetOrCreateMaterialAsset(string matName, Color color,
            SurfacePattern pattern = SurfacePattern.Plain, float metallic = 0f, float smoothness = 0.25f, Vector2? tiling = null)
        {
            const string folder = "Assets/Materials/Prototype";
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            {
                AssetDatabase.CreateFolder("Assets", "Materials");
            }
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder("Assets/Materials", "Prototype");
            }

            Texture2D tex = pattern != SurfacePattern.Plain
                ? GetOrCreatePatternTexture(folder, $"{matName}_Tex", color, pattern)
                : null;

            string path = $"{folder}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = VisualFactory.CreateColorMaterial(tex != null ? Color.white : color);
                AssetDatabase.CreateAsset(mat, path);
            }

            Color tint = tex != null ? Color.white : color;
            mat.color = tint;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (tex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (tex != null) mat.mainTexture = tex;
            if (tiling.HasValue)
            {
                mat.mainTextureScale = tiling.Value;
                if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling.Value);
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D GetOrCreatePatternTexture(string folder, string texName, Color baseColor, SurfacePattern pattern)
        {
            string assetPath = $"{folder}/{texName}.png";
            int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            var rng = new System.Random(texName.GetHashCode());

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float noise = (float)(rng.NextDouble() * 0.08 - 0.04);
                    float shade = 1f + noise;

                    if (pattern == SurfacePattern.Concrete)
                    {
                        bool seam = (x % 64 < 2) || (y % 64 < 2);
                        float blotch = Mathf.PerlinNoise(x * 0.045f, y * 0.045f) * 0.16f - 0.08f;
                        shade = (seam ? 0.78f : 1f) + blotch + noise;
                    }
                    else if (pattern == SurfacePattern.CorrugatedMetal)
                    {
                        // 컨테이너 세로 철판 골 + 미세 녹/스크래치
                        float rib = Mathf.Sin((x / (float)size) * Mathf.PI * 24f) * 0.18f;
                        bool frameBorder = y < 10 || y > size - 10 || x < 8 || x > size - 8;
                        shade = (frameBorder ? 0.76f : 1f + rib) + noise * 0.8f;
                    }
                    else if (pattern == SurfacePattern.WoodCrate)
                    {
                        // 군용/창고 나무 상자 테두리 + 대각선 보강판 + 나뭇결
                        bool border = x < 22 || x > size - 22 || y < 22 || y > size - 22;
                        bool diag = Mathf.Abs(x - y) < 12;
                        bool plankSeam = (y % 32) < 2;
                        float grain = Mathf.PerlinNoise(x * 0.02f, y * 0.18f) * 0.12f - 0.06f;
                        shade = (border || diag ? 0.84f : (plankSeam ? 0.72f : 1f)) + grain + noise * 0.5f;
                    }
                    else if (pattern == SurfacePattern.WallPanel)
                    {
                        bool seam = (x % 64 < 2) || (y % 128 < 3);
                        float dirt = (1f - y / (float)size) * -0.14f;
                        shade = (seam ? 0.82f : 1f) + dirt + noise;
                    }

                    Color c = new Color(
                        Mathf.Clamp01(baseColor.r * shade),
                        Mathf.Clamp01(baseColor.g * shade),
                        Mathf.Clamp01(baseColor.b * shade),
                        1f);
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            string fullPath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), assetPath);
            System.IO.File.WriteAllBytes(fullPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static void BuildScavengeArena(Transform parent)
        {
            Material floorMat = GetOrCreateMaterialAsset("ArenaFloor", new Color(0.45f, 0.52f, 0.36f));
            Material centerMat = GetOrCreateMaterialAsset("CenterPad", new Color(0.62f, 0.58f, 0.44f));
            Material wallMat = GetOrCreateMaterialAsset("ArenaWall", new Color(0.28f, 0.31f, 0.36f));
            Material containerRed = GetOrCreateMaterialAsset("ContainerRed", new Color(0.72f, 0.28f, 0.24f));
            Material containerBlue = GetOrCreateMaterialAsset("ContainerBlue", new Color(0.24f, 0.42f, 0.68f));
            Material crateMat = GetOrCreateMaterialAsset("Crate", new Color(0.62f, 0.48f, 0.3f));

            // 바닥 (60x60으로 템포를 좀 더 컴팩트하게)
            CreateBox("ArenaFloor", parent, new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f), floorMat);

            // 중앙 시작 존 마커
            var centerPad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            centerPad.name = "CenterSpawnPad";
            centerPad.transform.SetParent(parent, false);
            centerPad.transform.position = new Vector3(0f, 0.01f, 0f);
            centerPad.transform.localScale = new Vector3(11f, 0.03f, 11f);
            Object.DestroyImmediate(centerPad.GetComponent<Collider>());
            centerPad.GetComponent<Renderer>().sharedMaterial = centerMat;

            // 외벽 4면
            CreateBox("Wall_North", parent, new Vector3(0f, 3f, 30f), new Vector3(62f, 6f, 2f), wallMat);
            CreateBox("Wall_South", parent, new Vector3(0f, 3f, -30f), new Vector3(62f, 6f, 2f), wallMat);
            CreateBox("Wall_East", parent, new Vector3(30f, 3f, 0f), new Vector3(2f, 6f, 62f), wallMat);
            CreateBox("Wall_West", parent, new Vector3(-30f, 3f, 0f), new Vector3(2f, 6f, 62f), wallMat);

            // 4방향 엄폐물
            CreateBox("Container_NE", parent, new Vector3(13f, 1.5f, 13f), new Vector3(5.5f, 3f, 2.4f), containerRed, 35f);
            CreateBox("Container_NW", parent, new Vector3(-13f, 1.5f, 13f), new Vector3(5.5f, 3f, 2.4f), containerBlue, -35f);
            CreateBox("Container_SE", parent, new Vector3(13f, 1.5f, -13f), new Vector3(5.5f, 3f, 2.4f), containerBlue, -35f);
            CreateBox("Container_SW", parent, new Vector3(-13f, 1.5f, -13f), new Vector3(5.5f, 3f, 2.4f), containerRed, 35f);

            CreateBox("Cover_N", parent, new Vector3(0f, 1.0f, 16f), new Vector3(4.5f, 2f, 1.5f), crateMat);
            CreateBox("Cover_S", parent, new Vector3(0f, 1.0f, -16f), new Vector3(4.5f, 2f, 1.5f), crateMat);
            CreateBox("Cover_E", parent, new Vector3(16f, 1.0f, 0f), new Vector3(1.5f, 2f, 4.5f), crateMat);
            CreateBox("Cover_W", parent, new Vector3(-16f, 1.0f, 0f), new Vector3(1.5f, 2f, 4.5f), crateMat);
        }

        /// <summary>
        /// 서든어택 웨어하우스(Warehouse) 느낌의 직사각형 실내 창고 총싸움 맵 구성.
        /// 중앙 대형 컨테이너, 좌우 사이드 통로, 나무 상자 엄폐물, 양쪽 베이스 2층 발판 포함.
        /// </summary>
        private static Transform[] BuildWarehouseArena(Transform parent)
        {
            Material concreteFloor = GetOrCreateMaterialAsset("WH_ConcreteFloor", new Color(0.40f, 0.41f, 0.43f), SurfacePattern.Concrete, 0.05f, 0.22f, new Vector2(10f, 15f));
            Material laneStripe = GetOrCreateMaterialAsset("WH_LaneStripe", new Color(0.82f, 0.66f, 0.16f), SurfacePattern.Plain, 0f, 0.2f);
            Material whWall = GetOrCreateMaterialAsset("WH_Wall", new Color(0.50f, 0.48f, 0.44f), SurfacePattern.WallPanel, 0.05f, 0.18f, new Vector2(8f, 2f));
            Material steelBeam = GetOrCreateMaterialAsset("WH_SteelBeam", new Color(0.20f, 0.22f, 0.26f), SurfacePattern.Plain, 0.72f, 0.45f);
            Material containerRed = GetOrCreateMaterialAsset("ContainerRed", new Color(0.68f, 0.23f, 0.20f), SurfacePattern.CorrugatedMetal, 0.52f, 0.38f, new Vector2(2f, 1f));
            Material containerBlue = GetOrCreateMaterialAsset("ContainerBlue", new Color(0.20f, 0.38f, 0.64f), SurfacePattern.CorrugatedMetal, 0.52f, 0.38f, new Vector2(2f, 1f));
            Material containerGreen = GetOrCreateMaterialAsset("WH_ContainerGreen", new Color(0.22f, 0.46f, 0.31f), SurfacePattern.CorrugatedMetal, 0.52f, 0.38f, new Vector2(2f, 1f));
            Material crateMat = GetOrCreateMaterialAsset("Crate", new Color(0.60f, 0.45f, 0.27f), SurfacePattern.WoodCrate, 0f, 0.18f);
            Material catwalkMat = GetOrCreateMaterialAsset("WH_Catwalk", new Color(0.30f, 0.33f, 0.38f), SurfacePattern.Concrete, 0.45f, 0.35f, new Vector2(6f, 1f));

            // 실내 창고 천장 포인트 라이트 4개 (웨어하우스 분위기 연출)
            Vector3[] lightPositions =
            {
                new Vector3(-8f, 9.2f, -12f),
                new Vector3(8f, 9.2f, -12f),
                new Vector3(-8f, 9.2f, 12f),
                new Vector3(8f, 9.2f, 12f)
            };
            for (int i = 0; i < lightPositions.Length; i++)
            {
                var ptGo = new GameObject($"WH_CeilingLight_{i + 1}");
                ptGo.transform.SetParent(parent, false);
                ptGo.transform.position = lightPositions[i];
                var pt = ptGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.range = 28f;
                pt.intensity = 18f;
                pt.color = new Color(1f, 0.92f, 0.78f);
            }

            // 1. 창고 콘크리트 바닥 (가로 36m x 세로 54m)
            CreateBox("WH_Floor", parent, new Vector3(0f, -0.5f, 0f), new Vector3(36f, 1f, 54f), concreteFloor);

            // 중앙 안전선 느낌의 바닥 노란 라인
            CreateBox("WH_CenterLine", parent, new Vector3(0f, 0.01f, 0f), new Vector3(34f, 0.02f, 0.35f), laneStripe);

            // 2. 창고 외벽 (높이 11m)
            CreateBox("WH_Wall_North", parent, new Vector3(0f, 5.5f, 27.5f), new Vector3(38f, 11f, 1f), whWall);
            CreateBox("WH_Wall_South", parent, new Vector3(0f, 5.5f, -27.5f), new Vector3(38f, 11f, 1f), whWall);
            CreateBox("WH_Wall_East", parent, new Vector3(18.5f, 5.5f, 0f), new Vector3(1f, 11f, 56f), whWall);
            CreateBox("WH_Wall_West", parent, new Vector3(-18.5f, 5.5f, 0f), new Vector3(1f, 11f, 56f), whWall);

            // 3. 실내 창고 느낌의 천장 철골 빔 (시야 방해 없이 공간감 연출)
            for (int z = -20; z <= 20; z += 10)
            {
                CreateBox($"WH_RoofBeam_{z}", parent, new Vector3(0f, 10.6f, z), new Vector3(36f, 0.6f, 0.6f), steelBeam);
            }
            CreateBox("WH_LongBeam_L", parent, new Vector3(-9f, 10.9f, 0f), new Vector3(0.5f, 0.5f, 54f), steelBeam);
            CreateBox("WH_LongBeam_R", parent, new Vector3(9f, 10.9f, 0f), new Vector3(0.5f, 0.5f, 54f), steelBeam);

            // 4. 웨어하우스 시그니처: 중앙 대형 컨테이너 2개 (좌/우 엇갈림 배치 + 사잇길 교전)
            CreateBox("WH_MidContainer_Red", parent, new Vector3(-4.2f, 1.6f, 2.2f), new Vector3(3.4f, 3.2f, 9.5f), containerRed);
            CreateBox("WH_MidContainer_Blue", parent, new Vector3(4.2f, 1.6f, -2.2f), new Vector3(3.4f, 3.2f, 9.5f), containerBlue);

            // 중앙 컨테이너 위로 올라가는 계단형 상자
            CreateBox("WH_MidStep_Red1", parent, new Vector3(-4.2f, 0.6f, 8.0f), new Vector3(2.2f, 1.2f, 2.0f), crateMat);
            CreateBox("WH_MidStep_Red2", parent, new Vector3(-4.2f, 1.2f, 7.2f), new Vector3(1.8f, 2.4f, 1.2f), crateMat);
            CreateBox("WH_MidStep_Blue1", parent, new Vector3(4.2f, 0.6f, -8.0f), new Vector3(2.2f, 1.2f, 2.0f), crateMat);
            CreateBox("WH_MidStep_Blue2", parent, new Vector3(4.2f, 1.2f, -7.2f), new Vector3(1.8f, 2.4f, 1.2f), crateMat);

            // 5. 좌/우 사이드 통로 (웨어하우스 특유의 우회 통로 & 컨뒤 엄폐물)
            CreateBox("WH_SideContainer_W", parent, new Vector3(-13.2f, 1.6f, -5.5f), new Vector3(3.2f, 3.2f, 8.0f), containerGreen);
            CreateBox("WH_SideContainer_E", parent, new Vector3(13.2f, 1.6f, 5.5f), new Vector3(3.2f, 3.2f, 8.0f), containerGreen);

            // 사이드 통로 엄폐 상자들
            CreateBox("WH_SideCrate_NW", parent, new Vector3(-13.0f, 0.9f, 8.5f), new Vector3(2.4f, 1.8f, 2.4f), crateMat);
            CreateBox("WH_SideCrate_SE", parent, new Vector3(13.0f, 0.9f, -8.5f), new Vector3(2.4f, 1.8f, 2.4f), crateMat);
            CreateBox("WH_SideCrate_W2", parent, new Vector3(-9.5f, 0.8f, 14.0f), new Vector3(2.0f, 1.6f, 2.0f), crateMat);
            CreateBox("WH_SideCrate_E2", parent, new Vector3(9.5f, 0.8f, -14.0f), new Vector3(2.0f, 1.6f, 2.0f), crateMat);

            // 6. 북쪽 / 남쪽 베이스 앞 방어용 컨테이너 & 엄폐 상자
            CreateBox("WH_NorthGuard_Container", parent, new Vector3(2.0f, 1.6f, 15.5f), new Vector3(8.5f, 3.2f, 3.0f), containerBlue);
            CreateBox("WH_SouthGuard_Container", parent, new Vector3(-2.0f, 1.6f, -15.5f), new Vector3(8.5f, 3.2f, 3.0f), containerRed);

            CreateBox("WH_NorthCrate_L", parent, new Vector3(-6.0f, 0.95f, 17.0f), new Vector3(2.2f, 1.9f, 2.2f), crateMat);
            CreateBox("WH_SouthCrate_R", parent, new Vector3(6.0f, 0.95f, -17.0f), new Vector3(2.2f, 1.9f, 2.2f), crateMat);

            // 7. 남/북 끝 2층 캣워크(발판) + 경사로
            BuildCatwalk(parent, "North", 23.2f, -1f, catwalkMat, steelBeam);
            BuildCatwalk(parent, "South", -23.2f, 1f, catwalkMat, steelBeam);

            // 8. 웨어하우스 10개 분산 스폰 포인트
            Vector3[] spawnCoords =
            {
                new Vector3(-11f, 0.6f, -19.2f),
                new Vector3(0f, 0.6f, -19.2f),
                new Vector3(11f, 0.6f, -19.2f),
                new Vector3(-11f, 0.6f, 19.2f),
                new Vector3(0f, 0.6f, 19.2f),
                new Vector3(11f, 0.6f, 19.2f),
                new Vector3(-15.8f, 0.6f, 0f),
                new Vector3(15.8f, 0.6f, 0f),
                new Vector3(-9.5f, 0.6f, -11.5f),
                new Vector3(9.5f, 0.6f, 11.5f)
            };

            var spawnsRoot = new GameObject("WarehouseSpawnPoints").transform;
            spawnsRoot.SetParent(parent, false);

            var spawnTransforms = new Transform[spawnCoords.Length];
            for (int i = 0; i < spawnCoords.Length; i++)
            {
                var sp = new GameObject($"WarehouseSpawn_{i + 1}");
                sp.transform.SetParent(spawnsRoot, false);
                sp.transform.position = spawnCoords[i];
                spawnTransforms[i] = sp.transform;
            }

            return spawnTransforms;
        }

        private static void BuildCatwalk(Transform parent, string sideName, float zPos, float towardCenterSign, Material deckMat, Material railMat)
        {
            // 2층 발판 (높이 3.2m)
            CreateBox($"WH_Catwalk_{sideName}", parent, new Vector3(0f, 3.2f, zPos), new Vector3(24f, 0.35f, 4.2f), deckMat);
            // 허리 높이 엄폐 난간
            CreateBox($"WH_CatwalkRail_{sideName}", parent, new Vector3(0f, 4.05f, zPos + towardCenterSign * 1.95f), new Vector3(24f, 1.1f, 0.25f), railMat);
            // 좌/우 올라가는 경사로
            var rampL = CreateBox($"WH_Ramp_{sideName}_L", parent, new Vector3(-14.2f, 1.6f, zPos), new Vector3(5.6f, 0.3f, 3.4f), deckMat);
            rampL.transform.rotation = Quaternion.Euler(0f, 0f, 34f);

            var rampR = CreateBox($"WH_Ramp_{sideName}_R", parent, new Vector3(14.2f, 1.6f, zPos), new Vector3(5.6f, 0.3f, 3.4f), deckMat);
            rampR.transform.rotation = Quaternion.Euler(0f, 0f, -34f);
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, float yRot = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.transform.rotation = Quaternion.Euler(0f, yRot, 0f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    scenes[i].enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }

            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
