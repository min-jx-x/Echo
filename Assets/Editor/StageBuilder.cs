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
        BuildTutorial,  // 걷기, 발소리, 손뼉으로 길 찾기
        BuildMaze,      // 보이지 않는 미로 + 구덩이
        BuildFreeze,    // 음파 동결: 소리를 굳혀 구덩이 건너기 + 데이터 "이름"
        BuildReflector, // 회전 반사판: 소리를 꺾어 숨은 센서를 맞혀 문 열기
        BuildFrequency, // 주파수 조절: 저음으로 벽 너머 전선 보기, 고음으로 유리 깨기 + 데이터 "2022"
        BuildCores,     // 입체 음향 코어 4개를 소리로 찾기 + GC 압박 + 데이터 "4058" → 엔딩
    };

    private static int currentStageIndex; // 지금 만들고 있는 스테이지 번호

    private static string SceneName(int index)
    {
        return "Stage" + index;
    }

    private const string TitleSceneName = "Title";
    private const string EndingSceneName = "Ending";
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

    private static readonly string[] EndingLines =
    {
        "마지막 데이터 조각이 맞춰진다.",
        "[SYSTEM] Rebuilding renderer...",
        "눈이 부시다.",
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
    private const string EchoMaterialPath = MaterialFolder + "EchoDot.mat";
    private const string GlowMaterialPath = MaterialFolder + "EchoGlow.mat";
    private const string BloomProfilePath = "Assets/Settings/StageVolume.asset";
    private const string ParticleMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";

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

        // 마지막 스테이지부터 거꾸로 만든다: 스테이지 N 을 만들 때 N+1 씬이 이미 있어야
        // 그 겉모습을 복사해서 "다음 방 미리보기"를 만들 수 있다
        for (int i = StageBuilders.Length - 1; i >= 0; i--)
        {
            currentStageIndex = i;
            StageBuilders[i]();
        }

        BuildTitleScene();
        BuildIntroLabScene();
        BuildAwakeningScene();
        BuildEndingScene();
        BuildEndingLabScene();
        RegisterBuildScenes();

        EditorSceneManager.OpenScene(SceneFolder + TitleSceneName + ".unity");
        Debug.Log("스테이지 전체 생성 완료");
    }

    // ======================================================================
    //  튜토리얼: 걷기(발소리)와 손뼉으로 보이지 않는 방을 빠져나간다
    //  ㄹ자로 꺾인 벽 두 개. 출구는 위쪽 가운데
    // ======================================================================
    private static void BuildTutorial()
    {
        Stage stage = BeginStage("아무것도 보이지 않는다. 걸으면 발밑이, 손뼉을 치면 멀리까지 윤곽이 떠오른다");
        AddMonologue(stage, "보이지 않는다. 하지만 들린다.\n소리가 닿은 곳만, 세상이 그려진다.", false);
        stage.tip = "막막하면 손뼉부터. 에코가 닿은 곳만 길이 보인다";
        World world = stage.world;

        AddWall(world, "Inner Wall A", new Vector2(-1f, -1.5f), new Vector2(7f, 0.5f)); // 오른쪽으로 돌아간다
        AddWall(world, "Inner Wall B", new Vector2(1f, 1.5f), new Vector2(7f, 0.5f));   // 왼쪽으로 돌아간다

        // 컴퓨터실 소품 (AI 3D 모델)
        AddDeskSpot(world, new Vector2(-4f, -4.3f), -90f);
        AddDeskSpot(world, new Vector2(4f, 0f), 90f);
        AddDeskSpot(world, new Vector2(-4f, 4.4f), -90f);

        AddExit(world, new Vector2(0f, 4.6f));
        AddPlayer(stage, new Vector2(0f, -4.5f));

        FinishStage(stage);
    }

    // 스테이지 1: 보이지 않는 미로
    // 6 x 7 칸 미로를 코드로 만든다 (재귀 백트래킹 = 길이 하나로 이어지고 막다른 길이 많은 "완전 미로")
    // 막다른 칸에는 구덩이가 있다 → 소리로 확인하지 않고 막 들어가면 떨어져서 처음으로 돌아간다
    // 무작위 씨앗을 학번으로 고정해서, 빌드할 때마다 같은 미로가 나온다
    private const int MazeColumns = 6;
    private const int MazeRows = 7;

    private static void BuildMaze()
    {
        Stage stage = BeginStage("보이지 않는 미로. 막다른 길의 바닥은 비어 있다");
        AddMonologue(stage, "발밑이 비어 있는 곳은, 소리도 돌아오지 않는다.\n막다른 길일수록 조심해야 한다.", false);
        stage.tip = "갈림길마다 손뼉으로 먼저 확인하라. 붉게 빛나는 바닥은 구덩이다";
        World world = stage.world;

        float cellWidth = 9f / MazeColumns;   // 1.5
        float cellHeight = 11f / MazeRows;    // 약 1.57
        bool[,] openEast = new bool[MazeColumns, MazeRows];   // (x,y) 칸과 오른쪽 칸 사이가 뚫려 있는지
        bool[,] openNorth = new bool[MazeColumns, MazeRows];  // (x,y) 칸과 위쪽 칸 사이가 뚫려 있는지
        CarveMaze(openEast, openNorth, new System.Random(20224058));

        // 시작 칸(아래 가운데 두 칸)과 출구 칸(위 가운데 두 칸)은 서로 이어 준다 (문이 두 칸 경계에 있어서)
        openEast[2, 0] = true;
        openEast[2, MazeRows - 1] = true;

        System.Func<int, int, Vector2> center = (x, y) =>
            new Vector2(-4.5f + cellWidth * (x + 0.5f), -5.5f + cellHeight * (y + 0.5f));

        for (int x = 0; x < MazeColumns; x++)
        {
            for (int y = 0; y < MazeRows; y++)
            {
                Vector2 c = center(x, y);
                if (x < MazeColumns - 1 && !openEast[x, y])
                {
                    AddWall(world, "Maze Wall", new Vector2(c.x + cellWidth / 2f, c.y), new Vector2(0.3f, cellHeight + 0.3f));
                }
                if (y < MazeRows - 1 && !openNorth[x, y])
                {
                    AddWall(world, "Maze Wall", new Vector2(c.x, c.y + cellHeight / 2f), new Vector2(cellWidth + 0.3f, 0.3f));
                }

                // 막다른 칸 (뚫린 방향이 하나뿐) → 구덩이. 시작/출구 칸은 제외
                bool isStartOrExit = (x == 2 || x == 3) && (y == 0 || y == MazeRows - 1);
                if (!isStartOrExit && CountOpenings(openEast, openNorth, x, y) == 1)
                {
                    AddPit(world, c, new Vector2(cellWidth * 0.75f, cellHeight * 0.75f));
                }
            }
        }

        AddExit(world, new Vector2(0f, center(3, MazeRows - 1).y));
        AddPlayer(stage, new Vector2(0f, center(3, 0).y));

        FinishStage(stage);
    }

    // 재귀 백트래킹 (스택으로 구현): 아직 안 간 이웃 칸으로 벽을 뚫으며 나아가고, 막히면 되돌아온다
    private static void CarveMaze(bool[,] openEast, bool[,] openNorth, System.Random random)
    {
        bool[,] visited = new bool[MazeColumns, MazeRows];
        Stack<Vector2Int> stack = new Stack<Vector2Int>();
        Vector2Int start = new Vector2Int(2, 0);
        visited[start.x, start.y] = true;
        stack.Push(start);
        Vector2Int[] directions = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        while (stack.Count > 0)
        {
            Vector2Int current = stack.Peek();
            List<Vector2Int> candidates = new List<Vector2Int>();
            foreach (Vector2Int direction in directions)
            {
                Vector2Int next = current + direction;
                if (next.x >= 0 && next.x < MazeColumns && next.y >= 0 && next.y < MazeRows && !visited[next.x, next.y])
                {
                    candidates.Add(next);
                }
            }

            if (candidates.Count == 0)
            {
                stack.Pop(); // 막혔다 → 되돌아가기
                continue;
            }

            Vector2Int chosen = candidates[random.Next(candidates.Count)];
            if (chosen.x != current.x) openEast[Mathf.Min(chosen.x, current.x), current.y] = true;
            else openNorth[current.x, Mathf.Min(chosen.y, current.y)] = true;
            visited[chosen.x, chosen.y] = true;
            stack.Push(chosen);
        }
    }

    private static int CountOpenings(bool[,] openEast, bool[,] openNorth, int x, int y)
    {
        int count = 0;
        if (x < MazeColumns - 1 && openEast[x, y]) count++;
        if (x > 0 && openEast[x - 1, y]) count++;
        if (y < MazeRows - 1 && openNorth[x, y]) count++;
        if (y > 0 && openNorth[x, y - 1]) count++;
        return count;
    }

    // 스테이지 2: 음파 동결
    // 구덩이가 두 줄 (가운데에 쉴 수 있는 땅). 손뼉이 퍼지는 순간 우클릭하면 소리가 굳어 4초짜리 발판이 된다
    //  - 굳히기는 3번까지 (떨어지면 다시 채워진다) → 아무 데서나 남발할 수 없다
    //  - 데이터 조각은 두 번째 구덩이 위 허공에 떠 있다 → 굳은 소리의 호가 그 위를 지나가도록 손뼉 위치를 골라야 한다
    //    (예: 가운데 땅 (-1, 0.5) 에서 손뼉 → 반경 약 4 에서 굳히면 (2.9,1.2) → 데이터 (2.5,2.4) → (1.5,3.6) 로 이어지는 호)
    private static void BuildFreeze()
    {
        Stage stage = BeginStage("소리를 굳혀 두 구덩이를 건너라. 데이터는 구덩이 위 허공에 있다");
        stage.guideText.text = "WASD 이동  ·  마우스 시점  ·  클릭 손뼉  ·  Space 점프  ·  우클릭        소리 굳히기 (3회)  ·  R 다시 시작";
        AddMonologue(stage, "소리는 흘러가 버린다.\n붙잡을 수만 있다면, 그 위를 걸을 수 있을 텐데.", false);
        stage.tip = "손뼉이 퍼지는 모습을 보고 우클릭. 소리가 지나는 자리가 발판이 된다";
        World world = stage.world;

        stage.echo.freezeCharges = 3;
        stage.echo.freezeDuration = 4f;

        AddPit(world, new Vector2(0f, -1.4f), new Vector2(9f, 2.4f)); // 첫 번째 구덩이: y -2.6 ~ -0.2
        AddPit(world, new Vector2(0f, 2.4f), new Vector2(9f, 2.4f));  // 두 번째 구덩이: y 1.2 ~ 3.6 (사이 땅 -0.2 ~ 1.2)
        AddDataFragment(stage, new Vector2(2.5f, 2.4f), "이름: " + PlayerName);
        // 컴퓨터실 소품 (가운데 땅은 손뼉 칠 자리라 비워 둔다)
        AddDeskSpot(world, new Vector2(-4f, -4.4f), -90f);
        AddDeskSpot(world, new Vector2(4f, -4.4f), 90f);
        AddDeskSpot(world, new Vector2(4f, 4.6f), 90f);

        AddExit(world, new Vector2(0f, 4.6f));
        AddPlayer(stage, new Vector2(0f, -4.5f));

        FinishStage(stage);
    }

    // 스테이지 3: 반사판 (방을 세 구역으로 나눠 꽉 차게)
    //
    //   y  5.5 ┌──────────────────────────┐
    //          │  서버랙      [출구]    서버랙 │  ← 출구 구역
    //   y  2.5 ├────[센서홈]──[노란문]────────┤  ← 노란 문 (x -2 ~ 0), 센서는 문 왼쪽 벽 홈 안
    //          │  ↑ 위쪽 구역   (가짜 반사판R3, 책상) │
    //   y  0.0 │ 틈 ├──────────────────────┤  ← 벽 W2 (왼쪽에 틈)
    //          │ R2 ←←←← 소리 통로 ←←←← R1   │  ← 통로: 북쪽 소리를 R1 이 서쪽으로, R2 가 다시 북쪽(센서)으로
    //   y -2.4 ├──────────────────┤ 틈   │  ← 벽 W1 (오른쪽에 틈)
    //          │ 책상    [시작]       ↑ 손뼉 자리│  ← 시작 구역
    //   y -5.5 └──────────────────────────┘
    //
    //  - R1 (3.2, -1.2): 시작 0도 → 135도 (E 세 번),  R2 (-3.2, -1.2): 시작 45도 → 135도 (E 두 번)
    //  - 센서는 반사판을 연속 두 번 거친 손뼉에만 반응. 문은 7.5초 동안 열린다 (손뼉 자리에서 문까지 약 12칸을 뛰어야 한다)
    //  - 센서는 2.5초마다 스스로 희미하게 깜빡이고 낮게 삑 울린다 → 처음 보는 사람도 "저기 뭔가 있다"를 알 수 있다
    //  - 위쪽 구역의 R3 는 가짜 (어떻게 돌려도 센서에 닿는 길이 없다)
    private static void BuildReflector()
    {
        Stage stage = BeginStage("반사판 두 개로 소리를 두 번 꺾어 센서를 맞혀라. 문은 잠깐만 열린다");
        stage.guideText.text = "WASD 이동  ·  마우스 시점  ·  클릭 손뼉  ·  Space 점프  ·  E             반사판 45도 돌리기  ·  R 다시 시작  ·  Esc 커서";
        AddMonologue(stage, "곧게 나아가는 소리는 닿지 않는 곳이 있다.\n두 번 꺾어야 닿는 곳도 있다.", false);
        stage.tip = "깜빡이는 센서를 먼저 찾아라. 반사판을 돌리고 손뼉을 치면 윤곽이 꺾이는 길이 보인다";
        World world = stage.world;

        // 출구 앞 가로벽 + 노란 문 (문은 가운데보다 왼쪽: x -2 ~ 0)
        AddDivider(world, 2.5f, -1f);
        SafeGate gate = AddSafeGate(world, new Vector2(-1f, 2.5f));

        // 구역 나누기: W1 (시작 구역 위, 오른쪽에 틈), W2 (통로 위, 왼쪽에 틈)
        AddWall(world, "Wall W1", new Vector2(-1.25f, -2.4f), new Vector2(6.5f, 0.4f));  // x -4.5 ~ 2.0
        AddWall(world, "Wall W2", new Vector2(1.15f, 0f), new Vector2(6.7f, 0.4f));      // x -2.2 ~ 4.5

        // 센서 홈: 노란 문 왼쪽, 가로벽 바로 아래. 좌우가 막혀 있어 아래(R2)에서 곧게 올라오는 소리만 들어간다
        AddWall(world, "Pocket Left", new Vector2(-3.8f, 1.93f), new Vector2(0.2f, 0.65f));
        AddWall(world, "Pocket Right", new Vector2(-2.6f, 1.93f), new Vector2(0.2f, 0.65f));
        GameObject sensorObject = CreateModelDevice(world.root, "Sound Sensor", "mic", new Vector2(-3.2f, 2.08f), new Vector2(0.8f, 0.3f), Yellow,
            Quaternion.Euler(0f, 0f, 180f) * Quaternion.Euler(-90f, 0f, 0f), 1f, false); // 마이크가 아래쪽(반사판 R2)을 본다
        SoundSensor sensor = sensorObject.AddComponent<SoundSensor>();
        sensor.gates = new[] { gate };
        sensor.echo = stage.echo;
        sensor.requiredReflections = 2;
        sensor.holdTime = 7.5f;
        sensor.beaconClip = LoadClip("core_ping");

        AddReflector(world, new Vector2(3.2f, -1.2f), 0f);    // R1
        AddReflector(world, new Vector2(-3.2f, -1.2f), 45f);  // R2
        AddReflector(world, new Vector2(1.8f, 1.1f), 90f);    // R3 (가짜)

        // 컴퓨터실 소품 (소리 통로와 손뼉 자리는 비워 둔다)
        AddDeskSpot(world, new Vector2(-3.9f, -4.6f), -90f);
        AddDeskSpot(world, new Vector2(-2f, -5.1f), 0f);
        AddDeskSpot(world, new Vector2(3.9f, 1.15f), 90f);
        AddProp(world, "server_rack", new Vector2(-3.6f, 5.05f), 1.6f, 180f);
        AddProp(world, "server_rack", new Vector2(3.6f, 5.05f), 1.6f, 180f);

        AddExit(world, new Vector2(0f, 4.6f));
        AddPlayer(stage, new Vector2(0f, -4.5f));

        FinishStage(stage);
    }

    // 회전 반사판: 얇은 판. 2D 콜라이더(단단함)가 함께 돌아가서 소리가 꺾이는 방향이 바뀐다
    private static void AddReflector(World world, Vector2 localPosition, float startAngle)
    {
        GameObject reflectorObject = CreateModelDevice(world.root, "Sound Reflector", "reflector", localPosition, new Vector2(1.4f, 0.15f), new Color(0.75f, 0.8f, 1f),
            Quaternion.Euler(-90f, 0f, 0f), 1.4f, true); // 판의 가로 폭을 1.4 에 맞춘다
        SoundReflector reflector = reflectorObject.AddComponent<SoundReflector>();
        reflector.turnClip = LoadClip("reflector_turn");
        reflector.angle = startAngle;
        reflectorObject.transform.localRotation = Quaternion.Euler(0f, 0f, startAngle);
    }

    // 스테이지 4: 주파수 조절 (마우스 휠 / 1·2·3)
    //  - 아래쪽 벽 스위치 3개 중 하나만 출구 앞 노란 문과 전선으로 이어져 있다
    //  - 전선은 바닥에 숨어 있고, 얇은 벽(통과 불가) 너머로 이어진다. 저음 손뼉만 얇은 벽을 통과하며 전선을 드러낸다
    //  - 왼쪽 아래 구석의 데이터 조각은 유리벽 안에 있다. 고음 손뼉으로 유리를 깨야 한다
    private static void BuildFrequency()
    {
        Stage stage = BeginStage("휠로 주파수를 바꿔라. 저음은 벽을 넘고, 고음은 유리를 깬다");
        stage.guideText.text = "클릭 손뼉  ·  Space 점프  ·  휠 / 1·2·3    주파수 (저음·중음·고음)  ·  우클릭        소리 굳히기 (2회)  ·  E             스위치 누르기  ·  R 다시 시작";
        AddMonologue(stage, "같은 소리라도 높이에 따라 닿는 곳이 다르다.\n낮은 소리는 벽을 지나고, 높은 소리는 무언가를 깨뜨린다.", false);
        stage.tip = "막히면 주파수를 바꿔 다시 손뼉. 같은 방도 소리에 따라 다르게 보인다";
        World world = stage.world;

        stage.echo.allowFrequency = true;
        stage.echo.frequencyText = CreateText(stage.canvas, "Frequency Text", "", 30,
            new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(800f, 50f), Color.white);

        // 출구 앞 가로벽 + 노란 문
        AddDivider(world, 2.5f, 0f);
        SafeGate gate = AddSafeGate(world, new Vector2(0f, 2.5f));

        // 얇은 벽: 사람은 못 지나가지만 저음은 통과한다 (오른쪽 끝에 지나갈 틈)
        GameObject partition = CreateBox(world.root, "Thin Wall", new Vector2(-1.05f, 0.3f), new Vector2(6.9f, 0.2f), new Color(0.55f, 0.45f, 0.65f), 1.6f);
        partition.AddComponent<BoxCollider2D>();
        partition.AddComponent<SoundPermeable>();
        SplitVisual(partition, 7, 1);

        // 스위치 5개. 진짜는 왼쪽에서 두 번째(x = -1.8). 가짜를 누르면 합선 → 과부하
        AddWiredSwitch(stage, new Vector2(-3.6f, -1.8f), null);
        AddWiredSwitch(stage, new Vector2(-1.8f, -1.8f), gate);
        AddWiredSwitch(stage, new Vector2(0f, -1.8f), null);
        AddWiredSwitch(stage, new Vector2(1.8f, -1.8f), null);
        AddWiredSwitch(stage, new Vector2(3.6f, -1.8f), null);

        // 전선 5가닥: 서로 엇갈리고 얇은 벽 너머에서 꺾여서, 저음으로 끝까지 따라가 봐야 어느 것이 문에 닿는지 알 수 있다
        AddWire(world, new Vector2(-1.8f, -1.8f), new Vector2(-1.8f, 0.65f), new Vector2(3.2f, 0.65f), new Vector2(3.2f, 1.9f),
            new Vector2(0.4f, 1.9f), new Vector2(0.4f, 2.2f));                                                                 // 진짜 → 문
        AddWire(world, new Vector2(-3.6f, -1.8f), new Vector2(-3.6f, 1.05f), new Vector2(2.2f, 1.05f), new Vector2(2.2f, 2.2f)); // 가짜 → 벽
        AddWire(world, new Vector2(0f, -1.8f), new Vector2(0f, 1.45f), new Vector2(-4f, 1.45f), new Vector2(-4f, 2.2f));         // 가짜 → 벽
        AddWire(world, new Vector2(1.8f, -1.8f), new Vector2(1.8f, 2.2f));                                                     // 가짜 → 벽
        AddWire(world, new Vector2(3.6f, -1.8f), new Vector2(3.6f, -0.4f), new Vector2(-2.6f, -0.4f), new Vector2(-2.6f, 2.2f)); // 가짜 → 벽

        // 왼쪽 아래 구석: 유리벽 안의 데이터 조각
        AddWall(world, "Glass Room Wall", new Vector2(-3.7f, -3.9f), new Vector2(1.6f, 0.3f));
        GameObject glass = CreateBox(world.root, "Glass Wall", new Vector2(-3.05f, -4.78f), new Vector2(0.2f, 1.45f), new Color(0.75f, 0.95f, 1f), WallHeight);
        glass.AddComponent<BoxCollider2D>();
        GlassPanel glassPanel = glass.AddComponent<GlassPanel>();
        glassPanel.echo = stage.echo;
        glassPanel.breakClip = LoadClip("glass_break");
        AddDataFragment(stage, new Vector2(-3.85f, -4.85f), "학번: 2022");

        // 유리 앞은 구덩이: 고음으로 유리를 깬 뒤, 소리를 굳혀(2회) 건너가야 한다 (스테이지 2 기믹 재사용)
        AddPit(world, new Vector2(-1.975f, -4.625f), new Vector2(1.95f, 1.75f)); // x -2.95 ~ -1.0, y -5.5 ~ -3.75
        stage.echo.freezeCharges = 2;
        stage.echo.freezeDuration = 4f;

        // 컴퓨터실 소품
        AddDeskSpot(world, new Vector2(4f, -4.6f), 90f);
        AddDeskSpot(world, new Vector2(-4f, 4.4f), -90f);

        AddExit(world, new Vector2(0f, 4.6f));
        AddPlayer(stage, new Vector2(0.5f, -4.5f));

        FinishStage(stage);
    }

    // 벽 스위치 (단단한 기둥, E 로 누른다). gate 가 null 이면 가짜
    private static void AddWiredSwitch(Stage stage, Vector2 localPosition, SafeGate gate)
    {
        GameObject switchObject = CreateBox(stage.world.root, "Wired Switch", localPosition, new Vector2(0.5f, 0.5f), new Color(1f, 0.75f, 0.4f), 1f);
        switchObject.AddComponent<BoxCollider2D>();
        WiredSwitch wired = switchObject.AddComponent<WiredSwitch>();
        wired.gates = gate != null ? new[] { gate } : new SafeGate[0];
        wired.echo = stage.echo;
    }

    // 숨은 전선: 점들을 잇는 바닥 위 얇은 띠. 저음이 지나갈 때만 드러난다 (트리거라 소리와 사람 모두 통과)
    private static void AddWire(World world, params Vector2[] points)
    {
        const float width = 0.22f;
        for (int i = 0; i + 1 < points.Length; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[i + 1];
            Vector2 center = (a + b) / 2f;
            Vector2 size = new Vector2(Mathf.Abs(b.x - a.x) + width, Mathf.Abs(b.y - a.y) + width);

            GameObject wire = CreateBox(world.root, "Hidden Wire", center, size, new Color(1f, 0.6f, 0.3f), 0.03f);
            BoxCollider2D wireCollider = wire.AddComponent<BoxCollider2D>();
            wireCollider.isTrigger = true;
            wire.AddComponent<HiddenWire>();
        }
    }

    // 스테이지 5 (마지막): 입체 음향 코어 + 가비지 컬렉터
    //  - 방이 가로벽 3개로 지그재그 길이 되어 있고, 구역마다 구석에 데이터 코어가 하나씩 숨어 있다 (모두 4개)
    //  - 코어는 계속 소리를 낸다 (3D 음향). 헤드폰으로 왼쪽/오른쪽, 크기를 듣고 찾아간다
    //  - 9초 동안 손뼉을 치지 않으면 GC 에게 삭제된다. 하지만 손뼉을 치면 코어 소리가 잠깐 묻힌다
    //  - 코어 4개 = 학번 뒷자리 4, 0, 5, 8 → 모두 모으고 출구로 나가면 엔딩
    private static void BuildCores()
    {
        Stage stage = BeginStage("코어의 소리를 따라가라. 너무 오래 조용하면 GC 가 지운다 (헤드폰 권장)");
        stage.guideText.text = "WASD 이동  ·  마우스 시점  ·  클릭 손뼉  ·  Space 점프  ·  GC 경고       7초 동안 손뼉이 없으면 삭제  ·  헤드폰        코어 소리의 방향을 듣는다  ·  R 다시 시작";
        AddMonologue(stage, "가비지 컬렉터가 돌기 시작했다. 아무 소리도 내지 않는 객체는 지워진다.\n깨진 데이터는 소리가 갈라진다. 잘 들어야 한다.", true);
        stage.tip = "멈춰서 듣고, 잊지 말고 손뼉. 에코는 보는 것, 코어 소리는 듣는 것";
        World world = stage.world;

        // 지그재그 길: 아래 → (오른쪽 틈) → 가운데 아래 → (왼쪽 틈) → 가운데 위 → (오른쪽 틈) → 위
        AddWall(world, "Zigzag A", new Vector2(-1.75f, -2.6f), new Vector2(5.5f, 0.4f));
        AddWall(world, "Zigzag B", new Vector2(1.75f, 0.5f), new Vector2(5.5f, 0.4f));
        AddWall(world, "Zigzag C", new Vector2(-1.5f, 3.2f), new Vector2(6f, 0.4f));
        AddPit(world, new Vector2(1.5f, -1f), new Vector2(1.5f, 1.5f));
        AddPit(world, new Vector2(-1.5f, 1.8f), new Vector2(1.5f, 1.2f));

        // GC (가짜 코어가 참조하므로 먼저 만든다)
        GameObject gcObject = new GameObject("Garbage Collector");
        GarbageCollector gc = gcObject.AddComponent<GarbageCollector>();
        gc.echo = stage.echo;
        gc.warnAfter = 4.5f;
        gc.deleteAfter = 7f;
        gc.warningClip = LoadClip("gc_warning");
        gc.warningText = CreateText(stage.canvas, "GC Warning", "", 34,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -160f), new Vector2(1400f, 100f), new Color(1f, 0.3f, 0.3f));

        AudioClip hum = LoadClip("core_hum");
        AddCore(stage, new Vector2(3.8f, -4.6f), "학번 조각 · 4", hum, 0.9f);
        AddCore(stage, new Vector2(-3.8f, -1f), "학번 조각 · 0", hum, 1.0f);
        AddCore(stage, new Vector2(3.7f, 2.4f), "학번 조각 · 5", hum, 1.1f);
        AddCore(stage, new Vector2(-3.7f, 4.6f), "학번 조각 · 8", hum, 1.2f);

        // 가짜 코어 2개: 겉모습은 같고 소리만 갈라진다 (진짜 코어와 같은 구역의 반대쪽 구석)
        AudioClip corruptHum = LoadClip("core_corrupt");
        AddCorruptCore(stage, gc, new Vector2(-3.8f, -4.6f), corruptHum, 0.95f);
        AddCorruptCore(stage, gc, new Vector2(-3.7f, 2.6f), corruptHum, 1.15f);

        // 서버실: 서버랙 (코어 소리가 서버에서 울리는 느낌). 지그재그 길을 막지 않게 벽에 붙여 둔다
        AddProp(world, "server_rack", new Vector2(-2.2f, -5.05f), 1.6f, 0f);
        AddProp(world, "server_rack", new Vector2(2.2f, -5.05f), 1.6f, 0f);
        AddProp(world, "server_rack", new Vector2(3f, -0.12f), 1.6f, 180f);
        AddProp(world, "server_rack", new Vector2(2.5f, 1.15f), 1.6f, 0f);
        AddProp(world, "server_rack", new Vector2(2.7f, 5.05f), 1.6f, 180f);
        AddProp(world, "server_rack", new Vector2(3.55f, 5.05f), 1.6f, 180f);

        AddExit(world, new Vector2(0f, 4.6f));
        AddPlayer(stage, new Vector2(0f, -4.5f));

        FinishStage(stage);
    }

    // 가짜 코어: 데이터 조각과 똑같이 생겼지만 밟으면 과부하 + GC 가 바로 다가온다
    private static void AddCorruptCore(Stage stage, GarbageCollector gc, Vector2 localPosition, AudioClip hum, float pitch)
    {
        GameObject core = CreateDataDrive(stage.world.root, "Corrupt Core", localPosition);
        BoxCollider2D coreCollider = core.GetComponent<BoxCollider2D>(); // SSD 모델이면 이미 있고, 상자로 대신했으면 없다
        if (coreCollider == null) coreCollider = core.AddComponent<BoxCollider2D>();
        coreCollider.isTrigger = true;
        CorruptCore corrupt = core.AddComponent<CorruptCore>();
        corrupt.echo = stage.echo;
        corrupt.gc = gc;
        core.AddComponent<AudioSource>();
        SoundCore sound = core.AddComponent<SoundCore>();
        sound.humClip = hum;
        sound.pingClip = LoadClip("core_ping");
        sound.pitch = pitch;
        sound.corrupted = true;
    }

    // 데이터 코어: 데이터 조각 + 계속 울리는 3D 소리
    private static void AddCore(Stage stage, Vector2 localPosition, string label, AudioClip hum, float pitch)
    {
        GameObject core = AddDataFragment(stage, localPosition, label);
        core.name = "Data Core";
        core.AddComponent<AudioSource>();
        SoundCore sound = core.AddComponent<SoundCore>();
        sound.humClip = hum;
        sound.pingClip = LoadClip("core_ping");
        sound.pitch = pitch;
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
        return prop;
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
        return root;
    }

    // OBJ 안의 메시. 실행 중에 꼭짓점을 읽어 윤곽선을 만들므로 "Read/Write" 를 켜 둔다 (빌드에서도 읽을 수 있게)
    private static Mesh LoadModelMesh(string modelName)
    {
        string path = "Assets/Models/" + modelName + ".obj";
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
        public int index = 0;               // 세계 번호 (이 버전은 세계가 하나뿐)
    }

    private class Stage
    {
        public World world;
        public GameManager gameManager;
        public EchoSystem echo;
        public Text guideText;
        public Text controlsText;        // Tab 조작법 창의 본문
        public string tip;               // 스테이지 팁 한 줄 (에코를 쓰라는 힌트)
        public ControlsOverlay controls;
        public Transform canvas;
        public GlitchOverlay glitch;
    }

    // 빈 씬을 만들고 암흑, 게임 매니저, 방, 에코, UI 를 배치한다
    private static Stage BeginStage(string goalMessage)
    {
        string stageLabel = "Stage " + currentStageIndex;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Stage stage = new Stage();

        // 완전한 암흑: 환경광 0, 조명 없음. 보이는 것은 소리가 그리는 윤곽뿐
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;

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
        stage.echo.wallColor = new Color(0.55f, 0.65f, 0.95f);
        stage.echo.frozenMaterial = GetGlowMaterial(); // 굳은 소리 발판도 스스로 빛나는 반투명 재질
        stage.echo.rippleMaterial = GetGlowMaterial(); // 손뼉 동심원
        stage.echo.clapClip = LoadClip("clap");
        stage.echo.overloadClip = LoadClip("overload");
        stage.echo.freezeClip = LoadClip("freeze");
        stage.gameManager.pickupClip = LoadClip("pickup");
        stage.gameManager.clearClip = LoadClip("door_open");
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

        CreateText(canvasTransform, "Goal Text", stageLabel + "  ·  " + goalMessage,
            30, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1700f, 60f), new Color(1f, 1f, 1f, 0.8f));
        stage.guideText = CreateText(canvasTransform, "Guide Text", "WASD 이동  ·  마우스 시점  ·  클릭 손뼉  ·  Space 점프  ·  R 다시 시작  ·  Esc 커서",
            26, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 50f), new Color(1f, 1f, 1f, 0.55f));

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
        heatRect.anchoredPosition = new Vector2(0f, 140f);
        heatRect.sizeDelta = new Vector2(320f, 8f);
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
        CreateText(heatBar.transform, "Label", "LOAD", 18, new Vector2(0f, 0.5f), new Vector2(-35f, 0f), new Vector2(60f, 24f), new Color(1f, 1f, 1f, 0.45f));

        // 조작법 창 (Tab). 본문은 FinishStage 에서 이 스테이지의 조작 안내로 채운다
        GameObject controlsPanel = new GameObject("Controls Panel");
        controlsPanel.transform.SetParent(canvasTransform, false);
        Image controlsBack = controlsPanel.AddComponent<Image>();
        controlsBack.color = new Color(0.02f, 0.04f, 0.08f, 0.88f);
        controlsBack.raycastTarget = false;
        RectTransform controlsRect = controlsPanel.GetComponent<RectTransform>();
        controlsRect.sizeDelta = new Vector2(900f, 560f);
        CreateText(controlsPanel.transform, "Title", "[ 조작법 ]", 36, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(800f, 60f), new Color(0.55f, 0.85f, 1f));
        stage.controlsText = CreateText(controlsPanel.transform, "Body", "", 28, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(760f, 420f), new Color(0.9f, 0.95f, 1f));
        stage.controlsText.alignment = TextAnchor.UpperLeft;
        stage.controls = canvasTransform.gameObject.AddComponent<ControlsOverlay>();
        stage.controls.panel = controlsPanel;

        stage.glitch = AddGlitchOverlay(canvasTransform); // 카메라는 플레이어가 만들어진 뒤 연결
        stage.glitch.burstOnStart = true;
        return stage;
    }

    // 조작법 창 본문: 기본 조작 + 이 스테이지에서 새로 쓰는 조작 (스테이지 안내 문구에서 골라낸다)
    private static string BuildControlsText(string guide, int stageNumber)
    {
        List<string> lines = new List<string>
        {
            "WASD          이동 (걸으면 발밑이 보인다)",
            "마우스        시점",
            "클릭          손뼉 (멀리까지 윤곽이 보인다)",
            "Space         작은 점프 (발판 사이 틈 넘기)",
        };
        string[] basics = { "WASD", "마우스", "Space", "R 다시", "Esc" };
        foreach (string item in guide.Split(new[] { "  ·  " }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            if (!basics.Any(basic => item.Contains(basic)))
            {
                lines.Add(item.Trim());
            }
        }
        if (stageNumber >= 1)
        {
            lines.Add("");
            lines.Add("LOAD 게이지   손뼉을 연달아 치면 과부하 (잠시 먹통)");
        }
        lines.Add("");
        lines.Add("R             다시 시작");
        lines.Add("Esc           커서 풀기");
        return string.Join("\n", lines);
    }

    // 컴포넌트끼리 연결하고, 방 연출을 붙이고, 씬을 저장하고, 빌드 목록에 등록한다
    private static void FinishStage(Stage stage)
    {
        int stageNumber = currentStageIndex;
        World world = stage.world;

        stage.glitch.cameras = new[] { world.camera };

        // 화면 아래 조작 안내는 지우고 Tab 조작법 창으로 옮긴다 (튜토리얼은 시작할 때 8초 자동 표시)
        stage.controlsText.text = BuildControlsText(stage.guideText.text, stageNumber);
        stage.guideText.text = "Tab  조작법";

        // 팁 한 줄: 위쪽 목표 문구 아래에 독백이 끝난 뒤 은은하게 나타나 계속 남는다. Tab 창 맨 아래에도 넣는다
        if (!string.IsNullOrEmpty(stage.tip))
        {
            Text tipText = CreateText(stage.canvas, "Tip Text", "TIP  " + stage.tip, 26,
                new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(1600f, 44f), new Color(0.55f, 0.85f, 1f, 0.7f));
            tipText.gameObject.AddComponent<DelayedFadeIn>().target = tipText;
            stage.controlsText.text += "\n\nTIP  " + stage.tip;
        }
        stage.controls.showOnStartSeconds = stageNumber == 0 ? 8f : 0f;
        stage.controls.autoShowDelay = 4.8f; // 시작 독백(3.5초 + 사라지는 1초)이 끝난 뒤에 뜬다

        // 보이는 물체(벽, 문, 출구, 구덩이 등)는 모두 소리에 닿으면 윤곽이 드러난다
        foreach (Tint visible in world.root.GetComponentsInChildren<Tint>(true))
        {
            if (visible.GetComponent<EchoRevealable>() == null && visible.GetComponent<PlayerController>() == null)
            {
                visible.gameObject.AddComponent<EchoRevealable>().glowMaterial = GetGlowMaterial();
            }
        }

        // 난이도 곡선: 뒤 스테이지일수록 발소리가 작고(가까운 곳만 보임) 윤곽이 빨리 사라진다
        // (발소리 속력 4 기준: 0.35초 = 약 1.4칸, 0.25초 = 약 1칸)
        if (stageNumber <= 1)
        {
            stage.echo.footstepLifetime = 0.35f;
            stage.echo.wallDotLife = 3f;
        }
        else if (stageNumber <= 3)
        {
            stage.echo.footstepLifetime = 0.3f;
            stage.echo.wallDotLife = 2.4f;
        }
        else
        {
            stage.echo.footstepLifetime = 0.25f;
            stage.echo.wallDotLife = 2f;
        }

        bool hasNext = stageNumber + 1 < StageBuilders.Length;
        stage.gameManager.nextSceneName = hasNext ? SceneName(stageNumber + 1) : EndingSceneName;

        Directory.CreateDirectory(SceneFolder);
        string path = SceneFolder + SceneName(stageNumber) + ".unity";
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        AddRoomTransition(stage, hasNext ? SceneFolder + SceneName(stageNumber + 1) + ".unity" : null);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        RegisterBuildScenes();

        Debug.Log(SceneName(stageNumber) + " 씬 생성 완료: " + path);
    }

    // 클리어 후 다음 방으로 이어지는 연출 (출구 문이 열리고 걸어서 다음 방으로)
    private static void AddRoomTransition(Stage stage, string nextScenePath)
    {
        World world = stage.world;
        RoomTransition transition = stage.gameManager.gameObject.AddComponent<RoomTransition>();
        transition.cameras = new Camera[0]; // 1인칭: 카메라가 캐릭터에 붙어 있어서 따로 옮기지 않는다
        transition.exitDoors = new[] { world.exitDoor };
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

        // 바깥 벽 (방 안쪽 크기: 가로 9, 세로 11)
        AddWall(world, "Wall Left", new Vector2(-4.75f, 0f), new Vector2(0.5f, 12f));
        AddWall(world, "Wall Right", new Vector2(4.75f, 0f), new Vector2(0.5f, 12f));

        // 위쪽 벽: 가운데에 다음 방으로 가는 출구 문 (클리어하면 열린다)
        AddWall(world, "Wall Top Left", new Vector2(-3f, 5.75f), new Vector2(4f, 0.5f));
        AddWall(world, "Wall Top Right", new Vector2(3f, 5.75f), new Vector2(4f, 0.5f));
        GameObject exitDoor = CreateRisingBox(world.root, "Exit Door", new Vector2(0f, 5.75f), new Vector2(2f, 0.5f), PassageDoorColor);
        exitDoor.AddComponent<BoxCollider2D>();
        world.exitDoor = exitDoor.GetComponent<HeightAnimator>();

        // 아래쪽 벽: 가운데에 앞 방에서 들어온 입구 문 (씬이 시작되면 등 뒤에서 닫힌다)
        AddWall(world, "Wall Bottom Left", new Vector2(-3f, -5.75f), new Vector2(4f, 0.5f));
        AddWall(world, "Wall Bottom Right", new Vector2(3f, -5.75f), new Vector2(4f, 0.5f));
        GameObject entranceDoor = CreateRisingBox(world.root, "Entrance Door", new Vector2(0f, -5.75f), new Vector2(2f, 0.5f), PassageDoorColor);
        entranceDoor.AddComponent<BoxCollider2D>();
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

    // 출구: 바닥의 초록 판. 어둠 속에서는 소리가 지나가야 초록으로 드러난다
    private static void AddExit(World world, Vector2 localPosition)
    {
        GameObject exitObject = CreateBox(world.root, "Exit", localPosition, new Vector2(2f, 1.5f), new Color(0.3f, 0.95f, 0.5f), 0.04f);
        BoxCollider2D exitCollider = exitObject.AddComponent<BoxCollider2D>();
        exitCollider.isTrigger = true;
        ExitZone exitZone = exitObject.AddComponent<ExitZone>();
        exitZone.worldIndex = 0;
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

    // Assets/Audio 에 있는 소리 파일 (AI 로 만든 효과음). 없으면 null → 코드가 임시 소리를 쓰거나 소리 없이 동작
    private static AudioClip LoadClip(string name)
    {
        foreach (string extension in new[] { ".wav", ".mp3", ".ogg" })
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + name + extension);
            if (clip != null)
            {
                return clip;
            }
        }
        return null;
    }

    // 스위치: 작은 받침대. 소리가 닿으면 그 색으로 드러난다
    private static void AddSwitch(World world, Vector2 localPosition, Color color, LinkedObject target)
    {
        GameObject switchObject = CreateBox(world.root, "Link Switch", localPosition, new Vector2(0.6f, 0.6f), color, 0.6f);
        BoxCollider2D switchCollider = switchObject.AddComponent<BoxCollider2D>();
        switchCollider.isTrigger = true;
        LinkSwitch linkSwitch = switchObject.AddComponent<LinkSwitch>();
        linkSwitch.target = target;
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
        monologue.eerie = eerie;
    }

    // 이야기만 나오는 씬(타이틀, 엔딩)의 공통 뼈대: 검은 배경 카메라 + 캔버스 + 문장 + Enter 안내
    private static StorySequence CreateStoryScene(string[] lines, string nextScene, out Transform canvasTransform)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Camera camera = new GameObject("Camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.02f, 0.02f, 0.04f);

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

        CreateText(titlePanel.transform, "Title Text", "E C H O",
            110, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1600f, 150f), new Color(0.85f, 0.95f, 1f)).font = GetUiFont(true);
        CreateText(titlePanel.transform, "Sub Text", "렌더러가 멈춘 세계, 소리로 길을 찾아라",
            36, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1400f, 60f), new Color(0.6f, 0.8f, 1f));
        CreateText(titlePanel.transform, "Author Text", PlayerName + "  ·  " + StudentId,
            28, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1000f, 50f), new Color(1f, 1f, 1f, 0.6f));
        CreateText(titlePanel.transform, "Start Text", "Enter: 시작",
            30, new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(600f, 50f), new Color(0.5f, 1f, 0.9f));

        TitleScreen title = canvasTransform.gameObject.AddComponent<TitleScreen>();
        title.titlePanel = titlePanel;
        title.intro = intro;

        Directory.CreateDirectory(SceneFolder);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SceneFolder + TitleSceneName + ".unity");
    }

    // 게임 속에서 눈을 뜬 뒤의 이야기 → 첫 스테이지
    private static void BuildAwakeningScene()
    {
        Transform canvasTransform;
        CreateStoryScene(AwakeningLines, SceneName(0), out canvasTransform);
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
        cutscene.credit = PlayerName + "  ·  " + StudentId;
        cutscene.nextScene = TitleSceneName;
        cutscene.successClip = LoadClip("build_success");
        lab.blackout.color = Color.black; // 암전 상태에서 시작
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

    // 엔딩: 이야기의 결말 + 자기소개 → 타이틀로
    private static void BuildEndingScene()
    {
        Transform canvasTransform;
        CreateStoryScene(EndingLines, EndingLabSceneName, out canvasTransform);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SceneFolder + EndingSceneName + ".unity");
    }

    // 미리보기: 장치들의 "처음 상태"를 겉모습에 반영한 뒤, 판정·동작 컴포넌트를 모두 지운다
    private static void StripToVisual(GameObject root)
    {
        // 1) 처음 상태를 겉모습으로 (실행 중에 Start 에서 정해지는 것들)
        foreach (LinkedDoor door in root.GetComponentsInChildren<LinkedDoor>(true))
        {
            if (door.startOn)
            {
                SetVisualHeight(door.transform, 0.03f);
            }
        }
        foreach (ShadowGate gate in root.GetComponentsInChildren<ShadowGate>(true))
        {
            if (gate.worldLight != null && !gate.worldLight.startOn)
            {
                SetVisualHeight(gate.transform, 0.03f);
            }
        }
        foreach (EntranceDoor entrance in root.GetComponentsInChildren<EntranceDoor>(true))
        {
            SetVisualHeight(entrance.transform, 0.03f); // 앞 방에서 들어가는 길이므로 열려 있다
        }
        foreach (LinkedBridge bridge in root.GetComponentsInChildren<LinkedBridge>(true))
        {
            if (!bridge.startOn)
            {
                SetRenderersEnabled(bridge.gameObject, false);
            }
        }
        foreach (LinkedPanel panel in root.GetComponentsInChildren<LinkedPanel>(true))
        {
            if (panel.label != null)
            {
                panel.label.text = panel.startOn ? panel.shownText : panel.hiddenText;
            }
        }
        foreach (Ghost ghost in root.GetComponentsInChildren<Ghost>(true))
        {
            SetRenderersEnabled(ghost.gameObject, false);
        }
        foreach (LinkSwitch linkSwitch in root.GetComponentsInChildren<LinkSwitch>(true))
        {
            if (linkSwitch.target != null && !linkSwitch.target.startOn)
            {
                Tint tint = linkSwitch.GetComponent<Tint>();
                tint.Color = tint.Color * 0.4f + new Color(0f, 0f, 0f, 0.6f);
            }
        }
        foreach (PressurePlate plate in root.GetComponentsInChildren<PressurePlate>(true))
        {
            Tint tint = plate.GetComponent<Tint>();
            tint.Color = tint.Color * 0.45f + new Color(0f, 0f, 0f, 0.55f);
        }

        // 2) 통째로 지울 오브젝트: 카메라, 에코 파티클, 앞 방 벽과 겹치는 장식 벽
        List<GameObject> removeObjects = new List<GameObject>();
        foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
        {
            removeObjects.Add(camera.gameObject);
        }
        foreach (ParticleSystem particles in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            removeObjects.Add(particles.gameObject);
        }
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            // 다음 씬 안에 들어 있던 "그다음 방" 미리보기도 지운다 (미리보기 안에 미리보기가 계속 쌓이지 않게)
            if (child.name == "Lower Cap" || (child.name == "Next Room Preview" && child != root.transform))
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
            bool keep = behaviour is Tint || behaviour is Graphic || behaviour is UniversalAdditionalLightData;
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
    }

    private static void SetRenderersEnabled(GameObject target, bool enabled)
    {
        foreach (Renderer targetRenderer in target.GetComponentsInChildren<Renderer>(true))
        {
            targetRenderer.enabled = enabled;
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

    // 에코 시스템: 음파의 점을 그리는 파티클 시스템 + EchoSystem 스크립트
    private static EchoSystem AddEchoSystem(World world)
    {
        GameObject echoObject = new GameObject("Echo System");
        echoObject.transform.SetParent(world.root, false);

        ParticleSystem particles = echoObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.playOnAwake = true;            // 계속 재생 상태로 두고, 점은 코드에서 직접 찍는다
        main.startSpeed = 0f;
        main.startLifetime = 1f;
        main.startSize = 0.1f;
        main.gravityModifier = 0f;
        main.maxParticles = 10000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false;           // 자동으로는 아무것도 뿜지 않는다
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = false;

        // 시간이 지나면 점이 서서히 투명해진다
        ParticleSystem.ColorOverLifetimeModule fade = particles.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);

        ParticleSystemRenderer particleRenderer = echoObject.GetComponent<ParticleSystemRenderer>();
        particleRenderer.sharedMaterial = GetEchoMaterial(); // 조명 영향 없음 + 밝게 빛나서 Bloom 으로 번진다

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
        EditorUtility.SetDirty(material);
        return material;
    }

    // 에코 점 머티리얼: URP 기본 파티클(조명 영향 없음)을 복사해서 색을 1보다 밝게(HDR) 올린다 → Bloom 으로 번진다
    private static Material GetEchoMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(EchoMaterialPath);
        if (material != null)
        {
            return material;
        }

        Directory.CreateDirectory(MaterialFolder);
        AssetDatabase.CopyAsset(ParticleMaterialPath, EchoMaterialPath);
        material = AssetDatabase.LoadAssetAtPath<Material>(EchoMaterialPath);
        material.SetColor("_BaseColor", new Color(3f, 3f, 3f, 1f));
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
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

    // 금고 문 (출구 앞을 막는다. SafeLock 이 열어 준다)
    private static SafeGate AddSafeGate(World world, Vector2 localPosition)
    {
        GameObject gateObject = CreateRisingBox(world.root, "Safe Gate", localPosition, new Vector2(DoorWidth, 0.5f), Yellow);
        gateObject.AddComponent<BoxCollider2D>();
        SafeGate gate = gateObject.AddComponent<SafeGate>();
        gate.moveClip = LoadClip("door_open"); // 출구 문과 같은 문 소리
        return gate;
    }

    // 숫자 다이얼 한 칸 (E 로 0~9 순환)
    private static DigitDial AddDial(World world, Vector2 localPosition, int correctDigit)
    {
        Vector2 size = new Vector2(1f, 1.3f);
        GameObject dialObject = CreateBox(world.root, "Digit Dial", localPosition, size, new Color(0.22f, 0.27f, 0.38f), 0.3f);
        BoxCollider2D dialCollider = dialObject.AddComponent<BoxCollider2D>();
        dialCollider.isTrigger = true;

        DigitDial dial = dialObject.AddComponent<DigitDial>();
        dial.correctDigit = correctDigit;
        dial.digitText = AddWorldText(world.root, "Dial Text", "0", localPosition, size, 90, Color.white, 0.31f);
        return dial;
    }

    // 힌트 패널 (반전 연결 대상). secret 은 "1234" 처럼 붙여 쓰고, 화면에는 "1 2 3 4" 로 보인다
    private static LinkedPanel AddHintPanel(World world, Vector2 localPosition, string secret, bool startsOn)
    {
        Vector2 size = new Vector2(6f, 1.4f);
        GameObject panelObject = CreateBox(world.root, "Hint Panel", localPosition, size, new Color(0.08f, 0.10f, 0.16f), 0.15f);

        LinkedPanel panel = panelObject.AddComponent<LinkedPanel>();
        panel.startOn = startsOn;
        panel.shownText = string.Join(" ", secret.Select(c => c.ToString()).ToArray());
        panel.hiddenText = "?  ?  ?  ?";
        panel.label = AddWorldText(world.root, "Hint Text", panel.hiddenText, localPosition, size, 100, Yellow, 0.16f);
        return panel;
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
        ordered.Add(EndingSceneName);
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
            if (!scenes.Any(scene => scene.path == existing.path))
            {
                scenes.Add(existing);
            }
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // 반전 문: 닫히면 솟아오르고 열리면 바닥으로 내려간다
    private static LinkedDoor AddDoor(World world, Vector2 localPosition, Color color, bool startsOpen)
    {
        GameObject doorObject = CreateRisingBox(world.root, "Linked Door", localPosition, new Vector2(DoorWidth, 0.5f), color);
        doorObject.AddComponent<BoxCollider2D>();
        LinkedDoor door = doorObject.AddComponent<LinkedDoor>();
        door.startOn = startsOpen;
        return door;
    }


    // 두 물체를 서로의 짝으로 연결 (반전 연결)
    private static void Pair(LinkedObject a, LinkedObject b)
    {
        a.pair = b;
        b.pair = a;
    }
}
