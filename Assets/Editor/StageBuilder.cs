using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 에디터 전용 도구: 상단 메뉴 ParallelEscape 에서 스테이지 씬을 코드로 만들어 준다
// 각 스테이지는 Build...() 메서드 하나로 정의되어 있고, 순서는 StageBuilders 배열이 정한다
// 공통 부품(방, 문, 스위치, 출구, UI)은 아래쪽의 Add...() 메서드를 재사용한다
// (게임 실행에는 포함되지 않는 Editor 폴더의 스크립트)
public static class StageBuilder
{
    private const string SceneFolder = "Assets/Scenes/";

    // 스테이지 순서 (빌드 목록에도 이 순서로 등록된다)
    // 이 배열 순서대로 Stage0, Stage1, ... 씬이 만들어지고 빌드 목록에도 이 순서로 등록된다
    // 스테이지를 중간에 끼워 넣을 때는 여기에 한 줄만 추가하면 번호, 제목, 다음 스테이지 연결이 자동으로 맞춰진다
    private static readonly System.Action[] StageBuilders =
    {
        BuildTutorial,      // 문 한 쌍
        BuildDoorOrder,     // 문 두 쌍 순서
        BuildLightReversal, // 불 반전, 그림자 문
        BuildBridge,        // 교차 실체화 발판, 구덩이
        BuildEcho,          // 완전 암흑, 에코
        // BuildGhost,      // 보이지 않는 귀신 (스토리 정리로 제외. 코드는 남겨 둠)
        // BuildMirror,     // 거울 이동 (1인칭에서 너무 어려워 제외. 코드는 남겨 둠)
        BuildSafe,          // 최종: 학번 금고
    };

    private static int currentStageIndex; // 지금 만들고 있는 스테이지 번호

    private const string TitleSceneName = "Title";
    private const string EndingSceneName = "Ending";

    // ---------- 이야기 (컨셉: 새벽 실습실의 무한 루프) ----------
    private static readonly string[] IntroLines =
    {
        "새벽 3시. 컴퓨터게임 실습실.",
        "기말 과제로 만들던 던전 게임.\n마지막 빌드 버튼을 눌렀다.",
        "[ERROR] Infinite loop detected.",
        "화면이 반으로 갈라졌다.",
        "눈을 떠 보니, 내가 만들던 던전 안이었다.",
        "갈라진 던전 저편에도 내가 있었다.\n눈을 감은 채로.",
        "\"...앞이 안 보여. 언제부턴가, 계속.\"",
        "\"그래도 소리는 들려. 네 발소리도.\"",
        "같은 밤이 반복되고 있다.\n둘 다 빠져나가야, 이 루프가 끝난다.",
    };

    private static readonly string[] EndingLines =
    {
        "2022.  4058.",
        "둘로 나뉘어 있던 숫자가, 하나가 된다.",
        "\"보이지 않아도 괜찮았어. 네가 보고 있었으니까.\"",
        "\"나도. 네가 들어 줘서, 여기까지 왔어.\"",
        "[SYSTEM] Loop terminated. Build succeeded.",
        "모니터 너머로, 실습실의 아침이 밝아 온다.",
        PlayerName + "  ·  " + StudentId + "\n\n플레이해 주셔서 감사합니다",
    };

    private static string SceneName(int index)
    {
        return "Stage" + index;
    }

    // 자기소개 (금고 비밀번호 = 학번 8자리, 마지막 클리어 화면에도 표시)
    private const string PlayerName = "강민재";
    private const string StudentId = "20224058";

    // 평행세계는 같은 씬 안에서 오른쪽으로 멀리 떨어진 곳에 만든다
    private const float WorldOffsetX = 40f;

    // 문 하나의 가로 길이
    private const float DoorWidth = 2f;

    // 색
    private static readonly Color Orange = new Color(1.00f, 0.62f, 0.15f);
    private static readonly Color Blue = new Color(0.30f, 0.60f, 1.00f);
    private static readonly Color MineColor = new Color(0.35f, 0.80f, 1.00f);
    private static readonly Color ParallelColor = new Color(1.00f, 0.50f, 0.85f);

    private static readonly Color Yellow = new Color(1.00f, 0.90f, 0.35f);
    private static readonly Color GateColor = new Color(0.75f, 0.65f, 1.00f);

    // 3D 표현 설정
    // 게임 판정(이동, 충돌, 에코)은 XY 평면 위의 2D 물리로 하고, 화면에는 3D 모델과 3D 조명을 보여 준다
    // 바닥은 z = 0 평면이고, 카메라 쪽(-Z)이 "위"다. 그래서 높이 h 인 물체는 z = 0 ~ -h 에 놓인다
    private const string ArtFolder = "Assets/Sprites/Generated/";
    private const string MaterialFolder = "Assets/Materials/Generated/";
    private const string LitMaterialPath = MaterialFolder + "BaseLit.mat";
    private const string EchoMaterialPath = MaterialFolder + "EchoDot.mat";
    private const string GlowMaterialPath = MaterialFolder + "EchoGlow.mat";
    private const string BloomProfilePath = "Assets/Settings/StageVolume.asset";

    private const float WallHeight = 2.2f;   // 벽, 문 높이 (1인칭 눈높이 0.85 보다 높아야 벽 너머가 안 보인다)
    private const float EyeHeight = 0.85f;   // 1인칭 카메라 높이
    private const float CameraTilt = 32f;    // 카메라가 수직에서 기울어진 각도 (0 = 탑뷰, 클수록 쿼터뷰)
    private const float CameraDistance = 19f;

    // 방과 방을 잇는 연출: 다음 방은 위쪽으로 RoomPitch 만큼 떨어진 곳에 있는 것처럼 보인다
    private const float RoomPitch = 12f;
    private static readonly Color PassageDoorColor = new Color(0.62f, 0.50f, 0.34f); // 방과 방 사이 문 (나무색)

    private static Material litMaterial;
    private static bool darkStage; // 지금 만드는 스테이지가 어둠을 쓰는 스테이지인지
    private static int blackWorldIndex = -1; // 빛이 전혀 없는 세계 (-1 = 없음). 출구·스위치도 빛나지 않는다

    private const string ParticleMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";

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
        BuildEndingScene();
        RegisterBuildScenes();

