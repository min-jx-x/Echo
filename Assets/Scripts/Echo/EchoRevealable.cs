using UnityEngine;

// 소리에 닿으면 "윤곽선"이 드러나는 물체
// 보이는 부분을 여러 조각(자식 렌더러)으로 가지고 있고,
// 소리가 닿은 지점 근처 조각의 테두리(모서리 선)만 희미하게 빛났다가 서서히 사라진다
//  → 어둠 속에서 벽과 바닥의 형태가 선으로 스치듯 떠올랐다 사라진다
//
// 표현 방법: 조각마다 LineRenderer 하나로 상자의 모서리 12개를 그린다
// 선의 재질은 조명 영향을 받지 않는(Unlit) 반투명 더하기 재질이라 완전한 어둠에서도 보인다
public class EchoRevealable : MonoBehaviour
{
    public Material glowMaterial;     // 선 재질 (빌더가 지정)
    public float intensity = 0.8f;    // 선 밝기 (낮을수록 희미하다)
    public float lineWidth = 0.02f;   // 선 굵기
    public bool gridLines = true;     // 키 큰 조각(벽, 문)에 가로 격자선을 더 그린다 (와이어프레임 느낌)
    public float gridIntensity = 0.45f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private Renderer[] parts;         // 조각들 (실제 상자)
    private LineRenderer[] outlines;  // 조각마다 하나씩 만든 윤곽선
    private LineRenderer[] grids;     // 벽 조각의 가로 격자선 (없으면 null)
    private float[] levels;           // 조각별 밝기 (1 = 막 소리가 닿음, 0 = 사라짐)
    private float[] durations;        // 조각별 사라지는 데 걸리는 시간
    private Color[] colors;           // 조각별 색
    private MaterialPropertyBlock block;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        parts = GetComponentsInChildren<MeshRenderer>(true);
        outlines = new LineRenderer[parts.Length];
        grids = new LineRenderer[parts.Length];
        levels = new float[parts.Length];
        durations = new float[parts.Length];
        colors = new Color[parts.Length];

