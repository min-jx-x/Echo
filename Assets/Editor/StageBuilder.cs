using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 에디터 전용 도구: 상단 메뉴 ParallelEscape > 튜토리얼(Stage0) 씬 만들기
// 튜토리얼 스테이지에 필요한 오브젝트를 코드로 배치하고 Assets/Scenes/Stage0.unity로 저장한다
// (게임 실행에는 포함되지 않는 Editor 폴더의 스크립트)
public static class StageBuilder
{
    private const string SpritePath = "Assets/Sprites/Square.png";
    private const string ScenePath = "Assets/Scenes/Stage0.unity";

    // 평행세계는 같은 씬 안에서 오른쪽으로 멀리 떨어진 곳에 만든다
    private const float WorldOffsetX = 40f;

    private static Sprite square;

    [MenuItem("ParallelEscape/튜토리얼(Stage0) 씬 만들기")]
    public static void BuildStage0()
    {
        // 작업 중인 씬이 있으면 저장할지 먼저 묻는다
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        square = GetSquareSprite();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------- 공통 오브젝트 ----------
        GameObject lightObject = new GameObject("Global Light 2D");
        Light2D globalLight = lightObject.AddComponent<Light2D>();
        globalLight.lightType = Light2D.LightType.Global;
        globalLight.intensity = 1f;

        GameObject managerObject = new GameObject("Game Manager");
        GameManager gameManager = managerObject.AddComponent<GameManager>();
        PlayerSwitcher switcher = managerObject.AddComponent<PlayerSwitcher>();

        // ---------- 두 세계 만들기 ----------
        // 내 세계: 문이 닫힌 채로 시작 / 평행세계: 문이 열린 채로 시작 (반전)
        WorldParts mine = BuildWorld(0, "내 세계", Vector2.zero,
            new Color(0.10f, 0.13f, 0.20f), new Color(0.35f, 0.80f, 1.00f), false, true);
        WorldParts parallel = BuildWorld(1, "평행세계", new Vector2(WorldOffsetX, 0f),
            new Color(0.17f, 0.10f, 0.20f), new Color(1.00f, 0.50f, 0.85f), true, false);

        // 두 문을 서로의 짝으로 연결
        mine.door.pair = parallel.door;
        parallel.door.pair = mine.door;

        // 화면 분할: 왼쪽 절반 = 내 세계, 오른쪽 절반 = 평행세계
        mine.camera.rect = new Rect(0f, 0f, 0.5f, 1f);
        parallel.camera.rect = new Rect(0.5f, 0f, 0.5f, 1f);
        mine.camera.gameObject.AddComponent<AudioListener>();

        // ---------- UI ----------
        GameObject canvasObject = new GameObject("Canvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();

        CreateText(canvasObject.transform, "Goal Text", "목표: 두 세계의 나를 모두 초록색 출구로 보내기",
            36, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1400f, 60f), Color.white);
        CreateText(canvasObject.transform, "Guide Text", "WASD 이동  ·  E 스위치  ·  Tab 세계 전환  ·  R 다시 시작",
            30, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 50f), new Color(1f, 1f, 1f, 0.8f));
        CreateText(canvasObject.transform, "Mine Label", "내 세계",
            30, new Vector2(0.25f, 1f), new Vector2(0f, -100f), new Vector2(400f, 50f), new Color(0.35f, 0.80f, 1.00f));
        CreateText(canvasObject.transform, "Parallel Label", "평행세계",
            30, new Vector2(0.75f, 1f), new Vector2(0f, -100f), new Vector2(400f, 50f), new Color(1.00f, 0.50f, 0.85f));
        Text controlText = CreateText(canvasObject.transform, "Control Text", "조작 중: 내 세계",
            32, new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(600f, 50f), new Color(1f, 0.9f, 0.4f));

        // 화면 가운데 구분선
        GameObject divider = new GameObject("Divider");
        divider.transform.SetParent(canvasObject.transform, false);
        Image dividerImage = divider.AddComponent<Image>();
        dividerImage.color = new Color(1f, 1f, 1f, 0.6f);
        RectTransform dividerRect = divider.GetComponent<RectTransform>();
        dividerRect.anchorMin = new Vector2(0.5f, 0f);
        dividerRect.anchorMax = new Vector2(0.5f, 1f);
        dividerRect.sizeDelta = new Vector2(4f, 0f);
        dividerRect.anchoredPosition = Vector2.zero;

