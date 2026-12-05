using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class StashAssetGenerator
{
    private const string RootDir = "Assets/Generated";
    private const string MatDir = RootDir + "/Materials";
    private const string MeshDir = RootDir + "/Meshes";
    private const string PrefabDir = RootDir + "/Prefabs";
    private const string SettingsDir = "Assets/Settings";
    private const string VolumeProfilePath = SettingsDir + "/StashGlobalVolumeProfile.asset";
    private const string AudioDir = "Assets/Audio";
    private const string NetworkPrefabsPath = "Assets/DefaultNetworkPrefabs.asset";
    private const float DropZoneEmissionIntensity = 2.4f;

    private static readonly string[] DropZoneMaterialNames =
    {
        "DropZone_Red",
        "DropZone_Blue",
        "DropZone_Green",
        "DropZone_Yellow"
    };

    private static readonly Color[] TeamColors =
    {
        new Color(0.90f, 0.22f, 0.21f), // 0: Merah
        new Color(0.12f, 0.53f, 0.90f), // 1: Biru
        new Color(0.26f, 0.63f, 0.28f), // 2: Hijau
        new Color(0.99f, 0.85f, 0.21f)  // 3: Kuning
    };

    private static readonly Vector3[] DropZonePositions =
    {
        new Vector3(-7.5f, 0f, -7.5f),
        new Vector3( 7.5f, 0f, -7.5f),
        new Vector3(-7.5f, 0f,  7.5f),
        new Vector3( 7.5f, 0f,  7.5f)
    };

    [MenuItem("Stash & Dash/Generate All Assets & Setup Scene")]
    public static void GenerateAll()
    {
        EnsureDirectories();

        Material floorMat = CreateLitMaterial("Mat_ArenaFloor", new Color(0.22f, 0.25f, 0.30f), 0.1f, 0.3f);
        Material centerPadMat = CreateLitMaterial("Mat_CenterZone", new Color(0.29f, 0.33f, 0.40f), 0.1f, 0.4f);
        Material wallMat = CreateLitMaterial("Mat_ArenaWall", new Color(0.14f, 0.16f, 0.20f), 0.2f, 0.4f);
        Material pillarMat = CreateLitMaterial("Mat_ArenaPillar", new Color(0.35f, 0.39f, 0.46f), 0.3f, 0.5f);
        Material regularItemMat = CreateLitMaterial("Mat_CollectibleRegular", new Color(0.15f, 0.82f, 0.88f), 0.25f, 0.65f, new Color(0.05f, 0.35f, 0.40f));
        Material regularAccentMat = CreateLitMaterial("Mat_CollectibleAccent", new Color(0.95f, 0.96f, 0.98f), 0.5f, 0.7f);
        Material goldenMat = CreateLitMaterial("Mat_GoldenItem", new Color(1.00f, 0.82f, 0.16f), 0.85f, 0.88f, new Color(0.75f, 0.52f, 0.04f));
        Material visorMat = CreateLitMaterial("Mat_PlayerVisor", new Color(0.10f, 0.12f, 0.16f), 0.3f, 0.85f);
        Material backpackMat = CreateLitMaterial("Mat_PlayerBackpack", new Color(0.28f, 0.30f, 0.35f), 0.2f, 0.4f);
        Material stunMat = CreateLitMaterial("Mat_StunStar", new Color(1.00f, 0.90f, 0.15f), 0.1f, 0.5f, new Color(0.8f, 0.65f, 0.05f));
        Material invulnMat = CreateLitMaterial("Mat_InvulnerableRing", new Color(0.45f, 0.92f, 1.00f), 0.2f, 0.8f, new Color(0.25f, 0.75f, 0.95f));

        Material[] teamMats = new Material[4];
        Material[] dropZoneMats = new Material[4];
        for (int i = 0; i < 4; i++)
        {
            teamMats[i] = CreateLitMaterial($"Mat_Team_{i}", TeamColors[i], 0.15f, 0.55f);
            Color hdrEmission = new Color(
                TeamColors[i].r * DropZoneEmissionIntensity,
                TeamColors[i].g * DropZoneEmissionIntensity,
                TeamColors[i].b * DropZoneEmissionIntensity,
                1f);
            dropZoneMats[i] = CreateLitMaterial(DropZoneMaterialNames[i], TeamColors[i], 0.15f, 0.55f, hdrEmission);
        }

        Mesh goldenMesh = CreateAndSaveGoldenMesh();

        GameObject collectiblePrefab = BuildCollectiblePrefab(regularItemMat, regularAccentMat);
        GameObject goldenPrefab = BuildGoldenItemPrefab(goldenMesh, goldenMat);
        GameObject dropZonePrefab = BuildDropZonePrefab(pillarMat);
        GameObject playerPrefab = BuildPlayerPrefab(teamMats[0], visorMat, backpackMat, regularItemMat, goldenMesh, goldenMat, stunMat, invulnMat);

        RegisterNetworkPrefabs(playerPrefab, collectiblePrefab, goldenPrefab, dropZonePrefab);
        SetupActiveScene(floorMat, centerPadMat, wallMat, pillarMat, dropZoneMats, playerPrefab, collectiblePrefab, goldenPrefab, dropZonePrefab);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[StashAssetGenerator] Seluruh aset low-poly, prefab, procedural Golden mesh, dan scene arena berhasil dibuat!");
    }

    [MenuItem("Stash & Dash/Generate Procedural Golden Mesh Only")]
    public static void GenerateGoldenMeshMenu()
    {
        EnsureDirectories();
        CreateAndSaveGoldenMesh();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void EnsureDirectories()
    {
        EnsureFolder("Assets", "Generated");
        EnsureFolder("Assets", "Settings");
        EnsureFolder(RootDir, "Materials");
        EnsureFolder(RootDir, "Meshes");
        EnsureFolder(RootDir, "Prefabs");
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string full = parent + "/" + folderName;
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, folderName);
    }

    private static Material CreateLitMaterial(string name, Color baseColor, float metallic, float smoothness, Color? emission = null)
    {
        string path = $"{MatDir}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>
    /// Membuat procedural low-poly mesh berbentuk bintang/permata mahkota 6-sisi dengan flat shading.
    /// </summary>
    private static Mesh CreateAndSaveGoldenMesh()
    {
        string path = $"{MeshDir}/GoldenItemMesh.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh { name = "GoldenItemMesh" };
        else mesh.Clear();

        const int points = 6;
        int ringCount = points * 2; // Alternating outer & inner vertices
        float outerRadius = 0.52f;
        float innerRadius = 0.24f;
        float topY = 0.55f;
        float midTopY = 0.14f;
        float midBotY = -0.14f;
        float botY = -0.50f;

        Vector3 topApex = new Vector3(0f, topY, 0f);
        Vector3 botApex = new Vector3(0f, botY, 0f);

        var ringTop = new Vector3[ringCount];
        var ringBot = new Vector3[ringCount];
        for (int i = 0; i < ringCount; i++)
        {
            float angle = (i * Mathf.PI * 2f) / ringCount;
            float r = (i % 2 == 0) ? outerRadius : innerRadius;
            float x = Mathf.Cos(angle) * r;
            float z = Mathf.Sin(angle) * r;
            ringTop[i] = new Vector3(x, midTopY, z);
            ringBot[i] = new Vector3(x, midBotY, z);
        }

        var verts = new List<Vector3>();
        var tris = new List<int>();

        void AddTri(Vector3 a, Vector3 b, Vector3 c)
        {
            int idx = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            tris.Add(idx);
            tris.Add(idx + 1);
            tris.Add(idx + 2);
        }

        for (int i = 0; i < ringCount; i++)
        {
            int next = (i + 1) % ringCount;

            // Top pyramid facets
            AddTri(topApex, ringTop[next], ringTop[i]);

            // Middle bevel quad split into 2 flat triangles
            AddTri(ringTop[i], ringTop[next], ringBot[next]);
            AddTri(ringTop[i], ringBot[next], ringBot[i]);

            // Bottom pyramid facets
            AddTri(botApex, ringBot[i], ringBot[next]);
        }

        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);

        return mesh;
    }

    private static GameObject BuildCollectiblePrefab(Material bodyMat, Material accentMat)
    {
        string path = $"{PrefabDir}/CollectibleItem.prefab";
        var root = new GameObject("CollectibleItem");
        root.AddComponent<NetworkObject>();
        root.AddComponent<CollectibleItem>();

        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.65f;

        // Kitbashing low-poly crate + inner crystal band
        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);

        var baseCube = CreatePrimitiveChild("BaseCrate", PrimitiveType.Cube, visual.transform,
            Vector3.zero, Quaternion.Euler(0f, 45f, 0f), new Vector3(0.55f, 0.55f, 0.55f), bodyMat, false);

        CreatePrimitiveChild("BandHorizontal", PrimitiveType.Cube, baseCube.transform,
            Vector3.zero, Quaternion.identity, new Vector3(1.08f, 0.25f, 1.08f), accentMat, false);

        CreatePrimitiveChild("TopDiamond", PrimitiveType.Cube, visual.transform,
            new Vector3(0f, 0.42f, 0f), Quaternion.Euler(45f, 45f, 0f), new Vector3(0.24f, 0.24f, 0.24f), accentMat, false);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildGoldenItemPrefab(Mesh goldenMesh, Material goldenMat)
    {
        string path = $"{PrefabDir}/GoldenItem.prefab";
        var root = new GameObject("GoldenItem");
        root.AddComponent<NetworkObject>();
        var item = root.AddComponent<CollectibleItem>();
        item.PickupRadius = 1.4f;

        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.8f;

        var visual = new GameObject("GoldenVisual");
        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = new Vector3(0f, 0.25f, 0f);

        var mf = visual.AddComponent<MeshFilter>();
        mf.sharedMesh = goldenMesh;
        var mr = visual.AddComponent<MeshRenderer>();
        mr.sharedMaterial = goldenMat;

        CreatePrimitiveChild("GoldenHalo", PrimitiveType.Cylinder, root.transform,
            new Vector3(0f, -0.45f, 0f), Quaternion.identity, new Vector3(1.25f, 0.03f, 1.25f), goldenMat, false);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildDropZonePrefab(Material bollardMat)
    {
        string path = $"{PrefabDir}/TeamDropZone.prefab";
        var root = new GameObject("TeamDropZone");
        root.AddComponent<NetworkObject>();
        var zone = root.AddComponent<TeamDropZone>();
        zone.radius = 2f;

        // Pad utama (radius 2 -> diameter 4)
        CreatePrimitiveChild("Pad", PrimitiveType.Cylinder, root.transform,
            new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(4.0f, 0.04f, 4.0f), bollardMat, false);

        // 4 pilar sudut low-poly penanda zona setor
        Vector3[] corners =
        {
            new Vector3(-1.45f, 0.25f, -1.45f),
            new Vector3( 1.45f, 0.25f, -1.45f),
            new Vector3(-1.45f, 0.25f,  1.45f),
            new Vector3( 1.45f, 0.25f,  1.45f)
        };
        for (int i = 0; i < corners.Length; i++)
        {
            CreatePrimitiveChild($"Bollard_{i}", PrimitiveType.Cube, root.transform,
                corners[i], Quaternion.Euler(0f, 45f, 0f), new Vector3(0.28f, 0.5f, 0.28f), bollardMat, false);
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildPlayerPrefab(
        Material defaultTeamMat,
        Material visorMat,
        Material backpackMat,
        Material regularItemMat,
        Mesh goldenMesh,
        Material goldenMat,
        Material stunMat,
        Material invulnMat)
    {
        string path = $"{PrefabDir}/StashPlayer.prefab";
        var root = new GameObject("StashPlayer");
        root.AddComponent<NetworkObject>();

        var cc = root.AddComponent<CharacterController>();
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.height = 1.8f;
        cc.radius = 0.45f;

        root.AddComponent<StashPlayerController>();
        root.AddComponent<PlayerVisualHandler>();

        var visualRoot = new GameObject("VisualRoot");
        visualRoot.transform.SetParent(root.transform, false);

        // Kitbashing tubuh karakter low-poly
        CreatePrimitiveChild("Body", PrimitiveType.Capsule, visualRoot.transform,
            new Vector3(0f, 0.72f, 0f), Quaternion.identity, new Vector3(0.75f, 0.58f, 0.75f), defaultTeamMat, false);

        var head = CreatePrimitiveChild("Head", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(0f, 1.45f, 0f), Quaternion.identity, new Vector3(0.56f, 0.52f, 0.56f), defaultTeamMat, false);

        CreatePrimitiveChild("Visor", PrimitiveType.Cube, head.transform,
            new Vector3(0f, 0.06f, 0.42f), Quaternion.identity, new Vector3(0.78f, 0.30f, 0.30f), visorMat, false);

        CreatePrimitiveChild("Backpack", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(0f, 0.85f, -0.42f), Quaternion.identity, new Vector3(0.46f, 0.56f, 0.28f), backpackMat, false);

        // Tumpukan item yang dibawa (0..3) + Golden Item visual
        var stackRoot = new GameObject("CarriedStackRoot");
        stackRoot.transform.SetParent(visualRoot.transform, false);
        stackRoot.transform.localPosition = new Vector3(0f, 1.88f, -0.15f);

        for (int i = 0; i < 3; i++)
        {
            var slotObj = CreatePrimitiveChild($"CarriedSlot_{i}", PrimitiveType.Cube, stackRoot.transform,
                new Vector3(0f, i * 0.34f, 0f), Quaternion.Euler(0f, 20f * i, 0f),
                new Vector3(0.32f, 0.28f, 0.32f), regularItemMat, false);
            slotObj.SetActive(false);
        }

        var goldenCarried = new GameObject("GoldenCarriedVisual");
        goldenCarried.transform.SetParent(stackRoot.transform, false);
        goldenCarried.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        goldenCarried.transform.localScale = Vector3.one * 0.65f;
        goldenCarried.AddComponent<MeshFilter>().sharedMesh = goldenMesh;
        goldenCarried.AddComponent<MeshRenderer>().sharedMaterial = goldenMat;
        goldenCarried.SetActive(false);

        // Indikator Stun (3 bintang berputar di atas kepala)
        var stunRoot = new GameObject("StunIndicator");
        stunRoot.transform.SetParent(visualRoot.transform, false);
        stunRoot.transform.localPosition = new Vector3(0f, 2.15f, 0f);
        for (int i = 0; i < 3; i++)
        {
            float rad = i * Mathf.PI * 2f / 3f;
            CreatePrimitiveChild($"StunStar_{i}", PrimitiveType.Cube, stunRoot.transform,
                new Vector3(Mathf.Cos(rad) * 0.42f, 0f, Mathf.Sin(rad) * 0.42f),
                Quaternion.Euler(45f, 45f, 0f), new Vector3(0.16f, 0.16f, 0.16f), stunMat, false);
        }
        stunRoot.SetActive(false);

        // Cincin Kebal (Invulnerable)
        var invulnRing = CreatePrimitiveChild("InvulnerableRing", PrimitiveType.Cylinder, visualRoot.transform,
            new Vector3(0f, 0.08f, 0f), Quaternion.identity, new Vector3(1.35f, 0.03f, 1.35f), invulnMat, false);
        invulnRing.SetActive(false);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void RegisterNetworkPrefabs(params GameObject[] prefabs)
    {
        var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
        if (list == null) return;

        bool changed = false;
        foreach (var prefab in prefabs)
        {
            if (prefab == null) continue;
            bool exists = false;
            foreach (var entry in list.PrefabList)
            {
                if (entry.Prefab == prefab) { exists = true; break; }
            }
            if (!exists)
            {
                list.Add(new NetworkPrefab { Prefab = prefab });
                changed = true;
            }
        }

        if (changed) EditorUtility.SetDirty(list);
    }

    private static void SetupActiveScene(
        Material floorMat,
        Material centerPadMat,
        Material wallMat,
        Material pillarMat,
        Material[] dropZoneMats,
        GameObject playerPrefab,
        GameObject collectiblePrefab,
        GameObject goldenPrefab,
        GameObject dropZonePrefab)
    {
        // Kamera Top-Down Statis menyorot arena 20m x 20m
        Camera cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
        }
        cam.transform.position = new Vector3(0f, 22f, -10.5f);
        cam.transform.rotation = Quaternion.Euler(64f, 0f, 0f);
        cam.fieldOfView = 50f;
        cam.backgroundColor = new Color(0.11f, 0.13f, 0.17f);
        cam.clearFlags = CameraClearFlags.SolidColor;

        var urpCamData = cam.GetComponent<UniversalAdditionalCameraData>();
        if (urpCamData == null) urpCamData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        urpCamData.renderPostProcessing = true;
        EditorUtility.SetDirty(urpCamData);

        SetupGlobalVolumeBloom();

        // Pencahayaan
        if (Object.FindFirstObjectByType<Light>() == null)
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.color = new Color(1.0f, 0.96f, 0.90f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        // Hapus Arena lama jika re-generate
        var oldArena = GameObject.Find("StashArena");
        if (oldArena != null) Object.DestroyImmediate(oldArena);

        var arena = new GameObject("StashArena");

        // Lantai 20m x 20m
        CreatePrimitiveChild("Floor", PrimitiveType.Cube, arena.transform,
            new Vector3(0f, -0.25f, 0f), Quaternion.identity, new Vector3(20f, 0.5f, 20f), floorMat, true);

        // Zona tengah tempat spawn item (9m x 9m sesuai spawnArea = 4.5f)
        CreatePrimitiveChild("CenterSpawnPad", PrimitiveType.Cube, arena.transform,
            new Vector3(0f, 0.015f, 0f), Quaternion.identity, new Vector3(9f, 0.03f, 9f), centerPadMat, false);

        // 4 Dinding pembatas arena 20m x 20m
        CreatePrimitiveChild("Wall_North", PrimitiveType.Cube, arena.transform,
            new Vector3(0f, 0.6f, 10.25f), Quaternion.identity, new Vector3(21f, 1.2f, 0.5f), wallMat, true);
        CreatePrimitiveChild("Wall_South", PrimitiveType.Cube, arena.transform,
            new Vector3(0f, 0.6f, -10.25f), Quaternion.identity, new Vector3(21f, 1.2f, 0.5f), wallMat, true);
        CreatePrimitiveChild("Wall_East", PrimitiveType.Cube, arena.transform,
            new Vector3(10.25f, 0.6f, 0f), Quaternion.identity, new Vector3(0.5f, 1.2f, 20f), wallMat, true);
        CreatePrimitiveChild("Wall_West", PrimitiveType.Cube, arena.transform,
            new Vector3(-10.25f, 0.6f, 0f), Quaternion.identity, new Vector3(0.5f, 1.2f, 20f), wallMat, true);

        // 4 Pilar sudut dekoratif
        Vector3[] cornerPillars =
        {
            new Vector3(-10.25f, 0.9f, -10.25f),
            new Vector3( 10.25f, 0.9f, -10.25f),
            new Vector3(-10.25f, 0.9f,  10.25f),
            new Vector3( 10.25f, 0.9f,  10.25f)
        };
        for (int i = 0; i < 4; i++)
        {
            CreatePrimitiveChild($"CornerPillar_{i}", PrimitiveType.Cube, arena.transform,
                cornerPillars[i], Quaternion.identity, new Vector3(1.0f, 1.8f, 1.0f), pillarMat, true);
        }

        // 4 TeamDropZone di 4 sudut arena
        for (int i = 0; i < 4; i++)
        {
            var zoneGo = (GameObject)PrefabUtility.InstantiatePrefab(dropZonePrefab, arena.transform);
            zoneGo.name = $"TeamDropZone_{i}";
            zoneGo.transform.position = DropZonePositions[i];
            var pad = zoneGo.transform.Find("Pad");
            if (pad != null)
            {
                var mr = pad.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = dropZoneMats[i];
            }
        }

        // NetworkManager & Lab Components
        var nm = Object.FindFirstObjectByType<NetworkManager>();
        if (nm == null)
        {
            var nmGo = new GameObject("NetworkManager");
            nm = nmGo.AddComponent<NetworkManager>();
        }
        if (nm.GetComponent<UnityTransport>() == null)
            nm.gameObject.AddComponent<UnityTransport>();
        if (nm.GetComponent<ConnectionRulesLab>() == null)
            nm.gameObject.AddComponent<ConnectionRulesLab>();
        if (nm.GetComponent<OnlineSessionLab>() == null)
            nm.gameObject.AddComponent<OnlineSessionLab>();

        nm.NetworkConfig.PlayerPrefab = playerPrefab;
        nm.NetworkConfig.ConnectionApproval = true;
        var defaultPrefabs = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
        if (defaultPrefabs != null && !nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(defaultPrefabs))
        {
            var so = new SerializedObject(nm);
            var listsProp = so.FindProperty("NetworkConfig.Prefabs.NetworkPrefabsLists");
            if (listsProp != null)
            {
                int idx = listsProp.arraySize;
                listsProp.InsertArrayElementAtIndex(idx);
                listsProp.GetArrayElementAtIndex(idx).objectReferenceValue = defaultPrefabs;
                so.ApplyModifiedProperties();
            }
        }
        EditorUtility.SetDirty(nm);

        // StashGameManager
        var gm = Object.FindFirstObjectByType<StashGameManager>();
        if (gm == null)
        {
            var gmGo = new GameObject("StashGameManager");
            gmGo.AddComponent<NetworkObject>();
            gm = gmGo.AddComponent<StashGameManager>();
        }
        gm.collectiblePrefab = collectiblePrefab;
        gm.goldenItemPrefab = goldenPrefab;
        EditorUtility.SetDirty(gm);

        // StashAudioManager + child BGMSource
        var audioManager = Object.FindFirstObjectByType<StashAudioManager>();
        if (audioManager == null)
        {
            var audioGo = new GameObject("StashAudioManager");
            audioManager = audioGo.AddComponent<StashAudioManager>();
        }

        SetupAudioManagerBgm(audioManager);

        // StashUIManager
        if (Object.FindFirstObjectByType<StashUIManager>() == null)
        {
            var uiGo = new GameObject("StashUIManager");
            uiGo.AddComponent<StashUIManager>();
        }

        // EventSystem
        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    private static void SetupGlobalVolumeBloom()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);
        }

        if (!profile.TryGet<Bloom>(out var bloom))
        {
            bloom = profile.Add<Bloom>(true);
            bloom.name = "Bloom";
            if (AssetDatabase.Contains(profile) && !AssetDatabase.Contains(bloom))
                AssetDatabase.AddObjectToAsset(bloom, profile);
        }

        bloom.active = true;
        bloom.threshold.Override(0.9f);
        bloom.intensity.Override(0.4f);
        bloom.scatter.Override(0.65f);
        EditorUtility.SetDirty(bloom);
        EditorUtility.SetDirty(profile);

        Volume volume = Object.FindFirstObjectByType<Volume>();
        if (volume == null)
        {
            var volGo = new GameObject("GlobalVolume");
            volume = volGo.AddComponent<Volume>();
        }
        else
        {
            volume.gameObject.name = "GlobalVolume";
        }

        volume.isGlobal = true;
        volume.sharedProfile = profile;
        EditorUtility.SetDirty(volume);
    }

    private static void SetupAudioManagerBgm(StashAudioManager audioManager)
    {
        if (audioManager == null) return;

        // Bersihkan GameObject BGMManager terpisah jika ada dari versi sebelumnya
        var legacyBgm = GameObject.Find("BGMManager");
        if (legacyBgm != null)
            Object.DestroyImmediate(legacyBgm);

        AudioClip bgmClip = FindFirstBgmClip();
        if (bgmClip == null)
            Debug.LogWarning($"[StashAssetGenerator] Tidak ditemukan file audio (.ogg/.wav) di {AudioDir}");

        Transform bgmChild = audioManager.transform.Find("BGMSource");
        GameObject bgmGo = bgmChild != null ? bgmChild.gameObject : new GameObject("BGMSource");
        if (bgmChild == null)
            bgmGo.transform.SetParent(audioManager.transform, false);

        AudioSource bgmSource = bgmGo.GetComponent<AudioSource>();
        if (bgmSource == null)
            bgmSource = bgmGo.AddComponent<AudioSource>();

        bgmSource.clip = bgmClip;
        bgmSource.playOnAwake = true;
        bgmSource.loop = true;
        bgmSource.spatialBlend = 0f;
        bgmSource.volume = audioManager.bgmVolume;
        EditorUtility.SetDirty(bgmSource);

        var so = new SerializedObject(audioManager);
        var bgmProp = so.FindProperty("bgmSource");
        if (bgmProp != null)
        {
            bgmProp.objectReferenceValue = bgmSource;
            so.ApplyModifiedProperties();
        }
        EditorUtility.SetDirty(audioManager);
    }

    private static AudioClip FindFirstBgmClip()
    {
        if (!AssetDatabase.IsValidFolder(AudioDir)) return null;

        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(".ogg", System.StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith(".wav", System.StringComparison.OrdinalIgnoreCase))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null) return clip;
            }
        }
        return null;
    }

    private static GameObject CreatePrimitiveChild(
        string name,
        PrimitiveType type,
        Transform parent,
        Vector3 localPos,
        Quaternion localRot,
        Vector3 localScale,
        Material mat,
        bool keepCollider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;

        if (!keepCollider)
        {
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
        }

        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;

        return go;
    }
}