        for (int i = 0; i < parts.Length; i++)
        {
            outlines[i] = CreateOutline(parts[i].transform);

            // 높이가 0.8 넘는 조각(벽, 문)만 격자선을 단다 (바닥, 구덩이, 발판은 제외)
            if (gridLines && parts[i].bounds.size.z > 0.8f)
            {
                grids[i] = CreateOutline(parts[i].transform);
                grids[i].positionCount = 10;
                grids[i].widthMultiplier = lineWidth * 0.7f;
            }
        }
    }

    private LineRenderer CreateOutline(Transform part)
    {
        GameObject lineObject = new GameObject("Echo Outline");
        lineObject.transform.SetParent(part, false);

        LineRenderer line = lineObject.AddComponent<LineRenderer>();
        line.sharedMaterial = glowMaterial;
        line.useWorldSpace = true;
        line.widthMultiplier = lineWidth;
        line.numCornerVertices = 0;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.positionCount = 16;
        line.enabled = false; // 평소에는 꺼 둔다
        return line;
    }

    // point 에서 radius 안에 있는 조각의 윤곽선을 color 로 켜고, duration 동안 서서히 사라지게 한다
    public void Reveal(Vector2 point, Color color, float radius, float duration)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            // 숨겨진 조각(예: 꺼진 다리)은 드러내지 않는다
            if (!parts[i].enabled)
            {
                continue;
            }

            // 조각의 영역(Bounds)과 소리 지점 사이의 바닥 평면 거리
            Bounds bounds = parts[i].bounds;
            float dx = Mathf.Max(bounds.min.x - point.x, 0f, point.x - bounds.max.x);
            float dy = Mathf.Max(bounds.min.y - point.y, 0f, point.y - bounds.max.y);
            if (dx * dx + dy * dy > radius * radius)
            {
                continue;
            }

            SetBoxEdges(outlines[i], parts[i].transform); // 문처럼 높이가 변하거나 반사판처럼 도는 물체도 있으니 켤 때마다 다시 잡는다
            levels[i] = 1f;
            durations[i] = Mathf.Max(0.1f, duration);
            colors[i] = color;
            outlines[i].enabled = true;
            if (grids[i] != null)
            {
                SetGridRings(grids[i], parts[i].transform);
                grids[i].enabled = true;
            }
            ApplyLine(i);
        }
    }

    private void Update()
    {
        for (int i = 0; i < parts.Length; i++)
        {
            if (levels[i] <= 0f)
            {
                continue;
            }

            levels[i] = Mathf.Max(0f, levels[i] - Time.deltaTime / durations[i]);
            if (levels[i] <= 0f)
            {
                outlines[i].enabled = false;
                if (grids[i] != null) grids[i].enabled = false;
            }
            else
            {
                ApplyLine(i);
            }
        }
    }

    // 밝기를 제곱해서 쓴다: 처음엔 또렷하고 끝으로 갈수록 빨리 옅어지는 잔상 느낌
    private void ApplyLine(int i)
    {
        float fade = levels[i] * levels[i];
        Color color = colors[i] * intensity;
        color.a = fade;

        outlines[i].GetPropertyBlock(block);
        block.SetColor(BaseColorId, color);
        outlines[i].SetPropertyBlock(block);

        if (grids[i] != null)
        {
            Color gridColor = colors[i] * intensity * gridIntensity;
            gridColor.a = fade;
            grids[i].GetPropertyBlock(block);
            block.SetColor(BaseColorId, gridColor);
            grids[i].SetPropertyBlock(block);
        }
    }

    // 벽 둘레를 1/3, 2/3 높이에서 한 바퀴씩 도는 가로선 두 줄 (사이는 모서리를 따라 올라간다)
    private static void SetGridRings(LineRenderer line, Transform part)
    {
        Vector3[] points = new Vector3[10];
        float[] heights = { 0.5f - 1f / 3f, 0.5f - 2f / 3f }; // 로컬 z: +0.5 = 바닥, -0.5 = 위
        Vector2[] corners = { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f), new Vector2(-0.5f, -0.5f) };
        for (int ring = 0; ring < 2; ring++)
        {
            for (int k = 0; k < 5; k++)
            {
                points[ring * 5 + k] = part.TransformPoint(new Vector3(corners[k].x, corners[k].y, heights[ring]));
            }
        }
        line.SetPositions(points);
    }

    // 상자의 모서리 12개를 한 붓 그리기로 잇는다 (점 16개, 몇 개 모서리는 두 번 지나간다)
    // 조각(기본 상자)의 꼭짓점 8개를 실제 위치로 바꿔서 쓰므로, 돌아간 물체도 정확한 모양이 나온다
    // 아래 사각형(바닥 쪽, 로컬 z = +0.5) → 위로 → 위 사각형(로컬 z = -0.5) → 남은 세로 모서리 3개
    private static void SetBoxEdges(LineRenderer line, Transform part)
    {
        Vector3 b0 = part.TransformPoint(new Vector3(-0.5f, -0.5f, 0.5f));
        Vector3 b1 = part.TransformPoint(new Vector3(0.5f, -0.5f, 0.5f));
        Vector3 b2 = part.TransformPoint(new Vector3(0.5f, 0.5f, 0.5f));
        Vector3 b3 = part.TransformPoint(new Vector3(-0.5f, 0.5f, 0.5f));
        Vector3 t0 = part.TransformPoint(new Vector3(-0.5f, -0.5f, -0.5f));
        Vector3 t1 = part.TransformPoint(new Vector3(0.5f, -0.5f, -0.5f));
        Vector3 t2 = part.TransformPoint(new Vector3(0.5f, 0.5f, -0.5f));
        Vector3 t3 = part.TransformPoint(new Vector3(-0.5f, 0.5f, -0.5f));

        line.SetPositions(new[] { b0, b1, b2, b3, b0, t0, t1, t2, t3, t0, t1, b1, b2, t2, t3, b3 });
    }
}
