using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 에디터 전용 도구: 상단 메뉴 ParallelEscape > 스테이지 전체 만들기 로 모든 씬을 코드로 만든다
//  - Title (제목 + 도입 이야기) → Stage0, Stage1, ... → Ending
//  - 각 스테이지는 Build...() 메서드 하나로 정의되고, 순서는 StageBuilders 배열이 정한다
//  - 공통 부품(벽, 문, 출구, 구덩이, UI)은 아래쪽 Add...() 메서드를 재사용한다
//
// 게임 컨셉: 렌더링이 깨진 "내가 만들던 게임" 속. 세상은 완전한 암흑이고,
//            소리(발소리, 손뼉)가 닿은 곳의 윤곽만 잠깐 떠오른다 (에코로케이션)
//
// 좌표: 판정(이동, 충돌, 에코 반사)은 XY 평면 위의 2D 물리로 하고, 화면은 3D로 그린다
//       바닥은 z = 0 평면이고, 카메라 쪽(-Z)이 "위"다. 높이 h 인 물체는 z = 0 ~ -h 에 놓인다
// (게임 실행에는 포함되지 않는 Editor 폴더의 스크립트)
public static class StageBuilder
{
    private const string SceneFolder = "Assets/Scenes/";

    // 자기소개 (엔딩 크레딧, 데이터 조각)
    private const string PlayerName = "강민재";
    private const string StudentId = "20224058";

    // 이 배열 순서대로 Stage0, Stage1, ... 씬이 만들어진다
    // 스테이지를 끼워 넣을 때는 여기에 한 줄만 추가하면 번호, 제목, 다음 스테이지 연결이 자동으로 맞춰진다
    private static readonly System.Action[] StageBuilders =
    {
        BuildMaze,      // 첫 소리: 위에서 떨어져 들어온 뒤, 손뼉으로 보이지 않는 미로 빠져나가기 (튜토리얼과 합침)
        BuildFreeze,    // 음파 동결: 소리를 굳혀 구덩이 건너기 + 데이터 "이름"
        BuildReflector, // 회전 반사판: 소리를 꺾어 숨은 센서를 맞혀 문 열기
        BuildFrequency, // 주파수 조절: 저음으로 벽 너머 전선 보기, 고음으로 유리 깨기 + 데이터 "2022"
        BuildCores,     // 종합 맵: 4구역마다 배운 기믹 하나 + 구역별 GC 드론 + 내 데이터 4조각 → 탈출 버튼 → 엔딩
    };

    private static int currentStageIndex; // 지금 만들고 있는 스테이지 번호
    private static bool buildingStage;    // 스테이지 씬을 만드는 중인지 (실습실 등 다른 씬과 구분)

    private static string SceneName(int index)
    {
        return "Stage" + index;
    }

    private const string TitleSceneName = "Title";
    private const string IntroLabSceneName = "IntroLab";     // 인트로 컷신: 실습실 → 크래시 → 빨려 들어감
    private const string AwakeningSceneName = "Awakening";   // 게임 속에서 눈을 뜬 뒤의 이야기
    private const string EndingLabSceneName = "EndingLab";   // 엔딩 컷신: 모니터 밖으로 → 아침의 실습실

    // ---------- 이야기 ----------
    private static readonly string[] IntroLines =
    {
        "기말 과제로 만들던 게임.\n소리로만 세상을 보는 게임이었다.",
    };

    // 실습실 컷신 뒤: 게임 속에서 눈을 뜬다
    private static readonly string[] AwakeningLines =
    {
        "눈을 떠 보니, 내가 만들던 게임 안이었다.",
        "아무것도 보이지 않는다.",
        "손뼉을 치자, 소리가 닿은 곳의 윤곽만 떠올랐다.",
        "이 게임을 다시 빌드해야 나갈 수 있다.\n흩어진 내 데이터를 찾아서.",
    };


    // ---------- 크기와 색 ----------
    private const float DoorWidth = 2f;
    private const float WallHeight = 2.2f;   // 벽 높이 (1인칭 눈높이보다 높아야 벽 너머가 안 보인다)
    private const float EyeHeight = 0.85f;   // 1인칭 카메라 높이
    private const float RoomPitch = 12f;     // 다음 방은 위쪽으로 이만큼 떨어진 곳에 있는 것처럼 보인다

    private static readonly Color Orange = new Color(1.00f, 0.62f, 0.15f);
    private static readonly Color Blue = new Color(0.30f, 0.60f, 1.00f);
    private static readonly Color Yellow = new Color(1.00f, 0.90f, 0.35f);
    private static readonly Color WallTint = new Color(0.45f, 0.48f, 0.55f);
    private static readonly Color FloorTint = new Color(0.22f, 0.23f, 0.27f);
    private static readonly Color PassageDoorColor = new Color(0.62f, 0.50f, 0.34f);

    // ---------- 에셋 경로 ----------
    private const string MaterialFolder = "Assets/Materials/Generated/";
    private const string LitMaterialPath = MaterialFolder + "BaseLit.mat";
    private const string GlowMaterialPath = MaterialFolder + "EchoGlow.mat";
    private const string BloomProfilePath = "Assets/Settings/StageVolume.asset";

    private static Material litMaterial;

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

        litMaterial = GetLitMaterial();

        // 스테이지 수가 줄었으면 남은 예전 씬(예: Stage5)을 지운다 → 빌드 목록에 끼어들지 않게
        for (int i = StageBuilders.Length; File.Exists(SceneFolder + SceneName(i) + ".unity"); i++)
        {
            AssetDatabase.DeleteAsset(SceneFolder + SceneName(i) + ".unity");
        }

        // 마지막 스테이지부터 거꾸로 만든다: 스테이지 N 을 만들 때 N+1 씬이 이미 있어야
        // 그 겉모습을 복사해서 "다음 방 미리보기"를 만들 수 있다
        buildingStage = true;
        for (int i = StageBuilders.Length - 1; i >= 0; i--)
        {
            currentStageIndex = i;
            StageBuilders[i]();
        }
        buildingStage = false;

        BuildTitleScene();
        BuildIntroLabScene();
        BuildAwakeningScene();
        BuildEndingLabScene();
        RegisterBuildScenes();

