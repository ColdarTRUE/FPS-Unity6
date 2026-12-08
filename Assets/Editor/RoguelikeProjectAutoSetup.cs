using System.Collections.Generic;
using System.IO;
using StarterAssets;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Automatyczny konfigurator projektu Roguelike FPS w Unity 6.
/// Przy pierwszym przełączeniu do edytora (lub z menu Tools -> Roguelike FPS)
/// importuje zasoby TMP, tworzy materiały URP, 4 prefaby Zombie, buduje arenę,
/// wypieka NavMesh, osadza prefab First Person z modelem broni, tworzy pełny Canvas UI
/// i podpina wszystkie referencje w Inspektorze.
/// </summary>
[InitializeOnLoad]
public static class RoguelikeProjectAutoSetup
{
    private const string StarterPrefabPath = "Assets/Starter Assets/Runtime/FirstPersonController/Prefabs/NestedParent_Unpack.prefab";
    private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
    private const string TmpPackagePath = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

    private const string MaterialsFolder = "Assets/Materials";
    private const string PrefabsFolder = "Assets/Prefabs/Zombies";
    private const string NavMeshAssetPath = "Assets/Settings/ArenaNavMeshData.asset";

    private static bool _isImportingTmp;

    static RoguelikeProjectAutoSetup()
    {
        EditorApplication.delayCall += TryAutoBuildOnce;
    }

