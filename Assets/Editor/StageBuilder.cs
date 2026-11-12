using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 에디터 전용 도구: 상단 메뉴 ParallelEscape 에서 스테이지 씬을 코드로 만들어 준다
// 각 스테이지는 BuildStageN() 메서드 하나로 정의되어 있고,
// 공통 부품(방, 문, 스위치, 출구, UI)은 아래쪽의 Add...() 메서드를 재사용한다
// (게임 실행에는 포함되지 않는 Editor 폴더의 스크립트)
public static class StageBuilder
{
    private const string SpritePath = "Assets/Sprites/Square.png";
    private const string SceneFolder = "Assets/Scenes/";

    // 스테이지 순서 (빌드 목록에도 이 순서로 등록된다)
    private static readonly string[] StageNames = { "Stage0", "Stage1", "Stage2" };

    // 평행세계는 같은 씬 안에서 오른쪽으로 멀리 떨어진 곳에 만든다
    private const float WorldOffsetX = 40f;

    // 문 하나의 가로 길이
    private const float DoorWidth = 2f;

    // 색
    private static readonly Color WallColor = new Color(0.55f, 0.58f, 0.65f);
    private static readonly Color Orange = new Color(1.00f, 0.62f, 0.15f);
    private static readonly Color Blue = new Color(0.30f, 0.60f, 1.00f);
    private static readonly Color MineColor = new Color(0.35f, 0.80f, 1.00f);
    private static readonly Color ParallelColor = new Color(1.00f, 0.50f, 0.85f);

    private static readonly Color Yellow = new Color(1.00f, 0.90f, 0.35f);
    private static readonly Color GateColor = new Color(0.75f, 0.65f, 1.00f);

    // 조명의 영향을 받는 스프라이트 재질 (URP 2D 기본 제공)
    private const string LitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat";

    private static Sprite square;
    private static Material litMaterial;
    private static bool darkStage; // 지금 만드는 스테이지가 어둠을 쓰는 스테이지인지

    // ======================================================================
    //  메뉴
    // ======================================================================

    [MenuItem("ParallelEscape/스테이지 전체 만들기")]
    public static void BuildAll()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("스테이지 만들기",
                "Play 모드에서는 실행할 수 없어요.\nPlay 버튼을 눌러 정지한 뒤 다시 실행해 주세요.", "확인");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        BuildStage0();
        BuildStage1();
        BuildStage2();