        EditorSceneManager.OpenScene(SceneFolder + TitleSceneName + ".unity");
        Debug.Log("스테이지 전체 생성 완료");
    }

    // 시작 연출: 모니터 속으로 빨려 들어온 뒤 위에서 "쿵" 떨어진다 (첫 스테이지)
    private static void AddSpawnDrop(Stage stage)
    {
        World world = stage.world;
        SpawnDrop drop = world.player.gameObject.AddComponent<SpawnDrop>();
        drop.player = world.player;
        drop.cam = world.camera.GetComponent<FirstPersonCamera>();
        drop.echo = stage.echo;
        drop.thudClip = LoadClip("land_thud");
        drop.whooshClip = LoadClip("drop_whoosh");
        Transform ceilingObject = world.root.Find("Ceiling");
        drop.ceiling = ceilingObject != null ? ceilingObject.gameObject : null;
        GameObject flashObject = new GameObject("Drop Flash");
        flashObject.transform.SetParent(stage.canvas, false);
        drop.flash = flashObject.AddComponent<Image>();
        drop.flash.color = Color.white; // 하얀 화면에서 시작
        drop.flash.raycastTarget = false;
        RectTransform flashRect = drop.flash.rectTransform;
        flashRect.anchorMin = Vector2.zero;
        flashRect.anchorMax = Vector2.one;
        flashRect.offsetMin = flashRect.offsetMax = Vector2.zero;
    }

    // 스테이지 0: 보이지 않는 미로 (6 x 7 칸, 칸 하나 = 가로 1.5, 세로 약 1.57)
    // 막다른 칸 바닥에는 구덩이가 있다 → 소리로 확인하지 않고 막 들어가면 떨어져서 처음으로 돌아간다
    // 벽과 구덩이 위치는 아래 표에 직접 적혀 있다 (숫자를 고치면 미로가 바뀐다)
    private static void BuildMaze()
    {
        Stage stage = BeginStage("보이지 않는 미로를 빠져나가기");
        AddMonologue(stage, "보이지 않는다. 하지만 들린다.\n손뼉이 닿은 곳만, 길이 그려진다.", false);
        stage.tip = "- 손뼉: 소리가 닿은 곳의 윤곽만 잠깐 보인다\n- 막막하면 갈림길에서 멈추고 손뼉을 쳐 길을 확인";
        World world = stage.world;

        // 가로벽 (칸과 칸 사이를 위아래로 막는 벽, 크기 1.8 x 0.3)
        Vector2[] horizontalWalls =
        {
            new Vector2(2.25f, -3.929f),
            new Vector2(3.75f, -3.929f),
            new Vector2(-0.75f, -3.929f),
            new Vector2(-2.25f, -2.357f),
            new Vector2(0.75f, -2.357f),
            new Vector2(2.25f, -2.357f),
            new Vector2(-3.75f, -0.786f),
            new Vector2(-0.75f, -0.786f),
            new Vector2(3.75f, -0.786f),
            new Vector2(-0.75f, 0.786f),
            new Vector2(0.75f, 0.786f),
            new Vector2(2.25f, 0.786f),
            new Vector2(3.75f, 2.357f),
            new Vector2(2.25f, 3.929f)
        };
        // 세로벽 (칸과 칸 사이를 좌우로 막는 벽, 크기 0.3 x 1.87)
        Vector2[] verticalWalls =
        {
            new Vector2(-3.0f, -4.714f),
            new Vector2(-1.5f, -3.143f),
            new Vector2(-1.5f, -1.571f),
            new Vector2(1.5f, -1.571f),
            new Vector2(-3.0f, 0.0f),
            new Vector2(-1.5f, 0.0f),
            new Vector2(1.5f, 0.0f),
            new Vector2(-3.0f, 1.571f),
            new Vector2(-1.5f, 1.571f),
            new Vector2(1.5f, 1.571f),
            new Vector2(-3.0f, 3.143f),
            new Vector2(-1.5f, 3.143f),
            new Vector2(0.0f, 3.143f),
            new Vector2(1.5f, 3.143f)
        };
        // 막다른 칸의 구덩이 (크기 1.125 x 1.18)
        Vector2[] deadEndPits =
        {
            new Vector2(-3.75f, -4.714f),
            new Vector2(3.75f, -4.714f),
            new Vector2(-3.75f, 0.0f),
            new Vector2(-0.75f, 0.0f)
        };

        foreach (Vector2 position in horizontalWalls)
        {
            AddWall(world, "Maze Wall", position, new Vector2(1.8f, 0.3f));
        }
        foreach (Vector2 position in verticalWalls)
        {
            AddWall(world, "Maze Wall", position, new Vector2(0.3f, 1.871f));
        }
        // 막다른 길: 구덩이 대신 버려진 기계들 (AI 3D 소품을 보여 주는 자리)
        //  소품은 칸 안쪽 벽에 붙이고 앞면이 입구(플레이어가 오는 쪽)를 보게 한다. yaw: 0 = 북쪽(+Y)을 봄, 180 = 남쪽, -90 = 동쪽, 90 = 서쪽
        //  [0] 왼쪽 아래: 입구 북쪽 / [1] 오른쪽 아래: 입구 서쪽 / [2] 왼쪽 가운데: 입구 북쪽 / [3] 가운데: 입구 동쪽
        List<GameObject> showcase = new List<GameObject>
        {
            AddProp(world, "server_rack", deadEndPits[0] + new Vector2(0f, -0.35f), 1.4f, 0f),
            AddProp(world, "chair", deadEndPits[0] + new Vector2(0.4f, 0.1f), 0.55f, 160f),
            AddProp(world, "desk_set", deadEndPits[1] + new Vector2(0.3f, 0f), 0.8f, 90f),
            AddProp(world, "chair", deadEndPits[1] + new Vector2(-0.2f, 0f), 0.55f, -90f),
            AddProp(world, "server_rack", deadEndPits[2] + new Vector2(0f, -0.35f), 1.4f, 0f),
            AddProp(world, "chair", deadEndPits[2] + new Vector2(-0.4f, 0.15f), 0.55f, 200f),
            AddProp(world, "server_rack", deadEndPits[3] + new Vector2(-0.35f, 0f), 1.4f, -90f),
            AddProp(world, "chair", deadEndPits[3] + new Vector2(0.1f, 0.4f), 0.55f, 120f),
        };
        foreach (GameObject item in showcase)
        {
            if (item != null) item.AddComponent<ShowcaseProp>(); // 가까이 가면 무슨 물건인지 보이게
        }
        AddMemo(stage, new Vector2(-2.25f, -1.571f), 0); // 숨은 메모 1/3: 정답 길 위의 칸

        AddExit(world, new Vector2(0.85f, 5.25f));
        AddPlayer(stage, new Vector2(0f, -4.714f));
        AddSpawnDrop(stage);

        // 첫 손뼉 안내: 독백이 끝나고 첫 손뼉을 칠 때까지 가운데 아래에서 깜빡인다
        FirstClapPrompt clapPrompt = new GameObject("First Clap Prompt").AddComponent<FirstClapPrompt>();
        clapPrompt.echo = stage.echo;
        clapPrompt.label = CreateText(stage.canvas, "First Clap Text", "클릭  손뼉  ·  소리가 닿은 곳만 보인다", 28,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -130f), new Vector2(900f, 50f), Color.white);

        FinishStage(stage);
    }

    // 스테이지 2: 음파 동결
    // 구덩이가 두 줄 (가운데에 쉴 수 있는 땅). 손뼉이 퍼지는 순간 우클릭하면 소리가 굳어 4초짜리 발판이 된다
    //  - 굳히기는 3번까지 (떨어지면 다시 채워진다) → 아무 데서나 남발할 수 없다
    //  - 데이터 조각은 두 번째 구덩이 위 허공에 떠 있다 → 굳은 소리의 호가 그 위를 지나가도록 손뼉 위치를 골라야 한다
    //    (예: 가운데 땅 (-1, 0.5) 에서 손뼉 → 반경 약 4 에서 굳히면 (2.9,1.2) → 데이터 (2.5,2.4) → (1.5,3.6) 로 이어지는 호)
    private static void BuildFreeze()
    {
        Stage stage = BeginStage("구덩이 너머 기억 조각 되찾기");
        stage.guideText.text = "우클릭 굳히기";
        AddMonologue(stage, "소리는 흘러가 버린다.\n붙잡을 수만 있다면, 그 위를 걸을 수 있을 텐데.", false);
        stage.tip = "- 굳히기: 손뼉을 치고, 물결이 구덩이 위를 지날 때 우클릭 → 그 자리에 발판\n- 굳히기는 횟수가 정해져 있다. 떨어지면 다시 채워진다";
        World world = stage.world;

        stage.echo.freezeCharges = 3;
        stage.echo.freezeDuration = 4f;

        AddPit(world, new Vector2(0f, -1.4f), new Vector2(9f, 2.4f)); // 첫 번째 구덩이: y -2.6 ~ -0.2
        AddPit(world, new Vector2(0f, 2.4f), new Vector2(9f, 2.4f));  // 두 번째 구덩이: y 1.2 ~ 3.6 (사이 땅 -0.2 ~ 1.2)
        AddDataFragment(stage, new Vector2(2.5f, 2.4f), "기억: 새벽 3시, 실습실");
        // 컴퓨터실 소품 (가운데 땅은 손뼉 칠 자리라 비워 둔다)
        AddDeskSpot(world, new Vector2(-4f, -4.4f), -90f);
        AddDeskSpot(world, new Vector2(4f, -4.4f), 90f);
        AddDeskSpot(world, new Vector2(4f, 4.6f), 90f);

        AddExit(world, new Vector2(0.85f, 5.25f));
        AddPlayer(stage, new Vector2(0f, -4.5f));

        FinishStage(stage);
    }

    // 스테이지 3: 소리 골짜기와 반사판
    //
    //   y  5.5 ┌───────────────────────────┐
    //          │ 서버랙   [출구]        ┊유리장┊ │  ← 센서는 낮은 유리장 안 (보이지만 들어갈 수 없다). 아래 창으로만 소리가 들어간다
    //   y  2.5 │                      └─창─┘ │
    //   y  2.2 │▒▒[다리]▒▒▒▒▒ R2 ▒▒▒▒▒▒▒▒ R1 ▒│  ← 골짜기 B: 방을 가로로 끊는다. 건너려면 다리가 필요하다
    //   y  1.0 │            ▒▒▒          ▓기둥▓│  ← 골짜기 A 아래는 기둥 (창으로 곧장 치는 길 차단)
    //          │            ▒C▒                │  ← 골짜기 C: 끝에서 손뼉 → R2 → R1 → 창 → 센서 → 다리가 놓인다
    //   y -1.2 │              ↑손뼉               │
    //   y -5.5 └────────[시작]──────────────────┘
    //
    //  목표가 눈에 보이게: 빨간 골짜기가 출구 쪽을 막고 있고, 건너편 유리장 안에 센서(마이크)가 보인다
    //  → 센서에 소리를 보내면 다리가 놓인다. 센서 앞(창 아래)도 골짜기라 직접 칠 수 없고, 골짜기를 따라 소리를 꺾어야 한다
    //  - R2 (0.6, 1.6): 북쪽 → 동쪽 = 45도 (시작 0도, E 한 번),  R1 (3.75, 1.6): 동쪽 → 북쪽 = 45도 (시작 135도, E 두 번)
    private static void BuildReflector()
    {
        Stage stage = BeginStage("골짜기 너머로 탈출하기");
        stage.guideText.text = "E 반사판";
        AddMonologue(stage, "사람은 건널 수 없는 골짜기도, 소리는 건넌다.\n소리가 닿으면, 길이 열린다.", false);
        stage.tip = "- 반사판: 가까이에서 E 로 45°씩 돌린다\n- 센서: 반사판 두 개를 차례로 거친 소리만 받는다\n- 돌린 뒤 줄기가 초록이 되면, 첫 반사판 앞에서 손뼉";
        World world = stage.world;

        // 골짜기: B(방을 가로로 끊음) + A(창 아래)
        AddPit(world, new Vector2(-0.675f, 1.6f), new Vector2(7.65f, 2.0f));   // B: x -4.5 ~ 3.15, y 0.6 ~ 2.6 (점프 거리 1.2 로는 못 건너게 폭 2.0)
        AddPit(world, new Vector2(3.825f, 1.55f), new Vector2(1.35f, 1.9f));   // A: x 3.15 ~ 4.5, y 0.6 ~ 2.5 (창 아래, 골짜기와 이어짐)

        // 센서: 골짜기 건너편 바닥에 그대로 둔다 (예전 낮은 상자 벽 "유리장"은 어색하다는 피드백으로 뺌.
        //  센서는 반사판을 거친 소리에만 반응하므로 벽이 없어도 직접 손뼉으로는 풀리지 않는다)
        GameObject sensorObject = CreateModelDevice(world.root, "Sound Sensor", "mic", new Vector2(3.75f, 3.9f), new Vector2(0.5f, 0.3f), Yellow,
            Quaternion.Euler(0f, 0f, 180f) * Quaternion.Euler(-90f, 0f, 0f), 0.9f, false); // 마이크가 아래쪽(창)을 본다
        SoundSensor sensor = sensorObject.AddComponent<SoundSensor>();
        sensor.gates = new SafeGate[0];
        sensor.echo = stage.echo;
        sensor.requiredReflections = 2; // 반사판 두 개를 차례로 거친 소리만 (오른쪽 하나만 돌려도 풀리던 문제)
        sensor.holdTime = 0f;
        sensor.beaconClip = LoadClip("core_ping");
        sensor.activateMessage = "센서 작동: 골짜기에 다리가 놓였다";
        sensor.activateClip = LoadClip("build_success");
        sensor.objectiveKey = "sensor";

        // 소리 다리: 골짜기 B 왼쪽에 놓인다 (x -3.2 ~ -1.8)
        GameObject bridgeObject = CreateBox(world.root, "Sound Bridge", new Vector2(-2.5f, 1.6f), new Vector2(1.1f, 2.6f), new Color(0.4f, 0.9f, 1f), 0.08f);
        AttachBridgeModel(bridgeObject, new Vector2(1.1f, 2.6f)); // 다리 모델 한 칸 (폭 1.1, 골짜기 2.0 을 넉넉히 덮는 길이 2.6)
        bridgeObject.AddComponent<BoxCollider2D>().isTrigger = true;
        SensorBridge bridge = bridgeObject.AddComponent<SensorBridge>();
        bridge.echo = stage.echo;
        sensor.bridges = new[] { bridge };

        // 반사판 (정답은 둘 다 45도)
        // 둘 다 골짜기 앞 바닥(남쪽 기슭)에 선다: R2 → 동쪽으로 기슭을 따라 → R1 → 북쪽으로 골짜기 위를 건너 창으로
        SoundReflector r2 = AddReflector(world, new Vector2(0.6f, 0.2f), 0f);
        r2.previewIncoming = Vector2.up;       // R2: 남쪽에서 손뼉
        SoundReflector r1 = AddReflector(world, new Vector2(3.75f, 0.2f), 135f);
        r1.previewIncoming = Vector2.right;    // R1: 기슭을 따라 동쪽으로 들어온다
        r1.linkedSensors = r2.linkedSensors = new[] { sensor }; // 센서가 작동하면 반사판은 조용해진다
        r1.feeder = r2; // R1 은 R2 에서 꺾여 온 소리를 받는다

        // 장식: 벽에 붙은 부서진 서버실
        AddProp(world, "server_rack", new Vector2(4.05f, -5.05f), 1.6f, 0f);
        AddProp(world, "server_rack", new Vector2(3.2f, -5.05f), 1.6f, 0f);
        AddDeskSpot(world, new Vector2(4f, -2.8f), 90f);
        AddDeskSpot(world, new Vector2(-4f, -3.5f), -90f);
        AddProp(world, "server_rack", new Vector2(-4.05f, 5.05f), 1.6f, 180f);
        AddProp(world, "server_rack", new Vector2(-3.2f, 5.05f), 1.6f, 180f);
        AddDeskSpot(world, new Vector2(1.5f, 5.15f), 180f);
        AddMemo(stage, new Vector2(-1.5f, -2.5f), 1); // 숨은 메모 2/3: 시작 구역 왼쪽

        AddObjectives(stage, new[] { "aim", "sensor", "exit" }, new[] {
            "건너편 센서로 가는 길 잇기",
            "센서 깨우기",
            "골짜기를 건너 탈출" });

        AddExit(world, new Vector2(0.85f, 5.25f));
        AddPlayer(stage, new Vector2(0f, -4.5f));

        FinishStage(stage);
    }

    // 할 일 목록 (화면 왼쪽 위): 퍼즐의 의도를 단계별로 보여 준다. 끝난 단계는 [V], 지금 할 단계는 노란색
    // 힌트 목록: Tab 힌트 창 본문에 붙는다. 끝낸 단계와 지금 단계의 실마리만 보인다
    private static void AddObjectives(Stage stage, string[] keys, string[] lines)
    {
        ObjectiveList list = stage.questText.gameObject.AddComponent<ObjectiveList>();
        list.text = stage.questText;
        list.keys = keys;
        list.lines = lines;
        list.completeClip = LoadClip("core_ping");
        stage.hasObjectives = true;
    }

    // 낮은 벽 (유리장 등): 충돌과 소리 막기는 일반 벽과 같지만 높이가 낮아서 너머가 보인다
    private static void AddLowWall(World world, string name, Vector2 localPosition, Vector2 size, Color color)
    {
        GameObject wall = CreateBox(world.root, name, localPosition, size, color, 0.6f);
        wall.AddComponent<BoxCollider2D>();
        if (name.StartsWith("Glass")) AddSurfaceSound(wall, "echo_glass");
    }

    // 반사판 받침 기둥 (골짜기 위 반사판용): 보이기만 하고 밟을 수는 없다 (반사판 판 자체가 단단해서 올라설 수 없다)
    //  기둥 높이만큼 반사판 모델을 들어 올려서 기둥 위에 서 있게 한다
    private static void AddReflectorPillar(World world, SoundReflector reflector)
    {
        const float height = 0.35f;
        Vector2 position = reflector.transform.localPosition;
        GameObject pillar = CreateBox(world.root, "Reflector Pillar", position, new Vector2(0.55f, 0.55f), new Color(0.42f, 0.45f, 0.52f), height);
        GameObject cap = CreateBox(pillar.transform, "Pillar Cap", Vector2.zero, Vector2.one * 1.35f, new Color(0.42f, 0.45f, 0.52f), 0.05f); // 위쪽이 살짝 넓은 기둥 머리
        cap.transform.localPosition = new Vector3(0f, 0f, -height + 0.05f);
        Object.DestroyImmediate(cap.GetComponent<Tint>());
        Transform visual = reflector.transform.Find("Visual");
        if (visual != null) visual.localPosition += new Vector3(0f, 0f, -height); // -Z = 위
    }

    // 회전 반사판: 얇은 판. 2D 콜라이더(단단함)가 함께 돌아가서 소리가 꺾이는 방향이 바뀐다
    private static SoundReflector AddReflector(World world, Vector2 localPosition, float startAngle)
    {
        GameObject reflectorObject = CreateModelDevice(world.root, "Sound Reflector", "reflector", localPosition, new Vector2(1.4f, 0.15f), new Color(0.75f, 0.8f, 1f),
            Quaternion.Euler(-90f, 0f, 0f), 1.4f, true); // 판의 가로 폭을 1.4 에 맞춘다
        SoundReflector reflector = reflectorObject.AddComponent<SoundReflector>();
        reflector.turnClip = LoadClip("reflector_turn");
        AddSurfaceSound(reflectorObject, "echo_metal");
        reflector.angle = startAngle;
        reflectorObject.transform.localRotation = Quaternion.Euler(0f, 0f, startAngle);
        return reflector;
    }

    // 스테이지 4: 반사판 + 주파수 "세 개의 신호"
    //
    //   y  5.5 ┌──────────────────────────────────┐
    //          │   [주황]       [출구]  [파랑] [흰색]│  센서 3개 + 빛기둥 (색 = 필요한 주파수)
    //   y  4.4 │   ┄보라┄               ┊유리┊      │  주황: 보라 칸막이 뒤 / 파랑: 유리 뒤 / 흰색: 열려 있음
    //   y  3.6 ├──────────[다리 자리]────────────────┤
    //          │▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓│  큰 골짜기: 이 방의 손뼉은 짧아서(약 4.8) 건너편까지 안 닿는다
    //   y -2.3 ├──────────────────────────────────┤
    //          │   [Ro]               [Rb]         │  센서마다 바로 아래(남쪽)에 반사판 하나
    //          │┊유리┊데이터  [시작]          [Rw] │
    //   y -5.5 └──────────────────────────────────┘
    //
    //  규칙 하나: 반사판이 꺾은 줄기는 골짜기를 건너고, 내 소리의 색(주파수)을 그대로 싣는다
    //   - 주황: 저음 줄기 (보라 칸막이는 저음만 통과)
    //   - 파랑: 고음 줄기로 유리를 깨고 → 중음 줄기
    //   - 흰색: 고음 줄기
    private static void BuildFrequency()
    {
        Stage stage = BeginStage("세 개의 센서를 깨워 탈출하기");
        stage.guideText.text = "E 반사판  ·  1 2 3 소리 바꾸기";
        stage.tip = "- 소리 바꾸기: 1 발 구르기 · 2 손뼉 · 3 손가락 튕기기\n- 센서: 색이 곧 필요한 소리 (주황 1 · 파랑 2 · 흰색 3)\n- 보라 칸막이: 발 구르기만 통과한다\n- 유리: 가까이서 손가락 튕기기로 깬다\n- 반사판으로 꺾은 소리도 그 소리 그대로 날아간다";
        AddMonologue(stage, "손뼉만이 소리는 아니다.\n발을 구르면 울림이 벽을 넘고, 손가락을 튕기면 유리가 깨진다.", false);
        World world = stage.world;

        // 이 방의 손뼉은 짧다: 골짜기 건너편까지 직접 닿지 않는다 (반사판 줄기만 건너간다)
        stage.echo.lifetime = 0.8f;      // 중음 6 x 0.8 = 4.8
        stage.echo.lowLifetime = 1.2f;   // 저음 4 x 1.2 = 4.8
        stage.echo.highLifetime = 0.5f;  // 고음 9 x 0.5 = 4.5

        AddFrequencyUI(stage);

        Color thinTint = new Color(0.62f, 0.45f, 0.85f);   // 보라: 저음만 통과하는 칸막이 (구멍 뚫린 그릴)
        Color glassTint = new Color(0.75f, 0.95f, 1f);     // 유리

        // 골짜기: x -4.5 ~ 4.5, y -2.3 ~ 3.6
        AddPit(world, new Vector2(0f, 0.65f), new Vector2(9f, 5.9f));

        // ---------- 북쪽: 센서 3개 (모두 남쪽을 본다) ----------
        AddThinWall(world, "Thin Wall", new Vector2(-3.0f, 4.4f), new Vector2(1.2f, 0.15f), thinTint);            // x -3.6 ~ -2.4
        SoundSensor orange = AddFrequencySensor(stage, new Vector2(-3.0f, 5.0f), SoundFrequency.Low, null, "주황 센서 작동", 180f);

        AddGlassWall(stage, "Blue Case Glass", new Vector2(2.0f, 4.4f), new Vector2(1.2f, 0.15f), glassTint);     // x 1.4 ~ 2.6
        SoundSensor blue = AddFrequencySensor(stage, new Vector2(2.0f, 5.0f), SoundFrequency.Mid, null, "파랑 센서 작동", 180f);

        SoundSensor white = AddFrequencySensor(stage, new Vector2(3.9f, 5.0f), SoundFrequency.High, null, "흰색 센서 작동", 180f);

        // 소리 다리: 센서 3개의 신호가 모두 모여야 놓인다 (x -2.1 ~ -0.9)
        GameObject bridgeObject = CreateBox(world.root, "Sound Bridge", new Vector2(-1.5f, 0.65f), new Vector2(1.2f, 6.1f), new Color(0.4f, 0.9f, 1f), 0.08f);
        AttachBridgeModel(bridgeObject, new Vector2(1.2f, 6.1f));
        bridgeObject.AddComponent<BoxCollider2D>().isTrigger = true;
        SensorBridge bridge = bridgeObject.AddComponent<SensorBridge>();
        bridge.echo = stage.echo;
        bridge.requiredSignals = 3;
        bridge.ghostSize = new Vector2(1.2f, 6.1f); // 다리가 놓일 자리를 희미하게 보여 준다
        foreach (SoundSensor target in new[] { orange, blue, white })
        {
            target.pillar = true;       // 골짜기 건너편에서도 보이는 빛기둥
            target.caseRadius = 1.0f;   // 앞을 막은 보라 칸막이 / 유리도 원래 색으로 보인다
            target.beaconInterval = 2f;
            target.bridges = new[] { bridge };
        }

        // ---------- 남쪽: 센서마다 바로 아래에 반사판 (꺾인 줄기가 곧장 북쪽 센서로 간다) ----------
        SoundReflector orangeReflector = AddReflector(world, new Vector2(-3.0f, -3.0f), 45f);  // 주황용: 동쪽에서 손뼉 (정답 135도)
        orangeReflector.previewIncoming = Vector2.left;
        orangeReflector.linkedSensors = new[] { orange };
        SoundReflector blueReflector = AddReflector(world, new Vector2(2.0f, -3.0f), 90f);    // 파랑용: 서쪽에서 손뼉 (정답 45도)
        blueReflector.previewIncoming = Vector2.right;
        blueReflector.linkedSensors = new[] { blue };
        SoundReflector whiteReflector = AddReflector(world, new Vector2(3.9f, -4.3f), 0f);    // 흰색용: 서쪽에서 손뼉 (정답 45도)
        whiteReflector.previewIncoming = Vector2.right;
        whiteReflector.linkedSensors = new[] { white };

        // ---------- 데이터: 시작 옆 유리장 (가까우면 고음 손뼉이 닿는다 → 고음은 유리를 깬다) ----------
        AddWall(world, "Data Alcove North", new Vector2(-3.8f, -3.9f), new Vector2(1.4f, 0.2f));     // x -4.5 ~ -3.1. 방 벽과 같은 높이의 벽 → 구석의 움푹한 칸으로 보이게 (낮은 상자 벽은 어색하다는 피드백)
        AddGlassWall(stage, "Data Case Glass", new Vector2(-3.1f, -4.7f), new Vector2(0.15f, 1.6f), glassTint).objectiveKey = "glass_data"; // y -5.5 ~ -3.9
        AddDataFragment(stage, new Vector2(-3.8f, -4.7f), "기억: 빌드 버튼을 눌렀다");

        AddObjectives(stage, new[] { "glass_data", "data", "aim", "signal1", "signal2", "signal3", "bridge" }, new[] {
            "갇힌 기억 조각 꺼내기",
            "기억 조각 회수",
            "센서로 가는 길 잇기",
            "센서 3개 깨우기",
            "남은 센서 2개",
            "남은 센서 1개",
            "다리를 건너 탈출" });

        // 장식
        AddProp(world, "server_rack", new Vector2(2.2f, -5.05f), 1.6f, 0f);
        AddMemo(stage, new Vector2(-1.8f, -5.1f), 2); // 숨은 메모 3/3: 입구 문 왼쪽 벽 아래 (기믹 동선과 떨어진 곳. 예전 자리는 반사판 가는 길이라 퍼즐 중에 주워졌다)

        // 복선: 다리가 놓이고 잠시 뒤, 빨간 GC 스캔선이 건너편(북쪽)에서 플레이어 쪽으로 한 번 지나가며 버려진 의자를 지운다 (판정 없음)
        GameObject foreshadowObject = new GameObject("GC Foreshadow");
        GarbageCollector foreshadow = foreshadowObject.AddComponent<GarbageCollector>();
        foreshadow.drones = CreateGcDrones(world, 2);
        foreshadow.echo = stage.echo;
        foreshadow.foreshadow = true;
        foreshadow.scanSpeed = 3.5f;
        foreshadow.triggerBridge = bridge;
        foreshadow.deleteClip = LoadClip("crash");
        GameObject oldChair = AddProp(world, "chair", new Vector2(0.3f, 4.0f), 0.55f, 200f); // 다리 끝 근처: 남쪽에서 잘 보이는 자리
        if (oldChair != null)
        {
            oldChair.name = "버려진 의자";
            foreshadow.garbage = new[] { oldChair };
        }

        AddExit(world, new Vector2(0.85f, 5.25f));
        AddPlayer(stage, new Vector2(0f, -4.5f));

        FinishStage(stage);
    }

    // 주파수(1 발 구르기 · 2 손뼉 · 3 손가락 튕기기) 켜기 + 화면 아래 글자 + 가장자리 색 테두리
    private static void AddFrequencyUI(Stage stage)
    {
        stage.echo.humClip = LoadClip("stomp") ?? LoadClip("land_thud"); // 발 구르기 (stomp 파일이 아직 없으면 착지 쿵으로 대신)
        stage.echo.whistleClip = LoadClip("snap");                       // 손가락 튕기기 (snap 파일이 없으면 손뼉 소리로 대신)
        stage.echo.allowFrequency = true;
        stage.echo.frequencyText = CreateText(stage.canvas, "Frequency Text", "", 26,
            new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(800f, 50f), Color.white);
        // (가장자리 색 테두리는 뺐다: 화면이 복잡하다는 피드백. 주파수는 아래 글자 색으로만 보여 준다)
    }

    // 주파수 센서 (마이크): 색 = 필요한 주파수. 작동하면 gate 를 연다 (null 이면 문 없음). yaw: -90 = 동쪽, 180 = 남쪽을 본다
    private static SoundSensor AddFrequencySensor(Stage stage, Vector2 position, SoundFrequency frequency, SafeGate gate, string message, float yaw = -90f)
    {
        Color[] colors = { new Color(1f, 0.6f, 0.3f), new Color(0.4f, 0.75f, 1f), new Color(0.9f, 1f, 1f) };
        bool facesNorthSouth = Mathf.Abs(Mathf.DeltaAngle(yaw, 0f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(yaw, 180f)) < 1f;
        Vector2 size = facesNorthSouth ? new Vector2(0.5f, 0.3f) : new Vector2(0.3f, 0.5f);
        GameObject sensorObject = CreateModelDevice(stage.world.root, "Frequency Sensor", "mic", position, size, colors[(int)frequency],
            Quaternion.Euler(0f, 0f, yaw) * Quaternion.Euler(-90f, 0f, 0f), 0.9f, false);
        SoundSensor sensor = sensorObject.AddComponent<SoundSensor>();
        sensor.gates = gate != null ? new[] { gate } : new SafeGate[0];
        sensor.echo = stage.echo;
        sensor.requiredReflections = 0;
        sensor.holdTime = 0f;
        sensor.requireFrequency = true;
        sensor.requiredFrequency = frequency;
        sensor.activateMessage = message;
        sensor.activateClip = LoadClip("build_success");
        sensor.beaconClip = LoadClip("core_ping");
        return sensor;
    }

    // 얇은 칸막이 (보라, 낮음): 사람과 중음·고음은 막고 저음만 통과
    // 모양: 세로 살 9개 + 위아래 틀 → 소리가 빠져나갈 틈이 보이는 "그릴"
    private static void AddThinWall(World world, string name, Vector2 position, Vector2 size, Color color)
    {
        GameObject wall = CreateBox(world.root, name, position, size, color, 0.6f);
        Object.DestroyImmediate(wall.transform.Find("Visual").gameObject);
        bool alongX = size.x >= size.y;
        float length = alongX ? size.x : size.y;
        int slats = 9;
        for (int i = 0; i < slats; i++)
        {
            float t = -0.5f + (i + 0.5f) / slats;
            float w = 0.04f / length; // 살 두께 0.04
            AddUnitCube(wall.transform, "Visual Slat", alongX ? new Vector3(t, 0f, -0.3f) : new Vector3(0f, t, -0.3f),
                alongX ? new Vector3(w, 0.6f, 0.6f) : new Vector3(0.6f, w, 0.6f));
        }
        AddUnitCube(wall.transform, "Visual Rail Top", new Vector3(0f, 0f, -0.58f), new Vector3(1f, 1f, 0.04f));
        AddUnitCube(wall.transform, "Visual Rail Bottom", new Vector3(0f, 0f, -0.02f), new Vector3(1f, 1f, 0.04f));
        wall.AddComponent<BoxCollider2D>();
        wall.AddComponent<SoundPermeable>();
    }

    // 부모(크기만큼 늘어난 상자) 안에 단위 정육면체 조각 하나 (충돌 없음)
    private static void AddUnitCube(Transform parent, string name, Vector3 localPosition, Vector3 localScale)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        Object.DestroyImmediate(cube.GetComponent<Collider>());
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPosition;
        cube.transform.localScale = localScale;
        cube.GetComponent<MeshRenderer>().sharedMaterial = litMaterial;
    }

    // 유리벽 (낮음): 고음 손뼉에 깨진다
    private static GlassPanel AddGlassWall(Stage stage, string name, Vector2 position, Vector2 size, Color color)
    {
        GameObject glass = CreateBox(stage.world.root, name, position, size, color, 0.6f);
        // 유리판은 조금 얇게, 둘레에 창틀 (깨지면 판만 사라지고 틀은 남는다)
        bool alongX = size.x >= size.y;
        float length = alongX ? size.x : size.y;
        Transform pane = glass.transform.Find("Visual");
        pane.localScale = alongX ? new Vector3(1f, 0.4f, 0.52f) : new Vector3(0.4f, 1f, 0.52f);
        pane.localPosition = new Vector3(0f, 0f, -0.3f);
        float post = 0.06f / length;
        AddUnitCube(glass.transform, "Frame Post A", alongX ? new Vector3(-0.5f + post / 2f, 0f, -0.3f) : new Vector3(0f, -0.5f + post / 2f, -0.3f),
            alongX ? new Vector3(post, 1f, 0.6f) : new Vector3(1f, post, 0.6f));
        AddUnitCube(glass.transform, "Frame Post B", alongX ? new Vector3(0.5f - post / 2f, 0f, -0.3f) : new Vector3(0f, 0.5f - post / 2f, -0.3f),
            alongX ? new Vector3(post, 1f, 0.6f) : new Vector3(1f, post, 0.6f));
        AddUnitCube(glass.transform, "Frame Top", new Vector3(0f, 0f, -0.58f), new Vector3(1f, 1f, 0.04f));
        AddUnitCube(glass.transform, "Frame Bottom", new Vector3(0f, 0f, -0.02f), new Vector3(1f, 1f, 0.04f));
        glass.AddComponent<BoxCollider2D>();
        AttachWindowModel(glass, size, true);
        GlassPanel panel = glass.AddComponent<GlassPanel>();
        panel.echo = stage.echo;
        panel.breakClip = LoadClip("glass_break");
        AddSurfaceSound(glass, "echo_glass");
        return panel;
    }

    // ======================================================================
    //  마지막 스테이지: 종합 맵 (방 4칸 크기, 가로 18 x 세로 22)
    //  가운데 남북 통로(안전)를 따라 4구역이 붙어 있고, 구역마다 앞에서 배운 소리 하나가 있어야 내 데이터 조각을 얻는다
    //   SW 굳은 소리(동결) / SE 꺾이는 소리(반사판) / NW 발 구르기(보라 벽 너머 센서) / NE 손가락 튕기기(유리 깨기)
    //  구역마다 GC 드론이 자기 구역만 훑는다 (통로는 안전). 지워지면 구역 입구로 복구
    //  데이터 4개를 모아 통로 북쪽 끝 탈출 버튼을 밟으면 → 빨려 올라가는 클리어 연출
    // ======================================================================
    private static void BuildCores()
    {
        Stage stage = BeginStage("흩어진 나를 모아 탈출하기");
        stage.guideText.text = "우클릭 굳히기  ·  E 반사판  ·  1 2 3 소리 바꾸기";
        AddMonologue(stage, "가비지 컬렉터가 깨어났다. 참조되지 않은 데이터는 지워진다.\n흩어진 '나'를 모아, 북쪽 끝에서 빠져나가야 한다.", true);
        stage.tip = "- GC 드론: 빨간 선이 지나가기 직전에 손뼉 (참조 중이면 지워지지 않는다)\n- 가운데 통로: 데이터 3개를 모으기 전까지 안전\n- 구역: A 굳히기 · B 반사판 두 개 · C 발 구르기 · D 손가락 튕기기\n- C 구역 문: 5초 안에 들어가기만 하면 된다 (안에 있으면 닫히지 않는다)\n- 작성자 서명: 잠금이 들려준 소리를 같은 순서로 (1·2·3 으로 바꾸며 클릭)";
        World world = stage.world;
        BuildFinalShell(stage);
        AddFrequencyUI(stage);
        stage.echo.freezeCharges = 2;    // 난이도: 굳히기 2번 (건너고 돌아오면 끝. 떨어지면 다시 채워진다)
        stage.echo.lifetime = 1.4f;      // 난이도: 손뼉이 닿는 거리 약 12 → 8.4 (넓은 맵을 한 번에 다 볼 수 없다)
        stage.echo.lowLifetime = 2.2f;
        stage.echo.freezeAreas = new[] { new Rect(-9f, -5.5f, 7.45f, 10.85f) }; // 굳히기는 SW 구역에서만 (다른 구역 골짜기를 굳혀서 건너뛰지 못하게)

        Color thinTint = new Color(0.62f, 0.45f, 0.85f);
        Color glassTint = new Color(0.75f, 0.95f, 1f);

        // ---------- 가운데 통로 (x -1.25 ~ 1.25) + 구역 칸막이 ----------
        // 통로 벽에 구역마다 문 틈(폭 1.6): 남쪽 구역 y -4.6 ~ -3.0, 북쪽 구역 y 6.4 ~ 8.0
        foreach (float side in new[] { -1f, 1f })
        {
            string tag = side < 0f ? "West" : "East";
            AddWall(world, "Corridor " + tag + " A", new Vector2(1.4f * side, -5.05f), new Vector2(0.3f, 0.9f));   // y -5.5 ~ -4.6
            AddWall(world, "Corridor " + tag + " B", new Vector2(1.4f * side, 1.7f), new Vector2(0.3f, 9.4f));     // y -3.0 ~ 6.4
            AddWall(world, "Corridor " + tag + " C", new Vector2(1.4f * side, 12.25f), new Vector2(0.3f, 8.5f));   // y 8.0 ~ 16.5
            AddWall(world, "Zone Divider " + tag, new Vector2(5.275f * side, 5.5f), new Vector2(7.45f, 0.3f));      // 남북 구역 사이
        }

        // ---------- GC: 구역마다 하나 (드론 1대씩, 시작 시간을 엇갈리게) ----------
        Text gcText = CreateText(stage.canvas, "GC Warning", "", 26,
            new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1200f, 80f), new Color(1f, 0.35f, 0.35f)); // 화면 위쪽 가운데 (조준점 근처는 비워 둔다)
        gcText.supportRichText = true;
        GarbageCollector gcSW = AddZoneGc(stage, gcText, "SW", -5.275f, -5.5f, 5.35f, 7f);
        GarbageCollector gcSE = AddZoneGc(stage, gcText, "SE", 5.275f, -5.5f, 5.35f, 10f);
        GarbageCollector gcNW = AddZoneGc(stage, gcText, "NW", -5.275f, 5.65f, 16.5f, 13f);
        GarbageCollector gcNE = AddZoneGc(stage, gcText, "NE", 5.275f, 5.65f, 16.5f, 16f);
        // 가운데 통로 GC: 처음엔 쉬고 있다가, 데이터 3개를 모으면 깨어난다 (모든 GC 가 몰아붙인다)
        GarbageCollector gcCorridor = AddZoneGc(stage, gcText, "Corridor", 0f, -5.5f, 16.5f, 0f);
        gcCorridor.halfWidth = 1.4f;
        gcCorridor.dormant = true;
        FinalRush rush = new GameObject("Final Rush").AddComponent<FinalRush>();
        rush.zoneGcs = new[] { gcSW, gcSE, gcNW, gcNE };
        rush.corridorGc = gcCorridor;
        rush.alarmClip = LoadClip("gc_alarm") ?? LoadClip("gc_pulse"); // 몰아붙이기 시작: 평소 경고음과 다른 낮은 경보

        AddZoneGarbage(world, gcSW, new Vector2(-4.0f, -2.6f), 40f);
        AddZoneGarbage(world, gcSE, new Vector2(6.6f, -4.3f), 110f);
        AddZoneGarbage(world, gcNW, new Vector2(-6.4f, 8.0f), 200f);
        AddZoneGarbage(world, gcNE, new Vector2(4.0f, 9.0f), 300f);

        // ---------- SW: 굳은 소리. 구역을 가로지르는 골짜기(폭 2.0) 건너편에 데이터 ----------
        AddCheckpoint(stage, new Vector2(-2.6f, -3.8f), "");
        AddPit(world, new Vector2(-5.275f, 0.2f), new Vector2(7.45f, 2.0f));   // x -9 ~ -1.55, y -0.8 ~ 1.2
        AddCore(stage, new Vector2(-5.3f, 3.6f), "이름 · " + PlayerName);
        AddCorruptCore(stage, gcSW, new Vector2(-7.8f, -4.3f));

        // ---------- SE: 꺾이는 소리. 반사판으로 골짜기 건너편 센서 → 다리 ----------
        AddCheckpoint(stage, new Vector2(2.6f, -3.8f), "");
        AddPit(world, new Vector2(5.275f, 0.2f), new Vector2(7.45f, 2.0f));    // x 1.55 ~ 9, y -0.8 ~ 1.2
        SoundSensor seSensor = AddFrequencySensor(stage, new Vector2(7.6f, 3.6f), SoundFrequency.Mid, null, "센서 작동: 다리가 놓였다", 180f);
        seSensor.requireFrequency = false;
        seSensor.requiredReflections = 2; // 난이도: 반사판 두 개를 차례로 거친 소리만
        seSensor.pillar = true;
        GameObject seBridge = CreateBox(world.root, "Sound Bridge", new Vector2(5.0f, 0.2f), new Vector2(1.1f, 2.6f), new Color(0.4f, 0.9f, 1f), 0.08f);
        AttachBridgeModel(seBridge, new Vector2(1.1f, 2.6f));
        seBridge.AddComponent<BoxCollider2D>().isTrigger = true;
        SensorBridge bridge = seBridge.AddComponent<SensorBridge>();
        bridge.echo = stage.echo;
        bridge.ghostSize = new Vector2(1.1f, 2.6f);
        seSensor.bridges = new[] { bridge };
        SoundReflector ra = AddReflector(world, new Vector2(3.2f, -2.2f), 0f);
        ra.previewIncoming = Vector2.up;      // 남쪽에서 손뼉 → 동쪽으로 (정답 45도)
        SoundReflector rb = AddReflector(world, new Vector2(7.6f, -2.2f), 135f);
        rb.previewIncoming = Vector2.right;   // ra 에서 온 줄기 → 북쪽 센서로 (정답 45도)
        ra.linkedSensors = rb.linkedSensors = new[] { seSensor };
        rb.feeder = ra;
        AddCore(stage, new Vector2(5.0f, 3.9f), "학번 · " + StudentId);
        AddProp(world, "server_rack", new Vector2(8.45f, 4.6f), 1.6f, 90f);
        AddCorruptCore(stage, gcSE, new Vector2(3.0f, 3.9f)); // 다리 건너 왼쪽: 진짜 옆의 가짜

        // ---------- NW: 발 구르기. 보라 칸막이 뒤 주황 센서 (발 구르기는 칸막이를 지나 센서에 직접 닿는다) → 구석 방의 노란 문이 열린다 ----------
        AddCheckpoint(stage, new Vector2(-2.6f, 7.2f), "");
        AddWall(world, "Vault East", new Vector2(-6.2f, 15.05f), new Vector2(0.3f, 2.9f));     // 구석 방: x -9 ~ -6.2, y 13.6 ~ 16.5
        AddWall(world, "Vault South A", new Vector2(-8.8f, 13.6f), new Vector2(0.4f, 0.3f));
        AddWall(world, "Vault South B", new Vector2(-6.325f, 13.6f), new Vector2(0.55f, 0.3f));
        SafeGate vaultGate = AddSafeGate(world, new Vector2(-7.6f, 13.6f));
        // 상자 대신 AI 3D 문 모델 (출입문과 같은 모델). 색은 주황 센서와 같게 → "이 센서가 여는 문"으로 읽히고, 다음 방 출구(갈색)와 구별된다
        Tint vaultTint = vaultGate.GetComponent<Tint>();
        if (vaultTint != null) vaultTint.Color = new Color(1f, 0.6f, 0.3f);
        AttachDoorModel(vaultGate.gameObject);
        vaultGate.keepOpenArea = new Rect(-9f, 13.3f, 2.8f, 3.2f); // 문 안쪽(구석 방)에 들어갔으면 닫히지 않는다 (월드 원점 = 방 원점)
        AddThinWall(world, "Thin Wall", new Vector2(-2.7f, 15.0f), new Vector2(1.2f, 0.15f), thinTint);
        SoundSensor orange = AddFrequencySensor(stage, new Vector2(-2.7f, 15.8f), SoundFrequency.Low, vaultGate, "주황 센서 작동: 구석 방 문이 5초 동안 열린다 · 안에 들어가면 다시 닫히지 않는다", 180f);
        orange.holdTime = 5f; // 난이도: 센서에서 구석 방 문까지 약 5칸을 5초 안에 달려가야 한다
        orange.hearArea = new Rect(-9f, 5.6f, 7.45f, 10.9f); // NW 구역 안(x -9 ~ -1.55)에서 구른 발소리만 듣는다. 통로·다른 구역에서는 안 열림, 구역 안이면 대각선 자리도 OK
        orange.pillar = true;
        orange.caseRadius = 1.0f;
        AddCore(stage, new Vector2(-7.6f, 15.3f), "과제 · ECHO, 기말 프로젝트");

        // ---------- NE: 손가락 튕기기. 유리로 막힌 방 안에 데이터 ----------
        AddCheckpoint(stage, new Vector2(2.6f, 7.2f), "");
        AddWall(world, "Glass Room West", new Vector2(5.5f, 14.5f), new Vector2(0.3f, 4.0f));    // 유리 방: x 5.5 ~ 9, y 12.5 ~ 16.5
        AddWall(world, "Glass Room South A", new Vector2(5.925f, 12.5f), new Vector2(1.15f, 0.3f));
        AddWall(world, "Glass Room South B", new Vector2(8.5f, 12.5f), new Vector2(1.0f, 0.3f));
        AddGlassWall(stage, "Glass Room Window", new Vector2(7.25f, 12.5f), new Vector2(1.5f, 0.15f), glassTint);
        AddCore(stage, new Vector2(6.5f, 15.4f), "기억 · 끝까지 만들고 싶었다");
        AddCorruptCore(stage, gcNE, new Vector2(8.1f, 13.6f)); // 유리 방 안에도 가짜: 깨고 들어가서 구별해야 한다
        AddCorruptCore(stage, gcNE, new Vector2(3.0f, 14.8f));

        // ---------- 빈 공간 채우기: 버려진 실습실 소품 (벽에 붙여서 퍼즐 동선·줄기 길은 비워 둔다) ----------
        // SW: 남쪽 벽 서버랙, 서쪽 벽 책상, 골짜기 건너편 북쪽 벽 서버랙
        AddProp(world, "server_rack", new Vector2(-6.0f, -5.05f), 1.6f, 0f);
        AddProp(world, "server_rack", new Vector2(-5.15f, -5.05f), 1.6f, 0f);
        AddDeskSpot(world, new Vector2(-8.4f, -2.0f), -90f);
        AddProp(world, "server_rack", new Vector2(-3.4f, 4.9f), 1.6f, 180f);
        AddProp(world, "server_rack", new Vector2(-2.55f, 4.9f), 1.6f, 180f);
        // SE: 남쪽 벽 서버랙 (반사판 줄기 y -2.2 보다 아래), 건너편 책상
        AddProp(world, "server_rack", new Vector2(5.0f, -5.05f), 1.6f, 0f);
        AddProp(world, "server_rack", new Vector2(5.85f, -5.05f), 1.6f, 0f);
        AddDeskSpot(world, new Vector2(6.2f, 4.85f), 180f);
        // NW: 서쪽 벽 서버랙·책상, 칸막이 아래 서버랙 (센서 → 구석 방 문으로 달리는 길 y 12.5 ~ 14.5 는 비움)
        AddProp(world, "server_rack", new Vector2(-8.55f, 6.6f), 1.6f, -90f);
        AddProp(world, "server_rack", new Vector2(-8.55f, 7.45f), 1.6f, -90f);
        AddDeskSpot(world, new Vector2(-8.4f, 10.3f), -90f);
        AddProp(world, "server_rack", new Vector2(-4.4f, 6.1f), 1.6f, 0f);
        AddProp(world, "server_rack", new Vector2(-8.55f, 16.05f), 1.6f, 180f); // 구석 방 안 (서쪽 구석)
        // NE: 동쪽 벽 책상 두 자리, 칸막이 위 서버랙, 유리 방 안 서버랙 (유리 앞 x 6 ~ 8.5, y 10 ~ 12.5 는 비움)
        AddDeskSpot(world, new Vector2(8.4f, 7.4f), 90f);
        AddDeskSpot(world, new Vector2(8.4f, 9.5f), 90f);
        AddProp(world, "server_rack", new Vector2(5.4f, 6.1f), 1.6f, 0f);
        AddProp(world, "server_rack", new Vector2(6.25f, 6.1f), 1.6f, 0f);
        AddProp(world, "server_rack", new Vector2(8.5f, 16.05f), 1.6f, 180f);

        AddObjectives(stage, new[] { "exit" }, new[] { "흩어진 나 4조각 모으고 탈출" });

        // 지금 있는 구역 이름: 왼쪽 위에 작게 (큰 안내 문구 대신)
        ZoneLabel zoneLabel = new GameObject("Zone Label").AddComponent<ZoneLabel>();
        zoneLabel.label = CreateText(stage.canvas, "Zone Label Text", "", 22,
            new Vector2(0f, 1f), new Vector2(150f, -40f), new Vector2(260f, 36f), new Color(1f, 0.93f, 0.62f, 0.85f));
        zoneLabel.label.alignment = TextAnchor.MiddleLeft;

        ExitButton finalExit = AddExit(world, new Vector2(0f, 16.25f));
        finalExit.glowWhenReady = true; // 종합 맵: 북쪽 끝 가운데. 데이터를 다 모으면 스스로 빛난다
        // 마지막 보안: 작성자 서명 잠금 (내 학번을 소리로 쳐야 빌드가 승인된다)
        SoundLock soundLock = finalExit.gameObject.AddComponent<SoundLock>();
        soundLock.echo = stage.echo;
        soundLock.tickClip = LoadClip("core_ping");
        soundLock.okClip = LoadClip("build_success");
        soundLock.failClip = LoadClip("gc_pulse");
        soundLock.alarmClip = LoadClip("gc_alarm") ?? LoadClip("gc_pulse"); // 서명 시작: 보안 드론이 모여든다
        soundLock.droneOffClip = LoadClip("drone_off"); // 서명 성공: 드론이 하나씩 꺼지는 소리 (파일이 없으면 소리 없이)
        soundLock.authorName = PlayerName;   // 작성자 서명 = 학번 끝 4자리를 배운 세 소리로 친다
        soundLock.studentId = StudentId;
        finalExit.soundLock = soundLock;
        AddPlayer(stage, new Vector2(0f, -4.5f));

        FinishStage(stage);
    }

    // 종합 맵의 바깥 껍데기: 기본 방(9 x 11)을 지우고 가로 18 x 세로 22 로 다시 만든다. 남쪽 입구 문은 그대로 (앞 방에서 이어진다)
    private static void BuildFinalShell(Stage stage)
    {
        World world = stage.world;
        foreach (string name in new[] { "Floor", "Ceiling", "Wall Left", "Wall Right", "Wall Top Left", "Wall Top Right", "Exit Door", "Wall Bottom Left", "Wall Bottom Right" })
        {
            Transform old = world.root.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }
        world.exitDoor = null;

        GameObject floor = CreateBox(world.root, "Floor", new Vector2(0f, 5.5f), new Vector2(18.5f, 22.5f), FloorTint, 0.1f);
        floor.transform.Find("Visual").localPosition = new Vector3(0f, 0f, 0.05f);
        SplitVisual(floor, 18, 22);
        world.floorReveal = floor.AddComponent<EchoRevealable>();
        world.floorReveal.glowMaterial = GetGlowMaterial();
        world.floorReveal.intensity = 0.5f;

        GameObject ceiling = CreateBox(world.root, "Ceiling", new Vector2(0f, 5.5f), new Vector2(18.5f, 22.5f), WallTint, 0.1f);
        ceiling.transform.Find("Visual").localPosition = new Vector3(0f, 0f, -WallHeight - 0.05f);
        SplitVisual(ceiling, 18, 22);
        world.ceilingReveal = ceiling.AddComponent<EchoRevealable>();
        world.ceilingReveal.glowMaterial = GetGlowMaterial();
        world.ceilingReveal.gridLines = false;
        stage.echo.floor = world.floorReveal;
        stage.echo.ceiling = world.ceilingReveal;

        AddWall(world, "Wall Left", new Vector2(-9.25f, 5.5f), new Vector2(0.5f, 23f));
        AddWall(world, "Wall Right", new Vector2(9.25f, 5.5f), new Vector2(0.5f, 23f));
        AddWall(world, "Wall Top", new Vector2(0f, 16.75f), new Vector2(19f, 0.5f));
        AddWall(world, "Wall Bottom Left", new Vector2(-5.25f, -5.75f), new Vector2(8.5f, 0.5f));
        AddWall(world, "Wall Bottom Right", new Vector2(5.25f, -5.75f), new Vector2(8.5f, 0.5f));
    }

    // 구역 GC: 그 구역만 남→북으로 훑는다. 플레이어가 그 구역에 있을 때만 경고·판정, 지워지면 구역 입구로 복구
    private static GarbageCollector AddZoneGc(Stage stage, Text warningText, string zone, float centerX, float minY, float maxY, float firstDelay)
    {
        GameObject gcObject = new GameObject("Garbage Collector " + zone);
        GarbageCollector gc = gcObject.AddComponent<GarbageCollector>();
        gc.zoned = true;
        gc.respawnOnDelete = true;
        gc.centerX = centerX;
        gc.halfWidth = 3.725f;
        gc.minY = minY;
        gc.maxY = maxY;
        gc.firstScanDelay = firstDelay;
        gc.scanInterval = 8f;   // 난이도: 스캔 간격 짧게 (구역 안에서 퍼즐을 풀다 보면 한두 번은 맞는다)
        gc.scanSpeed = 3.5f;
        gc.drones = CreateGcDrones(stage.world, 1);
        gc.echo = stage.echo;
        gc.warningClip = LoadClip("gc_pulse");
        gc.deleteClip = LoadClip("crash");
        gc.warningText = warningText;
        gc.playerDeleteClip = LoadClip("gc_delete");
        gc.confirmClip = LoadClip("build_success");
        return gc;
    }

    // 버려진 의자: 구역 GC 의 첫 스캔에 눈앞에서 지워진다 (GC 가 무엇을 하는지 보여 준다)
    private static void AddZoneGarbage(World world, GarbageCollector gc, Vector2 position, float yaw)
    {
        GameObject chair = AddProp(world, "chair", position, 0.55f, yaw);
        if (chair == null) return;
        chair.name = "버려진 의자";
        gc.garbage = new[] { chair };
    }

    // 체크포인트: 지나가면 복귀 지점이 되고, 처음 한 번 구역 안내를 띄운다
    private static void AddCheckpoint(Stage stage, Vector2 position, string message)
    {
        GameObject point = new GameObject("Checkpoint");
        point.transform.SetParent(stage.world.root, false);
        point.transform.localPosition = position;
        BoxCollider2D trigger = point.AddComponent<BoxCollider2D>();
        trigger.size = new Vector2(1.4f, 1.8f);
        trigger.isTrigger = true;
        point.AddComponent<Checkpoint>().message = message;
    }

    // 가짜 코어: 데이터 조각과 똑같이 생겼지만 밟으면 과부하 + 그 구역 GC 가 바로 다가온다
    private static void AddCorruptCore(Stage stage, GarbageCollector gc, Vector2 localPosition)
    {
        GameObject core = CreateDataDrive(stage.world.root, "Corrupt Core", localPosition);
        Tint fakeTint = core.GetComponent<Tint>();
        if (fakeTint != null) fakeTint.Color = IdentityColor; // 진짜 신원 조각과 같은 색 (구별은 붉은 일그러짐으로만)
        BoxCollider2D coreCollider = core.GetComponent<BoxCollider2D>(); // SSD 모델이면 이미 있고, 상자로 대신했으면 없다
        if (coreCollider == null) coreCollider = core.AddComponent<BoxCollider2D>();
        coreCollider.isTrigger = true;
        CorruptCore corrupt = core.AddComponent<CorruptCore>();
        corrupt.echo = stage.echo;
        corrupt.gc = gc;
    }

    private static readonly Color IdentityColor = new Color(1f, 0.6f, 0.9f); // 신원 조각 색 (분홍빛 보라)

    // 데이터 코어: 내 데이터 조각 (스스로 깜빡이는 빛으로 위치를 알린다)
    private static void AddCore(Stage stage, Vector2 localPosition, string label)
    {
        GameObject core = AddDataFragment(stage, localPosition, label);
        core.name = "Data Core";
        Tint tint = core.GetComponent<Tint>();
        if (tint != null) tint.Color = IdentityColor; // 앞 단계 기억 조각(하늘색)과 구별: 마지막 단계는 "나"를 복구한다
    }

    // ======================================================================
    //  AI 로 만든 3D 소품 (Hi3D 생성 → Bambu Studio 로 단순화 → STL → OBJ 변환, Assets/Models)
    // ======================================================================

    private static readonly Color PropTint = new Color(0.32f, 0.34f, 0.40f);

    // 책상 세트 + 의자 한 자리. yaw 는 모니터가 바라보는 방향 (0 = +Y, -90 = +X, 90 = -X, 180 = -Y)
    private static void AddDeskSpot(World world, Vector2 position, float yaw)
    {
        AddProp(world, "desk_set", position, 0.8f, yaw);
        Vector2 front = Quaternion.Euler(0f, 0f, yaw) * Vector2.up; // 모니터 앞쪽 = 사람이 앉는 쪽
        AddProp(world, "chair", position + front * 0.45f, 0.55f, yaw + 180f);
    }

    // 소품 하나 배치
    //  - 모델 파일은 Y 가 위쪽이므로 X 축으로 -90도 눕혀서 이 게임의 위쪽(-Z)에 맞춘다
    //  - height 에 맞게 크기를 바꾸고, 바닥 가운데가 position 에 오도록 옮긴다
    //  - 단단한 물체: 바닥 면적만큼 2D 콜라이더 (사람이 부딪히고 소리도 튕긴다)
    private static GameObject AddProp(World world, string modelName, Vector2 position, float height, float yaw)
    {
        GameObject prop = new GameObject("Prop " + modelName);
        prop.transform.SetParent(world.root, false);
        prop.transform.localPosition = position;

        Vector2 footprint;
        Quaternion rotation = Quaternion.Euler(0f, 0f, yaw) * Quaternion.Euler(-90f, 0f, 0f);
        if (AttachModel(prop.transform, modelName, rotation, height, false, 0f, out footprint) == null)
        {
            Object.DestroyImmediate(prop);
            return null;
        }

        BoxCollider2D propCollider = prop.AddComponent<BoxCollider2D>();
        propCollider.size = footprint * 0.9f;
        prop.AddComponent<Tint>().Color = PropTint;
        AddSurfaceSound(prop, modelName == "server_rack" ? "echo_metal" : "echo_wood");
        return prop;
    }

    // 손뼉이 닿으면 재질 소리 (금속 탱 / 나무 톡 / 유리 팅)
    private static void AddSurfaceSound(GameObject target, string clipName)
    {
        // 11/28: 모든 스테이지에서 끔 (손뼉이 물체에 닿을 때 나던 금속/나무/유리 반향음이 "분위기랑 안 맞는다"는 피드백)
        // 소리 파일(echo_metal, echo_wood, echo_glass)은 Unused/Audio 로 옮겼다. SurfaceSound.cs 는 남겨 둠
    }

    // 모델을 parent 아래에 "Visual" 로 붙인다
    //  rotation : 모델 파일(Y 위쪽) → 게임 방향. Euler(-90,0,0) 이면 똑바로 선다 (게임의 위쪽 = -Z)
    //  size     : fitWidth 가 false 면 높이, true 면 가로(X) 폭을 이 값에 맞춘다
    //  lift     : 바닥에서 띄우는 높이
    //  footprint: 바닥에 닿는 면적 (콜라이더 크기 계산용)
    // 바닥 가운데가 parent 의 원점(바닥 위 lift)에 오도록 옮긴다
    private static GameObject AttachModel(Transform parent, string modelName, Quaternion rotation, float size, bool fitWidth, float lift, out Vector2 footprint)
    {
        footprint = Vector2.zero;
        Mesh mesh = LoadModelMesh(modelName);
        if (mesh == null)
        {
            Debug.LogWarning("모델을 찾을 수 없음: Assets/Models/" + modelName + ".obj");
            return null;
        }

        // 돌린 뒤의 크기 (모서리 8개를 돌려서 최소/최대)
        Bounds bounds = mesh.bounds;
        Vector3 min = Vector3.one * float.MaxValue;
        Vector3 max = Vector3.one * float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? bounds.min.x : bounds.max.x,
                (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                (i & 4) == 0 ? bounds.min.z : bounds.max.z);
            Vector3 turned = rotation * corner;
            min = Vector3.Min(min, turned);
            max = Vector3.Max(max, turned);
        }
        Vector3 extent = max - min;
        float scale = size / (fitWidth ? extent.x : extent.z);

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(parent, false);
        visual.AddComponent<MeshFilter>().sharedMesh = mesh;
        visual.AddComponent<MeshRenderer>().sharedMaterial = litMaterial;
        visual.transform.localRotation = rotation;
        visual.transform.localScale = Vector3.one * scale;
        // 가로·세로는 가운데, 높이는 바닥(+Z 쪽 끝)을 기준으로
        visual.transform.localPosition = new Vector3(
            -(min.x + max.x) / 2f * scale,
            -(min.y + max.y) / 2f * scale,
            -max.z * scale - lift);

        footprint = new Vector2(extent.x, extent.y) * scale;
        return visual;
    }

    // 퍼즐 장치를 AI 모델로: 판정(2D 콜라이더)은 예전 상자 크기 그대로, 보이는 것만 모델
    // 모델이 없으면 예전 상자로 대신한다
    private static GameObject CreateModelDevice(Transform parent, string name, string modelName, Vector2 localPosition, Vector2 colliderSize, Color color,
        Quaternion rotation, float size, bool fitWidth)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPosition;
        Vector2 footprint;
        if (AttachModel(root.transform, modelName, rotation, size, fitWidth, 0f, out footprint) == null)
        {
            Object.DestroyImmediate(root);
            GameObject box = CreateBox(parent, name, localPosition, colliderSize, color, 1.2f);
            box.AddComponent<BoxCollider2D>();
            return box;
        }
        root.AddComponent<BoxCollider2D>().size = colliderSize;
        root.AddComponent<Tint>().Color = color;
        return root;
    }

    // SSD 모델 (데이터 조각, 가짜 코어 공용): 세운 채로 바닥에서 조금 떠서 천천히 돈다
    // 판정은 0.5 x 0.5 트리거 (예전 상자와 같은 크기)
    private static GameObject CreateDataDrive(Transform parent, string name, Vector2 localPosition)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPosition;

        const float height = 0.5f;
        const float lift = 0.2f;
        GameObject pivot = new GameObject("Spinner");
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.localPosition = new Vector3(0f, 0f, -(lift + height / 2f)); // 회전 중심 = 모델 가운데
        Vector2 footprint;
        // 회전 없음: 모델의 얇은 쪽(Y)이 수평이 되어 SSD 가 세워진다
        if (AttachModel(pivot.transform, "ssd", Quaternion.identity, height, false, -height / 2f, out footprint) == null)
        {
            // 모델이 없으면 예전처럼 상자
            Object.DestroyImmediate(root);
            return CreateBox(parent, name, localPosition, new Vector2(0.5f, 0.5f), new Color(0.4f, 0.85f, 1f), 0.5f);
        }
        pivot.AddComponent<ModelSpinner>();

        BoxCollider2D trigger = root.AddComponent<BoxCollider2D>();
        trigger.size = new Vector2(0.5f, 0.5f);
        root.AddComponent<Tint>().Color = new Color(0.4f, 0.85f, 1f);
        root.AddComponent<GimmickBeacon>(); // 기믹 표시: 스스로 희미하게 깜빡인다
        return root;
    }

    // OBJ 안의 메시. 실행 중에 꼭짓점을 읽어 윤곽선을 만들므로 "Read/Write" 를 켜 둔다 (빌드에서도 읽을 수 있게)
    private static Mesh LoadModelMesh(string modelName)
    {
        string path = "Assets/Models/" + modelName + ".obj";
        if (File.Exists(path)) AssetDatabase.ImportAsset(path); // 새로 넣은 모델도 바로 읽히게
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            return null;
        }
        if (!importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
    }

    // ======================================================================
    //  공통: 스테이지 시작 / 마무리
    // ======================================================================

    private class World
    {
        public Transform root;
        public Camera camera;
        public PlayerController player;
        public HeightAnimator exitDoor;     // 위쪽 벽 가운데의 출구 문 (클리어하면 열린다)
        public EchoRevealable floorReveal;  // 바닥 (소리가 지나간 자리가 드러난다)
        public EchoRevealable ceilingReveal; // 천장 (갇힌 방 느낌)
        public int index = 0;               // 세계 번호 (이 버전은 세계가 하나뿐)
    }

    private class Stage
    {
        public World world;
        public GameManager gameManager;
        public EchoSystem echo;
        public Text guideText;
        public Text controlsText;        // Tab 조작법 창의 본문
        public string tip;               // 스테이지 팁 한 줄 (Tab 힌트 창에 들어간다)
        public bool hasObjectives;       // 단계별 퀘스트가 있는지
        public Text questText;           // 오른쪽 위 퀘스트 글자
        public string goal;              // 스테이지 목표 한 줄 (단계별 퀘스트가 없을 때 퀘스트로 쓴다)
        public MemoPanel memoPanel;      // 숨은 메모를 찾으면 뜨는 창
        public ControlsOverlay controls;
        public Transform canvas;
        public GlitchOverlay glitch;
    }

    // 빈 씬을 만들고 암흑, 게임 매니저, 방, 에코, UI 를 배치한다
    private static Stage BeginStage(string goalMessage)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Stage stage = new Stage();

        // 완전한 암흑: 환경광 0, 환경 반사 0, 조명 없음. 보이는 것은 소리가 그리는 윤곽뿐
        // (하늘이 없으면 Unity 가 기본 회색 반사를 써서, 조명이 없어도 벽·바닥이 희미하게 비쳐 보일 수 있다)
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.ambientIntensity = 0f;
        RenderSettings.reflectionIntensity = 0f;

        // 빛 번짐(Bloom): 윤곽선이 은은하게 번져 보이게
        GameObject volumeObject = new GameObject("Post Process Volume");
        Volume volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = GetVolumeProfile();

        GameObject managerObject = new GameObject("Game Manager");
        stage.gameManager = managerObject.AddComponent<GameManager>();
        stage.gameManager.requiredArrivals = 1; // 세계가 하나라서 한 명만 출구에 도착하면 된다

        stage.world = CreateWorld();

        stage.echo = AddEchoSystem(stage.world);
        stage.echo.floor = stage.world.floorReveal;
        stage.echo.ceiling = stage.world.ceilingReveal;
        stage.echo.wallColor = new Color(0.55f, 0.65f, 0.95f);
        stage.echo.frozenMaterial = GetGlowMaterial(); // 굳은 소리 발판도 스스로 빛나는 반투명 재질
        stage.echo.rippleMaterial = GetGlowMaterial(); // 손뼉 동심원
        stage.echo.beamMaterial = GetGlowMaterial();   // 반사판 빛줄기
        stage.echo.clapClip = LoadClip("clap");
        stage.echo.overloadClip = LoadClip("overload");
        stage.echo.freezeClip = LoadClip("freeze");
        stage.gameManager.pickupClip = LoadClip("pickup");
        stage.gameManager.clearClip = LoadClip("door_open");
        stage.gameManager.gameOverClip = LoadClip("gc_delete");
        stage.echo.footstepClip = LoadClip("footstep");

        // ---------- UI ----------
        GameObject canvasObject = new GameObject("Canvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        Transform canvasTransform = canvasObject.transform;
        stage.canvas = canvasTransform;

        // 오른쪽 위 퀘스트 판: 지금 할 일 한 줄 + 데이터 조각 개수 (항상 보인다)
        stage.goal = goalMessage;
        GameObject questObject = new GameObject("Quest Panel");
        questObject.transform.SetParent(canvasTransform, false);
        Image questBack = questObject.AddComponent<Image>();
        questBack.color = new Color(0.02f, 0.04f, 0.07f, 0.55f);
        questBack.raycastTarget = false;
        RectTransform questRect = questObject.GetComponent<RectTransform>();
        questRect.anchorMin = questRect.anchorMax = new Vector2(1f, 1f);
        questRect.pivot = new Vector2(1f, 1f);
        questRect.anchoredPosition = new Vector2(-36f, -36f);
        questRect.sizeDelta = new Vector2(600f, 190f);
        stage.questText = CreateText(questObject.transform, "Quest Text", "", 27, new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(560f, 160f), Color.white);
        stage.questText.alignment = TextAnchor.UpperLeft;
        stage.questText.rectTransform.pivot = new Vector2(0f, 1f);
        stage.questText.supportRichText = true;
        stage.questText.horizontalOverflow = HorizontalWrapMode.Wrap;
        stage.questText.lineSpacing = 1.2f;
        stage.guideText = CreateText(canvasTransform, "Guide Text", "",
            22, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 50f), new Color(1f, 1f, 1f, 0.55f));

        // 추락 등 알림 문구
        stage.gameManager.noticeText = CreateText(canvasTransform, "Notice Text", "",
            40, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1400f, 60f), new Color(1f, 0.45f, 0.45f));

        // 1인칭 조준점
        GameObject crosshair = new GameObject("Crosshair");
        crosshair.transform.SetParent(canvasTransform, false);
        Image crosshairImage = crosshair.AddComponent<Image>();
        crosshairImage.color = new Color(1f, 1f, 1f, 0.4f);
        crosshairImage.raycastTarget = false;
        crosshair.GetComponent<RectTransform>().sizeDelta = new Vector2(5f, 5f);

        // 과부하 게이지: 화면 아래 가운데의 가는 막대 (튜토리얼은 없음)
        stage.echo.useOverload = currentStageIndex >= 1;
        GameObject heatBar = new GameObject("Overload Bar");
        heatBar.transform.SetParent(canvasTransform, false);
        Image heatBack = heatBar.AddComponent<Image>();
        heatBack.color = new Color(1f, 1f, 1f, 0.12f);
        heatBack.raycastTarget = false;
        RectTransform heatRect = heatBar.GetComponent<RectTransform>();
        heatRect.anchorMin = heatRect.anchorMax = new Vector2(0.5f, 0f);
        heatRect.anchorMin = heatRect.anchorMax = new Vector2(0.5f, 0.5f); // 조준점 바로 아래 (시선을 옮기지 않고 확인)
        heatRect.anchoredPosition = new Vector2(0f, -50f);
        heatRect.sizeDelta = new Vector2(260f, 9f);
        GameObject heatFillObject = new GameObject("Fill");
        heatFillObject.transform.SetParent(heatBar.transform, false);
        Image heatFill = heatFillObject.AddComponent<Image>();
        heatFill.raycastTarget = false;
        RectTransform fillRect = heatFillObject.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.pivot = new Vector2(0f, 0.5f); // 왼쪽 끝을 기준으로 가로 길이가 늘어난다
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
        fillRect.localScale = new Vector3(0f, 1f, 1f);
        stage.echo.heatFill = heatFill;
        CreateText(heatBar.transform, "Label", "LOAD", 18, new Vector2(0f, 0.5f), new Vector2(-34f, 0f), new Vector2(60f, 24f), new Color(1f, 1f, 1f, 0.5f));

        // 힌트 창 (Tab 을 누르고 있는 동안). 본문은 할 일 목록(3·4단계) 또는 스테이지 팁
        GameObject controlsPanel = new GameObject("Controls Panel");
        controlsPanel.transform.SetParent(canvasTransform, false);
        Image controlsBack = controlsPanel.AddComponent<Image>();
        controlsBack.color = new Color(0.02f, 0.04f, 0.08f, 0.88f);
        controlsBack.raycastTarget = false;
        RectTransform controlsRect = controlsPanel.GetComponent<RectTransform>();
        controlsRect.sizeDelta = new Vector2(1100f, 320f);
        CreateText(controlsPanel.transform, "Title", "[ 힌트 ]", 34, new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(1000f, 60f), new Color(0.55f, 0.85f, 1f));
        stage.controlsText = CreateText(controlsPanel.transform, "Body", "", 26, new Vector2(0.5f, 0.5f), new Vector2(0f, -25f), new Vector2(1000f, 200f), new Color(0.9f, 0.95f, 1f));
        stage.controlsText.alignment = TextAnchor.UpperLeft;
        stage.controlsText.supportRichText = true;
        stage.controlsText.lineSpacing = 1.3f;
        stage.controls = canvasTransform.gameObject.AddComponent<ControlsOverlay>();
        stage.controls.panel = controlsPanel;

        // 숨은 메모 창 (화면 아래쪽, 평소엔 투명)
        GameObject memoObject = new GameObject("Memo Panel");
        memoObject.transform.SetParent(canvasTransform, false);
        Image memoBack = memoObject.AddComponent<Image>();
        memoBack.color = new Color(0.10f, 0.09f, 0.05f, 0.85f);
        memoBack.raycastTarget = false;
        RectTransform memoRect = memoObject.GetComponent<RectTransform>();
        memoRect.anchorMin = memoRect.anchorMax = new Vector2(0.5f, 0f);
        memoRect.anchoredPosition = new Vector2(0f, 230f);
        memoRect.sizeDelta = new Vector2(560f, 92f); // 한 줄짜리 이스터에그라 작게 (위에 "숨은 메모 n / 3" 한 줄)
        stage.memoPanel = memoObject.AddComponent<MemoPanel>();
        stage.memoPanel.group = memoObject.AddComponent<CanvasGroup>();
        stage.memoPanel.text = CreateText(memoObject.transform, "Memo Text", "", 24, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 84f), new Color(1f, 0.93f, 0.7f));
        stage.memoPanel.text.supportRichText = true;
        stage.memoPanel.text.horizontalOverflow = HorizontalWrapMode.Wrap;

        // 일시정지 메뉴 (Esc): 어두운 판 + 키보드로 고르는 글자 목록
        GameObject pauseObject = new GameObject("Pause Panel");
        pauseObject.transform.SetParent(canvasTransform, false);
        Image pauseBack = pauseObject.AddComponent<Image>();
        pauseBack.color = new Color(0f, 0.01f, 0.03f, 0.82f);
        pauseBack.raycastTarget = false;
        RectTransform pauseRect = pauseObject.GetComponent<RectTransform>();
        pauseRect.anchorMin = Vector2.zero;
        pauseRect.anchorMax = Vector2.one;
        pauseRect.offsetMin = pauseRect.offsetMax = Vector2.zero;
        CreateText(pauseObject.transform, "Pause Title", "[ 일시정지 ]", 40, new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(800f, 60f), new Color(0.55f, 0.85f, 1f));
        Text pauseText = CreateText(pauseObject.transform, "Pause Items", "", 32, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(800f, 340f), Color.white);
        pauseText.alignment = TextAnchor.UpperLeft;
        pauseText.supportRichText = true;
        pauseText.lineSpacing = 1.35f;
        pauseText.rectTransform.anchoredPosition = new Vector2(180f, -60f);
        PauseMenu pause = canvasTransform.gameObject.AddComponent<PauseMenu>();
        pause.panel = pauseObject;
        pause.text = pauseText;

        // 배경음: 서버실 웅웅 소리 (위험할수록 커진다)
        Ambience ambience = canvasTransform.gameObject.AddComponent<Ambience>();
        ambience.clip = LoadClip("ambience_server");

        stage.glitch = AddGlitchOverlay(canvasTransform); // 카메라는 플레이어가 만들어진 뒤 연결
        stage.glitch.burstOnStart = true;
        return stage;
    }

    // 컴포넌트끼리 연결하고, 방 연출을 붙이고, 씬을 저장하고, 빌드 목록에 등록한다
    private static void FinishStage(Stage stage)
    {
        int stageNumber = currentStageIndex;
        World world = stage.world;

        stage.glitch.cameras = new[] { world.camera };

        // 스테이지별 색 테마: 벽 윤곽선과 바닥 색이 스테이지마다 조금씩 다르다 ("같은 방 재활용"으로 보이지 않게)
        //  기믹 색(빨간 구덩이, 초록 출구, 주황·파랑·흰색 센서)과 겹치지 않는 옅은 색만 쓴다
        Color theme = StageThemes[Mathf.Clamp(stageNumber, 0, StageThemes.Length - 1)];
        stage.echo.wallColor = theme;
        stage.echo.floorColor = new Color(theme.r * 0.32f, theme.g * 0.36f, theme.b * 0.52f, 1f);

        // 스테이지 제목 카드: "STAGE 3 / 꺾이는 소리" (스테이지 0 은 떨어지는 연출이 끝난 뒤)
        Text card = CreateText(stage.canvas, "Title Card", "STAGE " + stageNumber + "\n<size=56>" + StageTitles[Mathf.Clamp(stageNumber, 0, StageTitles.Length - 1)] + "</size>",
            30, new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(1200f, 180f), new Color(theme.r, theme.g, theme.b, 0.95f));
        card.supportRichText = true;
        card.lineSpacing = 1.2f;
        TitleCard titleCard = card.gameObject.AddComponent<TitleCard>();
        titleCard.text = card;
        titleCard.delay = stageNumber == 0 ? 2.8f : 0.4f; // 0 단계: 떨어지는 연출(약 2.7초)이 끝난 뒤
        titleCard.hold = 1.2f;     // 진행이 느리다는 느낌을 줄이려고 짧게 (전체 약 2.6초)
        titleCard.fadeOut = 0.5f;
        StageMonologue stageMonologue = stage.canvas.GetComponentInChildren<StageMonologue>(true);
        if (stageMonologue != null) stageMonologue.startDelay = titleCard.delay + 2.2f; // 제목이 사라지자마자 독백 (그동안 못 움직인다, Enter 로 넘김)

        // 소리 굳히기(우클릭)는 스테이지 2 에서만 쓸 수 있다 (다른 스테이지의 구덩이를 건너뛰는 편법 방지)
        stage.echo.allowFreeze = stageNumber == 1 || stageNumber == StageBuilders.Length - 1; // 동결: 배우는 스테이지 + 종합 맵

        // 화면 아래: 짧은 조작 한 줄 (기본 + 이 스테이지에서 새로 쓰는 것)
        string extra = stage.guideText.text;
        stage.guideText.text = "WASD 이동  ·  클릭 손뼉  ·  Space 점프" + (string.IsNullOrEmpty(extra) ? "" : "  ·  " + extra) + "  ·  Tab 힌트  ·  Esc 메뉴";

        // Tab 힌트 창: 단계별 목록이 없으면 스테이지 팁 한 줄
        // 단계별 퀘스트가 없는 스테이지는 목표 한 줄을 퀘스트로. Tab 힌트 창에는 짧은 팁
        if (!stage.hasObjectives)
        {
            AddObjectives(stage, new[] { "goal" }, new[] { stage.goal });
        }
        stage.controlsText.text = string.IsNullOrEmpty(stage.tip) ? "소리를 내 보자." : stage.tip;
        stage.controls.showOnStartSeconds = 0f;
        stage.controls.autoShowDelay = 0f;

        // 보이는 물체(벽, 문, 출구, 구덩이 등)는 모두 소리에 닿으면 윤곽이 드러난다
        foreach (Tint visible in world.root.GetComponentsInChildren<Tint>(true))
        {
            if (visible.GetComponent<EchoRevealable>() == null && visible.GetComponent<PlayerController>() == null)
            {
                EchoRevealable revealable = visible.gameObject.AddComponent<EchoRevealable>();
                revealable.glowMaterial = GetGlowMaterial();
                // 장식(책상, 의자, 서버랙)은 기믹과 헷갈리지 않게 어둡게만 보인다
                if (visible.name.StartsWith("Prop ") && visible.GetComponent<ShowcaseProp>() == null) revealable.intensity = 0.7f; // 미로 전시 소품은 밝게
            }
        }

        // 난이도 곡선: 뒤 스테이지일수록 발소리가 작고(가까운 곳만 보임) 윤곽이 빨리 사라진다
        // (발소리 속력 4 기준: 0.35초 = 약 1.4칸, 0.25초 = 약 1칸)
        if (stageNumber <= 0)
        {
            stage.echo.footstepLifetime = 0.35f;
            stage.echo.wallDotLife = 4.5f;
        }
        else if (stageNumber <= 2)
        {
            stage.echo.footstepLifetime = 0.3f;
            stage.echo.wallDotLife = 3.9f;
        }
        else
        {
            stage.echo.footstepLifetime = 0.25f;
            stage.echo.wallDotLife = 3.5f;
        }

        bool hasNext = stageNumber + 1 < StageBuilders.Length;
        stage.gameManager.nextSceneName = hasNext ? SceneName(stageNumber + 1) : EndingLabSceneName; // 마지막 → 바로 실습실 엔딩

        // 마지막 스테이지: 방 전체가 빛나고 시점이 위로 빠져나가는 클리어 연출 (인트로의 반대)
        if (!hasNext)
        {
            FinalClear final = stage.gameManager.gameObject.AddComponent<FinalClear>();
            final.echo = stage.echo;
            final.cam = world.camera;
            final.roomCenter = world.root.position;
            Transform ceilingObject = world.root.Find("Ceiling");
            final.ceiling = ceilingObject != null ? ceilingObject.gameObject : null;
            final.successClip = LoadClip("build_success");
            final.whooshClip = LoadClip("fall_whoosh");
            final.nextScene = EndingLabSceneName;
            final.subtitle = CreateText(stage.canvas, "Final Subtitle", "", 34,
                new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(1400f, 60f), new Color(0.95f, 0.97f, 1f));
            GameObject whiteObject = new GameObject("Whiteout");
            whiteObject.transform.SetParent(stage.canvas, false);
            final.whiteout = whiteObject.AddComponent<Image>();
            final.whiteout.color = new Color(1f, 1f, 1f, 0f);
            final.whiteout.raycastTarget = false;
            RectTransform whiteRect = final.whiteout.rectTransform;
            whiteRect.anchorMin = Vector2.zero;
            whiteRect.anchorMax = Vector2.one;
            whiteRect.offsetMin = whiteRect.offsetMax = Vector2.zero;
            stage.gameManager.finalClear = final;

        }

        // 배경음악: 스테이지 0 ~ 4 는 옅은 플레이 음악 (이어서 재생), 마지막 스테이지는 음악 없이 긴장감
        if (hasNext) AddSceneMusic("play", 0.16f, 2f);
        else AddSceneMusic("play", 0.09f, 2.5f); // 마지막 스테이지: 전용곡 대신 같은 플레이 음악을 아주 작게 (무음은 너무 정적이라는 피드백) // 마지막 스테이지: 음악 없이 GC 경고음과 배경 웅웅 소리로만 긴장감 (갑자기 다른 게임 같다는 피드백)

        Directory.CreateDirectory(SceneFolder);
        string path = SceneFolder + SceneName(stageNumber) + ".unity";
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        AddRoomTransition(stage, hasNext ? SceneFolder + SceneName(stageNumber + 1) + ".unity" : null);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        RegisterBuildScenes();

        Debug.Log(SceneName(stageNumber) + " 씬 생성 완료: " + path);
    }

    // 숨은 개발자 메모: 바닥에 떨어진 종이 한 장 (memo 모델이 있으면 모델). 비콘 없음 → 소리로 탐험해야 보인다
    private static readonly string[] MemoTexts =
    {
        "컴퓨터게임 수업 재밌습니다",
        "게임 진짜 열심히 만들었습니다..",
        "종!강!종!강",
    };

    private static void AddMemo(Stage stage, Vector2 position, int index)
    {
        GameObject memo = new GameObject("Hidden Memo");
        memo.transform.SetParent(stage.world.root, false);
        memo.transform.localPosition = position;
        Vector2 footprint;
        if (AttachModel(memo.transform, "memo", Quaternion.Euler(0f, 0f, 25f), 0.35f, true, 0f, out footprint) == null)
        {
            // 모델이 없으면 얇은 종이 상자
            GameObject paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            paper.name = "Visual";
            Object.DestroyImmediate(paper.GetComponent<Collider>());
            paper.transform.SetParent(memo.transform, false);
            paper.transform.localScale = new Vector3(0.45f, 0.34f, 0.03f);
            paper.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            paper.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
            paper.GetComponent<MeshRenderer>().sharedMaterial = litMaterial;
        }
        memo.AddComponent<Tint>().Color = new Color(1f, 0.85f, 0.45f); // 누런 종이색
        BoxCollider2D trigger = memo.AddComponent<BoxCollider2D>();
        trigger.size = new Vector2(0.6f, 0.6f);
        trigger.isTrigger = true;
        HiddenMemo hidden = memo.AddComponent<HiddenMemo>();
        hidden.index = index;
        hidden.text = index < MemoTexts.Length ? MemoTexts[index] : "[메모]";
        hidden.panel = stage.memoPanel;
        hidden.pickupClip = LoadClip("pickup");
    }

    // 이 씬의 배경음악 (clipName 이 null 이면 음악을 끈다). 같은 곡이 이어지는 씬끼리는 끊기지 않는다
    private static void AddSceneMusic(string clipName, float volume, float fadeSeconds)
    {
        SceneMusic music = new GameObject("Scene Music").AddComponent<SceneMusic>();
        music.clip = clipName != null ? LoadClip("bgm_" + clipName) : null;
        music.volume = volume;
        music.fadeSeconds = fadeSeconds;
    }

    // 스테이지 제목 (소리의 성질): 0~1 보기, 2~4 조작, 5 존재 증명
    private static readonly string[] StageTitles = { "첫 소리", "굳은 소리", "꺾이는 소리", "소리의 높이", "존재 증명" };

    // 스테이지 색 테마 (벽 윤곽선)
    private static readonly Color[] StageThemes =
    {
        new Color(0.60f, 1.00f, 0.75f), // 0 첫 소리 (미로): 민트
        new Color(0.55f, 0.82f, 1.00f), // 1 굳은 소리: 얼음 파랑
        new Color(1.00f, 0.80f, 0.55f), // 2 꺾이는 소리: 호박색
        new Color(0.76f, 0.70f, 1.00f), // 3 소리의 높이: 연보라
        new Color(1.00f, 0.93f, 0.62f), // 4 존재 증명: 바랜 형광 노랑 (빨강은 GC 스캔선과 겹쳐서 바꿨다)
    };

    // 클리어 후 다음 방으로 이어지는 연출 (출구 문이 열리고 걸어서 다음 방으로)
    private static void AddRoomTransition(Stage stage, string nextScenePath)
    {
        World world = stage.world;
        RoomTransition transition = stage.gameManager.gameObject.AddComponent<RoomTransition>();
        transition.cameras = new Camera[0]; // 1인칭: 카메라가 캐릭터에 붙어 있어서 따로 옮기지 않는다
        transition.exitDoors = world.exitDoor != null ? new[] { world.exitDoor } : new HeightAnimator[0];
        transition.nextScene = stage.gameManager.nextSceneName;
        transition.roomPitch = RoomPitch;
        transition.roomLights = new Light[0];
        transition.players = new[] { world.player.transform };
        transition.dimOverlays = new GameObject[0];
        transition.nextDimmed = new bool[0];

        if (nextScenePath != null && File.Exists(nextScenePath))
        {
            Vector3 arrival;
            transition.previews = new[] { CreateNextRoomPreview(stage, nextScenePath, out arrival) };
            transition.arrivalPoints = new[] { arrival };
        }
        else
        {
            transition.previews = new GameObject[0];
            transition.arrivalPoints = new Vector3[0];
        }

        // 화면 전체를 덮는 검은 판 (타이틀에서 들어올 때 / 엔딩으로 나갈 때)
        GameObject fadeObject = new GameObject("Fade");
        fadeObject.transform.SetParent(stage.canvas, false);
        Image fade = fadeObject.AddComponent<Image>();
        fade.color = Color.black;
        fade.raycastTarget = false;
        RectTransform fadeRect = fade.rectTransform;
        fadeRect.anchorMin = Vector2.zero;
        fadeRect.anchorMax = Vector2.one;
        fadeRect.offsetMin = Vector2.zero;
        fadeRect.offsetMax = Vector2.zero;
        transition.fadeImage = fade;

        stage.gameManager.transition = transition;
    }

    // 다음 스테이지 씬을 잠깐 열어서 방의 겉모습만 복사해 지금 방 바로 위에 깔아 둔다 (클리어하면 켜진다)
    // arrival: 다음 방의 캐릭터 시작 위치 (지금 캐릭터가 걸어가서 설 자리)
    private static GameObject CreateNextRoomPreview(Stage stage, string nextScenePath, out Vector3 arrival)
    {
        UnityEngine.SceneManagement.Scene current = EditorSceneManager.GetActiveScene();
        UnityEngine.SceneManagement.Scene next = EditorSceneManager.OpenScene(nextScenePath, OpenSceneMode.Additive);
        GameObject preview = null;
        arrival = stage.world.root.position + new Vector3(0f, RoomPitch - 4.5f, 0f);

        foreach (GameObject root in next.GetRootGameObjects())
        {
            if (!root.name.StartsWith("World"))
            {
                continue;
            }

            preview = Object.Instantiate(root);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(preview, current);
            preview.name = "Next Room Preview";
            preview.transform.SetParent(stage.world.root, false);
            preview.transform.localPosition = new Vector3(0f, RoomPitch, 0f);

            // 미리보기 속 캐릭터는 지운다: 지금 캐릭터가 직접 걸어 들어가 그 자리에 서게 된다
            Transform previewPlayer = preview.transform.Find("Player");
            if (previewPlayer != null)
            {
                arrival = previewPlayer.position;
                Object.DestroyImmediate(previewPlayer.gameObject);
            }

            StripToVisual(preview);
            preview.SetActive(false);
        }

        EditorSceneManager.CloseScene(next, true);
        EditorSceneManager.SetActiveScene(current);
        return preview;
    }

    // ======================================================================
    //  공통: 방과 부품 만들기
    // ======================================================================

    // 방의 뼈대: 바닥(타일 조각), 바깥 벽, 위·아래 문
    private static World CreateWorld()
    {
        World world = new World();
        world.root = new GameObject("World").transform;
        world.root.position = Vector3.zero;

        // 바닥: 약 1칸 크기 타일로 나눠서 소리가 지나간 자리만 드러나게
        GameObject floor = CreateBox(world.root, "Floor", Vector2.zero, new Vector2(9.5f, 11.5f), FloorTint, 0.1f);
        floor.transform.Find("Visual").localPosition = new Vector3(0f, 0f, 0.05f);
        SplitVisual(floor, 10, 12);
        world.floorReveal = floor.AddComponent<EchoRevealable>();
        world.floorReveal.glowMaterial = GetGlowMaterial();
        world.floorReveal.intensity = 0.5f; // 바닥은 벽보다 은은하게

        // 천장: 벽 꼭대기 높이에 덮는 얇은 판. 바닥처럼 1칸 조각으로 나뉘고, 소리가 지나가면 벽과 같은 색으로 윤곽이 드러난다
        GameObject ceiling = CreateBox(world.root, "Ceiling", Vector2.zero, new Vector2(9.5f, 11.5f), WallTint, 0.1f);
        ceiling.transform.Find("Visual").localPosition = new Vector3(0f, 0f, -WallHeight - 0.05f);
        SplitVisual(ceiling, 10, 12);
        world.ceilingReveal = ceiling.AddComponent<EchoRevealable>();
        world.ceilingReveal.glowMaterial = GetGlowMaterial();
        world.ceilingReveal.gridLines = false;

        // 바깥 벽 (방 안쪽 크기: 가로 9, 세로 11)
        AddWall(world, "Wall Left", new Vector2(-4.75f, 0f), new Vector2(0.5f, 12f));
        AddWall(world, "Wall Right", new Vector2(4.75f, 0f), new Vector2(0.5f, 12f));

        // 위쪽 벽: 가운데에 다음 방으로 가는 출구 문 (클리어하면 열린다)
        AddWall(world, "Wall Top Left", new Vector2(-3f, 5.75f), new Vector2(4f, 0.5f));
        AddWall(world, "Wall Top Right", new Vector2(3f, 5.75f), new Vector2(4f, 0.5f));
        GameObject exitDoor = CreateRisingBox(world.root, "Exit Door", new Vector2(0f, 5.75f), new Vector2(2f, 0.5f), PassageDoorColor);
        exitDoor.AddComponent<BoxCollider2D>();
        AttachDoorModel(exitDoor);
        world.exitDoor = exitDoor.GetComponent<HeightAnimator>();

        // 아래쪽 벽: 가운데에 앞 방에서 들어온 입구 문 (씬이 시작되면 등 뒤에서 닫힌다)
        AddWall(world, "Wall Bottom Left", new Vector2(-3f, -5.75f), new Vector2(4f, 0.5f));
        AddWall(world, "Wall Bottom Right", new Vector2(3f, -5.75f), new Vector2(4f, 0.5f));
        GameObject entranceDoor = CreateRisingBox(world.root, "Entrance Door", new Vector2(0f, -5.75f), new Vector2(2f, 0.5f), PassageDoorColor);
        entranceDoor.AddComponent<BoxCollider2D>();
        AttachDoorModel(entranceDoor);
        entranceDoor.AddComponent<EntranceDoor>();

        return world;
    }

    // 벽: 높이 WallHeight 의 상자. 충돌은 바닥 평면의 2D 상자 하나로 판정하고,
    // 보이는 부분은 1칸 단위 조각으로 나눈다 (소리가 닿은 부분의 윤곽만 드러나게)
    private static void AddWall(World world, string name, Vector2 localPosition, Vector2 size)
    {
        GameObject wall = CreateBox(world.root, name, localPosition, size, WallTint, WallHeight);
        wall.AddComponent<BoxCollider2D>();

        int countX = size.x >= size.y ? Mathf.Max(1, Mathf.RoundToInt(size.x)) : 1;
        int countY = size.x >= size.y ? 1 : Mathf.Max(1, Mathf.RoundToInt(size.y));
        SplitVisual(wall, countX, countY);
    }

    // 출구 버튼: 출구 문 오른쪽 옆에 남쪽(방 안)을 보고 선 버튼 받침대 (AI 3D 모델). E 로 누르면 문이 열린다
    //  (예전: 바닥의 초록 판을 밟으면 클리어 → 목표 지점이 눈에 안 띄고 "어디가 출구냐"는 피드백)
    //  문 가운데(x -0.4 ~ 0.4)로 걸어 나가는 길은 막지 않는다
    private static ExitButton AddExit(World world, Vector2 localPosition)
    {
        GameObject buttonObject = CreateModelDevice(world.root, "Exit Button", "button", localPosition, new Vector2(0.45f, 0.45f),
            new Color(0.40f, 0.45f, 0.48f), Quaternion.Euler(0f, 0f, 180f) * Quaternion.Euler(-90f, 0f, 0f), 1.0f, false);
        ExitButton button = buttonObject.AddComponent<ExitButton>();
        button.pressClip = LoadClip("reflector_turn");
        return button;
    }

    // 데이터 조각: 작은 상자. 소리가 닿으면 하늘색으로 드러나고, 위로 지나가면 회수된다
    private static GameObject AddDataFragment(Stage stage, Vector2 localPosition, string label)
    {
        GameObject fragmentObject = CreateDataDrive(stage.world.root, "Data Fragment", localPosition);
        BoxCollider2D fragmentCollider = fragmentObject.GetComponent<BoxCollider2D>(); // SSD 모델이면 이미 있고, 상자로 대신했으면 없다
        if (fragmentCollider == null) fragmentCollider = fragmentObject.AddComponent<BoxCollider2D>();
        fragmentCollider.isTrigger = true;
        fragmentObject.AddComponent<DataFragment>().label = label;
        stage.gameManager.fragmentsRequired++;
        return fragmentObject;
    }

    // UI 이미지 (png) 를 Sprite 로 불러온다. 처음이면 가져오기 설정을 Sprite 로 바꾼다
    private static Sprite LoadSprite(string path)
    {
        AssetDatabase.ImportAsset(path);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            return null;
        }
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // Assets/Audio 에 있는 소리 파일 (AI 로 만든 효과음). 없으면 null → 코드가 임시 소리를 쓰거나 소리 없이 동작
    private static AudioClip LoadClip(string name)
    {
        foreach (string extension in new[] { ".wav", ".mp3", ".ogg" })
        {
            string path = "Assets/Audio/" + name + extension;
            if (!File.Exists(path)) continue;
            AssetDatabase.ImportAsset(path); // 방금 넣거나 바꾼 파일도 확실히 불러오게 (안 하면 빈 소리로 저장될 수 있다)
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null)
            {
                return clip;
            }
            Debug.LogWarning("소리 파일을 불러오지 못함: " + path);
        }
        return null;
    }

    // 1인칭 손 (AI 3D 모델 hand.obj = 오른손). 카메라의 자식으로 두 개 만들고, 왼손은 x 크기를 -1 로 뒤집는다
    //  카메라 기준 좌표라 이 게임의 "-Z 위쪽" 규칙과 상관없이 x 오른쪽, y 위, z 앞
    //  모델이 없으면 손 없이 진행 (예전과 같음)
    private static void AddHands(Transform cameraTransform, PlayerController player)
    {
        Mesh mesh = LoadModelMesh("hand");
        if (mesh == null) return;
        const float handHeight = 0.17f; // 손목 ~ 가운데 손가락 끝
        float scale = handHeight / Mathf.Max(0.001f, mesh.bounds.size.y);
        Transform[] hands = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject hand = new GameObject(i == 0 ? "Left Hand" : "Right Hand");
            hand.transform.SetParent(cameraTransform, false);
            if (i == 0) hand.transform.localScale = new Vector3(-1f, 1f, 1f); // 왼손 = 오른손 거울상
            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(hand.transform, false);
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterial = litMaterial;
            visual.transform.localScale = Vector3.one * scale;
            // 손목(모델 아래쪽 가운데)이 hand 의 원점에 오게
            Bounds b = mesh.bounds;
            visual.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z) * scale;
            hand.AddComponent<Tint>().Color = new Color(0.95f, 0.85f, 0.75f);
            hands[i] = hand.transform;
        }
        FirstPersonHands rig = cameraTransform.gameObject.AddComponent<FirstPersonHands>();
        rig.leftHand = hands[0];
        rig.rightHand = hands[1];
        rig.player = player;
    }

    // 플레이어: 2D 판정(리지드바디, 콜라이더)은 루트에, 눈 위치에 1인칭 카메라
    private static void AddPlayer(Stage stage, Vector2 localPosition)
    {
        World world = stage.world;
        GameObject playerObject = new GameObject("Player");
        playerObject.transform.SetParent(world.root, false);
        playerObject.transform.localPosition = localPosition;
        playerObject.AddComponent<Tint>(); // 추락·충격 연출 코드와의 호환용 (1인칭이라 몸은 그리지 않는다)

        Rigidbody2D playerRigidbody = playerObject.AddComponent<Rigidbody2D>();
        playerRigidbody.gravityScale = 0f;
        playerRigidbody.freezeRotation = true;
        playerRigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        playerRigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
        BoxCollider2D playerCollider = playerObject.AddComponent<BoxCollider2D>();
        playerCollider.size = new Vector2(0.75f, 0.62f);

        PlayerController player = playerObject.AddComponent<PlayerController>();
        player.worldIndex = 0;
        player.isControlled = true; // 조작할 캐릭터는 하나뿐
        player.echo = stage.echo;   // 발소리와 손뼉
        player.fallClip = LoadClip("fall_whoosh");
        player.landClip = LoadClip("jump_land");
        // 장치 앞에서 뜨는 안내 문구 (화면 가운데 조준점 조금 아래)
        player.interactPrompt = CreateText(stage.canvas, "Interact Prompt", "", 30,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -95f), new Vector2(800f, 50f), new Color(1f, 0.9f, 0.5f));
        world.player = player;

        // 1인칭 카메라: 플레이어 눈 위치(바닥에서 EyeHeight 위 = -Z 방향)
        GameObject cameraObject = new GameObject("Camera");
        cameraObject.transform.SetParent(playerObject.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 0f, -EyeHeight);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 70f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 60f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        cameraObject.AddComponent<AudioListener>();
        FirstPersonCamera view = cameraObject.AddComponent<FirstPersonCamera>();
        AddHands(cameraObject.transform, player);
        view.player = player;
        player.view = view;
        world.camera = camera;
    }

    // 화면 글리치용 색 띠 6개와 깨진 픽셀 블록 12개를 화면 맨 위에 깐다 (평소에는 꺼져 있음)
    // cameras: 글리치 때 위아래로 살짝 튀게 할 카메라들
    private static GlitchOverlay AddGlitchOverlay(Transform canvas, params Camera[] cameras)
    {
        GameObject overlayObject = new GameObject("Glitch Overlay");
        overlayObject.transform.SetParent(canvas, false);
        RectTransform overlayRect = overlayObject.AddComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        Image[] bars = new Image[6];
        for (int i = 0; i < bars.Length; i++)
        {
            GameObject barObject = new GameObject("Bar " + i);
            barObject.transform.SetParent(overlayObject.transform, false);
            bars[i] = barObject.AddComponent<Image>();
            bars[i].raycastTarget = false;
            RectTransform barRect = bars[i].rectTransform;
            barRect.offsetMin = Vector2.zero;
            barRect.offsetMax = Vector2.zero;
        }

        Image[] blocks = new Image[12];
        for (int i = 0; i < blocks.Length; i++)
        {
            GameObject blockObject = new GameObject("Block " + i);
            blockObject.transform.SetParent(overlayObject.transform, false);
            blocks[i] = blockObject.AddComponent<Image>();
            blocks[i].raycastTarget = false;
        }

        GlitchOverlay glitch = overlayObject.AddComponent<GlitchOverlay>();
        glitch.bars = bars;
        glitch.blocks = blocks;
        glitch.cameras = cameras;
        return glitch;
    }

    // 스테이지 시작 때 잠깐 떠오르는 한 줄 독백 (eerie = 서늘한 글리치 연출)
    private static void AddMonologue(Stage stage, string line, bool eerie)
    {
        Color color = eerie ? new Color(0.95f, 0.62f, 0.68f) : new Color(0.92f, 0.92f, 1f);
        Text text = CreateText(stage.canvas, "Monologue", line,
            40, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1500f, 140f), color);
        Shadow shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
        shadow.effectDistance = new Vector2(2f, -2f);

        StageMonologue monologue = text.gameObject.AddComponent<StageMonologue>();
        monologue.monologueText = text;
        monologue.holdTime = 3f;
        monologue.eerie = eerie;
    }

    // 이야기만 나오는 씬(타이틀, 엔딩)의 공통 뼈대: 검은 배경 카메라 + 캔버스 + 문장 + Enter 안내
    private static StorySequence CreateStoryScene(string[] lines, string nextScene, out Transform canvasTransform)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Camera camera = new GameObject("Camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.02f, 0.02f, 0.04f);
        camera.gameObject.AddComponent<AudioListener>(); // 소리를 듣는 귀 (없으면 타이틀·스토리에서 음악과 효과음이 안 들린다)

        GameObject canvasObject = new GameObject("Canvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasTransform = canvasObject.transform;

        Text lineText = CreateText(canvasTransform, "Line Text", "",
            44, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 300f), new Color(0.92f, 0.92f, 1f));
        Text promptText = CreateText(canvasTransform, "Prompt Text", "",
            26, new Vector2(1f, 0f), new Vector2(-120f, 60f), new Vector2(200f, 40f), new Color(1f, 1f, 1f, 0.5f));

        AddGlitchOverlay(canvasTransform, camera);

        StorySequence story = canvasObject.AddComponent<StorySequence>();
        story.lines = lines;
        story.lineText = lineText;
        story.promptText = promptText;
        story.nextScene = nextScene;
        story.typeClip = LoadClip("story_type");
        story.nextClip = null; // Enter 소리("둥") 없이 타자 소리만 (11/28 피드백)
        return story;
    }

    // 타이틀: 제목 + 이름·학번 → Enter → 도입 이야기 → 첫 스테이지
    private static void BuildTitleScene()
    {
        Transform canvasTransform;
        StorySequence intro = CreateStoryScene(IntroLines, IntroLabSceneName, out canvasTransform);
        intro.playOnStart = false;

        GameObject titlePanel = new GameObject("Title Panel");
        titlePanel.transform.SetParent(canvasTransform, false);
        RectTransform panelRect = titlePanel.AddComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        // 엠블럼: 제미나이로 만든 동심원 물결 (원 바깥은 투명하게 다듬어 Assets/UI/title_emblem.png). 제목 글자 뒤에 깔린다
        Sprite emblemSprite = LoadSprite("Assets/UI/title_emblem.png");
        TitleEmblem titleEmblem = null;
        if (emblemSprite != null)
        {
            GameObject emblemObject = new GameObject("Title Emblem");
            emblemObject.transform.SetParent(titlePanel.transform, false);
            Image emblem = emblemObject.AddComponent<Image>();
            emblem.sprite = emblemSprite;
            emblem.preserveAspect = true;
            emblem.raycastTarget = false;
            emblem.color = new Color(1f, 1f, 1f, 0.4f); // 글자가 잘 읽히게 어둡게 (더 진하게 하려면 이 값을 올린다)
            RectTransform emblemRect = emblem.rectTransform;
            emblemRect.anchorMin = emblemRect.anchorMax = new Vector2(0.5f, 0.5f);
            emblemRect.anchoredPosition = Vector2.zero; // 화면 정중앙
            emblemRect.sizeDelta = new Vector2(820f, 820f); // 정중앙에서 아래 "Enter: 시작" 글자에 닿지 않는 크기
            titleEmblem = emblemObject.AddComponent<TitleEmblem>();
        }

        CreateText(titlePanel.transform, "Title Text", "E C H O",
            110, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1600f, 150f), new Color(0.85f, 0.95f, 1f)).font = GetUiFont(true);
        CreateText(titlePanel.transform, "Sub Text", "렌더러가 멈춘 세계, 소리로 길을 찾아라",
            36, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1400f, 60f), new Color(0.6f, 0.8f, 1f));
        CreateText(titlePanel.transform, "Author Text", PlayerName + "  ·  " + StudentId,
            28, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1000f, 50f), new Color(1f, 1f, 1f, 0.6f));
        CreateText(titlePanel.transform, "Start Text", "Enter: 시작",
            30, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(600f, 50f), new Color(0.5f, 1f, 0.9f));

        TitleScreen title = canvasTransform.gameObject.AddComponent<TitleScreen>();
        title.titlePanel = titlePanel;
        title.intro = intro;
        title.startClip = LoadClip("ui_start");
        title.emblem = titleEmblem;

        AddSceneMusic("title", 0.5f, 1.5f); // 타이틀 + 도입 이야기
        Directory.CreateDirectory(SceneFolder);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SceneFolder + TitleSceneName + ".unity");
    }

    // 게임 속에서 눈을 뜬 뒤의 이야기 → 첫 스테이지
    private static void BuildAwakeningScene()
    {
        Transform canvasTransform;
        CreateStoryScene(AwakeningLines, SceneName(0), out canvasTransform);
        AddSceneMusic("play", 0.16f, 3f); // 눈을 뜬 순간부터 플레이 음악이 서서히
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SceneFolder + AwakeningSceneName + ".unity");
    }

    // 인트로 컷신 씬: 조명이 켜진 새벽 실습실 (AI 3D 소품: 책상 세트, 의자, 서버랙)
    // 내 자리 모니터 화면 위치는 책상 모델에서 "위쪽 38% 높이에 있는 꼭짓점들"의 범위로 찾는다 (= 모니터)
    private static readonly Color LabFloor = new Color(0.22f, 0.23f, 0.27f);
    private static readonly Color LabWall = new Color(0.30f, 0.32f, 0.38f);

    // 실습실 씬에서 컷신 스크립트가 쓰는 것들
    private class Lab
    {
        public Camera camera;
        public Vector3 seatPosition;   // 의자에 앉은 눈 위치
        public Vector3 screenFront;    // 내 모니터 화면 앞면 가운데
        public Text screenText;
        public Image screenBackground;
        public Light[] roomLights;
        public Light screenLight;
        public Text subtitle;
        public Image blackout;
        public Transform canvas;
    }

    // 인트로: 새벽 (푸른빛), 빌드 → 크래시 → 빨려 들어감 → 깨어남
    private static void BuildIntroLabScene()
    {
        Lab lab = CreateLab(false);
        IntroCutscene cutscene = lab.canvas.gameObject.AddComponent<IntroCutscene>();
        cutscene.cam = lab.camera;
        cutscene.screenPoint = lab.screenFront;
        cutscene.screenText = lab.screenText;
        cutscene.screenBackground = lab.screenBackground;
        cutscene.subtitle = lab.subtitle;
        cutscene.blackout = lab.blackout;
        cutscene.roomLights = lab.roomLights;
        cutscene.screenLight = lab.screenLight;
        cutscene.nextScene = AwakeningSceneName;
        cutscene.crashClip = LoadClip("crash");
        AddSceneMusic("title", 0.4f, 1.5f); // 인트로 장면에도 타이틀 음악이 이어지다가, 크래시 순간 IntroCutscene 이 끊는다
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SceneFolder + IntroLabSceneName + ".unity");
    }

    // 엔딩: 아침 (따뜻한 빛), 모니터 밖으로 빠져나와 빌드 성공 화면 → 타이틀
    private static void BuildEndingLabScene()
    {
        Lab lab = CreateLab(true);
        EndingCutscene cutscene = lab.canvas.gameObject.AddComponent<EndingCutscene>();
        cutscene.cam = lab.camera;
        cutscene.seatPosition = lab.seatPosition;
        cutscene.screenPoint = lab.screenFront;
        cutscene.screenText = lab.screenText;
        cutscene.subtitle = lab.subtitle;
        cutscene.blackout = lab.blackout;
        // 이름·학번 + AI 에셋 출처 (Hi3D 무료 모델은 CC BY 4.0 이라 "Generated by Hitem3D", ElevenLabs 무료 플랜은 elevenlabs.io 표기가 필요)
        cutscene.credit = PlayerName + "  ·  " + StudentId
            + "\n   3D: Generated by Hitem3D\n   SFX: elevenlabs.io · Music: Suno";
        cutscene.nextScene = TitleSceneName;
        cutscene.successClip = LoadClip("build_success");
        cutscene.whooshClip = LoadClip("drop_whoosh");
        cutscene.thudClip = LoadClip("land_thud");
        cutscene.clapClip = LoadClip("clap");
        lab.blackout.color = Color.black; // 암전 상태에서 시작
        // 엔딩 음악: 밝은 곡 대신 "겨우 빠져나왔지만 컴퓨터가 아직 이상한" 어두운 곡 (bgm_ending_dark). 파일이 없으면 음악 없이 (예전 밝은 곡은 쓰지 않는다)
        AddSceneMusic("ending_dark", 0.4f, 4f); // 4초에 걸쳐 천천히 커진다 (첫 "뚠" 소리가 갑자기 튀어나온다는 피드백) // 파일은 +6dB 로 키워 두고, 재생은 조금 작게 (최대 볼륨은 크다는 피드백)
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SceneFolder + EndingLabSceneName + ".unity");
    }

    // 실습실: 방, AI 소품, 조명, 카메라(내 자리), 모니터 화면, 자막
    // 내 모니터 위치는 책상 모델에서 "위쪽 38% 높이에 있는 꼭짓점들"의 범위로 찾는다 (= 모니터)
    private static Lab CreateLab(bool morning)
    {
        Lab result = new Lab();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = morning ? new Color(0.42f, 0.36f, 0.30f) : new Color(0.16f, 0.18f, 0.24f); // 아침: 따뜻하게 / 새벽: 푸르스름하게

        GameObject volumeObject = new GameObject("Post Process Volume");
        Volume volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = GetVolumeProfile();

        World lab = new World();
        lab.root = new GameObject("Lab").transform;

        // 방: 바닥 + 벽 4면
        CreateBox(lab.root, "Floor", Vector2.zero, new Vector2(12f, 10f), LabFloor, 0.02f);
        CreateBox(lab.root, "Wall North", new Vector2(0f, 5.1f), new Vector2(12.4f, 0.2f), LabWall, 2.6f);
        CreateBox(lab.root, "Wall South", new Vector2(0f, -5.1f), new Vector2(12.4f, 0.2f), LabWall, 2.6f);
        CreateBox(lab.root, "Wall East", new Vector2(6.1f, 0f), new Vector2(0.2f, 10.4f), LabWall, 2.6f);
        CreateBox(lab.root, "Wall West", new Vector2(-6.1f, 0f), new Vector2(0.2f, 10.4f), LabWall, 2.6f);

        // 책상 3줄 x 3자리 (모니터는 -Y 를 본다). 가운데 줄 가운데가 내 자리
        GameObject myDesk = null;
        float[] rows = { -2.4f, 0f, 2.4f };
        float[] columns = { -3.2f, 0f, 3.2f };
        foreach (float y in rows)
        {
            foreach (float x in columns)
            {
                GameObject desk = AddProp(lab, "desk_set", new Vector2(x, y), 0.8f, 180f);
                if (x == 0f && y == 0f)
                {
                    myDesk = desk; // 내 의자는 카메라가 앉아 있으니 뺀다
                }
                else
                {
                    AddProp(lab, "chair", new Vector2(x, y - 0.45f), 0.55f, 0f);
                }
            }
        }
        AddProp(lab, "server_rack", new Vector2(-5.4f, 4.4f), 1.6f, 180f);
        AddProp(lab, "server_rack", new Vector2(-4.5f, 4.4f), 1.6f, 180f);
        AddProp(lab, "server_rack", new Vector2(5.4f, 4.4f), 1.6f, 180f);

        // 내 모니터 위치 찾기 (모델이 없으면 대략적인 위치)
        Vector3 screenCenter = new Vector3(0f, 0f, -0.62f);
        Vector2 screenSize = new Vector2(0.4f, 0.25f);
        float screenFrontY = -0.05f;
        if (myDesk != null)
        {
            Transform visual = myDesk.transform.Find("Visual");
            Vector3[] vertices = visual.GetComponent<MeshFilter>().sharedMesh.vertices;
            float top = float.MaxValue, bottom = float.MinValue;
            foreach (Vector3 v in vertices)
            {
                float z = visual.TransformPoint(v).z;
                top = Mathf.Min(top, z);       // 위쪽 = -Z 이므로 가장 작은 값이 꼭대기
                bottom = Mathf.Max(bottom, z);
            }
            float threshold = bottom + (top - bottom) * 0.62f;
            Bounds monitor = new Bounds();
            bool any = false;
            foreach (Vector3 v in vertices)
            {
                Vector3 p = visual.TransformPoint(v);
                if (p.z > threshold) continue;
                if (!any) { monitor = new Bounds(p, Vector3.zero); any = true; }
                else monitor.Encapsulate(p);
            }
            if (any)
            {
                screenCenter = monitor.center;
                screenSize = new Vector2(monitor.size.x * 0.85f, monitor.size.z * 0.8f);
                screenFrontY = monitor.min.y - 0.01f; // 모니터 앞면 (카메라 쪽 = -Y)
            }
        }
        result.screenFront = new Vector3(screenCenter.x, screenFrontY, screenCenter.z);

        // 카메라 = 의자에 앉은 내 눈 (화면보다 조금 위에서 내려다본다)
        GameObject cameraObject = new GameObject("Camera");
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.02f, 0.02f, 0.04f);
        camera.fieldOfView = 60f;
        camera.nearClipPlane = 0.02f;
        cameraObject.AddComponent<AudioListener>();
        result.seatPosition = result.screenFront + new Vector3(0f, -0.75f, -0.08f);
        cameraObject.transform.position = result.seatPosition;
        cameraObject.transform.rotation = Quaternion.LookRotation(result.screenFront - result.seatPosition, Vector3.back);
        result.camera = camera;

        // 모니터 화면: 월드 공간 UI (어두워도 보이는 화면)
        GameObject screenObject = new GameObject("Monitor Screen");
        Canvas screenCanvas = screenObject.AddComponent<Canvas>();
        screenCanvas.renderMode = RenderMode.WorldSpace;
        RectTransform screenRect = screenObject.GetComponent<RectTransform>();
        screenRect.sizeDelta = new Vector2(800f, 500f);
        screenRect.position = result.screenFront;
        screenRect.rotation = Quaternion.LookRotation(Vector3.up, Vector3.back); // 화면 앞면이 카메라(-Y)를 본다
        screenRect.localScale = new Vector3(screenSize.x / 800f, screenSize.y / 500f, 1f);
        Image screenBackground = new GameObject("Background").AddComponent<Image>();
        screenBackground.transform.SetParent(screenObject.transform, false);
        screenBackground.color = morning ? new Color(0.03f, 0.10f, 0.08f) : new Color(0.03f, 0.06f, 0.12f);
        RectTransform backgroundRect = screenBackground.rectTransform;
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
        result.screenBackground = screenBackground;
        result.screenText = CreateText(screenObject.transform, "Console", "", 30,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 450f), new Color(0.6f, 1f, 0.75f));
        result.screenText.alignment = TextAnchor.UpperLeft;
        result.screenText.resizeTextForBestFit = true; // 엔딩 크레딧이 길어도 모니터 밖으로 넘치지 않게 글자가 줄어든다
        result.screenText.resizeTextMinSize = 18;
        result.screenText.resizeTextMaxSize = 30;

        // 조명: 천장 등 3개 + 모니터 빛 (+ 아침이면 창문 쪽 햇살)
        Color ceiling = morning ? new Color(1f, 0.92f, 0.8f) : new Color(0.85f, 0.9f, 1f);
        result.roomLights = new[]
        {
            AddGlow(lab.root, "Ceiling Light A", new Vector2(-2.5f, 0f), 2.4f, ceiling, 9f, 8f),
            AddGlow(lab.root, "Ceiling Light B", new Vector2(2.5f, 1.5f), 2.4f, ceiling, 9f, 8f),
            AddGlow(lab.root, "Ceiling Light C", new Vector2(0f, -3f), 2.4f, ceiling, 9f, 8f),
        };
        result.screenLight = AddGlow(lab.root, "Screen Glow", new Vector2(result.screenFront.x, result.screenFront.y - 0.25f), -result.screenFront.z,
            morning ? new Color(0.5f, 1f, 0.7f) : new Color(0.45f, 0.65f, 1f), 2.5f, 1.5f);
        if (morning)
        {
            GameObject sunObject = new GameObject("Morning Sun");
            Light sun = sunObject.AddComponent<Light>();
            sun.type = UnityEngine.LightType.Directional;
            sun.color = new Color(1f, 0.82f, 0.6f);
            sun.intensity = 1.2f;
            sunObject.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, 0.4f, 0.6f), Vector3.back); // 동쪽 위에서 비스듬히
        }

        // 화면 UI: 검은 판, 자막, 건너뛰기 안내, 글리치
        GameObject canvasObject = new GameObject("Canvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        result.canvas = canvasObject.transform;
        Image blackout = new GameObject("Blackout").AddComponent<Image>();
        blackout.transform.SetParent(canvasObject.transform, false);
        blackout.color = new Color(0f, 0f, 0f, 0f);
        blackout.raycastTarget = false;
        RectTransform blackoutRect = blackout.rectTransform;
        blackoutRect.anchorMin = Vector2.zero;
        blackoutRect.anchorMax = Vector2.one;
        blackoutRect.offsetMin = blackoutRect.offsetMax = Vector2.zero;
        result.blackout = blackout;
        result.subtitle = CreateText(canvasObject.transform, "Subtitle", "", 40,
            new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(1600f, 80f), new Color(0.95f, 0.95f, 1f));
        CreateText(canvasObject.transform, "Skip Text", "Enter: 건너뛰기", 22,
            new Vector2(1f, 0f), new Vector2(-130f, 40f), new Vector2(240f, 40f), new Color(1f, 1f, 1f, 0.35f));
        AddGlitchOverlay(canvasObject.transform, camera);
        return result;
    }

    // 미리보기: 장치들의 "처음 상태"를 겉모습에 반영한 뒤, 판정·동작 컴포넌트를 모두 지운다
    private static void StripToVisual(GameObject root)
    {
        // 1) 처음 상태를 겉모습으로: 입구 문은 앞 방에서 들어가는 길이므로 열려 있다
        foreach (EntranceDoor entrance in root.GetComponentsInChildren<EntranceDoor>(true))
        {
            SetVisualHeight(entrance.transform, 0.03f);
        }

        // 2) 통째로 지울 오브젝트: 카메라, 앞 방 벽과 겹치는 장식 벽
        List<GameObject> removeObjects = new List<GameObject>();
        foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
        {
            removeObjects.Add(camera.gameObject);
        }
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            // 다음 씬 안에 들어 있던 "그다음 방" 미리보기도 지운다 (미리보기 안에 미리보기가 계속 쌓이지 않게)
            if (child.name == "Lower Cap" || child.name == "GC Drone" || (child.name == "Next Room Preview" && child != root.transform))
            {
                removeObjects.Add(child.gameObject);
            }
        }
        foreach (GameObject target in removeObjects)
        {
            if (target != null)
            {
                Object.DestroyImmediate(target);
            }
        }

        // 3) 동작 스크립트 지우기 (색 Tint, UI 글자, 조명 설정만 남긴다)
        foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            bool keep = behaviour is Tint || behaviour is Graphic || behaviour is UniversalAdditionalLightData
                || behaviour is EchoRevealable; // 문이 열릴 때 다음 방 윤곽이 빛으로 드러나게 남긴다
            if (!keep)
            {
                Object.DestroyImmediate(behaviour);
            }
        }

        // 4) 물리 판정 지우기
        foreach (Collider2D collider in root.GetComponentsInChildren<Collider2D>(true))
        {
            Object.DestroyImmediate(collider);
        }
        foreach (Rigidbody2D body in root.GetComponentsInChildren<Rigidbody2D>(true))
        {
            Object.DestroyImmediate(body);
        }
        foreach (AudioSource sound in root.GetComponentsInChildren<AudioSource>(true))
        {
            Object.DestroyImmediate(sound); // 미리보기 방의 코어 소리가 앞 방에서 들리지 않게
        }
    }

    private static void SetVisualHeight(Transform box, float height)
    {
        Transform visual = box.Find("Visual");
        if (visual == null)
        {
            return;
        }
        visual.localScale = new Vector3(visual.localScale.x, visual.localScale.y, height);
        visual.localPosition = new Vector3(visual.localPosition.x, visual.localPosition.y, -height / 2f);

        // 3D 문 모델도 같은 높이로 (열린 문 = 바닥 밑으로 내려간 상태)
        Transform model = box.Find("Door Model");
        if (model != null)
        {
            float open = Mathf.Clamp01(1f - height / WallHeight); // 0 = 닫힘, 1 = 열림
            model.localPosition = new Vector3(model.localPosition.x, model.localPosition.y, -(WallHeight + 0.1f) * open); // 천장 속으로 올라간 상태
        }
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

    // 주변을 비추는 점 조명. height 만큼 바닥 위(카메라 쪽)에 띄운다
    // URP 의 점 조명은 거리의 제곱에 반비례해 어두워지므로, 높이 띄울수록 intensity 를 크게 줘야 한다
    private static Light AddGlow(Transform parent, string name, Vector2 localPosition, float height, Color color, float range, float intensity)
    {
        GameObject glowObject = new GameObject(name);
        glowObject.transform.SetParent(parent, false);
        glowObject.transform.localPosition = new Vector3(localPosition.x, localPosition.y, -height);

        Light glow = glowObject.AddComponent<Light>();
        glow.type = UnityEngine.LightType.Point;
        glow.color = color;
        glow.range = range;
        glow.intensity = intensity;
        glow.shadows = LightShadows.None; // 실습실 PC 부담을 줄이기 위해 점 조명 그림자는 끈다
        return glow;
    }

    // 에코 시스템 오브젝트 (EchoSystem 스크립트)
    private static EchoSystem AddEchoSystem(World world)
    {
        GameObject echoObject = new GameObject("Echo System");
        echoObject.transform.SetParent(world.root, false);
        return echoObject.AddComponent<EchoSystem>();
    }

    // 모든 3D 상자가 같이 쓰는 기본 머티리얼 (색은 Tint 가 물체마다 입힌다)
    private static Material GetLitMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(LitMaterialPath);
        if (material == null)
        {
            Directory.CreateDirectory(MaterialFolder);
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, LitMaterialPath);
        }

        // 발광(Emission)을 켜 둔다: 평소엔 검정(빛나지 않음), 에코가 닿은 조각만 EchoRevealable 이 색을 넣는다
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", Color.black);

        // 반짝이는 하이라이트를 없앤다 (하이라이트가 빛 번짐으로 번져 눈부셨음)
        material.SetFloat("_Smoothness", 0f);
        material.SetFloat("_SpecularHighlights", 0f);
        material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");

        // 주변 환경 반사도 끈다 (암흑 스테이지에서 표면이 희미하게 회색으로 비치는 것 방지)
        material.SetFloat("_EnvironmentReflections", 0f);
        material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(material);
        return material;
    }

    // 에코 빛 껍데기 머티리얼: URP Unlit(조명 영향 없음) + 반투명 더하기 섞기(Additive)
    // 검은 화면 위에 색이 더해지듯 빛나고, 투명도(알파)를 줄이면 서서히 사라진다
    private static Material GetGlowMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(GlowMaterialPath);
        if (material == null)
        {
            Directory.CreateDirectory(MaterialFolder);
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(material, GlowMaterialPath);
        }

        material.SetFloat("_Surface", 1f); // 반투명
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.One); // 더하기: 겹칠수록 밝아진다
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(material);
        return material;
    }

    // 포스트 프로세싱 설정 (Bloom: 밝은 곳이 번져 보이는 효과)
    private static VolumeProfile GetVolumeProfile()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(BloomProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, BloomProfilePath);
        }

        Bloom bloom;
        if (!profile.TryGet(out bloom))
        {
            bloom = profile.Add<Bloom>(true);
            bloom.name = "Bloom";
            AssetDatabase.AddObjectToAsset(bloom, profile);
        }

        // 문턱을 높여서 조명 받은 물체는 번지지 않고, 에코 점처럼 아주 밝은 것만 번지게 한다
        bloom.threshold.Override(1.4f);
        bloom.intensity.Override(1.2f);
        bloom.scatter.Override(0.6f);
        EditorUtility.SetDirty(bloom);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    // 구덩이 (빠지면 시작점으로). 바닥 위에 아주 얇게 깔린 검은 판
    private static void AddPit(World world, Vector2 localPosition, Vector2 size)
    {
        GameObject pitObject = CreateBox(world.root, "Pit", localPosition, size, new Color(0.02f, 0.02f, 0.04f), 0.01f);
        BoxCollider2D pitCollider = pitObject.AddComponent<BoxCollider2D>();
        pitCollider.isTrigger = true;
        pitObject.AddComponent<Pit>();
    }

    // 노란 문 (출구 앞을 막는다. 센서·스위치가 열어 준다)
    private static SafeGate AddSafeGate(World world, Vector2 localPosition)
    {
        GameObject gateObject = CreateRisingBox(world.root, "Safe Gate", localPosition, new Vector2(DoorWidth, 0.5f), Yellow);
        gateObject.AddComponent<BoxCollider2D>();
        SafeGate gate = gateObject.AddComponent<SafeGate>();
        gate.moveClip = LoadClip("door_open"); // 출구 문과 같은 문 소리
        return gate;
    }

    // 월드 공간에 놓이는 글자 (캔버스 크기 100픽셀 = 1유닛). lift 만큼 바닥 위(카메라 쪽)에 띄운다
    private static Text AddWorldText(Transform parent, string name, string content, Vector2 localPosition, Vector2 size, int fontSize, Color color, float lift)
    {
        GameObject canvasObject = new GameObject(name);
        canvasObject.transform.SetParent(parent, false);
        canvasObject.transform.localPosition = new Vector3(localPosition.x, localPosition.y, -lift);
        canvasObject.transform.localScale = new Vector3(0.01f, 0.01f, 1f);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 20;
        canvasObject.GetComponent<RectTransform>().sizeDelta = size * 100f;

        GameObject textObject = new GameObject("Text");
        textObject.transform.SetParent(canvasObject.transform, false);
        Text text = textObject.AddComponent<Text>();
        text.text = content;
        text.font = GetUiFont(false);
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        return text;
    }

    // 바닥 평면 위에 높이 height 인 상자를 만든다
    // 루트: 바닥 평면에서의 위치와 크기(x, y)를 가진다. 2D 콜라이더는 여기에 붙인다 (크기 1 x 1 이 스케일과 곱해짐)
    // 자식 "Visual": 실제로 보이는 3D 상자. 3D 콜라이더는 지운다 (판정은 2D 로만 한다)
    private static GameObject CreateBox(Transform parent, string name, Vector2 localPosition, Vector2 size, Color color, float height)
    {
        GameObject box = new GameObject(name);
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPosition;
        box.transform.localScale = new Vector3(size.x, size.y, 1f);

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Visual";
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(box.transform, false);
        visual.transform.localScale = new Vector3(1f, 1f, height);
        visual.transform.localPosition = new Vector3(0f, 0f, -height / 2f);
        visual.GetComponent<MeshRenderer>().sharedMaterial = litMaterial;

        box.AddComponent<Tint>().Color = color;
        return box;
    }

    // 보이는 상자(Visual)를 countX x countY 조각으로 나눈다 (에코가 닿은 부분만 빛나게 하려고)
    // 충돌(루트의 2D 콜라이더)은 그대로 하나다
    private static void SplitVisual(GameObject box, int countX, int countY)
    {
        Transform visual = box.transform.Find("Visual");
        Vector3 scale = visual.localScale;
        float z = visual.localPosition.z;

        for (int x = 0; x < countX; x++)
        {
            for (int y = 0; y < countY; y++)
            {
                GameObject piece = Object.Instantiate(visual.gameObject, box.transform);
                piece.name = "Visual Piece";
                piece.transform.localScale = new Vector3(scale.x / countX, scale.y / countY, scale.z);
                piece.transform.localPosition = new Vector3(-0.5f + (x + 0.5f) / countX, -0.5f + (y + 0.5f) / countY, z);
            }
        }
        Object.DestroyImmediate(visual.gameObject);

        // 새 조각들에도 색을 다시 입힌다
        box.GetComponent<Tint>().Apply();
    }

    // 솟았다 내려가는 상자 (문, 그림자 문, 금고 문)
    // 방 출입문에 AI 3D 문 모델(door.obj)을 씌운다. 판정(콜라이더)과 열고 닫기(HeightAnimator)는 상자 그대로,
    // 보이는 것만 모델로 바꾸고 상자는 숨긴다. 열리면 모델이 바닥 밑으로 내려간다
    //  상자 루트는 (2, 0.5) 로 늘어나 있으므로, 그 아래 한 단계를 역크기로 둬서 모델이 찌그러지지 않게 한다
    private static void AttachDoorModel(GameObject door)
    {
        Vector3 boxScale = door.transform.localScale;
        GameObject holder = new GameObject("Door Model");
        holder.transform.SetParent(door.transform, false);
        holder.transform.localScale = new Vector3(1f / boxScale.x, 1f / boxScale.y, 1f);
        Vector2 footprint;
        GameObject model = AttachModel(holder.transform, "door", Quaternion.Euler(-90f, 0f, 0f), WallHeight, false, 0f, out footprint); // 벽 높이에 맞춘다 (폭은 양옆 벽에 살짝 묻힌다)
        if (model == null)
        {
            Object.DestroyImmediate(holder); // 모델이 없으면 예전 상자 문 그대로
            return;
        }
        door.transform.Find("Visual").GetComponent<MeshRenderer>().enabled = false;
        // 문 두께를 벽 두께(0.5)에 맞춰 얇게: 벽 밖으로 튀어나오지 않게
        if (footprint.y > 0.5f)
        {
            holder.transform.localScale = new Vector3(1f / boxScale.x, (0.5f / footprint.y) / boxScale.y, 1f);
        }
        HeightAnimator animator = door.GetComponent<HeightAnimator>();
        animator.sinkModel = holder.transform;
        animator.liftHeight = WallHeight + 0.1f; // 셔터처럼 위로 올라가 천장 속으로 사라진다 (벽과 겹치지 않게)
        animator.openDuration = 1.8f;            // 느리고 묵직하게 (방 전환은 문이 충분히 올라간 뒤에 걷기 시작한다)
    }

    // GC 스캔 드론 여러 대
    private static Transform[] CreateGcDrones(World world, int count)
    {
        List<Transform> list = new List<Transform>();
        for (int i = 0; i < count; i++)
        {
            Transform drone = CreateGcDrone(world);
            if (drone != null) list.Add(drone);
        }
        return list.ToArray();
    }

    // GC 스캔 드론 (AI 3D 모델 drone.obj): 빨간 스캔선을 쏘며 방을 가로지른다. 평소엔 방 밖에 숨어 있다
    private static Transform CreateGcDrone(World world)
    {
        GameObject drone = new GameObject("GC Drone");
        drone.transform.SetParent(world.root, false);
        drone.transform.localPosition = new Vector3(0f, -20f, 0f);
        Vector2 footprint;
        if (AttachModel(drone.transform, "drone", Quaternion.Euler(-90f, 0f, 0f), 1.1f, true, 0f, out footprint) == null)
        {
            Object.DestroyImmediate(drone);
            return null;
        }
        drone.AddComponent<Tint>().Color = new Color(1f, 0.3f, 0.3f);

        // 비행음: 드론에 붙은 3D 소리. 평소엔 방 밖(y -20)에 숨어 있어 안 들리고, 스캔하며 다가오면 점점 커진다
        AudioClip hum = LoadClip("drone");
        if (hum != null)
        {
            AudioSource source = drone.AddComponent<AudioSource>();
            source.clip = hum;
            source.loop = true;
            source.playOnAwake = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = 7f;  // 다른 구역 드론은 거의 안 들린다
            source.volume = 0.7f;
            source.dopplerLevel = 0f;
        }
        return drone.transform;
    }

    // 소리 다리에 AI 3D 다리 모델(bridge.obj)을 씌운다. 모델은 짧은 한 칸이라 다리 크기에 맞춰 여러 칸을 이어 붙인다
    //  size.x = 폭(동서), size.y = 길이(남북, 건너는 방향). 한 칸의 비율(길이 / 폭 ≈ 2.3)에 가깝게 칸 수를 정한다
    //  상자(판정용)는 지우고 모델만 보인다 → SensorBridge 가 처음엔 숨겼다가 놓일 때 켠다
    private static void AttachBridgeModel(GameObject bridge, Vector2 size)
    {
        Mesh mesh = LoadModelMesh("bridge");
        if (mesh == null) return; // 모델이 없으면 예전 판 그대로
        const float aspect = 2.3f;
        int columns = size.y < size.x * aspect ? Mathf.Max(1, Mathf.RoundToInt(size.x * aspect / size.y)) : 1;
        float columnWidth = size.x / columns;
        int rows = Mathf.Max(1, Mathf.RoundToInt(size.y / (columnWidth * aspect)));
        float rowLength = size.y / rows;

        GameObject holder = new GameObject("Bridge Model");
        holder.transform.SetParent(bridge.transform, false);
        holder.transform.localScale = new Vector3(1f / size.x, 1f / size.y, 1f); // 늘어난 상자 크기를 되돌린다
        Quaternion rotation = Quaternion.Euler(0f, 0f, 90f) * Quaternion.Euler(-90f, 0f, 0f); // 모델의 길이 방향 → 남북
        for (int c = 0; c < columns; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                GameObject segment = new GameObject("Bridge Segment");
                segment.transform.SetParent(holder.transform, false);
                segment.transform.localPosition = new Vector3(-size.x / 2f + columnWidth * (c + 0.5f), -size.y / 2f + rowLength * (r + 0.5f), 0f);
                Vector2 footprint;
                if (AttachModel(segment.transform, "bridge", rotation, columnWidth, true, 0f, out footprint) == null) continue;
                // 폭에 맞춘 뒤, 남은 길이 차이는 남북으로만 살짝 늘이거나 줄인다
                if (footprint.y > 0.001f) segment.transform.localScale = new Vector3(1f, rowLength / footprint.y, 1f);
            }
        }
        Object.DestroyImmediate(bridge.transform.Find("Visual").gameObject);
    }

    // 유리에 AI 3D 창문 모델(window.obj)을 씌운다 (깨지면 모델은 사라지고 코드로 만든 얇은 틀만 남는다)
    private static void AttachWindowModel(GameObject glass, Vector2 size, bool breakable)
    {
        Mesh mesh = LoadModelMesh("window");
        if (mesh == null) return;
        bool alongX = size.x >= size.y;
        float length = alongX ? size.x : size.y;
        GameObject holder = new GameObject("Window Model");
        holder.transform.SetParent(glass.transform, false);
        holder.transform.localScale = new Vector3(1f / size.x, 1f / size.y, 1f);
        // 세로로 놓인 유리는 한 단계 더 두고 90도 돌린다 (늘어난 크기와 회전이 섞여 찌그러지지 않게)
        GameObject turn = new GameObject("Window Turn");
        turn.transform.SetParent(holder.transform, false);
        if (!alongX) turn.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Vector2 footprint;
        if (AttachModel(turn.transform, "window", Quaternion.Euler(-90f, 0f, 0f), length, true, 0f, out footprint) == null)
        {
            Object.DestroyImmediate(holder);
            return;
        }
        Transform pane = glass.transform.Find("Visual");
        if (pane != null) Object.DestroyImmediate(pane.gameObject);
        if (breakable)
        {
            // 코드로 만든 틀은 숨겨 두었다가, 깨진 뒤에만 보인다 (GlassPanel 이 켠다)
            foreach (Transform child in glass.transform)
            {
                if (child.name.StartsWith("Frame")) child.GetComponent<MeshRenderer>().enabled = false;
            }
        }
    }

    private static GameObject CreateRisingBox(Transform parent, string name, Vector2 localPosition, Vector2 size, Color color)
    {
        GameObject box = CreateBox(parent, name, localPosition, size, color, WallHeight);
        HeightAnimator height = box.AddComponent<HeightAnimator>();
        height.visual = box.transform.Find("Visual");
        height.fullHeight = WallHeight;
        return box;
    }

    private static Text CreateText(Transform parent, string name, string content, int fontSize,
        Vector2 anchor, Vector2 anchoredPosition, Vector2 size, Color color)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);

        Text text = textObject.AddComponent<Text>();
        text.text = content;
        text.font = GetUiFont(false);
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

    // UI 글꼴: Assets/Fonts 의 D2Coding (한글 포함 코딩용 글꼴, SIL OFL 라이선스). 없으면 Unity 기본 글꼴
    private static Font GetUiFont(bool bold)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(bold ? "Assets/Fonts/D2CodingBold.ttf" : "Assets/Fonts/D2Coding.ttf");
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    // 빌드 목록을 "스테이지 순서대로 + 그 밖의 기존 씬" 으로 정리한다
    // (R 재시작과 다음 스테이지 이동은 씬이 빌드 목록에 있어야 동작한다)
    private static void RegisterBuildScenes()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();

        // 게임은 빌드 목록의 첫 씬(타이틀)부터 시작한다
        List<string> ordered = new List<string>();
        ordered.Add(TitleSceneName);
        ordered.Add(IntroLabSceneName);
        ordered.Add(AwakeningSceneName);
        for (int i = 0; i < StageBuilders.Length; i++)
        {
            ordered.Add(SceneName(i));
        }
        ordered.Add(EndingLabSceneName);

        foreach (string sceneName in ordered)
        {
            string path = SceneFolder + sceneName + ".unity";
            if (File.Exists(path))
            {
                scenes.Add(new EditorBuildSettingsScene(path, true));
            }
        }

        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
        {
            // 지워진 씬(예: 예전 Stage6)은 목록에서 뺀다 → 남아 있으면 빌드가 실패한다
            if (File.Exists(existing.path) && !scenes.Any(scene => scene.path == existing.path))
            {
                scenes.Add(existing);
            }
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }


}
