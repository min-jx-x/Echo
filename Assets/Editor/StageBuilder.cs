using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 에디터 전용 도구: 상단 메뉴 ParallelEscape 에서 스테이지 씬을 코드로 만들어 준다
// 각 스테이지는 Build...() 메서드 하나로 정의되어 있고, 순서는 StageBuilders 배열이 정한다
// 공통 부품(방, 문, 스위치, 출구, UI)은 아래쪽의 Add...() 메서드를 재사용한다
// (게임 실행에는 포함되지 않는 Editor 폴더의 스크립트)
public static class StageBuilder
{
    private const string SpritePath = "Assets/Sprites/Square.png";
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
        BuildGhost,         // 보이지 않는 귀신
        BuildSafe,          // 최종: 학번 금고
    };

    private static int currentStageIndex; // 지금 만들고 있는 스테이지 번호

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

    // 조명의 영향을 받는 스프라이트 재질 (URP 2D 기본 제공)
    private const string LitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat";

    private static Sprite square;

    // 에셋 원본 (내려받은 스프라이트 시트) 과 잘라낸 결과를 저장할 폴더
    private const string ArtFolder = "Assets/Sprites/Generated/";
    private const string GroundSheet = "Assets/Sprites/Ground Tiles.png";
    private const string WallSheet = "Assets/Sprites/DungeonWalls.png";
    private const string SlimeSheet = "Assets/Sprites/Slime-Sheet.png";
    private const string ObjectSheet = "Assets/Sprites/Objects.png";

    private static Sprite floorSprite;
    private static Sprite[] floorDecorSprites;
    private static Sprite wallHorizontalSprite;
    private static Sprite wallVerticalSprite;
    private static Sprite slimeSprite;
    private static Sprite candleSprite;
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

        square = GetSquareSprite();
        PrepareArt();

        for (int i = 0; i < StageBuilders.Length; i++)
        {
            currentStageIndex = i;
            StageBuilders[i]();
        }

        // 다 만든 뒤에는 첫 스테이지를 열어 둔다
        EditorSceneManager.OpenScene(SceneFolder + SceneName(0) + ".unity");
        Debug.Log("스테이지 전체 생성 완료");
    }

    // ======================================================================
    //  튜토리얼: 스위치 하나, 문 한 쌍
    //  풀이: 평행세계의 나를 먼저 출구로 → 내 세계에서 스위치 → 나도 출구로
    // ======================================================================
    private static void BuildTutorial()
    {
        Stage stage = BeginStage("목표: 두 세계의 나를 모두 초록색 출구로 보내기");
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
    //   1) (선택) 조명 스위치를 눌러 평행세계를 밝혀 길을 외운 뒤 다시 누른다
    //   2) 평행세계의 나: 어둠 속에서 열린 그림자 문을 지나 미로를 통과해 출구로
    //   3) 나: 내 세계의 길을 외운 뒤 조명 스위치 (내 세계가 어두워지고 문이 열림)
    //   4) 나: 어둠 속에서 문을 지나 출구로
    // ======================================================================
    private static void BuildLightReversal()
    {
        Stage stage = BeginStage("빛이 있으면 그림자 문이 닫히고, 어두우면 열린다", true);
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
        Stage stage = BeginStage("빛이 없는 세계에서는 소리(Space)로 길을 찾아라", true);
        stage.guideText.text = "WASD 이동  ·  E 스위치  ·  Space 에코(평행세계)  ·  Tab 세계 전환  ·  R 다시 시작";
        World mine = stage.worlds[0];
        World parallel = stage.worlds[1];
        blackWorldIndex = parallel.index;

        // 내 세계만 방 전체를 밝힌다 (평행세계는 조명 없음)
        Light2D roomLight = AddGlow(mine.root, "Room Light", Vector2.zero, Color.white, 10f, 1f);
        roomLight.pointLightInnerRadius = 9f;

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
        EchoSystem echo = AddEchoSystem(parallel);
        parallel.player.echo = echo;
        parallelDoor.gameObject.AddComponent<EchoOnChange>().echo = echo;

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
        Stage stage = BeginStage("보이지 않는 무언가가 나를 쫓는다. 그것은 평행세계의 소리에만 드러난다", true);
        stage.guideText.text = "WASD 이동  ·  E 스위치  ·  Space 에코(평행세계)  ·  Tab 세계 전환  ·  R 다시 시작";
        World mine = stage.worlds[0];
        World parallel = stage.worlds[1];
        blackWorldIndex = parallel.index;

        Light2D roomLight = AddGlow(mine.root, "Room Light", Vector2.zero, Color.white, 10f, 1f);
        roomLight.pointLightInnerRadius = 9f;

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

        EchoSystem echo = AddEchoSystem(parallel);
        parallel.player.echo = echo;
        parallelDoor.gameObject.AddComponent<EchoOnChange>().echo = echo;

        // ---------- 귀신 ----------
        AddGhost(stage, mine, parallel, new Vector2(-3f, 4.4f));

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
        public GameObject dimOverlay;
        public Color tint;         // 이 세계의 바닥과 벽에 입히는 색 (내 세계 = 푸른빛, 평행세계 = 붉은 보랏빛)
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
    }

    // 빈 씬을 만들고 조명, 게임 매니저, 두 세계의 방과 카메라, UI를 배치한다
    // dark가 true면 전체 조명을 끄고, 방 조명과 작은 빛들로만 보이게 한다
    private static Stage BeginStage(string goalMessage, bool dark = false)
    {
        string stageLabel = "Stage " + currentStageIndex;
        darkStage = dark;
        blackWorldIndex = -1;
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
        stage.canvas = canvasTransform;

        CreateText(canvasTransform, "Goal Text", stageLabel + "  ·  " + goalMessage,
            34, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1600f, 60f), Color.white);
        stage.guideText = CreateText(canvasTransform, "Guide Text", "WASD 이동  ·  E 스위치  ·  Tab 세계 전환  ·  R 다시 시작",
            30, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 50f), new Color(1f, 1f, 1f, 0.8f));
        CreateText(canvasTransform, "Mine Label", "내 세계",
            30, new Vector2(0.25f, 1f), new Vector2(0f, -100f), new Vector2(400f, 50f), MineColor);
        CreateText(canvasTransform, "Parallel Label", "평행세계",
            30, new Vector2(0.75f, 1f), new Vector2(0f, -100f), new Vector2(400f, 50f), ParallelColor);
        stage.controlText = CreateText(canvasTransform, "Control Text", "조작 중: 내 세계",
            32, new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(600f, 50f), new Color(1f, 0.9f, 0.4f));

        // 추락 등 알림 문구 (평소에는 비어 있다)
        stage.gameManager.noticeText = CreateText(canvasTransform, "Notice Text", "",
            40, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1400f, 60f), new Color(1f, 0.45f, 0.45f));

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
    private static void FinishStage(Stage stage)
    {
        int stageNumber = currentStageIndex;
        stage.switcher.players = new[] { stage.worlds[0].player, stage.worlds[1].player };
        stage.switcher.dimOverlays = new[] { stage.worlds[0].dimOverlay, stage.worlds[1].dimOverlay };
        stage.switcher.controlText = stage.controlText;

        // 두 플레이어를 서로의 "반대편의 나"로 연결 (추락 충격 전달용)
        stage.worlds[0].player.counterpart = stage.worlds[1].player;
        stage.worlds[1].player.counterpart = stage.worlds[0].player;

        // 다음 스테이지가 있으면 Enter로 넘어가고, 없으면 마지막 스테이지
        bool hasNext = stageNumber + 1 < StageBuilders.Length;
        stage.gameManager.nextSceneName = hasNext ? SceneName(stageNumber + 1) : "";
        stage.clearSubText.text = hasNext
            ? "Enter: 다음 스테이지   ·   R: 다시 하기"
            : "모든 스테이지를 탈출했습니다\n" + PlayerName + "  ·  " + StudentId + "\nR: 다시 하기";

        Directory.CreateDirectory(SceneFolder);
        string path = SceneFolder + SceneName(stageNumber) + ".unity";
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
        RegisterBuildScenes();

        Debug.Log(SceneName(stageNumber) + " 씬 생성 완료: " + path);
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

        world.tint = index == 0 ? new Color(0.80f, 0.90f, 1.00f) : new Color(1.00f, 0.78f, 0.92f);

        // 방 바깥 배경 (조명을 받는 판. 어두운 세계에서는 바닥과 벽이 함께 검게 보인다)
        CreateBox(world.root, "Backdrop", Vector2.zero, new Vector2(14f, 14f), backgroundColor, -11);

        // 방 바닥: 바닥 타일을 9x11 칸에 반복해서 깐다
        GameObject floor = CreateBox(world.root, "Floor", Vector2.zero, Vector2.one, world.tint, -10);
        SpriteRenderer floorRenderer = floor.GetComponent<SpriteRenderer>();
        floorRenderer.sprite = floorSprite;
        floorRenderer.drawMode = SpriteDrawMode.Tiled;
        floorRenderer.size = new Vector2(9f, 11f);

        // 바닥 무늬(금, 돌)를 몇 칸에 흩뿌린다. 시드를 고정해 매번 같은 배치가 나온다 (무작위 요소 없음)
        System.Random random = new System.Random(7 + index);
        for (int i = 0; i < 8; i++)
        {
            Vector2 cell = new Vector2(random.Next(-4, 5), random.Next(-5, 6));
            GameObject decor = CreateBox(world.root, "Floor Decor", cell, Vector2.one, world.tint, -9);
            decor.GetComponent<SpriteRenderer>().sprite = floorDecorSprites[random.Next(floorDecorSprites.Length)];
        }

        // 바깥 벽 (방 안쪽 크기: 가로 9, 세로 11)
        AddWall(world, "Wall Top", new Vector2(0f, 5.75f), new Vector2(10f, 0.5f));
        AddWall(world, "Wall Bottom", new Vector2(0f, -5.75f), new Vector2(10f, 0.5f));
        AddWall(world, "Wall Left", new Vector2(-4.75f, 0f), new Vector2(0.5f, 12f));
        AddWall(world, "Wall Right", new Vector2(4.75f, 0f), new Vector2(0.5f, 12f));

        // 조작 중이 아닐 때 이 세계를 어둡게 덮는 판
        world.dimOverlay = CreateBox(world.root, "Dim Overlay", Vector2.zero, new Vector2(14f, 14f), new Color(0f, 0f, 0f, 0.55f), 100);

        return world;
    }

    // 벽: 충돌 크기는 그대로 두고, 보이는 모습만 벽 타일을 반복해서 그린다
    // 가로 벽은 가로 타일을 옆으로, 세로 벽은 세로 타일을 위아래로 반복한다
    private static void AddWall(World world, string name, Vector2 localPosition, Vector2 size)
    {
        GameObject wall = CreateBox(world.root, name, localPosition, Vector2.one, world.tint, 0);
        SpriteRenderer wallRenderer = wall.GetComponent<SpriteRenderer>();
        wallRenderer.drawMode = SpriteDrawMode.Tiled;

        bool horizontal = size.x >= size.y;
        if (horizontal)
        {
            wallRenderer.sprite = wallHorizontalSprite;
            wallRenderer.size = new Vector2(size.x, 1f);
            wall.transform.localScale = new Vector3(1f, size.y, 1f); // 타일 한 장 높이를 벽 두께로 줄인다
        }
        else
        {
            wallRenderer.sprite = wallVerticalSprite;
            wallRenderer.size = new Vector2(1f, size.y);
            wall.transform.localScale = new Vector3(size.x, 1f, 1f);
        }

        BoxCollider2D wallCollider = wall.AddComponent<BoxCollider2D>();
        wallCollider.size = wallRenderer.size; // 스케일과 곱해져서 실제 크기 = size
        wallCollider.offset = Vector2.zero;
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
        particleRenderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterialPath); // 조명 영향 없음
        particleRenderer.sortingOrder = 50; // 바닥·벽보다 위, 조작 중이 아닐 때 덮는 판보다 아래

        return echoObject.AddComponent<EchoSystem>();
    }

    // 귀신 (haunted 세계에 있고, echoWorld 의 음파에만 드러난다)
    private static Ghost AddGhost(Stage stage, World haunted, World echoWorld, Vector2 localPosition)
    {
        GameObject ghostObject = CreateBox(haunted.root, "Ghost", localPosition, new Vector2(1.2f, 1.2f), new Color(0.25f, 0.05f, 0.35f), 6);
        ghostObject.GetComponent<SpriteRenderer>().sprite = slimeSprite; // 임시 모습: 검보라색 그림자 슬라임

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
        ghost.dangerVignette = AddDangerVignette(stage, haunted.index);
        proxyObject.AddComponent<GhostEcho>().ghost = ghost;
        return ghost;
    }

    // 한쪽 화면 가장자리를 어둡게 덮는 UI 이미지 (평소에는 투명, 귀신이 가까우면 진해진다)
    private static Image AddDangerVignette(Stage stage, int worldIndex)
    {
        GameObject vignetteObject = new GameObject("Danger Vignette");
        vignetteObject.transform.SetParent(stage.canvas, false);
        vignetteObject.transform.SetSiblingIndex(0); // 다른 글자보다 뒤에 그린다

        Image image = vignetteObject.AddComponent<Image>();
        image.sprite = GetVignetteSprite();
        image.color = new Color(0.08f, 0f, 0.12f, 0f);
        image.raycastTarget = false;

        RectTransform rect = vignetteObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(worldIndex == 0 ? 0f : 0.5f, 0f);
        rect.anchorMax = new Vector2(worldIndex == 0 ? 0.5f : 1f, 1f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return image;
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

    // 구덩이 (빠지면 시작점으로)
    private static void AddPit(World world, Vector2 localPosition, Vector2 size)
    {
        GameObject pitObject = CreateBox(world.root, "Pit", localPosition, size, new Color(0.03f, 0.03f, 0.06f), -8);
        BoxCollider2D pitCollider = pitObject.AddComponent<BoxCollider2D>();
        pitCollider.isTrigger = true;
        pitObject.AddComponent<Pit>();
    }

    // 구덩이 위의 다리 (반전 연결 대상). 콜라이더는 "여기 다리가 있다"는 판정용 트리거
    private static LinkedBridge AddBridge(World world, Vector2 localPosition, Vector2 size, Color color, bool startsOn)
    {
        GameObject bridgeObject = CreateBox(world.root, "Linked Bridge", localPosition, size, color, -7);
        BoxCollider2D bridgeCollider = bridgeObject.AddComponent<BoxCollider2D>();
        bridgeCollider.isTrigger = true;
        LinkedBridge bridge = bridgeObject.AddComponent<LinkedBridge>();
        bridge.startOn = startsOn;
        return bridge;
    }

    // 발판 (올라가 있는 동안 target 을 켠다)
    private static void AddPlate(World world, Vector2 localPosition, Color color, LinkedObject target)
    {
        GameObject plateObject = CreateBox(world.root, "Pressure Plate", localPosition, new Vector2(1f, 1f), color, -7);
        BoxCollider2D plateCollider = plateObject.AddComponent<BoxCollider2D>();
        plateCollider.isTrigger = true;
        PressurePlate plate = plateObject.AddComponent<PressurePlate>();
        plate.target = target;
        plate.pressedState = true;
    }

    // 금고 문 (출구 앞을 막는다. SafeLock 이 열어 준다)
    private static SafeGate AddSafeGate(World world, Vector2 localPosition)
    {
        GameObject gateObject = CreateBox(world.root, "Safe Gate", localPosition, new Vector2(DoorWidth, 0.5f), Yellow, 1);
        gateObject.AddComponent<BoxCollider2D>();
        return gateObject.AddComponent<SafeGate>();
    }

    // 숫자 다이얼 한 칸 (E 로 0~9 순환)
    private static DigitDial AddDial(World world, Vector2 localPosition, int correctDigit)
    {
        Vector2 size = new Vector2(1f, 1.3f);
        GameObject dialObject = CreateBox(world.root, "Digit Dial", localPosition, size, new Color(0.22f, 0.27f, 0.38f), 1);
        BoxCollider2D dialCollider = dialObject.AddComponent<BoxCollider2D>();
        dialCollider.isTrigger = true;

        DigitDial dial = dialObject.AddComponent<DigitDial>();
        dial.correctDigit = correctDigit;
        dial.digitText = AddWorldText(world.root, "Dial Text", "0", localPosition, size, 90, Color.white);
        return dial;
    }

    // 힌트 패널 (반전 연결 대상). secret 은 "1234" 처럼 붙여 쓰고, 화면에는 "1 2 3 4" 로 보인다
    private static LinkedPanel AddHintPanel(World world, Vector2 localPosition, string secret, bool startsOn)
    {
        Vector2 size = new Vector2(6f, 1.4f);
        GameObject panelObject = CreateBox(world.root, "Hint Panel", localPosition, size, new Color(0.08f, 0.10f, 0.16f), 1);

        LinkedPanel panel = panelObject.AddComponent<LinkedPanel>();
        panel.startOn = startsOn;
        panel.shownText = string.Join(" ", secret.Select(c => c.ToString()).ToArray());
        panel.hiddenText = "?  ?  ?  ?";
        panel.label = AddWorldText(world.root, "Hint Text", panel.hiddenText, localPosition, size, 100, Yellow);
        return panel;
    }

    // 월드 공간에 놓이는 글자 (캔버스 크기 100픽셀 = 1유닛)
    private static Text AddWorldText(Transform parent, string name, string content, Vector2 localPosition, Vector2 size, int fontSize, Color color)
    {
        GameObject canvasObject = new GameObject(name);
        canvasObject.transform.SetParent(parent, false);
        canvasObject.transform.localPosition = localPosition;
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

    private static void AddSwitch(World world, Vector2 localPosition, Color color, LinkedObject target)
    {
        GameObject switchObject = CreateBox(world.root, "Link Switch", localPosition, new Vector2(1f, 1f), color, 1);
        switchObject.GetComponent<SpriteRenderer>().sprite = candleSprite; // 흰 촛대에 스위치 색을 입힌다
        BoxCollider2D switchCollider = switchObject.AddComponent<BoxCollider2D>();
        switchCollider.isTrigger = true;
        LinkSwitch linkSwitch = switchObject.AddComponent<LinkSwitch>();
        linkSwitch.target = target;

        // 어두운 스테이지에서는 스위치 위치를 알 수 있게 약하게 빛난다 (완전 암흑 세계는 제외)
        if (darkStage && world.index != blackWorldIndex)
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

        // 어두운 스테이지에서는 출구가 어둠 속에서도 빛난다 (완전 암흑 세계는 제외)
        if (darkStage && world.index != blackWorldIndex)
        {
            AddGlow(world.root, "Exit Glow", localPosition, new Color(0.4f, 1f, 0.55f), 1.6f, 0.9f);
        }
    }

    private static void AddPlayer(World world, Vector2 localPosition)
    {
        // 내 세계의 나 = 원래 색 슬라임 / 평행세계의 나 = 보랏빛으로 물든 슬라임
        Color color = world.index == 0 ? Color.white : new Color(1.00f, 0.72f, 1.00f);
        GameObject playerObject = CreateBox(world.root, "Player " + world.index, localPosition, new Vector2(1.1f, 1.1f), color, 5);
        playerObject.GetComponent<SpriteRenderer>().sprite = slimeSprite;
        Rigidbody2D playerRigidbody = playerObject.AddComponent<Rigidbody2D>();
        playerRigidbody.gravityScale = 0f;
        playerRigidbody.freezeRotation = true;
        playerRigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        playerRigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
        // 충돌 범위는 그림의 몸통 부분만 (스케일 1.1 을 곱하면 약 0.8 x 0.66)
        BoxCollider2D playerCollider = playerObject.AddComponent<BoxCollider2D>();
        playerCollider.size = new Vector2(0.72f, 0.6f);
        playerCollider.offset = new Vector2(0f, -0.08f);
        PlayerController player = playerObject.AddComponent<PlayerController>();
        player.worldIndex = world.index;
        world.player = player;

        // 어두운 스테이지에서는 플레이어 주변만 살짝 보인다 (완전 암흑 세계에서는 자기 몸만 겨우 보인다)
        if (darkStage)
        {
            bool black = world.index == blackWorldIndex;
            AddGlow(playerObject.transform, "Player Glow", Vector2.zero, Color.white, black ? 0.7f : 1.8f, black ? 0.7f : 0.9f);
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
    // 가져오기 설정이 바뀌어 있으면(예: 여러 스프라이트를 한꺼번에 PPU 16 으로 바꾼 경우) 다시 맞춘다
    private static Sprite GetSquareSprite()
    {
        if (File.Exists(SpritePath))
        {
            SetupSpriteImport(SpritePath, 4f);
            return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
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

    // 내려받은 스프라이트 시트에서 필요한 칸만 잘라 Generated 폴더에 따로 저장한다
    // 원본 시트의 가져오기 설정은 건드리지 않는다
    private static void PrepareArt()
    {
        floorSprite = CropSprite(GroundSheet, 0, 0, 16, 16, "Floor");
        floorDecorSprites = new[]
        {
            CropSprite(GroundSheet, 16, 96, 16, 16, "FloorCrack"),
            CropSprite(GroundSheet, 2, 110, 16, 16, "FloorStones"),
            CropSprite(GroundSheet, 48, 104, 16, 16, "FloorBricks"),
        };
        wallHorizontalSprite = CropSprite(WallSheet, 80, 5, 16, 16, "WallHorizontal");
        wallVerticalSprite = CropSprite(WallSheet, 1, 40, 16, 16, "WallVertical");
        slimeSprite = CropSprite(SlimeSheet, 0, 0, 32, 32, "Slime");
        candleSprite = CropSprite(ObjectSheet, 102, 34, 20, 20, "Candle");
    }

    // 원본 그림의 (x, y) 에서 w x h 픽셀을 잘라 새 PNG 로 저장하고 스프라이트로 불러온다
    // (x, y) 는 그림판처럼 왼쪽 위가 기준. 잘라낸 그림은 가로 w 픽셀이 1유닛이 되도록 설정한다
    // 원본이 없으면 경고를 남기고 흰 네모를 대신 쓴다
    private static Sprite CropSprite(string sourcePath, int x, int y, int w, int h, string name)
    {
        if (!File.Exists(sourcePath))
        {
            Debug.LogWarning("에셋 원본을 찾지 못했습니다: " + sourcePath + " (흰 네모로 대신합니다)");
            return square;
        }

        Texture2D source = new Texture2D(2, 2);
        source.LoadImage(File.ReadAllBytes(sourcePath));

        // Texture2D 는 왼쪽 아래가 (0, 0) 이므로 세로 좌표를 뒤집는다
        Color[] pixels = source.GetPixels(x, source.height - y - h, w, h);
        Texture2D cropped = new Texture2D(w, h, TextureFormat.RGBA32, false);
        cropped.SetPixels(pixels);
        cropped.Apply();

        Directory.CreateDirectory(ArtFolder);
        string outputPath = ArtFolder + name + ".png";
        File.WriteAllBytes(outputPath, cropped.EncodeToPNG());
        Object.DestroyImmediate(source);
        Object.DestroyImmediate(cropped);

        AssetDatabase.ImportAsset(outputPath, ImportAssetOptions.ForceUpdate);
        SetupSpriteImport(outputPath, w);
        return AssetDatabase.LoadAssetAtPath<Sprite>(outputPath);
    }

    // 픽셀 아트용 스프라이트 가져오기 설정 (한 장짜리, 흐림 없음, 압축 없음, 반복 그리기 가능)
    private static void SetupSpriteImport(string path, float pixelsPerUnit)
    {
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);

        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);

        // 이미 올바르게 설정되어 있으면 다시 가져오지 않는다 (시간 절약)
        bool alreadyOk = importer.textureType == TextureImporterType.Sprite
            && importer.spriteImportMode == SpriteImportMode.Single
            && Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit)
            && importer.filterMode == FilterMode.Point
            && settings.spriteMeshType == SpriteMeshType.FullRect;
        if (alreadyOk)
        {
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = pixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        // Tiled 그리기 모드는 메시 타입이 Full Rect 여야 한다
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);

        importer.SaveAndReimport();
    }

    // 빌드 목록을 "스테이지 순서대로 + 그 밖의 기존 씬" 으로 정리한다
    // (R 재시작과 다음 스테이지 이동은 씬이 빌드 목록에 있어야 동작한다)
    private static void RegisterBuildScenes()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();

        for (int i = 0; i < StageBuilders.Length; i++)
        {
            string path = SceneFolder + SceneName(i) + ".unity";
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