    private static void TryAutoBuildOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid() || !activeScene.isLoaded)
            return;

        // Jeśli scena ma już skonfigurowany WaveManager, nie nadpisujemy ręcznych zmian użytkownika
        if (Object.FindAnyObjectByType<WaveManager>() != null)
            return;

        // Sprawdzamy tylko na domyślnej scenie SampleScene
        if (activeScene.name != "SampleScene")
            return;

        EnsureTmpAndBuild();
    }

    [MenuItem("Tools/Roguelike FPS/Zbuduj lub Odśwież całą scenę, UI i Prefaby", priority = 1)]
    public static void MenuBuildCompleteScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Roguelike FPS] Wyjdź z trybu Play przed przebudową sceny.");
            return;
        }

        EnsureTmpAndBuild();
    }

    [MenuItem("Tools/Roguelike FPS/Wypiecz ponownie NavMesh Areny", priority = 2)]
    public static void MenuRebakeNavMesh()
    {
        GameObject arena = GameObject.Find("Arena");
        if (arena == null)
        {
            Debug.LogWarning("[Roguelike FPS] Nie znaleziono obiektu 'Arena' na scenie.");
            return;
        }

        BakeArenaNavMesh(arena);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Roguelike FPS] Pomyślnie wypieczono ponownie NavMesh dla Areny!");
    }

    private static void EnsureTmpAndBuild()
    {
        if (!File.Exists(TmpSettingsPath))
        {
            string fullTmpPkgPath = Path.GetFullPath(TmpPackagePath);
            if (File.Exists(fullTmpPkgPath) && !_isImportingTmp)
            {
                _isImportingTmp = true;
                AssetDatabase.importPackageCompleted += OnTmpPackageImported;
                Debug.Log("[Roguelike FPS] Importuję zasoby TextMeshPro Essential Resources...");
#pragma warning disable CS0618
                AssetDatabase.ImportPackage(fullTmpPkgPath, false);
#pragma warning restore CS0618
                return;
            }
        }

        BuildEverything();
    }

    private static void OnTmpPackageImported(string packageName)
    {
        AssetDatabase.importPackageCompleted -= OnTmpPackageImported;
        _isImportingTmp = false;
        AssetDatabase.Refresh();
        EditorApplication.delayCall += BuildEverything;
    }

    private static void BuildEverything()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EnsureFolder("Assets", "Materials");
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder("Assets/Prefabs", "Zombies");
        EnsureFolder("Assets", "Settings");

        // 1. Tworzenie materiałów URP
        Material floorMat = CreateOrUpdateUrpMaterial($"{MaterialsFolder}/Mat_ArenaFloor.mat", new Color(0.18f, 0.20f, 0.24f), 0.1f, 0.25f);
        Material wallMat = CreateOrUpdateUrpMaterial($"{MaterialsFolder}/Mat_ArenaWall.mat", new Color(0.28f, 0.31f, 0.36f), 0.15f, 0.35f);
        Material pillarMat = CreateOrUpdateUrpMaterial($"{MaterialsFolder}/Mat_ArenaPillar.mat", new Color(0.35f, 0.38f, 0.43f), 0.2f, 0.4f);
        Material weaponMat = CreateOrUpdateUrpMaterial($"{MaterialsFolder}/Mat_Weapon.mat", new Color(0.12f, 0.13f, 0.16f), 0.75f, 0.65f);

        Material normalZombieMat = CreateOrUpdateUrpMaterial($"{MaterialsFolder}/Mat_Zombie_Normal.mat", new Color(0.24f, 0.58f, 0.26f), 0.05f, 0.3f);
        Material runnerZombieMat = CreateOrUpdateUrpMaterial($"{MaterialsFolder}/Mat_Zombie_Runner.mat", new Color(0.85f, 0.22f, 0.18f), 0.1f, 0.45f);
        Material tankZombieMat = CreateOrUpdateUrpMaterial($"{MaterialsFolder}/Mat_Zombie_Tank.mat", new Color(0.38f, 0.18f, 0.58f), 0.3f, 0.35f);
        Material exploderZombieMat = CreateOrUpdateUrpMaterial(
            $"{MaterialsFolder}/Mat_Zombie_Exploder.mat",
            new Color(1.0f, 0.55f, 0.05f),
            0.1f,
            0.6f,
            emissionColor: new Color(1.2f, 0.4f, 0.0f));
        Material eyeMat = CreateOrUpdateUrpMaterial($"{MaterialsFolder}/Mat_Zombie_Eyes.mat", new Color(1f, 0.95f, 0.8f), 0f, 0.8f, emissionColor: new Color(1.5f, 0.2f, 0.1f));

        // 2. Tworzenie 4 prefabów Zombie
        ZombieEnemy normalPrefab = CreateOrUpdateZombiePrefab(
            $"{PrefabsFolder}/Zombie_Normal.prefab",
            "Zombie_Normal",
            normalZombieMat,
            eyeMat,
            bodyScale: new Vector3(1.0f, 1.0f, 1.0f),
            maxHp: 60f,
            speed: 3.3f,
            damage: 12f,
            xp: 20f,
            attackRange: 1.8f,
            isExploder: false,
            explosionTriggerDist: 2.2f,
            explosionRadius: 4.5f);

        ZombieEnemy runnerPrefab = CreateOrUpdateZombiePrefab(
            $"{PrefabsFolder}/Zombie_Runner.prefab",
            "Zombie_Runner",
            runnerZombieMat,
            eyeMat,
            bodyScale: new Vector3(0.72f, 0.82f, 0.72f),
            maxHp: 35f,
            speed: 6.2f,
            damage: 9f,
            xp: 25f,
            attackRange: 1.6f,
            isExploder: false,
            explosionTriggerDist: 2.0f,
            explosionRadius: 4.0f);

        ZombieEnemy tankPrefab = CreateOrUpdateZombiePrefab(
            $"{PrefabsFolder}/Zombie_Tank.prefab",
            "Zombie_Tank",
            tankZombieMat,
            eyeMat,
            bodyScale: new Vector3(1.65f, 1.55f, 1.65f),
            maxHp: 220f,
            speed: 1.9f,
            damage: 28f,
            xp: 55f,
            attackRange: 2.4f,
            isExploder: false,
            explosionTriggerDist: 2.5f,
            explosionRadius: 5.0f);

        ZombieEnemy exploderPrefab = CreateOrUpdateZombiePrefab(
            $"{PrefabsFolder}/Zombie_Exploder.prefab",
            "Zombie_Exploder",
            exploderZombieMat,
            eyeMat,
            bodyScale: new Vector3(1.05f, 1.0f, 1.05f),
            maxHp: 45f,
            speed: 4.4f,
            damage: 38f,
            xp: 35f,
            attackRange: 2.0f,
            isExploder: true,
            explosionTriggerDist: 2.3f,
            explosionRadius: 4.8f);

        // 3. Czyszczenie poprzednich obiektów przy ewentualnym przebudowaniu
        DestroyExistingIfPresent("Arena");
        DestroyExistingIfPresent("PlayerRig_FirstPerson");
        DestroyExistingIfPresent("NestedParent_Unpack");
        DestroyExistingIfPresent("GameSystems");
        DestroyExistingIfPresent("GameCanvas");

        // Usuwamy domyślną kamerę z pustej sceny, żeby nie kolidowała z MainCamera z pakietu Starter Assets
        GameObject defaultCam = GameObject.Find("Main Camera");
        if (defaultCam != null)
            Object.DestroyImmediate(defaultCam);

        // 4. Budowa Areny (podłoga 50x50, mury graniczne i osłony taktyczne) + wypieczenie NavMesh
        GameObject arenaRoot = BuildArenaGeometry(floorMat, wallMat, pillarMat);
        BakeArenaNavMesh(arenaRoot);

        // 5. Wrzucenie i skonfigurowanie prefaba First Person + modelu broni pod kamerą
        GameObject starterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StarterPrefabPath);
        if (starterPrefab == null)
        {
            Debug.LogError($"[Roguelike FPS] Nie znaleziono prefaba Starter Assets pod ścieżką: {StarterPrefabPath}");
            return;
        }

        GameObject playerHierarchy = (GameObject)PrefabUtility.InstantiatePrefab(starterPrefab);
        PrefabUtility.UnpackPrefabInstance(playerHierarchy, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
        playerHierarchy.name = "PlayerRig_FirstPerson";
        playerHierarchy.transform.position = Vector3.zero;
        playerHierarchy.transform.rotation = Quaternion.identity;
        playerHierarchy.transform.localScale = Vector3.one;

        FirstPersonController fpController = playerHierarchy.GetComponentInChildren<FirstPersonController>(true);
        GameObject playerCapsule = fpController != null ? fpController.gameObject : null;
        if (playerCapsule == null)
        {
            Debug.LogError("[Roguelike FPS] Nie znaleziono PlayerCapsule wewnątrz prefaba First Person.");
            return;
        }

        playerCapsule.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        playerCapsule.tag = "Player";

        PlayerStats playerStats = GetOrAddComponent<PlayerStats>(playerCapsule);
        playerStats.firstPersonController = fpController;
        playerStats.starterInputs = playerCapsule.GetComponent<StarterAssetsInputs>();
        playerStats.playerInput = playerCapsule.GetComponent<PlayerInput>();

        Camera mainCam = playerHierarchy.GetComponentInChildren<Camera>(true);
        WeaponController weaponController = null;
        if (mainCam != null)
        {
            weaponController = GetOrAddComponent<WeaponController>(mainCam.gameObject);
            BuildWeaponViewModel(mainCam.transform, weaponController, weaponMat);
            weaponController.playerStats = playerStats;
            playerStats.weaponController = weaponController;
        }

        // Upewniamy się, że na scenie jest dokładnie jeden EventSystem
        EventSystem[] eventSystems = Object.FindObjectsByType<EventSystem>();
        for (int i = 1; i < eventSystems.Length; i++)
        {
            Object.DestroyImmediate(eventSystems[i].gameObject);
        }

        // 6. Utworzenie Canvasa UI (HUD, Paski HP/XP, Runda, Level-Up z 3 kartami, Game Over)
        UiReferences uiRefs = BuildCompleteUiCanvas();

        // 7. Utworzenie GameSystems (WaveManager + UpgradeManager + 8 punktów spawnu na krawędziach areny)
        GameObject gameSystems = new GameObject("GameSystems");
        Transform[] spawnPoints = CreateArenaSpawnPoints(gameSystems.transform, 20.5f);

        UpgradeManager upgradeManager = gameSystems.AddComponent<UpgradeManager>();
        upgradeManager.upgradePanel = uiRefs.upgradePanel;
        upgradeManager.cardButtons = uiRefs.cardButtons;
        upgradeManager.cardTexts = uiRefs.cardTexts;
        upgradeManager.playerStats = playerStats;
        upgradeManager.weaponController = weaponController;
        upgradeManager.firstPersonController = fpController;

        WaveManager waveManager = gameSystems.AddComponent<WaveManager>();
        waveManager.spawnPoints = spawnPoints;
        waveManager.playerStats = playerStats;
        waveManager.roundText = uiRefs.roundText;
        waveManager.zombiesRemainingText = uiRefs.zombiesRemainingText;
        waveManager.waveAnnouncementText = uiRefs.waveAnnouncementText;
        waveManager.zombieTypes = new List<WaveManager.ZombieTypeEntry>
        {
            new WaveManager.ZombieTypeEntry
            {
                typeName = "Zwykły Zombie (Runda 1+)",
                prefab = normalPrefab,
                minRound = 1,
                spawnWeight = 1.0f
            },
            new WaveManager.ZombieTypeEntry
            {
                typeName = "Biegacz (Runda 2+)",
                prefab = runnerPrefab,
                minRound = 2,
                spawnWeight = 0.75f
            },
            new WaveManager.ZombieTypeEntry
            {
                typeName = "Tank (Runda 4+)",
                prefab = tankPrefab,
                minRound = 4,
                spawnWeight = 0.45f
            },
            new WaveManager.ZombieTypeEntry
            {
                typeName = "Wybuchowy (Runda 6+)",
                prefab = exploderPrefab,
                minRound = 6,
                spawnWeight = 0.40f
            }
        };

        // 8. Podpięcie referencji UI w PlayerStats (w tym trwałego listenera przycisku Restart w Inspektorze)
        playerStats.upgradeManager = upgradeManager;
        playerStats.hpSlider = uiRefs.hpSlider;
        playerStats.hpText = uiRefs.hpText;
        playerStats.xpSlider = uiRefs.xpSlider;
        playerStats.levelText = uiRefs.levelText;
        playerStats.crosshairUI = uiRefs.crosshairRoot;
        playerStats.gameOverPanel = uiRefs.gameOverPanel;
        playerStats.restartButton = uiRefs.restartButton;

        UnityEditor.Events.UnityEventTools.AddPersistentListener(uiRefs.restartButton.onClick, playerStats.RestartScene);

        EditorUtility.SetDirty(playerStats);
        EditorUtility.SetDirty(upgradeManager);
        EditorUtility.SetDirty(waveManager);
        if (weaponController != null)
            EditorUtility.SetDirty(weaponController);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();

        Debug.Log("[Roguelike FPS] Scena SampleScene została w pełni skonfigurowana! Kliknij Play, aby grać.");
    }

    private static GameObject BuildArenaGeometry(Material floorMat, Material wallMat, Material pillarMat)
    {
        GameObject arena = new GameObject("Arena");
        arena.layer = 0; // Warstwa Default dla wykrywania podłoża (GroundLayers) w FirstPersonController

        // Podłoga 50x50m (górna powierzchnia na Y = 0)
        CreateBoxChild(arena.transform, "ArenaFloor", new Vector3(0f, -0.5f, 0f), new Vector3(50f, 1f, 50f), floorMat);

        // Ściany zewnętrzne areny
        float halfSize = 25f;
        float wallHeight = 4f;
        CreateBoxChild(arena.transform, "Wall_North", new Vector3(0f, wallHeight * 0.5f, halfSize), new Vector3(51f, wallHeight, 1f), wallMat);
        CreateBoxChild(arena.transform, "Wall_South", new Vector3(0f, wallHeight * 0.5f, -halfSize), new Vector3(51f, wallHeight, 1f), wallMat);
        CreateBoxChild(arena.transform, "Wall_East", new Vector3(halfSize, wallHeight * 0.5f, 0f), new Vector3(1f, wallHeight, 51f), wallMat);
        CreateBoxChild(arena.transform, "Wall_West", new Vector3(-halfSize, wallHeight * 0.5f, 0f), new Vector3(1f, wallHeight, 51f), wallMat);

        // 4 filary / osłony taktyczne (NavMesh automatycznie wytnie wokół nich ścieżki omijania)
        Vector3[] pillarPositions =
        {
            new Vector3(9f, 1.5f, 9f),
            new Vector3(-9f, 1.5f, 9f),
            new Vector3(9f, 1.5f, -9f),
            new Vector3(-9f, 1.5f, -9f)
        };

        for (int i = 0; i < pillarPositions.Length; i++)
        {
            CreateBoxChild(arena.transform, $"CoverPillar_{i + 1}", pillarPositions[i], new Vector3(2.8f, 3f, 2.8f), pillarMat);
        }

        return arena;
    }

    private static void BakeArenaNavMesh(GameObject arenaRoot)
    {
        List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        MeshFilter[] filters = arenaRoot.GetComponentsInChildren<MeshFilter>();

        foreach (MeshFilter mf in filters)
        {
            if (mf.sharedMesh == null)
                continue;

            NavMeshBuildSource src = new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Mesh,
                sourceObject = mf.sharedMesh,
                transform = mf.transform.localToWorldMatrix,
                area = 0 // Walkable
            };
            sources.Add(src);
        }

        NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
        settings.agentRadius = 0.5f;
        settings.agentHeight = 2.0f;
        settings.agentSlope = 45f;
        settings.agentClimb = 0.4f;

        Bounds worldBounds = new Bounds(Vector3.zero, new Vector3(65f, 20f, 65f));
        NavMeshData bakedData = NavMeshBuilder.BuildNavMeshData(settings, sources, worldBounds, Vector3.zero, Quaternion.identity);

        NavMeshData existingAsset = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshAssetPath);
        if (existingAsset != null)
            AssetDatabase.DeleteAsset(NavMeshAssetPath);

        AssetDatabase.CreateAsset(bakedData, NavMeshAssetPath);
        AssetDatabase.SaveAssets();

        ArenaNavMeshHolder holder = GetOrAddComponent<ArenaNavMeshHolder>(arenaRoot);
        holder.navMeshData = bakedData;
        holder.ApplyNavMesh();
        EditorUtility.SetDirty(holder);
    }

    private static void BuildWeaponViewModel(Transform camTransform, WeaponController weaponController, Material weaponMat)
    {
        Transform existing = camTransform.Find("WeaponModel");
        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);

        GameObject weaponRoot = new GameObject("WeaponModel");
        weaponRoot.transform.SetParent(camTransform, false);
        weaponRoot.transform.localPosition = new Vector3(0.28f, -0.24f, 0.52f);
        weaponRoot.transform.localRotation = Quaternion.identity;

        // Korpus karabinu/pistoletu (bez colliderów, żeby nie kolidować z fizyką)
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "GunBody";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(weaponRoot.transform, false);
        body.transform.localPosition = Vector3.zero;
        body.transform.localScale = new Vector3(0.10f, 0.14f, 0.46f);
        body.GetComponent<Renderer>().sharedMaterial = weaponMat;
        body.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        barrel.name = "GunBarrel";
        Object.DestroyImmediate(barrel.GetComponent<Collider>());
        barrel.transform.SetParent(weaponRoot.transform, false);
        barrel.transform.localPosition = new Vector3(0f, 0.03f, 0.28f);
        barrel.transform.localScale = new Vector3(0.05f, 0.05f, 0.24f);
        barrel.GetComponent<Renderer>().sharedMaterial = weaponMat;
        barrel.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        GameObject muzzle = new GameObject("MuzzlePoint");
        muzzle.transform.SetParent(weaponRoot.transform, false);
        muzzle.transform.localPosition = new Vector3(0f, 0.03f, 0.42f);

        weaponController.weaponModel = weaponRoot.transform;
        weaponController.muzzlePoint = muzzle.transform;
    }

    private static Transform[] CreateArenaSpawnPoints(Transform parent, float distanceFromCenter)
    {
        Vector3[] coords =
        {
            new Vector3(0f, 0.1f, distanceFromCenter),
            new Vector3(0f, 0.1f, -distanceFromCenter),
            new Vector3(distanceFromCenter, 0.1f, 0f),
            new Vector3(-distanceFromCenter, 0.1f, 0f),
            new Vector3(distanceFromCenter, 0.1f, distanceFromCenter),
            new Vector3(-distanceFromCenter, 0.1f, distanceFromCenter),
            new Vector3(distanceFromCenter, 0.1f, -distanceFromCenter),
            new Vector3(-distanceFromCenter, 0.1f, -distanceFromCenter)
        };

        GameObject container = new GameObject("SpawnPoints");
        container.transform.SetParent(parent, false);

        Transform[] points = new Transform[coords.Length];
        for (int i = 0; i < coords.Length; i++)
        {
            GameObject sp = new GameObject($"SpawnPoint_{i + 1}");
            sp.transform.SetParent(container.transform, false);
            sp.transform.position = coords[i];
            points[i] = sp.transform;
        }

        return points;
    }

    private static ZombieEnemy CreateOrUpdateZombiePrefab(
        string assetPath,
        string prefabName,
        Material bodyMat,
        Material eyeMat,
        Vector3 bodyScale,
        float maxHp,
        float speed,
        float damage,
        float xp,
        float attackRange,
        bool isExploder,
        float explosionTriggerDist,
        float explosionRadius)
    {
        GameObject root = new GameObject(prefabName);

        // Wizualna kapsuła z colliderem na wysokości od Y=0 do Y=2 * skala
        GameObject meshObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        meshObj.name = "ZombieBody";
        meshObj.transform.SetParent(root.transform, false);
        meshObj.transform.localPosition = new Vector3(0f, bodyScale.y, 0f);
        meshObj.transform.localScale = bodyScale;
        meshObj.GetComponent<Renderer>().sharedMaterial = bodyMat;

        // Oczy / wizjer wskazujący przód przeciwnika
        GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visor.name = "Visor";
        Object.DestroyImmediate(visor.GetComponent<Collider>());
        visor.transform.SetParent(meshObj.transform, false);
        visor.transform.localPosition = new Vector3(0f, 0.52f, 0.42f);
        visor.transform.localScale = new Vector3(0.55f, 0.14f, 0.25f);
        visor.GetComponent<Renderer>().sharedMaterial = eyeMat;

        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        agent.speed = speed;
        agent.angularSpeed = 360f;
        agent.acceleration = 14f;
        agent.radius = 0.42f * bodyScale.x;
        agent.height = 2.0f * bodyScale.y;
        agent.stoppingDistance = isExploder ? explosionTriggerDist * 0.75f : attackRange * 0.75f;

        ZombieEnemy enemy = root.AddComponent<ZombieEnemy>();
        enemy.maxHealth = maxHp;
        enemy.moveSpeed = speed;
        enemy.damage = damage;
        enemy.xpReward = xp;
        enemy.attackRange = attackRange;
        enemy.attackCooldown = 1.0f;
        enemy.isExploder = isExploder;
        enemy.explosionTriggerDistance = explosionTriggerDist;
        enemy.explosionRadius = explosionRadius;

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, assetPath);
        Object.DestroyImmediate(root);

        return savedPrefab.GetComponent<ZombieEnemy>();
    }

    private struct UiReferences
    {
        public GameObject crosshairRoot;
        public Slider hpSlider;
        public TMP_Text hpText;
        public Slider xpSlider;
        public TMP_Text levelText;
        public TMP_Text roundText;
        public TMP_Text zombiesRemainingText;
        public TMP_Text waveAnnouncementText;
        public GameObject upgradePanel;
        public Button[] cardButtons;
        public TMP_Text[] cardTexts;
        public GameObject gameOverPanel;
        public Button restartButton;
    }

    private static UiReferences BuildCompleteUiCanvas()
    {
        UiReferences refs = new UiReferences();

        GameObject canvasObj = new GameObject("GameCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        // 1. Celownik na środku ekranu (+)
        GameObject crosshair = CreateUiObject("Crosshair", canvasObj.transform);
        SetRect(crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(32f, 32f));
        CreateCrosshairLine(crosshair.transform, "HorizontalLine", new Vector2(20f, 2.5f));
        CreateCrosshairLine(crosshair.transform, "VerticalLine", new Vector2(2.5f, 20f));
        refs.crosshairRoot = crosshair;

        // 2. Lewy górny róg: Pasek HP oraz Pasek XP z numerem poziomu
        GameObject statsContainer = CreateUiObject("PlayerHUD_TopLeft", canvasObj.transform);
        SetRect(statsContainer, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -28f), new Vector2(420f, 120f));

        refs.hpSlider = CreateHudBar(
            statsContainer.transform,
            "HP_Bar",
            anchoredPos: new Vector2(0f, 0f),
            size: new Vector2(400f, 34f),
            bgColor: new Color(0.10f, 0.10f, 0.12f, 0.85f),
            fillColor: new Color(0.86f, 0.18f, 0.22f, 1f),
            out refs.hpText,
            initialLabel: "HP: 100 / 100");

        refs.xpSlider = CreateHudBar(
            statsContainer.transform,
            "XP_Bar",
            anchoredPos: new Vector2(0f, -46f),
            size: new Vector2(400f, 28f),
            bgColor: new Color(0.10f, 0.10f, 0.14f, 0.85f),
            fillColor: new Color(0.18f, 0.68f, 0.96f, 1f),
            out refs.levelText,
            initialLabel: "POZIOM 1");

        // 3. Prawy górny róg: Numer rundy i liczba pozostałych zombie
        GameObject waveContainer = CreateUiObject("WaveHUD_TopRight", canvasObj.transform);
        SetRect(waveContainer, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -28f), new Vector2(420f, 95f));

        refs.roundText = CreateTmpLabel(
            waveContainer.transform,
            "RoundText",
            "Runda: 1",
            34f,
            TextAlignmentOptions.TopRight,
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            Vector2.zero,
            new Vector2(420f, 44f));
        refs.roundText.fontStyle = FontStyles.Bold;

        refs.zombiesRemainingText = CreateTmpLabel(
            waveContainer.transform,
            "ZombiesRemainingText",
            "Pozostało zombie: 0",
            24f,
            TextAlignmentOptions.TopRight,
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0f, -44f),
            new Vector2(420f, 36f));
        refs.zombiesRemainingText.color = new Color(0.9f, 0.9f, 0.9f, 0.95f);

        // Środek-góra: Duży komunikat odliczania 3s między rundami
        refs.waveAnnouncementText = CreateTmpLabel(
            canvasObj.transform,
            "WaveAnnouncementText",
            "Runda 1 za 3.0s...",
            38f,
            TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -95f),
            new Vector2(700f, 60f));
        refs.waveAnnouncementText.fontStyle = FontStyles.Bold;
        refs.waveAnnouncementText.color = new Color(1f, 0.84f, 0.25f, 1f);

        // 4. Panel wyboru 3 kart ulepszeń na Level-Up
        GameObject upgradePanel = CreateFullScreenOverlay("UpgradePanel", canvasObj.transform, new Color(0.04f, 0.05f, 0.08f, 0.86f));

        TMP_Text upgradeHeader = CreateTmpLabel(
            upgradePanel.transform,
            "UpgradeHeader",
            "AWANS NA WYŻSZY POZIOM! WYBIERZ ULEPSZENIE",
            42f,
            TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, 250f),
            new Vector2(1200f, 70f));
        upgradeHeader.fontStyle = FontStyles.Bold;
        upgradeHeader.color = new Color(1f, 0.86f, 0.28f, 1f);

        refs.cardButtons = new Button[3];
        refs.cardTexts = new TMP_Text[3];
        float[] cardXOffsets = { -420f, 0f, 420f };

        for (int i = 0; i < 3; i++)
        {
            GameObject cardObj = CreateUiObject($"UpgradeCard_{i + 1}", upgradePanel.transform);
            SetRect(cardObj, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(cardXOffsets[i], -20f), new Vector2(370f, 400f));

            Image cardBg = cardObj.AddComponent<Image>();
            cardBg.color = Color.white;

            Outline outline = cardObj.AddComponent<Outline>();
            outline.effectColor = new Color(0.35f, 0.72f, 1f, 0.85f);
            outline.effectDistance = new Vector2(3f, -3f);

            Button btn = cardObj.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(0.15f, 0.18f, 0.26f, 0.98f);
            cb.highlightedColor = new Color(0.25f, 0.35f, 0.52f, 1f);
            cb.selectedColor = new Color(0.25f, 0.35f, 0.52f, 1f);
            cb.pressedColor = new Color(0.10f, 0.13f, 0.20f, 1f);
            btn.colors = cb;

            TMP_Text cardText = CreateTmpLabel(
                cardObj.transform,
                "CardText",
                "<b>Karta Ulepszenia</b>\n<size=75%>Opis ulepszenia</size>",
                28f,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-44f, -44f));
            cardText.raycastTarget = false;

            refs.cardButtons[i] = btn;
            refs.cardTexts[i] = cardText;
        }

        upgradePanel.SetActive(false);
        refs.upgradePanel = upgradePanel;

        // 5. Panel Game Over z przyciskiem Restartu
        GameObject gameOverPanel = CreateFullScreenOverlay("GameOverPanel", canvasObj.transform, new Color(0.12f, 0.02f, 0.02f, 0.90f));

        TMP_Text gameOverTitle = CreateTmpLabel(
            gameOverPanel.transform,
            "GameOverTitle",
            "KONIEC GRY",
            72f,
            TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, 90f),
            new Vector2(900f, 100f));
        gameOverTitle.fontStyle = FontStyles.Bold;
        gameOverTitle.color = new Color(0.95f, 0.22f, 0.22f, 1f);

        GameObject restartBtnObj = CreateUiObject("RestartButton", gameOverPanel.transform);
        SetRect(restartBtnObj, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -45f), new Vector2(360f, 76f));
        Image restartBg = restartBtnObj.AddComponent<Image>();
        restartBg.color = new Color(0.85f, 0.20f, 0.20f, 1f);

        Button restartBtn = restartBtnObj.AddComponent<Button>();
        TMP_Text restartLabel = CreateTmpLabel(
            restartBtnObj.transform,
            "RestartText",
            "ZAGRAJ PONOWNIE",
            30f,
            TextAlignmentOptions.Center,
            Vector2.zero,
            Vector2.one,
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero);
        restartLabel.fontStyle = FontStyles.Bold;
        restartLabel.raycastTarget = false;

        gameOverPanel.SetActive(false);
        refs.gameOverPanel = gameOverPanel;
        refs.restartButton = restartBtn;

        return refs;
    }

    private static Slider CreateHudBar(
        Transform parent,
        string name,
        Vector2 anchoredPos,
        Vector2 size,
        Color bgColor,
        Color fillColor,
        out TMP_Text barLabel,
        string initialLabel)
    {
        GameObject barRoot = CreateUiObject(name, parent);
        SetRect(barRoot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), anchoredPos, size);

        Image bgImage = barRoot.AddComponent<Image>();
        bgImage.color = bgColor;
        bgImage.raycastTarget = false;

        GameObject fillArea = CreateUiObject("Fill Area", barRoot.transform);
        RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
        fillAreaRt.anchorMin = Vector2.zero;
        fillAreaRt.anchorMax = Vector2.one;
        fillAreaRt.offsetMin = new Vector2(3f, 3f);
        fillAreaRt.offsetMax = new Vector2(-3f, -3f);

        GameObject fillObj = CreateUiObject("Fill", fillArea.transform);
        RectTransform fillRt = fillObj.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;

        Image fillImg = fillObj.AddComponent<Image>();
        fillImg.color = fillColor;
        fillImg.raycastTarget = false;

        Slider slider = barRoot.AddComponent<Slider>();
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.fillRect = fillRt;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 100f;
        slider.value = 100f;

        barLabel = CreateTmpLabel(
            barRoot.transform,
            "Label",
            initialLabel,
            20f,
            TextAlignmentOptions.Center,
            Vector2.zero,
            Vector2.one,
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero);
        barLabel.fontStyle = FontStyles.Bold;
        barLabel.raycastTarget = false;

        return slider;
    }

    private static void CreateCrosshairLine(Transform parent, string name, Vector2 size)
    {
        GameObject line = CreateUiObject(name, parent);
        SetRect(line, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        Image img = line.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0.9f);
        img.raycastTarget = false;
    }

    private static GameObject CreateFullScreenOverlay(string name, Transform parent, Color bgColor)
    {
        GameObject panel = CreateUiObject(name, parent);
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = panel.AddComponent<Image>();
        img.color = bgColor;
        return panel;
    }

    private static TMP_Text CreateTmpLabel(
        Transform parent,
        string name,
        string content,
        float fontSize,
        TextAlignmentOptions alignment,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPos,
        Vector2 sizeDelta)
    {
        GameObject go = CreateUiObject(name, parent);
        SetRect(go, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.alignment = alignment;
        tmp.color = Color.white;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }

    private static GameObject CreateUiObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void SetRect(GameObject go, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
    }

    private static GameObject CreateBoxChild(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.layer = 0;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPos;
        box.transform.localScale = localScale;
        box.GetComponent<Renderer>().sharedMaterial = mat;
        return box;
    }

    private static Material CreateOrUpdateUrpMaterial(string path, Color baseColor, float metallic, float smoothness, Color? emissionColor = null)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            urpLit = Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = urpLit;
        }

        mat.SetColor("_BaseColor", baseColor);
        mat.color = baseColor;
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);

        if (emissionColor.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor.Value);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string full = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, folderName);
    }

    private static void DestroyExistingIfPresent(string objectName)
    {
        GameObject existing = GameObject.Find(objectName);
        while (existing != null)
        {
            Object.DestroyImmediate(existing);
            existing = GameObject.Find(objectName);
        }
    }

    private static T GetOrAddComponent<T>(GameObject target) where T : Component
    {
        T existing = target.GetComponent<T>();
        return existing != null ? existing : target.AddComponent<T>();
    }
}