        // 클리어 UI (평소에는 꺼져 있다가 클리어 시 켜짐)
        GameObject clearUI = new GameObject("Clear UI");
        clearUI.transform.SetParent(canvasObject.transform, false);
        Image clearBackground = clearUI.AddComponent<Image>();
        clearBackground.color = new Color(0f, 0f, 0f, 0.7f);
        RectTransform clearRect = clearUI.GetComponent<RectTransform>();
        clearRect.anchorMin = Vector2.zero;
        clearRect.anchorMax = Vector2.one;
        clearRect.sizeDelta = Vector2.zero;
        CreateText(clearUI.transform, "Clear Text", "탈출 성공!",
            90, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1200f, 140f), new Color(0.5f, 1f, 0.6f));
        CreateText(clearUI.transform, "Clear Sub Text", "R 키를 누르면 다시 시작합니다",
            34, new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(1200f, 60f), Color.white);

        // ---------- 컴포넌트끼리 연결 ----------
        gameManager.clearUI = clearUI;
        switcher.players = new[] { mine.player, parallel.player };
        switcher.dimOverlays = new[] { mine.dimOverlay, parallel.dimOverlay };
        switcher.controlText = controlText;

        // ---------- 저장 + 빌드 목록에 등록 ----------
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        AddSceneToBuildSettings(ScenePath);

        Debug.Log("Stage0 씬 생성 완료: " + ScenePath);
    }

    // 한 세계를 만들 때 나중에 서로 연결해야 하는 부품들
    private class WorldParts
    {
        public Camera camera;
        public PlayerController player;
        public LinkedDoor door;
        public GameObject dimOverlay;
    }

    // 세계 하나(방, 플레이어, 문, 출구, 카메라)를 만든다
    private static WorldParts BuildWorld(int worldIndex, string worldName, Vector2 origin,
        Color backgroundColor, Color playerColor, bool doorStartsOpen, bool hasSwitch)
    {
        WorldParts parts = new WorldParts();
        Transform root = new GameObject("World " + worldIndex + " (" + worldName + ")").transform;
        root.position = origin;

        Color wallColor = new Color(0.55f, 0.58f, 0.65f);
        Color linkColor = new Color(1.00f, 0.62f, 0.15f); // 연결된 짝은 같은 색(주황)

        // 카메라
        GameObject cameraObject = new GameObject("Camera " + worldIndex);
        cameraObject.transform.SetParent(root, false);
        cameraObject.transform.localPosition = new Vector3(0f, 0f, -10f);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 6.5f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = backgroundColor;
        parts.camera = camera;

        // 바깥 벽
        CreateWall(root, "Wall Top", new Vector2(0f, 5.75f), new Vector2(10f, 0.5f), wallColor);
        CreateWall(root, "Wall Bottom", new Vector2(0f, -5.75f), new Vector2(10f, 0.5f), wallColor);
        CreateWall(root, "Wall Left", new Vector2(-4.75f, 0f), new Vector2(0.5f, 12f), wallColor);
        CreateWall(root, "Wall Right", new Vector2(4.75f, 0f), new Vector2(0.5f, 12f), wallColor);

        // 방을 위아래로 나누는 가운데 벽 (가운데에 문 자리만 비워둔다)
        CreateWall(root, "Middle Left", new Vector2(-2.75f, 0.5f), new Vector2(3.5f, 0.5f), wallColor);
        CreateWall(root, "Middle Right", new Vector2(2.75f, 0.5f), new Vector2(3.5f, 0.5f), wallColor);

        // 반전 연결 문
        GameObject doorObject = CreateBox(root, "Linked Door", new Vector2(0f, 0.5f), new Vector2(2f, 0.5f), linkColor, 1);
        doorObject.AddComponent<BoxCollider2D>();
        LinkedDoor door = doorObject.AddComponent<LinkedDoor>();
        door.startOn = doorStartsOpen;
        parts.door = door;

        // 스위치 (튜토리얼에서는 내 세계에만 있다)
        if (hasSwitch)
        {
            GameObject switchObject = CreateBox(root, "Link Switch", new Vector2(-3f, -2f), new Vector2(0.7f, 0.7f), linkColor, 1);
            BoxCollider2D switchCollider = switchObject.AddComponent<BoxCollider2D>();
            switchCollider.isTrigger = true;
            LinkSwitch linkSwitch = switchObject.AddComponent<LinkSwitch>();
            linkSwitch.target = door;
        }

        // 출구
        GameObject exitObject = CreateBox(root, "Exit", new Vector2(0f, 4f), new Vector2(2f, 1.5f), new Color(0.3f, 0.9f, 0.45f, 0.8f), 0);
        BoxCollider2D exitCollider = exitObject.AddComponent<BoxCollider2D>();
        exitCollider.isTrigger = true;
        ExitZone exitZone = exitObject.AddComponent<ExitZone>();
        exitZone.worldIndex = worldIndex;

        // 플레이어
        GameObject playerObject = CreateBox(root, "Player " + worldIndex, new Vector2(0f, -3.5f), new Vector2(0.8f, 0.8f), playerColor, 5);
        Rigidbody2D playerRigidbody = playerObject.AddComponent<Rigidbody2D>();
        playerRigidbody.gravityScale = 0f;
        playerRigidbody.freezeRotation = true;
        playerRigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        playerRigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
        playerObject.AddComponent<BoxCollider2D>();
        PlayerController player = playerObject.AddComponent<PlayerController>();
        player.worldIndex = worldIndex;
        parts.player = player;

        // 조작 중이 아닐 때 이 세계를 어둡게 덮는 판
        GameObject dimObject = CreateBox(root, "Dim Overlay", Vector2.zero, new Vector2(14f, 14f), new Color(0f, 0f, 0f, 0.55f), 100);
        parts.dimOverlay = dimObject;

        return parts;
    }

    private static void CreateWall(Transform parent, string name, Vector2 localPosition, Vector2 size, Color color)
    {
        GameObject wall = CreateBox(parent, name, localPosition, size, color, 0);
        wall.AddComponent<BoxCollider2D>();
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

    // R 키 재시작(SceneManager.LoadScene)이 동작하려면 씬이 빌드 목록에 있어야 한다
    private static void AddSceneToBuildSettings(string path)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(scene => scene.path == path))
        {
            return;
        }

        scenes.Insert(0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
