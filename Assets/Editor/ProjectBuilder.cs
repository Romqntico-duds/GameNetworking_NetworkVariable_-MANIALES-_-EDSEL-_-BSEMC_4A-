using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ProjectBuilder
{
    private const string Generated = "Assets/Generated";
    private const string StickmanPrefabPath = "Assets/PolyOne/Free Stickman/Prefabs/Free Pack - Stick Man.prefab";

    [MenuItem("Tools/Build Simple Network Project")]
    public static void BuildProject()
    {
        Directory.CreateDirectory(Generated);
        AnimatorController controller = CreateAnimatorController();
        NetworkBullet bulletPrefab = CreateBulletPrefab();
        GameObject playerPrefab = CreatePlayerPrefab(controller, bulletPrefab);
        NetworkPrefabsList prefabList = CreateNetworkPrefabList(playerPrefab, bulletPrefab.gameObject);
        CreateScene(playerPrefab, prefabList);
        ConfigureProject();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("PROJECT_BUILD_COMPLETE");
    }

    public static void BuildWindowsPlayer()
    {
        BuildProject();
        Directory.CreateDirectory("Build");
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/NetworkArena.unity" },
            locationPathName = "Build/NetworkArena.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new System.Exception("Player build failed: " + report.summary.result);
        Debug.Log("WINDOWS_BUILD_COMPLETE");
    }

    private static AnimatorController CreateAnimatorController()
    {
        string path = Generated + "/NetworkStickman.controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("Moving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimationClip idle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/PolyOne/Free Stickman/Animation/Idle.anim");
        AnimationClip run = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/PolyOne/Free Stickman/Animation/Run.anim");
        AnimationClip defeated = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/PolyOne/Free Stickman/Animation/Sitting.anim");

        AnimatorState idleState = machine.AddState("Idle");
        idleState.motion = idle;
        AnimatorState runState = machine.AddState("Run");
        runState.motion = run;
        AnimatorState deadState = machine.AddState("Defeated");
        deadState.motion = defeated;
        machine.defaultState = idleState;

        AnimatorStateTransition toRun = idleState.AddTransition(runState);
        toRun.hasExitTime = false;
        toRun.duration = 0.12f;
        toRun.AddCondition(AnimatorConditionMode.If, 0f, "Moving");

        AnimatorStateTransition toIdle = runState.AddTransition(idleState);
        toIdle.hasExitTime = false;
        toIdle.duration = 0.12f;
        toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");

        AnimatorStateTransition toDead = machine.AddAnyStateTransition(deadState);
        toDead.hasExitTime = false;
        toDead.duration = 0.15f;
        toDead.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
        return controller;
    }

    private static NetworkBullet CreateBulletPrefab()
    {
        GameObject bullet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bullet.name = "NetworkBullet";
        bullet.transform.localScale = Vector3.one * 0.28f;
        Object.DestroyImmediate(bullet.GetComponent<Collider>());
        bullet.AddComponent<NetworkObject>();
        bullet.AddComponent<NetworkTransform>();
        NetworkBullet script = bullet.AddComponent<NetworkBullet>();

        Material material = new Material(Shader.Find("Standard"));
        material.color = new Color(1f, 0.8f, 0.05f);
        AssetDatabase.CreateAsset(material, Generated + "/Bullet.mat");
        bullet.GetComponent<Renderer>().sharedMaterial = material;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(bullet, Generated + "/NetworkBullet.prefab");
        Object.DestroyImmediate(bullet);
        return saved.GetComponent<NetworkBullet>();
    }

    private static GameObject CreatePlayerPrefab(AnimatorController controller, NetworkBullet bulletPrefab)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(StickmanPrefabPath);
        GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(source);
        player.name = "NetworkPlayer";
        player.transform.position = Vector3.zero;

        Animator animator = player.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        Material playerMaterial = new Material(Shader.Find("Standard"));
        playerMaterial.color = Color.white;
        AssetDatabase.CreateAsset(playerMaterial, Generated + "/NetworkPlayerBase.mat");
        foreach (Renderer rendererComponent in player.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = rendererComponent.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                materials[i] = playerMaterial;
            rendererComponent.sharedMaterials = materials;
        }

        player.AddComponent<NetworkObject>();
        player.AddComponent<NetworkTransform>();
        NetworkAnimator networkAnimator = player.AddComponent<NetworkAnimator>();
        networkAnimator.Animator = animator;
        CapsuleCollider collider = player.AddComponent<CapsuleCollider>();
        collider.center = new Vector3(0f, 0.9f, 0f);
        collider.height = 1.8f;
        collider.radius = 0.38f;

        NetworkPlayer script = player.AddComponent<NetworkPlayer>();
        SerializedObject serializedPlayer = new SerializedObject(script);
        serializedPlayer.FindProperty("bulletPrefab").objectReferenceValue = bulletPrefab;
        serializedPlayer.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(player, Generated + "/NetworkPlayer.prefab");
        Object.DestroyImmediate(player);
        return saved;
    }

    private static NetworkPrefabsList CreateNetworkPrefabList(GameObject playerPrefab, GameObject bulletPrefab)
    {
        string path = Generated + "/NetworkPrefabsList.asset";
        AssetDatabase.DeleteAsset(path);
        NetworkPrefabsList list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
        list.Add(new NetworkPrefab { Prefab = playerPrefab });
        list.Add(new NetworkPrefab { Prefab = bulletPrefab });
        AssetDatabase.CreateAsset(list, path);
        return list;
    }

    private static void CreateScene(GameObject playerPrefab, NetworkPrefabsList prefabList)
    {
        Directory.CreateDirectory("Assets/Scenes");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        scene.name = "NetworkArena";

        GameObject managerObject = new GameObject("NetworkManager");
        NetworkManager manager = managerObject.AddComponent<NetworkManager>();
        UnityTransport transport = managerObject.AddComponent<UnityTransport>();
        managerObject.AddComponent<NetworkLauncher>();
        manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport };
        manager.NetworkConfig.PlayerPrefab = playerPrefab;
        manager.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList> { prefabList };

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Arena Floor";
        floor.transform.localScale = new Vector3(2f, 1f, 1.4f);
        Material floorMaterial = new Material(Shader.Find("Standard"));
        floorMaterial.color = new Color(0.12f, 0.15f, 0.2f);
        AssetDatabase.CreateAsset(floorMaterial, Generated + "/ArenaFloor.mat");
        floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;

        for (int i = 0; i < 4; i++)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Arena Wall " + (i + 1);
            bool horizontal = i < 2;
            wall.transform.position = horizontal
                ? new Vector3(0f, 0.6f, i == 0 ? -7f : 7f)
                : new Vector3(i == 2 ? -10f : 10f, 0.6f, 0f);
            wall.transform.localScale = horizontal ? new Vector3(20f, 1.2f, 0.3f) : new Vector3(0.3f, 1.2f, 14f);
        }

        GameObject lightObject = new GameObject("Directional Light");
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.3f;
        lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.04f, 0.06f, 0.1f);
        cameraObject.AddComponent<AudioListener>();
        cameraObject.AddComponent<FollowCamera>();
        cameraObject.transform.position = new Vector3(0f, 9f, -11f);

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/NetworkArena.unity");
    }

    private static void ConfigureProject()
    {
        PlayerSettings.productName = "Network Arena";
        PlayerSettings.companyName = "Student Project";
        PlayerSettings.defaultScreenWidth = 960;
        PlayerSettings.defaultScreenHeight = 540;
        PlayerSettings.runInBackground = true;
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/NetworkArena.unity", true)
        };
    }
}