        // 다 만든 뒤에는 타이틀을 열어 둔다 (게임은 타이틀부터 시작)
        EditorSceneManager.OpenScene(SceneFolder + TitleSceneName + ".unity");
        Debug.Log("스테이지 전체 생성 완료");
    }

    // ======================================================================
    //  튜토리얼: 스위치 하나, 문 한 쌍
    //  풀이: 평행세계의 나를 먼저 출구로 → 내 세계에서 스위치 → 나도 출구로
    // ======================================================================
    private static void BuildTutorial()
    {
        Stage stage = BeginStage("평행세계의 나는 앞을 볼 수 없다. 걸으면 발소리로, Space 로 주변을 느낀다. 두 사람 모두 초록 출구로");
        AddMonologue(stage, "내가 만든 문은 이렇게 움직이지 않았다.\n내가 열면, 저쪽의 문은 닫힌다.", false);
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

        FinishStage(stage);
    }

    // ======================================================================
    //  문 반전, 순서 퍼즐: 문 두 쌍(주황, 파랑), 스위치 두 개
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
    private static void BuildDoorOrder()
    {
        Stage stage = BeginStage("같은 색 문은 두 세계에서 항상 반대로 움직인다");
        AddMonologue(stage, "먼저 지나간 뒤라면, 길이 닫혀도 괜찮다.", false);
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

        FinishStage(stage);
    }

    // ======================================================================
    //  불 반전: 방 조명 한 쌍, 그림자 문, 조명 스위치 하나
    //  두 세계의 조명은 반전 연결. 내 세계가 밝으면 평행세계는 어둡다
    //  그림자 문은 자기 세계가 밝으면 닫히고 어두우면 열린다
    //  → 밝으면 길이 보이지만 문이 닫히고, 어두우면 문이 열리지만 길이 안 보인다
    //
    //  시작 상태   내 세계: 밝음(문 닫힘) / 평행세계: 어두움(문 열림)
    //  스위치      조명 스위치 = 내 세계 아래 칸
    //
    //  풀이
    //   1) 평행세계의 나: (평행세계는 늘 암흑) 에코로 미로를 확인하며 열린 그림자 문을 지나 출구로
    //   2) (평행세계의 조명은 눈에 보이는 빛을 내지 않고, 그림자 문의 상태에만 영향을 준다)
    //   3) 나: 내 세계의 길을 외운 뒤 조명 스위치 (내 세계가 어두워지고 문이 열림)
    //   4) 나: 어둠 속에서 문을 지나 출구로
    // ======================================================================
    private static void BuildLightReversal()
    {
        Stage stage = BeginStage("빛이 있으면 그림자 문이 닫히고, 어두우면 열린다", true);
        AddMonologue(stage, "저쪽의 나에게 빛은 보이지 않는다.\n그래도 빛은 저쪽의 문을 움직인다.", false);
        World mine = stage.worlds[0];
        World parallel = stage.worlds[1];

        const float gateWallY = -1f;

        // 방 조명 한 쌍 (반전 연결)
        LinkedLight mineLight = AddRoomLight(mine, true);
        LinkedLight parallelLight = AddRoomLight(parallel, false);
        parallelLight.brightIntensity = 0f; // 앞을 볼 수 없는 세계: 조명의 상태는 그림자 문에만 영향을 준다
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

        FinishStage(stage);
    }

    // ======================================================================
    //  교차 실체화 발판: 구덩이 두 줄, 다리 두 쌍, 발판 두 개
    //  발판을 밟고 있는 동안에만 "반대편 세계"의 다리가 실체화된다
    //  다리도 반전 연결이라, 한쪽 다리가 생기면 반대쪽 같은 색 다리는 사라진다
    //  구덩이에 빠지면 빠진 사람은 시작점으로, 반대편의 나는 충격으로 시작점 쪽으로 밀려난다
    //
    //  방 구조 (아래 → 위): 시작 칸 / 구덩이 1 / 가운데 칸 / 구덩이 2 / 출구 칸
    //  주황 다리(구덩이 1): 처음엔 내 세계만 있음. 내 세계 주황 발판을 밟으면 평행세계 쪽에 생기고 내 쪽은 사라짐
    //  파랑 다리(구덩이 2): 처음엔 평행세계만 있음. 평행세계 가운데 칸 파랑 발판을 밟으면 내 쪽에 생기고 평행 쪽은 사라짐
    //
    //  풀이
    //   1) 나: 주황 발판 위에 선다 (평행세계 주황 다리 생김)
    //   2) 평행세계의 나: 주황 다리로 구덩이 1을 건너 가운데 칸의 파랑 발판 위에 선다 (내 파랑 다리 생김)
    //   3) 나: 발판에서 내려온다 (내 주황 다리가 다시 생김) → 주황 다리, 파랑 다리로 출구까지
    //   4) 평행세계의 나: 발판에서 내려온다 (평행 파랑 다리가 다시 생김) → 출구로
    //   주의: 다른 쪽이 다리 위에 있을 때 발판에서 내려오면 그 다리가 사라져 추락한다
    // ======================================================================
    private static void BuildBridge()
    {
        Stage stage = BeginStage("발판을 밟고 있는 동안에만 반대편 세계의 다리가 나타난다");
        AddMonologue(stage, "서로가 버텨 주는 동안에만, 길이 생긴다.", false);
        World mine = stage.worlds[0];
        World parallel = stage.worlds[1];

        const float pit1Y = 0.25f;   // 구덩이 1 중심 (y -0.5 ~ 1.0)
        const float pit1Height = 1.5f;
        const float pit2Y = 3.125f;  // 구덩이 2 중심 (y 2.5 ~ 3.75)
        const float pit2Height = 1.25f;
        const float orangeBridgeX = 2.5f;
        const float blueBridgeX = 0f;

        foreach (World world in stage.worlds)
        {
            AddPit(world, new Vector2(0f, pit1Y), new Vector2(9f, pit1Height));
            AddPit(world, new Vector2(0f, pit2Y), new Vector2(9f, pit2Height));
            AddExit(world, new Vector2(0f, 4.6f));
            AddPlayer(world, new Vector2(0f, -4.5f));
        }

        // 주황 다리 한 쌍: 처음엔 내 세계에만 있다
        LinkedBridge mineOrange = AddBridge(mine, new Vector2(orangeBridgeX, pit1Y), new Vector2(1.6f, pit1Height), Orange, true);
        LinkedBridge parallelOrange = AddBridge(parallel, new Vector2(orangeBridgeX, pit1Y), new Vector2(1.6f, pit1Height), Orange, false);
        Pair(mineOrange, parallelOrange);

        // 파랑 다리 한 쌍: 처음엔 평행세계에만 있다
        LinkedBridge mineBlue = AddBridge(mine, new Vector2(blueBridgeX, pit2Y), new Vector2(1.6f, pit2Height), Blue, false);
        LinkedBridge parallelBlue = AddBridge(parallel, new Vector2(blueBridgeX, pit2Y), new Vector2(1.6f, pit2Height), Blue, true);
        Pair(mineBlue, parallelBlue);

        // 발판은 "자기 세계"가 아니라 "반대편 세계"의 다리를 실체화한다 (교차 실체화)
        AddPlate(mine, new Vector2(-3f, -3f), Orange, parallelOrange);
        AddPlate(parallel, new Vector2(-3f, 1.75f), Blue, mineBlue);

        FinishStage(stage);
    }

    // ======================================================================
    //  완전 암흑 에코
    //  내 세계는 밝고, 평행세계는 빛이 전혀 없다. 평행세계의 벽·구덩이·출구는 보이지 않는다
    //  평행세계의 나는 Space 로 소리를 내고, 반사되어 오는 음파로 길을 찾아야 한다
    //  반전 연결된 문이 바뀌면 그 문에서도 소리가 나서, 어둠 속 문의 위치가 드러난다
    //
    //  평행세계 (미로, 아래 → 위): 4개의 줄을 지그재그로 오른쪽 → 왼쪽 → 오른쪽 → 왼쪽
    //   각 줄에 구덩이가 위나 아래 절반을 막고 있다. 둘째 벽의 왼쪽 틈은 반전 문(처음엔 닫힘)
    //  내 세계: 가운데 벽의 왼쪽 틈에 반전 문(처음엔 열림), 벽 너머에 스위치
    //
    //  풀이
    //   1) 나: 열린 문을 지나 스위치를 누른다 (내 문은 닫히고, 평행세계 문이 열리며 소리가 난다)
    //   2) 나: 출구로
    //   3) 평행세계의 나: 에코로 벽과 구덩이를 확인하며 지그재그로 올라가 출구로
    //   구덩이에 빠지면 시작점으로 돌아가고, 내 쪽도 충격으로 밀려난다
    // ======================================================================
    private static void BuildEcho()
    {
        Stage stage = BeginStage("멀리 있는 길은 Space 로 크게 소리를 내야 들린다");
        AddMonologue(stage, "저쪽의 나는 소리로 길을 그린다.\n크게 부를수록, 멀리까지 보인다.", false);
        stage.guideText.text = "WASD 이동  ·  E 스위치  ·  Space 에코(평행세계)  ·  Tab 세계 전환  ·  R 다시 시작";
        World mine = stage.worlds[0];
        World parallel = stage.worlds[1];

        // 내 세계만 방 전체를 밝힌다 (평행세계는 조명 없음)

        // ---------- 내 세계 ----------
        AddDivider(mine, 0.5f, -3.5f);
        AddExit(mine, new Vector2(0f, 4.5f));
        AddPlayer(mine, new Vector2(0f, -4.5f));
        LinkedDoor mineDoor = AddDoor(mine, new Vector2(-3.5f, 0.5f), Orange, true);

        // ---------- 평행세계 (보이지 않는 미로) ----------
        AddWall(parallel, "Maze Wall A", new Vector2(-1f, -2.5f), new Vector2(7f, 0.5f));   // 오른쪽에 틈
        AddWall(parallel, "Maze Wall B", new Vector2(1f, 0.5f), new Vector2(7f, 0.5f));     // 왼쪽 틈 = 반전 문
        AddWall(parallel, "Maze Wall C", new Vector2(-1f, 3f), new Vector2(7f, 0.5f));      // 오른쪽에 틈

        AddPit(parallel, new Vector2(1.5f, -3.375f), new Vector2(2f, 1.25f));    // 1번 줄: 오른쪽 위 절반
        AddPit(parallel, new Vector2(-0.5f, -1.625f), new Vector2(4f, 1.25f));   // 2번 줄: 아래 절반
        AddPit(parallel, new Vector2(0.5f, 2.25f), new Vector2(4f, 1f));         // 3번 줄: 위 절반
        AddPit(parallel, new Vector2(0.5f, 4.875f), new Vector2(2f, 1.25f));     // 4번 줄: 위 절반

        AddExit(parallel, new Vector2(-3f, 4.4f));
        AddPlayer(parallel, new Vector2(0f, -4.5f));
        LinkedDoor parallelDoor = AddDoor(parallel, new Vector2(-3.5f, 0.5f), Orange, false);
        Pair(mineDoor, parallelDoor);

        AddSwitch(mine, new Vector2(3f, 2.5f), Orange, mineDoor);

        // 평행세계에 에코 시스템을 두고, 평행세계의 나와 반전 문을 연결

        FinishStage(stage);
    }

    // ======================================================================
    //  보이지 않는 귀신
    //  내 세계(밝음)에 귀신이 있다. 나에게는 보이지 않고, 벽을 통과해 천천히 쫓아온다. 닿으면 처음부터
    //  평행세계(완전 암흑)의 내가 에코를 쓰면, 같은 위치에 있는 귀신의 울림이 드러나고 귀신이 밀려나 멈춘다
    //  귀신이 가까워지면 내 화면 가장자리가 어두워진다
    //
    //  내 세계: 지그재그 미로(보임). 마지막 벽의 오른쪽 틈은 주황 문(처음엔 닫힘). 출구는 왼쪽 위
    //  평행세계: 구덩이가 흩어진 아래 칸, 가운데 벽 왼쪽 틈에 주황 문(처음엔 열림), 위 칸에 스위치와 출구
    //
    //  풀이
    //   1) 나: 귀신을 피하며 지그재그로 올라가 닫힌 주황 문 앞까지 간다
    //   2) 평행세계의 나: 에코로 구덩이를 피해 열린 문을 지나 스위치를 누른다 (내 문이 열림)
    //      → 이동하면서 낸 에코가 귀신도 밀어내 준다
    //   3) 둘 다 출구로
    // ======================================================================
    private static void BuildGhost()
    {
        Stage stage = BeginStage("보이지 않는 무언가가 나를 쫓는다. 그것은 평행세계의 소리에만 드러난다");
        AddMonologue(stage, "...누군가 있다. 나에게는 보이지 않는다.\n저쪽의 나만이, 그 발소리를 듣고 있다.", true);
        stage.guideText.text = "WASD 이동  ·  E 스위치  ·  Space 에코(평행세계)  ·  Tab 세계 전환  ·  R 다시 시작";
        World mine = stage.worlds[0];
        World parallel = stage.worlds[1];


        // ---------- 내 세계: 보이는 지그재그 미로 ----------
        AddWall(mine, "Maze Wall A", new Vector2(-1f, -2.5f), new Vector2(7f, 0.5f));  // 오른쪽에 틈
        AddWall(mine, "Maze Wall B", new Vector2(1f, 0.5f), new Vector2(7f, 0.5f));    // 왼쪽에 틈
        AddWall(mine, "Maze Wall C", new Vector2(-1f, 3f), new Vector2(7f, 0.5f));     // 오른쪽 틈 = 주황 문
        AddExit(mine, new Vector2(-3f, 4.4f));
        AddPlayer(mine, new Vector2(0f, -4.5f));
        LinkedDoor mineDoor = AddDoor(mine, new Vector2(3.5f, 3f), Orange, false);

        // ---------- 평행세계: 보이지 않는 방 ----------
        AddDivider(parallel, 1.5f, -3.5f);
        AddPit(parallel, new Vector2(-1.5f, -2.5f), new Vector2(3f, 1f));
        AddPit(parallel, new Vector2(2f, -0.25f), new Vector2(3f, 1f));
        AddPit(parallel, new Vector2(-1f, 0.75f), new Vector2(2f, 0.9f));
        AddExit(parallel, new Vector2(0f, 4.6f));
        AddPlayer(parallel, new Vector2(0f, -4.5f));
        LinkedDoor parallelDoor = AddDoor(parallel, new Vector2(-3.5f, 1.5f), Orange, true);
        Pair(mineDoor, parallelDoor);
        AddSwitch(parallel, new Vector2(3f, 2.6f), Orange, parallelDoor);


        // ---------- 귀신 ----------
        AddGhost(stage, mine, parallel, new Vector2(-3f, 4.4f));

        FinishStage(stage);
    }

    // ======================================================================
    //  거울 이동: 두 세계의 내가 동시에 움직이고, 평행세계 쪽은 좌우가 반대 (Tab 잠김)
    //  두 방 모두 가로벽 두 줄로 나뉘어 있고, 벽의 틈 위치가 세계마다 다르다
    //   내 세계:   아래 벽 틈 = 왼쪽 끝, 위 벽 틈 = 가운데
    //   평행세계:  아래 벽 틈 = 왼쪽 끝, 위 벽 틈 = 오른쪽
    //  출구는 두 세계 모두 오른쪽 위
    //
    //  핵심: 막힘이 없으면 두 사람은 항상 거울처럼 대칭으로 움직여서 둘 다 틈에 맞출 수 없다
    //        한쪽만 벽에 막히게 해서 서로의 위치를 어긋나게 만들어야 한다
    //  (계산으로 풀 수 있는지 확인함: 최소 약 27칸 이동)
    // ======================================================================
    private static void BuildMirror()
    {
        Stage stage = BeginStage("거울 이동: 평행세계의 나는 좌우가 반대로 움직인다. 벽을 이용해 위치를 맞춰라");
        AddMonologue(stage, "이제 저쪽의 나와 함께 움직인다.\n거울처럼, 반대로.", false);
        stage.guideText.text = "WASD 이동 (두 세계 동시, 평행세계는 좌우 반대)  ·  E 스위치  ·  Space 에코  ·  R 다시 시작";
        stage.switcher.mirrorMode = true;
        World mine = stage.worlds[0];
        World parallel = stage.worlds[1];

        AddDivider(mine, -2f, -3.5f);
        AddDivider(mine, 2f, 0f);
        AddDivider(parallel, -2f, -3.5f);
        AddDivider(parallel, 2f, 2f);

        foreach (World world in stage.worlds)
        {
            AddExit(world, new Vector2(3f, 4.6f));
            AddPlayer(world, new Vector2(0f, -4.5f));
        }

        FinishStage(stage);
    }

    // ======================================================================
    //  최종, 학번 금고: 힌트 패널 한 쌍, 숫자 다이얼 8칸, 금고 문
    //  학번 8자리를 앞 4자리 / 뒤 4자리로 나눠서 두 세계에 흩어 놓았다
    //   - 내 세계 패널에는 "앞 4자리"가 적혀 있지만, 그 숫자를 입력하는 다이얼은 평행세계에 있다
    //   - 평행세계 패널에는 "뒤 4자리"가 적혀 있고, 그 숫자를 입력하는 다이얼은 내 세계에 있다
    //  두 패널은 반전 연결이라 한쪽 힌트가 보이면 다른 쪽은 가려진다 (스위치로 번갈아 확인)
    //
    //  풀이
    //   1) 내 세계 힌트(앞 4자리)를 읽고 외운다
    //   2) 패널 스위치를 눌러 평행세계 힌트(뒤 4자리)를 보이게 하고 읽는다
    //   3) 내 세계 다이얼에 뒤 4자리, 평행세계 다이얼에 앞 4자리를 입력한다
    //   4) 8칸이 모두 맞으면 금고 문이 열리고, 두 세계의 나를 출구로 보낸다
    // ======================================================================
    private static void BuildSafe()
    {
        Stage stage = BeginStage("서로의 힌트로 학번 금고를 열고 두 세계의 나를 탈출시키기");
        AddMonologue(stage, "숫자가 흩어져 있다.\n나의 반쪽은 저쪽에, 저쪽의 반쪽은 나에게.", false);
        World mine = stage.worlds[0];
        World parallel = stage.worlds[1];

        stage.guideText.text = "WASD 이동  ·  E 스위치/다이얼 올리기  ·  Q 다이얼 내리기  ·  Tab 세계 전환  ·  R 다시 시작";

        string front = StudentId.Substring(0, 4);
        string back = StudentId.Substring(4, 4);

        const float gateY = 3f;

        List<DigitDial> dials = new List<DigitDial>();
        List<SafeGate> gates = new List<SafeGate>();

        foreach (World world in stage.worlds)
        {
            AddDivider(world, gateY, 0f);
            AddExit(world, new Vector2(0f, 4.5f));
            AddPlayer(world, new Vector2(0f, -4.2f));
            gates.Add(AddSafeGate(world, new Vector2(0f, gateY)));

            // 내 세계 다이얼은 뒤 4자리, 평행세계 다이얼은 앞 4자리가 정답
            string answer = world.index == 0 ? back : front;
            for (int i = 0; i < 4; i++)
            {
                dials.Add(AddDial(world, new Vector2(-2.1f + i * 1.4f, -2.2f), answer[i] - '0'));
            }
        }

        // 힌트 패널: 내 세계는 앞 4자리(처음부터 보임), 평행세계는 뒤 4자리(처음에는 가려짐)
        LinkedPanel minePanel = AddHintPanel(mine, new Vector2(0f, 0.3f), front, true);
        LinkedPanel parallelPanel = AddHintPanel(parallel, new Vector2(0f, 0.3f), back, false);
        Pair(minePanel, parallelPanel);

        AddSwitch(mine, new Vector2(-3.5f, -4.2f), Yellow, minePanel);
        AddSwitch(parallel, new Vector2(3.5f, -4.2f), Yellow, parallelPanel);

        SafeLock safeLock = new GameObject("Safe Lock").AddComponent<SafeLock>();
        safeLock.dials = dials.ToArray();
        safeLock.gates = gates.ToArray();

        FinishStage(stage);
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
        public GameObject dimOverlay; // 조작 중이 아닐 때 화면을 덮는 UI
        public HeightAnimator exitDoor; // 위쪽 벽 가운데의 출구 문 (클리어하면 열린다)
        public Color background;   // 카메라 배경색
        public EchoRevealable floorReveal; // 빛이 없는 세계의 바닥 (에코로 조각조각 드러난다)
        public Color tint;         // 이 세계의 벽 색 (내 세계 = 푸른빛, 평행세계 = 붉은 보랏빛)
        public Color floorTint;    // 이 세계의 바닥 색
    }

    private class Stage
    {
        public World[] worlds = new World[2];
        public GameManager gameManager;
        public PlayerSwitcher switcher;
        public Text controlText;
        public Text guideText;
        public Text clearSubText;
        public Transform canvas;
        public EchoSystem echo;    // 평행세계의 에코 시스템 (모든 스테이지에 있다)
        public GlitchOverlay glitch; // 화면 글리치
    }

    // 빈 씬을 만들고 조명, 게임 매니저, 두 세계의 방과 카메라, UI를 배치한다
    // dark가 true면 전체 조명을 끄고, 방 조명과 작은 빛들로만 보이게 한다
    private static Stage BeginStage(string goalMessage, bool dark = false)
    {
        string stageLabel = "Stage " + currentStageIndex;
        darkStage = dark;
        blackWorldIndex = 1; // 평행세계의 나는 앞을 볼 수 없다: 모든 스테이지에서 평행세계는 완전 암흑
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Stage stage = new Stage();

        // 환경광은 0: 빛은 내 세계 위의 조명에서만 나온다 (평행세계를 완전 암흑으로 두기 위해)
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;

        // 빛 번짐(Bloom): 에코의 점, 출구 등 밝은 것이 은은하게 번져 보이게 한다
        GameObject volumeObject = new GameObject("Post Process Volume");
        Volume volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = GetVolumeProfile();

        GameObject managerObject = new GameObject("Game Manager");
        stage.gameManager = managerObject.AddComponent<GameManager>();
        stage.switcher = managerObject.AddComponent<PlayerSwitcher>();

        stage.worlds[0] = CreateWorld(0, "내 세계", Vector2.zero, new Color(0.10f, 0.13f, 0.20f));
        stage.worlds[1] = CreateWorld(1, "평행세계", new Vector2(WorldOffsetX, 0f), new Color(0.02f, 0.01f, 0.03f));

        // 내 세계는 위에서 비추는 조명으로 밝힌다 (dark 스테이지는 스테이지가 직접 조명을 만든다)
        if (!dark)
        {
            AddPlainRoomLight(stage.worlds[0]);
        }

        // 평행세계의 나는 소리로 세상을 본다: 모든 스테이지에 에코 시스템
        stage.echo = AddEchoSystem(stage.worlds[1]);
        stage.echo.floor = stage.worlds[1].floorReveal;
        stage.echo.wallColor = new Color(0.55f, 0.65f, 0.95f);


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
        stage.canvas = canvasTransform;

        CreateText(canvasTransform, "Goal Text", stageLabel + "  ·  " + goalMessage,
            34, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1600f, 60f), Color.white);
        stage.guideText = CreateText(canvasTransform, "Guide Text", "WASD 이동  ·  마우스 시점  ·  E 스위치  ·  Space 에코 / 공명  ·  Tab 세계 전환  ·  R 다시 시작  ·  Esc 커서",
            30, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 50f), new Color(1f, 1f, 1f, 0.8f));
        stage.controlText = CreateText(canvasTransform, "Control Text", "조작 중: 내 세계",
            32, new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(600f, 50f), new Color(1f, 0.9f, 0.4f));

        // 추락 등 알림 문구 (평소에는 비어 있다)
        stage.gameManager.noticeText = CreateText(canvasTransform, "Notice Text", "",
            40, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1400f, 60f), new Color(1f, 0.45f, 0.45f));

        // 1인칭 조준점 (E 로 상호작용할 방향)
        GameObject crosshair = new GameObject("Crosshair");
        crosshair.transform.SetParent(canvasTransform, false);
        Image crosshairImage = crosshair.AddComponent<Image>();
        crosshairImage.color = new Color(1f, 1f, 1f, 0.6f);
        crosshairImage.raycastTarget = false;
        RectTransform crosshairRect = crosshair.GetComponent<RectTransform>();
        crosshairRect.sizeDelta = new Vector2(6f, 6f);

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
        stage.glitch = AddGlitchOverlay(canvasTransform); // 카메라는 플레이어가 만들어진 뒤 FinishStage 에서 연결
        stage.glitch.burstOnStart = true;
        return stage;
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
        StorySequence intro = CreateStoryScene(IntroLines, SceneName(0), out canvasTransform);
        intro.playOnStart = false;

        GameObject titlePanel = new GameObject("Title Panel");
        titlePanel.transform.SetParent(canvasTransform, false);
        RectTransform panelRect = titlePanel.AddComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        // 화면을 반으로 가르는 세로선 (두 세계)
        GameObject divider = new GameObject("Divider");
        divider.transform.SetParent(titlePanel.transform, false);
        Image dividerImage = divider.AddComponent<Image>();
        dividerImage.color = new Color(1f, 1f, 1f, 0.25f);
        RectTransform dividerRect = divider.GetComponent<RectTransform>();
        dividerRect.anchorMin = new Vector2(0.5f, 0f);
        dividerRect.anchorMax = new Vector2(0.5f, 1f);
        dividerRect.sizeDelta = new Vector2(3f, 0f);

        CreateText(titlePanel.transform, "Title Text", PlayerName + "(" + StudentId + ")의 평행세계",
            72, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(1600f, 120f), Color.white);
        CreateText(titlePanel.transform, "Sub Text", "보는 나와, 듣는 나",
            34, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1200f, 60f), new Color(0.75f, 0.75f, 0.9f));
        CreateText(titlePanel.transform, "Start Text", "Enter: 시작",
            30, new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(600f, 50f), new Color(1f, 0.9f, 0.4f));

        TitleScreen title = canvasTransform.gameObject.AddComponent<TitleScreen>();
        title.titlePanel = titlePanel;
        title.intro = intro;

        Directory.CreateDirectory(SceneFolder);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SceneFolder + TitleSceneName + ".unity");
    }

    // 엔딩: 이야기의 결말 + 자기소개 → 타이틀로
    private static void BuildEndingScene()
    {
        Transform canvasTransform;
        CreateStoryScene(EndingLines, TitleSceneName, out canvasTransform);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SceneFolder + EndingSceneName + ".unity");
    }

    // 클리어 후 다음 방으로 이어지는 연출을 붙인다
    // nextScenePath 가 있으면 그 씬의 겉모습을 복사해 위쪽에 미리보기로 깔고, 없으면(마지막 방) 검게 페이드
    private static void AddRoomTransition(Stage stage, string nextScenePath)
    {
        RoomTransition transition = stage.gameManager.gameObject.AddComponent<RoomTransition>();
        transition.cameras = new Camera[0]; // 1인칭: 카메라가 캐릭터에 붙어 있어서 따로 옮기지 않는다
        transition.exitDoors = new[] { stage.worlds[0].exitDoor, stage.worlds[1].exitDoor };
        transition.nextScene = stage.gameManager.nextSceneName;
        transition.roomPitch = RoomPitch;

        // 지금 방의 방 조명 (미리보기를 만들기 전에 모아야 미리보기의 조명이 섞이지 않는다)
        List<Light> roomLights = new List<Light>();
        foreach (World world in stage.worlds)
        {
            foreach (Light roomLight in world.root.GetComponentsInChildren<Light>())
            {
                if (roomLight.name == "Room Light")
                {
                    roomLights.Add(roomLight);
                }
            }
        }
        transition.roomLights = roomLights.ToArray();

        transition.players = new[] { stage.worlds[0].player.transform, stage.worlds[1].player.transform };
        transition.dimOverlays = new[] { stage.worlds[0].dimOverlay, stage.worlds[1].dimOverlay };
        transition.nextDimmed = new[] { false, true }; // 보통 방은 내 세계를 조작하며 시작한다

        if (nextScenePath != null && File.Exists(nextScenePath))
        {
            Vector3[] arrivals;
            bool nextMirror;
            transition.previews = CreateNextRoomPreview(stage, nextScenePath, out arrivals, out nextMirror);
            transition.arrivalPoints = arrivals;
            if (nextMirror)
            {
                transition.nextDimmed = new[] { false, false }; // 거울 방은 둘 다 조작하므로 덮개가 없다
            }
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

    // 다음 스테이지 씬을 잠깐 열어서, 두 세계의 겉모습(벽, 바닥, 장치 모양, 조명)만 복사해 온다
    // 복사본은 지금 방 바로 위(RoomPitch)에 놓고 꺼 둔다. 클리어하면 RoomTransition 이 켠다
    // arrivals: 다음 방의 캐릭터 시작 위치 (지금 씬 기준 좌표). 지금 캐릭터가 걸어가서 설 자리
    // nextMirror: 다음 방이 거울 방인지
    private static GameObject[] CreateNextRoomPreview(Stage stage, string nextScenePath, out Vector3[] arrivals, out bool nextMirror)
    {
        UnityEngine.SceneManagement.Scene current = EditorSceneManager.GetActiveScene();
        UnityEngine.SceneManagement.Scene next = EditorSceneManager.OpenScene(nextScenePath, OpenSceneMode.Additive);
        GameObject[] previews = new GameObject[2];
        arrivals = new Vector3[2];
        nextMirror = false;

        foreach (GameObject root in next.GetRootGameObjects())
        {
            PlayerSwitcher nextSwitcher = root.GetComponent<PlayerSwitcher>();
            if (nextSwitcher != null)
            {
                nextMirror = nextSwitcher.mirrorMode;
            }
        }

        foreach (GameObject root in next.GetRootGameObjects())
        {
            for (int k = 0; k < 2; k++)
            {
                if (!root.name.StartsWith("World " + k))
                {
                    continue;
                }

                GameObject copy = Object.Instantiate(root);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(copy, current);
                copy.name = "Next Room Preview";
                copy.transform.SetParent(stage.worlds[k].root, false);
                copy.transform.localPosition = new Vector3(0f, RoomPitch, 0f);

                // 미리보기 속 캐릭터는 지운다: 지금 캐릭터가 직접 걸어 들어가 그 자리에 서게 된다
                Transform previewPlayer = copy.transform.Find("Player " + k);
                if (previewPlayer != null)
                {
                    arrivals[k] = previewPlayer.position;
                    Object.DestroyImmediate(previewPlayer.gameObject);
                }
                else
                {
                    arrivals[k] = stage.worlds[k].root.position + new Vector3(0f, RoomPitch - 4.5f, 0f);
                }

                StripToVisual(copy);
                copy.SetActive(false);
                previews[k] = copy;
            }
        }

        EditorSceneManager.CloseScene(next, true);
        EditorSceneManager.SetActiveScene(current);
        return previews;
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

    // 컴포넌트끼리 연결하고, 씬을 저장하고, 빌드 목록에 등록한다
    private static void FinishStage(Stage stage)
    {
        int stageNumber = currentStageIndex;
        stage.switcher.players = new[] { stage.worlds[0].player, stage.worlds[1].player };
        stage.switcher.dimOverlays = new[] { stage.worlds[0].dimOverlay, stage.worlds[1].dimOverlay };
        stage.switcher.controlText = stage.controlText;
        stage.switcher.cameras = new[] { stage.worlds[0].camera, stage.worlds[1].camera };
        stage.glitch.cameras = new[] { stage.worlds[0].camera, stage.worlds[1].camera };

        // 빛이 없는 세계의 보이는 물체(벽, 문, 스위치, 출구, 구덩이 등)는 소리에 닿으면 드러난다
        foreach (Tint visible in stage.worlds[1].root.GetComponentsInChildren<Tint>(true))
        {
            if (visible.GetComponent<EchoRevealable>() == null && visible.GetComponent<PlayerController>() == null)
            {
                visible.gameObject.AddComponent<EchoRevealable>().glowMaterial = GetGlowMaterial();
            }
        }

        // 평행세계의 나에게 에코를 주고, 평행세계의 반전 물체는 상태가 바뀔 때 소리를 내게 한다
        stage.worlds[1].player.echo = stage.echo;

        // 내 세계의 나: Space 로 평행세계의 같은 자리에 공명을 보낸다
        stage.worlds[0].player.resonanceEcho = stage.echo;
        stage.worlds[0].player.resonanceOffset = stage.worlds[1].root.position - stage.worlds[0].root.position;
        foreach (LinkedObject linked in stage.worlds[1].root.GetComponentsInChildren<LinkedObject>())
        {
            // 조명은 앞을 볼 수 없는 세계에서 소리를 내지 않는다
            if (linked is LinkedLight || linked.GetComponent<EchoOnChange>() != null)
            {
                continue;
            }

            if (linked.GetComponent<EchoOnChange>() == null)
            {
                linked.gameObject.AddComponent<EchoOnChange>().echo = stage.echo;
            }
        }

        // 난이도 곡선: 뒤 스테이지일수록 발소리가 작고(가까운 곳만 보임) 점이 빨리 사라진다
        if (stageNumber <= 2)
        {
            stage.echo.footstepLifetime = 0.3f;
            stage.echo.wallDotLife = 3f;
        }
        else if (stageNumber <= 5)
        {
            stage.echo.footstepLifetime = 0.22f;
            stage.echo.wallDotLife = 2.2f;
        }
        else
        {
            stage.echo.footstepLifetime = 0.16f;
            stage.echo.wallDotLife = 1.6f;
        }

        // 두 플레이어를 서로의 "반대편의 나"로 연결 (추락 충격 전달용)
        stage.worlds[0].player.counterpart = stage.worlds[1].player;
        stage.worlds[1].player.counterpart = stage.worlds[0].player;

        // 다음 스테이지가 있으면 Enter로 넘어가고, 없으면 마지막 스테이지
        bool hasNext = stageNumber + 1 < StageBuilders.Length;
        stage.gameManager.nextSceneName = hasNext ? SceneName(stageNumber + 1) : EndingSceneName;
        stage.clearSubText.text = hasNext
            ? "Enter: 다음 스테이지   ·   R: 다시 하기"
            : "Enter: 계속   ·   R: 다시 하기";

        Directory.CreateDirectory(SceneFolder);
        string path = SceneFolder + SceneName(stageNumber) + ".unity";
        // 한 번 저장한 뒤(다른 씬을 추가로 열려면 지금 씬에 경로가 있는 편이 안전하다) 방 연출을 붙이고 다시 저장
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        AddRoomTransition(stage, hasNext ? SceneFolder + SceneName(stageNumber + 1) + ".unity" : null);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        RegisterBuildScenes();

        Debug.Log(SceneName(stageNumber) + " 씬 생성 완료: " + path);
    }

    // ======================================================================
    //  공통: 세계와 부품 만들기
    // ======================================================================

    // 세계 하나의 뼈대(카메라, 바닥, 바깥 벽)를 만든다
    private static World CreateWorld(int index, string worldName, Vector2 origin, Color backgroundColor)
    {
        World world = new World();
        world.index = index;
        world.root = new GameObject("World " + index + " (" + worldName + ")").transform;
        world.root.position = origin;

        // 카메라는 AddPlayer 에서 플레이어의 눈 위치에 붙인다 (1인칭)
        world.background = backgroundColor;

        world.tint = index == 0 ? new Color(0.55f, 0.62f, 0.80f) : new Color(0.72f, 0.52f, 0.75f);
        world.floorTint = index == 0 ? new Color(0.22f, 0.25f, 0.33f) : new Color(0.29f, 0.20f, 0.31f);

        // 바닥: 두께 0.1 판을 바닥 평면(z = 0) 바로 아래에 둔다
        GameObject floor = CreateBox(world.root, "Floor", Vector2.zero, new Vector2(9.5f, 11.5f), world.floorTint, 0.1f);
        Transform floorVisual = floor.transform.Find("Visual");
        floorVisual.localPosition = new Vector3(0f, 0f, 0.05f);
        if (index == blackWorldIndex)
        {
            SplitVisual(floor, 10, 12); // 약 1칸 크기 타일로 나눠서 소리가 지나간 자리만 드러나게
            world.floorReveal = floor.AddComponent<EchoRevealable>();
            world.floorReveal.glowMaterial = GetGlowMaterial();
            world.floorReveal.intensity = 1f; // 바닥은 벽보다 은은하게
        }

        // 바깥 벽 (방 안쪽 크기: 가로 9, 세로 11)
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

        // 아래 벽 바깥의 장식 벽(앞 방의 위쪽 벽 자리). 앞 방에서 넘어올 때 화면 아래 끝이 비어 보이지 않게 한다
        // (충돌 없음. 다음 방 미리보기를 만들 때는 앞 방의 벽과 겹치므로 지운다)
        CreateBox(world.root, "Lower Cap", new Vector2(-3f, -6.25f), new Vector2(4f, 0.5f), world.tint, WallHeight);
        CreateBox(world.root, "Lower Cap", new Vector2(3f, -6.25f), new Vector2(4f, 0.5f), world.tint, WallHeight);
        AddWall(world, "Wall Left", new Vector2(-4.75f, 0f), new Vector2(0.5f, 12f));
        AddWall(world, "Wall Right", new Vector2(4.75f, 0f), new Vector2(0.5f, 12f));

        return world;
    }

    // 벽: 높이 WallHeight 의 상자. 충돌은 바닥 평면의 2D 상자로 판정한다
    private static void AddWall(World world, string name, Vector2 localPosition, Vector2 size)
    {
        GameObject wall = CreateBox(world.root, name, localPosition, size, world.tint, WallHeight);
        wall.AddComponent<BoxCollider2D>();

        // 빛이 없는 세계: 벽을 1칸 단위 조각으로 나눈다 (소리가 닿은 부분만 빛나게)
        if (world.index == blackWorldIndex)
        {
            int countX = size.x >= size.y ? Mathf.Max(1, Mathf.RoundToInt(size.x)) : 1;
            int countY = size.x >= size.y ? 1 : Mathf.Max(1, Mathf.RoundToInt(size.y));
            SplitVisual(wall, countX, countY);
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

    // 반전 문: 닫히면 솟아오르고 열리면 바닥으로 내려간다
    private static LinkedDoor AddDoor(World world, Vector2 localPosition, Color color, bool startsOpen)
    {
        GameObject doorObject = CreateRisingBox(world.root, "Linked Door", localPosition, new Vector2(DoorWidth, 0.5f), color);
        doorObject.AddComponent<BoxCollider2D>();
        LinkedDoor door = doorObject.AddComponent<LinkedDoor>();
        door.startOn = startsOpen;
        return door;
    }

    // 방 전체를 비추는 조명 (반전 연결 대상)
    private static LinkedLight AddRoomLight(World world, bool startsOn)
    {
        Light roomLight = AddPlainRoomLight(world);
        LinkedLight linkedLight = roomLight.gameObject.AddComponent<LinkedLight>();
        linkedLight.roomLight = roomLight;
        linkedLight.brightIntensity = roomLight.intensity;
        linkedLight.fadeSpeed = roomLight.intensity * 4f; // 약 0.25초 만에 켜지고 꺼진다
        linkedLight.startOn = startsOn;
        roomLight.intensity = startsOn ? roomLight.intensity : 0f;
        return linkedLight;
    }

    // 방 위에서 비스듬히 내려 비추는 스포트라이트 (벽에 그림자가 생긴다)
    // 방향광은 두 세계를 함께 비추기 때문에 쓰지 않는다. 스포트라이트는 범위가 정해져 있어 평행세계까지 닿지 않는다
    // URP 조명은 거리의 제곱에 반비례해 어두워지므로 거리(약 15)의 제곱 정도로 intensity 를 준다
    private static Light AddPlainRoomLight(World world)
    {
        GameObject lightObject = new GameObject("Room Light");
        lightObject.transform.SetParent(world.root, false);
        lightObject.transform.localPosition = new Vector3(-3f, -4f, -14f);
        Vector3 aim = world.root.TransformPoint(new Vector3(0f, 0.5f, 0f));
        lightObject.transform.rotation = Quaternion.LookRotation(aim - lightObject.transform.position, Vector3.up);

        Light roomLight = lightObject.AddComponent<Light>();
        roomLight.type = UnityEngine.LightType.Spot;
        roomLight.spotAngle = 75f;
        roomLight.innerSpotAngle = 50f;
        roomLight.range = 38f;
        roomLight.intensity = 170f;
        roomLight.color = new Color(1f, 0.95f, 0.88f);
        roomLight.shadows = LightShadows.Soft;
        return roomLight;
    }

    // 자기 세계가 밝으면 닫히고 어두우면 열리는 문
    private static void AddShadowGate(World world, Vector2 localPosition, LinkedLight worldLight)
    {
        GameObject gateObject = CreateRisingBox(world.root, "Shadow Gate", localPosition, new Vector2(DoorWidth, 0.5f), GateColor);
        gateObject.AddComponent<BoxCollider2D>();
        ShadowGate gate = gateObject.AddComponent<ShadowGate>();
        gate.worldLight = worldLight;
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

    // 귀신 (haunted 세계에 있고, echoWorld 의 음파에만 드러난다)
    private static Ghost AddGhost(Stage stage, World haunted, World echoWorld, Vector2 localPosition)
    {
        GameObject ghostObject = new GameObject("Ghost");
        ghostObject.transform.SetParent(haunted.root, false);
        ghostObject.transform.localPosition = localPosition;
        CreateCapsuleVisual(ghostObject.transform, 0.8f, 1.2f, 0.25f); // 임시 모습: 바닥에서 살짝 떠 있는 검보라색 형체
        ghostObject.AddComponent<Tint>().Color = new Color(0.35f, 0.08f, 0.50f);

        Rigidbody2D ghostRigidbody = ghostObject.AddComponent<Rigidbody2D>();
        ghostRigidbody.bodyType = RigidbodyType2D.Kinematic; // 벽에 막히지 않는다
        ghostRigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
        BoxCollider2D ghostCollider = ghostObject.AddComponent<BoxCollider2D>();
        ghostCollider.isTrigger = true;
        ghostCollider.size = new Vector2(0.6f, 0.5f);

        // 반대편 세계의 같은 위치에 있는 울림 (음파가 닿는 판정용, 보이지 않음)
        GameObject proxyObject = new GameObject("Ghost Echo");
        proxyObject.transform.SetParent(echoWorld.root, false);
        proxyObject.transform.localPosition = localPosition;
        BoxCollider2D proxyCollider = proxyObject.AddComponent<BoxCollider2D>();
        proxyCollider.isTrigger = true;
        proxyCollider.size = new Vector2(0.9f, 0.9f);

        Ghost ghost = ghostObject.AddComponent<Ghost>();
        ghost.target = haunted.player;
        ghost.echoProxy = proxyObject.transform;
        ghost.proxyOffset = echoWorld.root.position - haunted.root.position;
        ghost.glitch = stage.glitch;
        ghost.dangerVignette = CreateHalfScreenImage(stage.canvas, "Danger Vignette", haunted.index, new Color(0.08f, 0f, 0.12f, 0f), GetVignetteSprite());
        proxyObject.AddComponent<GhostEcho>().ghost = ghost;
        return ghost;
    }

    // 한쪽 세계의 화면 절반을 덮는 UI 이미지 (조작 중이 아닐 때 어둡게 덮는 판, 귀신 경고 등)
    // 다른 글자보다 뒤에 그려지도록 맨 앞 순서로 넣는다
    private static Image CreateHalfScreenImage(Transform canvas, string name, int worldIndex, Color color, Sprite sprite)
    {
        GameObject imageObject = new GameObject(name);
        imageObject.transform.SetParent(canvas, false);
        imageObject.transform.SetSiblingIndex(0);

        Image image = imageObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;

        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(worldIndex == 0 ? 0f : 0.5f, 0f);
        rect.anchorMax = new Vector2(worldIndex == 0 ? 0.5f : 1f, 1f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return image;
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

    // 가운데는 투명하고 가장자리로 갈수록 불투명한 흰색 그림 (색은 Image 가 입힌다)
    private static Sprite GetVignetteSprite()
    {
        string path = ArtFolder + "Vignette.png";
        const int size = 128;

        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, distance));
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        texture.Apply();

        Directory.CreateDirectory(ArtFolder);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer.textureType != TextureImporterType.Sprite || importer.filterMode != FilterMode.Bilinear)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Bilinear; // 부드러운 그라데이션
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // 구덩이 (빠지면 시작점으로). 바닥 위에 아주 얇게 깔린 검은 판
    private static void AddPit(World world, Vector2 localPosition, Vector2 size)
    {
        GameObject pitObject = CreateBox(world.root, "Pit", localPosition, size, new Color(0.02f, 0.02f, 0.04f), 0.01f);
        BoxCollider2D pitCollider = pitObject.AddComponent<BoxCollider2D>();
        pitCollider.isTrigger = true;
        pitObject.AddComponent<Pit>();
    }

    // 구덩이 위의 다리 (반전 연결 대상). 콜라이더는 "여기 다리가 있다"는 판정용 트리거
    private static LinkedBridge AddBridge(World world, Vector2 localPosition, Vector2 size, Color color, bool startsOn)
    {
        GameObject bridgeObject = CreateBox(world.root, "Linked Bridge", localPosition, size, color, 0.08f);
        BoxCollider2D bridgeCollider = bridgeObject.AddComponent<BoxCollider2D>();
        bridgeCollider.isTrigger = true;
        LinkedBridge bridge = bridgeObject.AddComponent<LinkedBridge>();
        bridge.startOn = startsOn;
        return bridge;
    }

    // 발판 (올라가 있는 동안 target 을 켠다)
    private static void AddPlate(World world, Vector2 localPosition, Color color, LinkedObject target)
    {
        GameObject plateObject = CreateBox(world.root, "Pressure Plate", localPosition, new Vector2(1f, 1f), color, 0.08f);
        BoxCollider2D plateCollider = plateObject.AddComponent<BoxCollider2D>();
        plateCollider.isTrigger = true;
        PressurePlate plate = plateObject.AddComponent<PressurePlate>();
        plate.target = target;
        plate.pressedState = true;
    }

    // 금고 문 (출구 앞을 막는다. SafeLock 이 열어 준다)
    private static SafeGate AddSafeGate(World world, Vector2 localPosition)
    {
        GameObject gateObject = CreateRisingBox(world.root, "Safe Gate", localPosition, new Vector2(DoorWidth, 0.5f), Yellow);
        gateObject.AddComponent<BoxCollider2D>();
        return gateObject.AddComponent<SafeGate>();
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
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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

    // 두 물체를 서로의 짝으로 연결 (반전 연결)
    private static void Pair(LinkedObject a, LinkedObject b)
    {
        a.pair = b;
        b.pair = a;
    }

    // 스위치: 작은 받침대. 대상의 상태에 따라 밝아지거나 어두워진다
    private static void AddSwitch(World world, Vector2 localPosition, Color color, LinkedObject target)
    {
        GameObject switchObject = CreateBox(world.root, "Link Switch", localPosition, new Vector2(0.6f, 0.6f), color, 0.6f);
        BoxCollider2D switchCollider = switchObject.AddComponent<BoxCollider2D>();
        switchCollider.isTrigger = true;
        LinkSwitch linkSwitch = switchObject.AddComponent<LinkSwitch>();
        linkSwitch.target = target;

        // 어두운 스테이지에서는 스위치 위치를 알 수 있게 약하게 빛난다 (완전 암흑 세계는 제외)
        if (darkStage && world.index != blackWorldIndex)
        {
            AddGlow(world.root, "Switch Glow", localPosition, 1.2f, color, 2.5f, 2f);
        }
    }

    // 출구: 바닥의 초록 판 + 초록 빛
    private static void AddExit(World world, Vector2 localPosition)
    {
        GameObject exitObject = CreateBox(world.root, "Exit", localPosition, new Vector2(2f, 1.5f), new Color(0.3f, 0.95f, 0.5f), 0.04f);
        BoxCollider2D exitCollider = exitObject.AddComponent<BoxCollider2D>();
        exitCollider.isTrigger = true;
        ExitZone exitZone = exitObject.AddComponent<ExitZone>();
        exitZone.worldIndex = world.index;

        // 완전 암흑 세계의 출구는 빛나지 않는다 (에코로만 찾을 수 있다)
        if (world.index != blackWorldIndex)
        {
            AddGlow(world.root, "Exit Glow", localPosition, 1f, new Color(0.4f, 1f, 0.55f), 3f, darkStage ? 2.5f : 1.2f);
        }
    }

    // 플레이어: 2D 판정(리지드바디, 콜라이더)은 루트에, 보이는 캡슐은 자식에
    private static void AddPlayer(World world, Vector2 localPosition)
    {
        GameObject playerObject = new GameObject("Player " + world.index);
        playerObject.transform.SetParent(world.root, false);
        playerObject.transform.localPosition = localPosition;
        // 1인칭이라 자기 몸은 그리지 않는다 (Tint 는 추락·충격 연출 코드와의 호환을 위해 남김)
        playerObject.AddComponent<Tint>().Color = world.index == 0 ? new Color(0.22f, 0.48f, 0.62f) : new Color(0.62f, 0.30f, 0.50f);

        Rigidbody2D playerRigidbody = playerObject.AddComponent<Rigidbody2D>();
        playerRigidbody.gravityScale = 0f;
        playerRigidbody.freezeRotation = true;
        playerRigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        playerRigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
        BoxCollider2D playerCollider = playerObject.AddComponent<BoxCollider2D>();
        playerCollider.size = new Vector2(0.75f, 0.62f);

        PlayerController player = playerObject.AddComponent<PlayerController>();
        player.worldIndex = world.index;
        world.player = player;

        // 1인칭 카메라: 플레이어 눈 위치(바닥에서 EyeHeight 위 = -Z 방향)에 붙인다
        GameObject cameraObject = new GameObject("Camera " + world.index);
        cameraObject.transform.SetParent(playerObject.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 0f, -EyeHeight);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 70f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 60f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = world.background;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        cameraObject.AddComponent<AudioListener>();
        FirstPersonCamera view = cameraObject.AddComponent<FirstPersonCamera>();
        view.player = player;
        player.view = view;
        world.camera = camera;

        // 어두운 곳에서는 플레이어 주변만 살짝 보인다 (완전 암흑 세계에서는 자기 몸만 겨우 보인다)
        bool black = world.index == blackWorldIndex;
        if (darkStage || black)
        {
            AddGlow(playerObject.transform, "Player Glow", Vector2.zero, 1.2f, Color.white, black ? 1.6f : 3.5f, black ? 0.8f : 3f);
        }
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

    // 세워진 캡슐 모양 (플레이어, 귀신). lift 만큼 바닥에서 떠 있다
    private static void CreateCapsuleVisual(Transform parent, float diameter, float height, float lift)
    {
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Visual";
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(parent, false);
        visual.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // 캡슐의 긴 축(Y)을 카메라 쪽(-Z)으로 세운다
        visual.transform.localScale = new Vector3(diameter, height / 2f, diameter); // 기본 캡슐 높이는 2
        visual.transform.localPosition = new Vector3(0f, 0f, -(height / 2f + lift));
        visual.GetComponent<MeshRenderer>().sharedMaterial = litMaterial;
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

    // 빌드 목록을 "스테이지 순서대로 + 그 밖의 기존 씬" 으로 정리한다
    // (R 재시작과 다음 스테이지 이동은 씬이 빌드 목록에 있어야 동작한다)
    private static void RegisterBuildScenes()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();

        // 게임은 빌드 목록의 첫 씬(타이틀)부터 시작한다
        List<string> ordered = new List<string>();
        ordered.Add(TitleSceneName);
        for (int i = 0; i < StageBuilders.Length; i++)
        {
            ordered.Add(SceneName(i));
        }
        ordered.Add(EndingSceneName);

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
}
