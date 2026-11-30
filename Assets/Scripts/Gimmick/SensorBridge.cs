using UnityEngine;

// 소리 다리: 처음에는 없다가, 연결된 센서가 소리를 들으면 구덩이 위에 놓이는 다리
// IFloorSupport 라서 Pit 이 "발밑에 다리가 있다"고 보고 떨어뜨리지 않는다 (굳은 소리 발판과 같은 방식)
public class SensorBridge : MonoBehaviour, IFloorSupport
{
    public EchoSystem echo;
    public Color color = new Color(0.4f, 0.9f, 1f);
    public int requiredSignals = 1; // 센서 몇 개가 신호를 보내야 놓이는지 (스테이지 4 는 3개)
    public Vector2 ghostSize = Vector2.zero; // > 0 이면 놓이기 전에 놓일 자리를 희미한 윤곽으로 보여 준다
    private LineRenderer ghost;
    private MaterialPropertyBlock ghostBlock;

    private int signals;

    private bool placed;
    private Renderer[] parts;

    public bool IsSupporting { get { return placed; } }
    public int Signals { get { return signals; } }
    public bool IsPlaced { get { return placed; } }

    private void Awake()
    {
        parts = GetComponentsInChildren<MeshRenderer>();
        foreach (Renderer part in parts)
        {
            part.enabled = false; // 놓이기 전에는 보이지도 않고 윤곽도 안 생긴다
        }
    }

    // 센서 하나가 신호를 보낸다. 다 모이면 다리가 놓인다
    private void Start()
    {
        if (ghostSize.x <= 0f || echo == null || echo.beamMaterial == null)
        {
            return;
        }
        GameObject ghostObject = new GameObject("Bridge Ghost");
        ghostObject.transform.SetParent(transform, false);
        ghost = ghostObject.AddComponent<LineRenderer>();
        ghost.sharedMaterial = echo.beamMaterial;
        ghost.useWorldSpace = true;
        ghost.loop = true;
        ghost.widthMultiplier = 0.025f;
        ghost.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Vector3 c = transform.position;
        float hx = ghostSize.x * 0.5f, hy = ghostSize.y * 0.5f;
        ghost.positionCount = 4;
        ghost.SetPositions(new[] { new Vector3(c.x - hx, c.y - hy, -0.03f), new Vector3(c.x + hx, c.y - hy, -0.03f),
                                   new Vector3(c.x + hx, c.y + hy, -0.03f), new Vector3(c.x - hx, c.y + hy, -0.03f) });
        ghostBlock = new MaterialPropertyBlock();
    }

    // 다리 양옆 난간: 모델의 난간처럼 실제로 막는다 (난간을 뚫고 골짜기로 걸어 나가지 않게). 양 끝(들어가고 나오는 쪽)은 열려 있다
    private void AddRails()
    {
        BoxCollider2D area = GetComponent<BoxCollider2D>();
        if (area == null) return;
        Bounds b = area.bounds;
        bool alongY = b.size.y >= b.size.x; // 긴 쪽 = 건너가는 방향
        const float thickness = 0.08f;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject rail = new GameObject("Bridge Rail");
            rail.transform.SetParent(transform.parent, false);
            // 난간은 다리 바깥 가장자리에 붙인다 → 다리 폭을 전부 걸을 수 있다 (좁아서 걸린다는 피드백)
            Vector2 center = alongY
                ? new Vector2(b.center.x + side * (b.extents.x + thickness * 0.5f), b.center.y)
                : new Vector2(b.center.x, b.center.y + side * (b.extents.y + thickness * 0.5f));
            rail.transform.position = new Vector3(center.x, center.y, transform.position.z);
            BoxCollider2D wall = rail.AddComponent<BoxCollider2D>();
            wall.size = alongY ? new Vector2(thickness, b.size.y) : new Vector2(b.size.x, thickness);
        }
    }

    public void Place()
    {
        if (placed)
        {
            return;
        }
        signals++;
        ObjectiveList.Complete("signal" + signals); // 힌트 목록: 신호 1개, 2개, 3개
        if (signals < requiredSignals)
        {
            return;
        }
        placed = true;
        if (ghost != null) ghost.enabled = false;
        AddRails();
        FirstPersonCamera.Shake(1.2f, 0.4f);
        ObjectiveList.Complete("bridge");
        foreach (Renderer part in parts)
        {
            part.enabled = true;
        }

        // 놓이는 순간: 다리 위치에서 소리가 퍼져서 다리와 주변이 보인다
        EchoRevealable revealable = GetComponent<EchoRevealable>();
        if (revealable != null)
        {
            revealable.Reveal(transform.position, color, 3f, 3f);
        }
        if (echo != null)
        {
            echo.Emit(transform.position, 36, 1f);
        }
    }

    private void Update()
    {
        if (ghost != null && ghost.enabled)
        {
            // 신호가 모일수록 윤곽이 진해진다 (0/3 → 3/3)
            Color g = color;
            g.a = (0.12f + 0.18f * signals / Mathf.Max(1, requiredSignals)) * (0.7f + 0.3f * Mathf.Sin(Time.time * 2f));
            ghostBlock.SetColor("_BaseColor", g);
            ghost.SetPropertyBlock(ghostBlock);
        }
        // 놓인 뒤에는 2초마다 희미하게 깜빡여서 어둠 속에서도 다리 위치를 알 수 있다
        if (placed && Mathf.Repeat(Time.time, 2f) < Time.deltaTime)
        {
            EchoRevealable revealable = GetComponent<EchoRevealable>();
            if (revealable != null)
            {
                revealable.Reveal(transform.position, color, 3f, 1.2f, 0.45f);
            }
        }
    }
}