        // 다 만든 뒤에는 첫 스테이지를 열어 둔다
        EditorSceneManager.OpenScene(SceneFolder + StageNames[0] + ".unity");
        Debug.Log("스테이지 전체 생성 완료");
    }

    // ======================================================================
    //  스테이지 0 (튜토리얼): 스위치 하나, 문 한 쌍
    //  풀이: 평행세계의 나를 먼저 출구로 → 내 세계에서 스위치 → 나도 출구로
    // ======================================================================
    private static void BuildStage0()
    {
        Stage stage = BeginStage("Stage 0", "목표: 두 세계의 나를 모두 초록색 출구로 보내기");
        World mine = stage.worlds[0];
        World parallel = stage.worlds[1];

        foreach (World world in stage.worlds)
        {
            AddDivider(world, 0.5f, 0f);
            AddExit(world, new Vector2(0f, 4f));
            AddPlayer(world, new Vector2(0f, -3.5f));
        }

        // 내 세계 문은 닫힌 채로, 평행세계 문은 열린 채로 시작 (반전)
        LinkedDoor mineDoor = AddDoor(mine, new Vector2(0f, 0.5f), Orange, false);
        LinkedDoor parallelDoor = AddDoor(parallel, new Vector2(0f, 0.5f), Orange, true);
        Pair(mineDoor, parallelDoor);

        AddSwitch(mine, new Vector2(-3f, -2f), Orange, mineDoor);

        FinishStage(stage, 0);
    }

    // ======================================================================
    //  스테이지 1 (문 반전, 순서 퍼즐): 문 두 쌍(주황, 파랑), 스위치 두 개
    //  방은 아래 / 가운데 / 위 세 칸. 아래-가운데 사이가 주황 문, 가운데-위 사이가 파랑 문
    //
    //  시작 상태   내 세계: 주황 닫힘, 파랑 열림 / 평행세계: 주황 열림, 파랑 닫힘
    //  스위치      주황 스위치 = 평행세계 가운데 칸 / 파랑 스위치 = 내 세계 가운데 칸
    //
    //  풀이
    //   1) 평행세계의 나: 열린 주황 문으로 가운데 칸 이동 → 주황 스위치 (내 세계 주황 문이 열림)
    //   2) 나: 가운데 칸으로 이동 → 파랑 스위치 (평행세계 파랑 문이 열림)
    //   3) 평행세계의 나: 위 칸 출구로 이동
    //   4) 나: 파랑 스위치를 한 번 더 (내 파랑 문이 다시 열림, 저쪽은 이미 지나갔으니 닫혀도 됨)
    //   5) 나: 위 칸 출구로 이동
    // ======================================================================
    private static void BuildStage1()
    {
        Stage stage = BeginStage("Stage 1", "같은 색 문은 두 세계에서 항상 반대로 움직인다");
        World mine = stage.worlds[0];
        World parallel = stage.worlds[1];

        const float lowerWallY = -1.75f;  // 아래 칸과 가운데 칸 사이
        const float upperWallY = 1.75f;   // 가운데 칸과 위 칸 사이
        const float orangeDoorX = -2.5f;
        const float blueDoorX = 2.5f;

        foreach (World world in stage.worlds)
        {
            AddDivider(world, lowerWallY, orangeDoorX);
            AddDivider(world, upperWallY, blueDoorX);
            AddExit(world, new Vector2(0f, 4.2f));
            AddPlayer(world, new Vector2(0f, -4f));
        }

        // 주황 문 한 쌍
        LinkedDoor mineOrange = AddDoor(mine, new Vector2(orangeDoorX, lowerWallY), Orange, false);
        LinkedDoor parallelOrange = AddDoor(parallel, new Vector2(orangeDoorX, lowerWallY), Orange, true);
        Pair(mineOrange, parallelOrange);

        // 파랑 문 한 쌍
        LinkedDoor mineBlue = AddDoor(mine, new Vector2(blueDoorX, upperWallY), Blue, true);
        LinkedDoor parallelBlue = AddDoor(parallel, new Vector2(blueDoorX, upperWallY), Blue, false);
        Pair(mineBlue, parallelBlue);

        // 스위치는 서로 다른 세계의 가운데 칸에 하나씩
        AddSwitch(parallel, new Vector2(2.5f, 0f), Orange, parallelOrange);
        AddSwitch(mine, new Vector2(-2.5f, 0f), Blue, mineBlue);

        FinishStage(stage, 1);
    }

    // ======================================================================
    //  스테이지 2 (불 반전): 방 조명 한 쌍, 그림자 문, 조명 스위치 하나
    //  두 세계의 조명은 반전 연결. 내 세계가 밝으면 평행세계는 어둡다
    //  그림자 문은 자기 세계가 밝으면 닫히고 어두우면 열린다
    //  → 밝으면 길이 보이지만 문이 닫히고, 어두우면 문이 열리지만 길이 안 보인다
    //
    //  시작 상태   내 세계: 밝음(문 닫힘) / 평행세계: 어두움(문 열림)
    //  스위치      조명 스위치 = 내 세계 아래 칸
    //
    //  풀이
    //   1) (선택) 조명 스위치를 눌러 평행세계를 밝혀 길을 외운 뒤 다시 누른다
    //   2) 평행세계의 나: 어둠 속에서 열린 그림자 문을 지나 미로를 통과해 출구로
    //   3) 나: 내 세계의 길을 외운 뒤 조명 스위치 (내 세계가 어두워지고 문이 열림)
    //   4) 나: 어둠 속에서 문을 지나 출구로
    // ======================================================================
    private static void BuildStage2()
    {
        Stage stage = BeginStage("Stage 2", "빛이 있으면 그림자 문이 닫히고, 어두우면 열린다", true);
        World mine = stage.worlds[0];
        World parallel = stage.worlds[1];

        const float gateWallY = -1f;

        // 방 조명 한 쌍 (반전 연결)
        LinkedLight mineLight = AddRoomLight(mine, true);
        LinkedLight parallelLight = AddRoomLight(parallel, false);
        Pair(mineLight, parallelLight);

        foreach (World world in stage.worlds)
        {
            // 평행세계의 미로는 내 세계를 좌우로 뒤집은 모양
            float flip = world.index == 0 ? 1f : -1f;

            AddDivider(world, gateWallY, 0f);
            AddWall(world, "Maze Wall A", new Vector2(-1.5f * flip, 1.25f), new Vector2(6f, 0.5f));
            AddWall(world, "Maze Wall B", new Vector2(1.5f * flip, 3.25f), new Vector2(6f, 0.5f));
            AddExit(world, new Vector2(2.5f * flip, 4.5f));
            AddPlayer(world, new Vector2(0f, -4f));
        }

        AddShadowGate(mine, new Vector2(0f, gateWallY), mineLight);
        AddShadowGate(parallel, new Vector2(0f, gateWallY), parallelLight);

        AddSwitch(mine, new Vector2(-3f, -3.5f), Yellow, mineLight);

        FinishStage(stage, 2);
    }

    // ======================================================================
    //  공통: 스테이지 시작 / 마무리
    // ======================================================================

    private class World
    {
        public int index;          // 0 = 내 세계, 1 = 평행세계
        public Transform root;
        public Camera camera;
        public PlayerController player;
        public GameObject dimOverlay;
    }

    private class Stage
    {
        public World[] worlds = new World[2];
        public GameManager gameManager;
        public PlayerSwitcher switcher;
        public Text controlText;
        public Text clearSubText;
    }

    // 빈 씬을 만들고 조명, 게임 매니저, 두 세계의 방과 카메라, UI를 배치한다
    // dark가 true면 전체 조명을 끄고, 방 조명과 작은 빛들로만 보이게 한다
    private static Stage BeginStage(string stageLabel, string goalMessage, bool dark = false)
    {
        darkStage = dark;
        square = GetSquareSprite();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Stage stage = new Stage();

        GameObject lightObject = new GameObject("Global Light 2D");
        Light2D globalLight = lightObject.AddComponent<Light2D>();
        globalLight.lightType = Light2D.LightType.Global;
        globalLight.intensity = dark ? 0f : 1f;

        GameObject managerObject = new GameObject("Game Manager");
        stage.gameManager = managerObject.AddComponent<GameManager>();
        stage.switcher = managerObject.AddComponent<PlayerSwitcher>();

        stage.worlds[0] = CreateWorld(0, "내 세계", Vector2.zero, new Color(0.10f, 0.13f, 0.20f));
        stage.worlds[1] = CreateWorld(1, "평행세계", new Vector2(WorldOffsetX, 0f), new Color(0.17f, 0.10f, 0.20f));

        // 화면 분할: 왼쪽 절반 = 내 세계, 오른쪽 절반 = 평행세계
        stage.worlds[0].camera.rect = new Rect(0f, 0f, 0.5f, 1f);
        stage.worlds[1].camera.rect = new Rect(0.5f, 0f, 0.5f, 1f);
        stage.worlds[0].camera.gameObject.AddComponent<AudioListener>();

        // ---------- UI ----------
        GameObject canvasObject = new GameObject("Canvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();
        Transform canvasTransform = canvasObject.transform;

        CreateText(canvasTransform, "Goal Text", stageLabel + "  ·  " + goalMessage,
            34, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1600f, 60f), Color.white);
        CreateText(canvasTransform, "Guide Text", "WASD 이동  ·  E 스위치  ·  Tab 세계 전환  ·  R 다시 시작",
            30, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 50f), new Color(1f, 1f, 1f, 0.8f));
        CreateText(canvasTransform, "Mine Label", "내 세계",
            30, new Vector2(0.25f, 1f), new Vector2(0f, -100f), new Vector2(400f, 50f), MineColor);
        CreateText(canvasTransform, "Parallel Label", "평행세계",
            30, new Vector2(0.75f, 1f), new Vector2(0f, -100f), new Vector2(400f, 50f), ParallelColor);
        stage.controlText = CreateText(canvasTransform, "Control Text", "조작 중: 내 세계",
            32, new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(600f, 50f), new Color(1f, 0.9f, 0.4f));

        // 화면 가운데 구분선
        GameObject divider = new GameObject("Divider");
        divider.transform.SetParent(canvasTransform, false);
        Image dividerImage = divider.AddComponent<Image>();
        dividerImage.color = new Color(1f, 1f, 1f, 0.6f);
        dividerImage.raycastTarget = false;
        RectTransform dividerRect = divider.GetComponent<RectTransform>();
        dividerRect.anchorMin = new Vector2(0.5f, 0f);
        dividerRect.anchorMax = new Vector2(0.5f, 1f);
        dividerRect.sizeDelta = new Vector2(4f, 0f);
        dividerRect.anchoredPosition = Vector2.zero;

        // 클리어 UI (평소에는 꺼져 있다가 클리어 시 켜짐)
        GameObject clearUI = new GameObject("Clear UI");
        clearUI.transform.SetParent(canvasTransform, false);
        Image clearBackground = clearUI.AddComponent<Image>();
        clearBackground.color = new Color(0f, 0f, 0f, 0.7f);
        RectTransform clearRect = clearUI.GetComponent<RectTransform>();
        clearRect.anchorMin = Vector2.zero;
        clearRect.anchorMax = Vector2.one;
        clearRect.sizeDelta = Vector2.zero;
        CreateText(clearUI.transform, "Clear Text", "탈출 성공!",
            90, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1200f, 140f), new Color(0.5f, 1f, 0.6f));
        stage.clearSubText = CreateText(clearUI.transform, "Clear Sub Text", "",
            34, new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(1200f, 60f), Color.white);

        stage.gameManager.clearUI = clearUI;
        return stage;
    }

    // 컴포넌트끼리 연결하고, 씬을 저장하고, 빌드 목록에 등록한다
    private static void FinishStage(Stage stage, int stageNumber)
    {
        stage.switcher.players = new[] { stage.worlds[0].player, stage.worlds[1].player };
        stage.switcher.dimOverlays = new[] { stage.worlds[0].dimOverlay, stage.worlds[1].dimOverlay };
        stage.switcher.controlText = stage.controlText;

        // 다음 스테이지가 있으면 Enter로 넘어가고, 없으면 마지막 스테이지
        bool hasNext = stageNumber + 1 < StageNames.Length;
        stage.gameManager.nextSceneName = hasNext ? StageNames[stageNumber + 1] : "";
        stage.clearSubText.text = hasNext
            ? "Enter: 다음 스테이지   ·   R: 다시 하기"
            : "준비된 스테이지를 모두 탈출했습니다   ·   R: 다시 하기";

        Directory.CreateDirectory(SceneFolder);
        string path = SceneFolder + StageNames[stageNumber] + ".unity";
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        RegisterBuildScenes();

        Debug.Log(StageNames[stageNumber] + " 씬 생성 완료: " + path);
    }

    // ======================================================================
    //  공통: 세계와 부품 만들기
    // ======================================================================

    // 세계 하나의 뼈대(카메라, 바깥 벽, 어둡게 덮는 판)를 만든다
    private static World CreateWorld(int index, string worldName, Vector2 origin, Color backgroundColor)
    {
        World world = new World();
        world.index = index;
        world.root = new GameObject("World " + index + " (" + worldName + ")").transform;
        world.root.position = origin;

        GameObject cameraObject = new GameObject("Camera " + index);
        cameraObject.transform.SetParent(world.root, false);
        cameraObject.transform.localPosition = new Vector3(0f, 0f, -10f);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 6.5f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = backgroundColor;
        world.camera = camera;

        // 바닥 (조명을 받는 판. 어두운 세계에서는 바닥과 벽이 함께 검게 보인다)
        CreateBox(world.root, "Floor", Vector2.zero, new Vector2(14f, 14f), backgroundColor, -10);

        // 바깥 벽 (방 안쪽 크기: 가로 9, 세로 11)
        AddWall(world, "Wall Top", new Vector2(0f, 5.75f), new Vector2(10f, 0.5f));
        AddWall(world, "Wall Bottom", new Vector2(0f, -5.75f), new Vector2(10f, 0.5f));
        AddWall(world, "Wall Left", new Vector2(-4.75f, 0f), new Vector2(0.5f, 12f));
        AddWall(world, "Wall Right", new Vector2(4.75f, 0f), new Vector2(0.5f, 12f));

        // 조작 중이 아닐 때 이 세계를 어둡게 덮는 판
        world.dimOverlay = CreateBox(world.root, "Dim Overlay", Vector2.zero, new Vector2(14f, 14f), new Color(0f, 0f, 0f, 0.55f), 100);

        return world;
    }

    private static void AddWall(World world, string name, Vector2 localPosition, Vector2 size)
    {
        GameObject wall = CreateBox(world.root, name, localPosition, size, WallColor, 0);
        wall.AddComponent<BoxCollider2D>();
    }

    // 방을 가로지르는 벽을 만들되, doorX 위치에 문 하나 크기의 틈을 남긴다
    private static void AddDivider(World world, float y, float doorX)
    {
        const float innerLeft = -4.5f;
        const float innerRight = 4.5f;
        float gapLeft = doorX - DoorWidth / 2f;
        float gapRight = doorX + DoorWidth / 2f;

        float leftWidth = gapLeft - innerLeft;
        if (leftWidth > 0.01f)
        {
            AddWall(world, "Divider Left", new Vector2(innerLeft + leftWidth / 2f, y), new Vector2(leftWidth, 0.5f));
        }

        float rightWidth = innerRight - gapRight;
        if (rightWidth > 0.01f)
        {
            AddWall(world, "Divider Right", new Vector2(gapRight + rightWidth / 2f, y), new Vector2(rightWidth, 0.5f));
        }
    }

    private static LinkedDoor AddDoor(World world, Vector2 localPosition, Color color, bool startsOpen)
    {
        GameObject doorObject = CreateBox(world.root, "Linked Door", localPosition, new Vector2(DoorWidth, 0.5f), color, 1);
        doorObject.AddComponent<BoxCollider2D>();
        LinkedDoor door = doorObject.AddComponent<LinkedDoor>();
        door.startOn = startsOpen;
        return door;
    }

    // 방 전체를 비추는 조명을 만든다 (반전 연결 대상)
    private static LinkedLight AddRoomLight(World world, bool startsOn)
    {
        Light2D roomLight = AddGlow(world.root, "Room Light", Vector2.zero, Color.white, 10f, startsOn ? 1f : 0f);
        roomLight.pointLightInnerRadius = 9f;

        LinkedLight linkedLight = roomLight.gameObject.AddComponent<LinkedLight>();
        linkedLight.roomLight = roomLight;
        linkedLight.startOn = startsOn;
        return linkedLight;
    }

    // 자기 세계가 밝으면 닫히고 어두우면 열리는 문
    private static void AddShadowGate(World world, Vector2 localPosition, LinkedLight worldLight)
    {
        GameObject gateObject = CreateBox(world.root, "Shadow Gate", localPosition, new Vector2(DoorWidth, 0.5f), GateColor, 1);
        gateObject.AddComponent<BoxCollider2D>();
        ShadowGate gate = gateObject.AddComponent<ShadowGate>();
        gate.worldLight = worldLight;
    }

    // 주변만 비추는 작은 점 조명
    private static Light2D AddGlow(Transform parent, string name, Vector2 localPosition, Color color, float radius, float intensity)
    {
        GameObject glowObject = new GameObject(name);
        glowObject.transform.SetParent(parent, false);
        glowObject.transform.localPosition = localPosition;

        Light2D glow = glowObject.AddComponent<Light2D>();
        glow.lightType = Light2D.LightType.Point;
        glow.color = color;
        glow.intensity = intensity;
        glow.pointLightInnerRadius = 0f;
        glow.pointLightOuterRadius = radius;
        glow.targetSortingLayers = SortingLayer.layers.Select(layer => layer.id).ToArray(); // 모든 레이어를 비춘다
        return glow;
    }

    // 두 물체를 서로의 짝으로 연결 (반전 연결)
    private static void Pair(LinkedObject a, LinkedObject b)
    {
        a.pair = b;
        b.pair = a;
    }

    private static void AddSwitch(World world, Vector2 localPosition, Color color, LinkedObject target)
    {
        GameObject switchObject = CreateBox(world.root, "Link Switch", localPosition, new Vector2(0.7f, 0.7f), color, 1);
        BoxCollider2D switchCollider = switchObject.AddComponent<BoxCollider2D>();
        switchCollider.isTrigger = true;
        LinkSwitch linkSwitch = switchObject.AddComponent<LinkSwitch>();
        linkSwitch.target = target;

        // 어두운 스테이지에서는 스위치 위치를 알 수 있게 약하게 빛난다
        if (darkStage)
        {
            AddGlow(world.root, "Switch Glow", localPosition, color, 1.2f, 0.8f);
        }
    }

    private static void AddExit(World world, Vector2 localPosition)
    {
        GameObject exitObject = CreateBox(world.root, "Exit", localPosition, new Vector2(2f, 1.5f), new Color(0.3f, 0.9f, 0.45f, 0.8f), 0);
        BoxCollider2D exitCollider = exitObject.AddComponent<BoxCollider2D>();
        exitCollider.isTrigger = true;
        ExitZone exitZone = exitObject.AddComponent<ExitZone>();
        exitZone.worldIndex = world.index;

        // 어두운 스테이지에서는 출구가 어둠 속에서도 빛난다
        if (darkStage)
        {
            AddGlow(world.root, "Exit Glow", localPosition, new Color(0.4f, 1f, 0.55f), 1.6f, 0.9f);
        }
    }

    private static void AddPlayer(World world, Vector2 localPosition)
    {
        Color color = world.index == 0 ? MineColor : ParallelColor;
        GameObject playerObject = CreateBox(world.root, "Player " + world.index, localPosition, new Vector2(0.8f, 0.8f), color, 5);
        Rigidbody2D playerRigidbody = playerObject.AddComponent<Rigidbody2D>();
        playerRigidbody.gravityScale = 0f;
        playerRigidbody.freezeRotation = true;
        playerRigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        playerRigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
        playerObject.AddComponent<BoxCollider2D>();
        PlayerController player = playerObject.AddComponent<PlayerController>();
        player.worldIndex = world.index;
        world.player = player;

        // 어두운 스테이지에서는 플레이어 주변만 살짝 보인다
        if (darkStage)
        {
            AddGlow(playerObject.transform, "Player Glow", Vector2.zero, Color.white, 1.8f, 0.9f);
        }
    }

    // 네모 스프라이트 하나를 만들어 위치·크기·색을 지정한다
    private static GameObject CreateBox(Transform parent, string name, Vector2 localPosition, Vector2 size, Color color, int sortingOrder)
    {
        GameObject box = new GameObject(name);
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPosition;
        box.transform.localScale = new Vector3(size.x, size.y, 1f);

        SpriteRenderer spriteRenderer = box.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = square;
        spriteRenderer.color = color;
        spriteRenderer.sortingOrder = sortingOrder;

        // 조명의 영향을 받도록 Lit 재질을 지정한다
        if (litMaterial == null)
        {
            litMaterial = AssetDatabase.LoadAssetAtPath<Material>(LitMaterialPath);
            if (litMaterial == null)
            {
                Debug.LogWarning("Sprite-Lit-Default 재질을 찾지 못했습니다. 어둠 표현이 동작하지 않을 수 있습니다.");
            }
        }
        if (litMaterial != null)
        {
            spriteRenderer.sharedMaterial = litMaterial;
        }
        return box;
    }

    private static Text CreateText(Transform parent, string name, string content, int fontSize,
        Vector2 anchor, Vector2 anchoredPosition, Vector2 size, Color color)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);

        Text text = textObject.AddComponent<Text>();
        text.text = content;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        return text;
    }

    // 1x1 크기의 흰색 네모 스프라이트를 준비한다 (없으면 새로 만든다)
    private static Sprite GetSquareSprite()
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        if (sprite != null)
        {
            return sprite;
        }

        Directory.CreateDirectory("Assets/Sprites");

        Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[16];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = Color.white;
        }
        texture.SetPixels(pixels);
        texture.Apply();
        File.WriteAllBytes(SpritePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(SpritePath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 4f; // 4픽셀 = 1유닛 → 스케일 1이 1x1 크기
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
    }

    // 빌드 목록을 "스테이지 순서대로 + 그 밖의 기존 씬" 으로 정리한다
    // (R 재시작과 다음 스테이지 이동은 씬이 빌드 목록에 있어야 동작한다)
    private static void RegisterBuildScenes()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();

        foreach (string stageName in StageNames)
        {
            string path = SceneFolder + stageName + ".unity";
            if (File.Exists(path))
            {
                scenes.Add(new EditorBuildSettingsScene(path, true));
            }
        }

        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
        {
            if (!scenes.Any(scene => scene.path == existing.path))
            {
                scenes.Add(existing);
            }
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
