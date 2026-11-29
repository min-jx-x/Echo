using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 소리에 닿으면 "윤곽선"이 드러나는 물체
// 보이는 부분을 여러 조각(자식 렌더러)으로 가지고 있고,
// 소리가 닿은 지점 근처 조각의 테두리(모서리 선)만 희미하게 빛났다가 서서히 사라진다
//
// 표현 방법
//  - 기본 상자 조각(벽, 문, 장치): LineRenderer 하나로 상자의 모서리 12개를 그린다 (+ 벽은 가로 격자선)
//  - AI 로 만든 3D 모델(책상, 의자, 서버랙): 모델에서 "각진 모서리"만 골라 선(Lines) 메시를 만든다
//    (두 면이 featureAngle 보다 크게 꺾이는 모서리 + 열린 가장자리. 평평한 면 안쪽의 대각선은 빠진다)
// 선의 재질은 조명 영향을 받지 않는(Unlit) 반투명 더하기 재질이라 완전한 어둠에서도 보인다
public class EchoRevealable : MonoBehaviour
{
    public Material glowMaterial;     // 선 재질 (빌더가 지정)
    public float intensity = 0.8f;    // 선 밝기 (낮을수록 희미하다)
    public float lineWidth = 0.02f;   // 선 굵기
    public bool gridLines = true;     // 키 큰 상자 조각(벽, 문)에 가로 격자선을 더 그린다
    public float gridIntensity = 0.45f;
    public float featureAngle = 35f;  // 3D 모델에서 이 각도보다 크게 꺾이는 모서리만 선으로 그린다

    // 파도처럼 보이게: 소리가 닿는 순간 밝게 번쩍했다가 pulseTime 만에 빠르게 어두워지고,
    // 그 뒤에는 afterglow 비율의 희미한 잔상만 남았다가 서서히 사라진다
    // → 밝은 띠가 파동의 앞부분을 따라 퍼져 나가고, 지나간 자리는 희미하게 기억된다
    public float pulseTime = 0.3f;
    public float afterglow = 0.2f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly Dictionary<Mesh, Mesh> edgeMeshCache = new Dictionary<Mesh, Mesh>(); // 같은 모델은 한 번만 계산

    private Renderer[] parts;         // 조각들 (실제 물체)
    private bool[] isModel;           // 조각이 3D 모델인지 (기본 상자가 아닌지)
    private Renderer[] outlines;      // 조각마다 하나씩 만든 윤곽선 (상자: LineRenderer, 모델: 선 메시의 MeshRenderer)
    private LineRenderer[] grids;     // 벽 조각의 가로 격자선 (없으면 null)
    private float[] levels;           // 조각별 밝기 (1 = 막 소리가 닿음, 0 = 사라짐)
    private bool[] shapeReady;        // 윤곽선 위치를 이미 계산했는지 (움직이지 않는 벽·바닥은 한 번만 계산 → 렉 줄이기)
    private static readonly Vector3[] boxBuffer = new Vector3[16];  // 매번 새 배열을 만들지 않게 재사용 (GC 렉 방지)
    private static readonly Vector3[] ringBuffer = new Vector3[10];
    private float[] durations;
    private float[] ages;             // 조각별로 마지막으로 소리가 닿은 뒤 지난 시간
    private float[] peaks;            // 조각별 최대 밝기 (튕겨 돌아온 소리는 약하게 닿는다)
    private Color[] colors;
    private MaterialPropertyBlock block;

    // 씬의 모든 윤곽 물체 목록 (Flash 가 매번 씬 전체를 찾지 않게: 렉 줄이기)
    public static readonly List<EchoRevealable> All = new List<EchoRevealable>();

    // 조각이 많은 큰 물체(바닥, 천장: 18x22 = 396 조각)는 움직이지 않으므로
    // 조각 영역을 처음 한 번만 저장하고, 1칸 격자로 나눠 소리 지점 근처 조각만 검사한다
    // (전에는 소리 한 걸음마다 바닥·천장 조각 800개의 Bounds 를 매번 계산 → 마지막 단계 렉의 주원인)
    private const int GridThreshold = 32;
    private bool useGrid;
    private float[] minX, maxX, minY, maxY;
    private float gridX0, gridY0;
    private int gridW, gridH;
    private int[][] cells;
    private int[] stamp;
    private int stampId;
    private int activeCount; // 지금 빛나고 있는 조각 수 (0 이면 Update 를 쉰다)

    private void OnDestroy()
    {
        All.Remove(this);
    }

    private void BuildGrid()
    {
        int n = parts.Length;
        minX = new float[n]; maxX = new float[n]; minY = new float[n]; maxY = new float[n];
        stamp = new int[n];
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            Bounds b = parts[i].bounds;
            minX[i] = b.min.x; maxX[i] = b.max.x; minY[i] = b.min.y; maxY[i] = b.max.y;
            x0 = Mathf.Min(x0, minX[i]); y0 = Mathf.Min(y0, minY[i]);
            x1 = Mathf.Max(x1, maxX[i]); y1 = Mathf.Max(y1, maxY[i]);
        }
        gridX0 = x0; gridY0 = y0;
        gridW = Mathf.Max(1, Mathf.CeilToInt(x1 - x0) + 1);
        gridH = Mathf.Max(1, Mathf.CeilToInt(y1 - y0) + 1);
        List<int>[] temp = new List<int>[gridW * gridH];
        for (int i = 0; i < n; i++)
        {
            int cx0 = Mathf.Clamp(Mathf.FloorToInt(minX[i] - gridX0), 0, gridW - 1);
            int cx1 = Mathf.Clamp(Mathf.FloorToInt(maxX[i] - gridX0), 0, gridW - 1);
            int cy0 = Mathf.Clamp(Mathf.FloorToInt(minY[i] - gridY0), 0, gridH - 1);
            int cy1 = Mathf.Clamp(Mathf.FloorToInt(maxY[i] - gridY0), 0, gridH - 1);
            for (int cx = cx0; cx <= cx1; cx++)
            {
                for (int cy = cy0; cy <= cy1; cy++)
                {
                    int c = cy * gridW + cx;
                    if (temp[c] == null) temp[c] = new List<int>(4);
                    temp[c].Add(i);
                }
            }
        }
        cells = new int[temp.Length][];
        for (int c = 0; c < temp.Length; c++)
        {
            cells[c] = temp[c] != null ? temp[c].ToArray() : System.Array.Empty<int>();
        }
        useGrid = true;
    }

    private void Awake()
    {
        All.Add(this);
        block = new MaterialPropertyBlock();
        parts = GetComponentsInChildren<MeshRenderer>(true);
        isModel = new bool[parts.Length];
        outlines = new Renderer[parts.Length];
        grids = new LineRenderer[parts.Length];
        levels = new float[parts.Length];
        shapeReady = new bool[parts.Length];
        durations = new float[parts.Length];
        ages = new float[parts.Length];
        peaks = new float[parts.Length];
        colors = new Color[parts.Length];

        for (int i = 0; i < parts.Length; i++)
        {
            MeshFilter filter = parts[i].GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            isModel[i] = mesh != null && mesh.vertexCount > 24; // 기본 상자는 꼭짓점 24개

            if (isModel[i])
            {
                outlines[i] = CreateEdgeMesh(parts[i].transform, mesh);
                continue;
            }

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

    private void Start()
    {
        if (parts.Length >= GridThreshold) BuildGrid();
        if (activeCount == 0) enabled = false; // 아무것도 빛나지 않으면 Update 를 쉰다
    }

    // 멀리서 내려다볼 때(엔딩 조망) 선이 끊겨 보이지 않게 굵게 한다 (모델의 선 메시는 1픽셀이라 그대로)
    public void SetWidthScale(float scale)
    {
        if (outlines == null) return;
        for (int i = 0; i < outlines.Length; i++)
        {
            LineRenderer line = outlines[i] as LineRenderer;
            if (line != null) line.widthMultiplier = lineWidth * scale;
            if (grids != null && grids[i] != null) grids[i].widthMultiplier = lineWidth * 0.7f * scale;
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
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.positionCount = 16;
        line.enabled = false; // 평소에는 꺼 둔다
        return line;
    }

    // 3D 모델용: 각진 모서리만 모은 선 메시를 모델과 같은 위치에 겹쳐 둔다
    private Renderer CreateEdgeMesh(Transform part, Mesh source)
    {
        Mesh edges;
        if (!edgeMeshCache.TryGetValue(source, out edges) || edges == null)
        {
            edges = BuildFeatureEdges(source, featureAngle);
            edgeMeshCache[source] = edges;
        }

        GameObject edgeObject = new GameObject("Echo Edges");
        edgeObject.transform.SetParent(part, false);
        edgeObject.AddComponent<MeshFilter>().sharedMesh = edges;
        MeshRenderer edgeRenderer = edgeObject.AddComponent<MeshRenderer>();
        edgeRenderer.sharedMaterial = glowMaterial;
        edgeRenderer.shadowCastingMode = ShadowCastingMode.Off;
        edgeRenderer.receiveShadows = false;
        edgeRenderer.enabled = false;
        return edgeRenderer;
    }

    // 각진 모서리 찾기
    // 1) 같은 위치의 꼭짓점을 하나로 합친다 (Unity 는 모서리에서 꼭짓점을 쪼개 두므로, 이웃 면을 찾으려면 필요)
    // 2) 모서리(꼭짓점 두 개)마다 그 모서리를 공유하는 면들의 방향(법선)을 비교한다
    // 3) 두 면이 angle 보다 크게 꺾이거나, 면이 하나뿐인 가장자리면 선으로 남긴다
    private static Mesh BuildFeatureEdges(Mesh source, float angle)
    {
        Vector3[] vertices = source.vertices;
        int[] triangles = source.triangles;

        Dictionary<Vector3Int, int> weldIndex = new Dictionary<Vector3Int, int>();
        List<Vector3> welded = new List<Vector3>();
        int[] remap = new int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3Int key = Vector3Int.RoundToInt(vertices[i] * 10000f);
            int id;
            if (!weldIndex.TryGetValue(key, out id))
            {
                id = welded.Count;
                weldIndex[key] = id;
                welded.Add(vertices[i]);
            }
            remap[i] = id;
        }

        Dictionary<long, Vector3> firstNormal = new Dictionary<long, Vector3>();
        Dictionary<long, bool> isFeature = new Dictionary<long, bool>();
        float cosLimit = Mathf.Cos(angle * Mathf.Deg2Rad);
        int[] ends = new int[6];

        for (int t = 0; t < triangles.Length; t += 3)
        {
            int a = remap[triangles[t]], b = remap[triangles[t + 1]], c = remap[triangles[t + 2]];
            Vector3 normal = Vector3.Cross(welded[b] - welded[a], welded[c] - welded[a]).normalized;
            ends[0] = a; ends[1] = b; ends[2] = b; ends[3] = c; ends[4] = c; ends[5] = a;
            for (int e = 0; e < 6; e += 2)
            {
                int p = Mathf.Min(ends[e], ends[e + 1]);
                int q = Mathf.Max(ends[e], ends[e + 1]);
                long key = ((long)p << 32) | (uint)q;
                Vector3 other;
                if (firstNormal.TryGetValue(key, out other))
                {
                    isFeature[key] = Vector3.Dot(other, normal) < cosLimit; // 두 번째 면: 꺾인 각도로 판정
                }
                else
                {
                    firstNormal[key] = normal;
                    isFeature[key] = true; // 아직 면이 하나뿐 = 가장자리 (두 번째 면이 나오면 다시 판정)
                }
            }
        }

        List<int> lineIndices = new List<int>();
        foreach (KeyValuePair<long, bool> edge in isFeature)
        {
            if (edge.Value)
            {
                lineIndices.Add((int)(edge.Key >> 32));
                lineIndices.Add((int)(edge.Key & 0xffffffff));
            }
        }

        Mesh lines = new Mesh();
        lines.name = source.name + " (echo edges)";
        lines.indexFormat = welded.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        lines.SetVertices(welded);
        lines.SetIndices(lineIndices, MeshTopology.Lines, 0);
        lines.RecalculateBounds();
        return lines;
    }

    // point 에서 radius 안에 있는 조각의 윤곽선을 color 로 켜고, duration 동안 서서히 사라지게 한다
    // strength: 닿는 세기 (1 = 처음 퍼져 나가는 소리, 튕겨 돌아온 소리는 더 약하게)
    //  지금 이미 그보다 밝게 빛나고 있는 조각은 건드리지 않는다 → 약한 반사음이 밝은 파도를 덮어쓰지 않는다
    public void Reveal(Vector2 point, Color color, float radius, float duration, float strength = 1f)
    {
        if (useGrid)
        {
            stampId++;
            int cx0 = Mathf.Clamp(Mathf.FloorToInt(point.x - radius - gridX0), 0, gridW - 1);
            int cx1 = Mathf.Clamp(Mathf.FloorToInt(point.x + radius - gridX0), 0, gridW - 1);
            int cy0 = Mathf.Clamp(Mathf.FloorToInt(point.y - radius - gridY0), 0, gridH - 1);
            int cy1 = Mathf.Clamp(Mathf.FloorToInt(point.y + radius - gridY0), 0, gridH - 1);
            if (point.x + radius < gridX0 || point.y + radius < gridY0) return;
            for (int cx = cx0; cx <= cx1; cx++)
            {
                for (int cy = cy0; cy <= cy1; cy++)
                {
                    int[] cell = cells[cy * gridW + cx];
                    for (int k = 0; k < cell.Length; k++)
                    {
                        int i = cell[k];
                        if (stamp[i] == stampId) continue;
                        stamp[i] = stampId;
                        float dx = Mathf.Max(minX[i] - point.x, 0f, point.x - maxX[i]);
                        float dy = Mathf.Max(minY[i] - point.y, 0f, point.y - maxY[i]);
                        if (dx * dx + dy * dy > radius * radius) continue;
                        RevealPart(i, color, duration, strength);
                    }
                }
            }
            return;
        }

        for (int i = 0; i < parts.Length; i++)
        {
            // 조각의 영역(Bounds)과 소리 지점 사이의 바닥 평면 거리
            Bounds bounds = parts[i].bounds;
            float dx = Mathf.Max(bounds.min.x - point.x, 0f, point.x - bounds.max.x);
            float dy = Mathf.Max(bounds.min.y - point.y, 0f, point.y - bounds.max.y);
            if (dx * dx + dy * dy > radius * radius)
            {
                continue;
            }
            RevealPart(i, color, duration, strength);
        }
    }

    private void RevealPart(int i, Color color, float duration, float strength)
    {
        // 숨겨진 조각(예: 꺼진 다리, 깨진 유리)은 드러내지 않는다
        if (!parts[i].enabled)
        {
            return;
        }
        if (levels[i] > 0f && Brightness(i) >= strength)
        {
            return;
        }

        if (!isModel[i])
        {
            // 높이가 변하거나 도는 물체(문, 반사판)는 움직였을 때만 다시 잡는다. 가만히 있는 벽·바닥은 처음 한 번만
            if (!shapeReady[i] || (!useGrid && parts[i].transform.hasChanged))
            {
                SetBoxEdges((LineRenderer)outlines[i], parts[i].transform);
                if (grids[i] != null) SetGridRings(grids[i], parts[i].transform);
                parts[i].transform.hasChanged = false;
                shapeReady[i] = true;
            }
        }
        if (levels[i] <= 0f) activeCount++;
        levels[i] = 1f;
        ages[i] = 0f;
        peaks[i] = strength;
        durations[i] = Mathf.Max(0.1f, duration);
        colors[i] = color;
        outlines[i].enabled = true;
        if (grids[i] != null)
        {
            grids[i].enabled = true;
        }
        ApplyLine(i);
        if (!enabled) enabled = true;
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
            ages[i] += Time.deltaTime;
            if (levels[i] <= 0f)
            {
                outlines[i].enabled = false;
                if (grids[i] != null) grids[i].enabled = false;
                activeCount--;
            }
            else
            {
                ApplyLine(i);
            }
        }
        if (activeCount <= 0)
        {
            activeCount = 0;
            enabled = false; // 다 꺼졌으면 다음 소리가 닿을 때까지 쉰다
        }
    }

    // 밝기 = 번쩍임(닿은 직후 빠르게 줄어듦) + 희미한 잔상(전체 시간 동안 서서히 줄어듦)
    private float Brightness(int i)
    {
        float pulse = Mathf.Exp(-ages[i] / pulseTime);
        return peaks[i] * (afterglow * levels[i] * levels[i] + (1f - afterglow) * pulse);
    }

    private void ApplyLine(int i)
    {
        float fade = Brightness(i);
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
        float[] heights = { 0.5f - 1f / 3f, 0.5f - 2f / 3f }; // 로컬 z: +0.5 = 바닥, -0.5 = 위
        for (int ring = 0; ring < 2; ring++)
        {
            float h = heights[ring];
            ringBuffer[ring * 5 + 0] = part.TransformPoint(new Vector3(-0.5f, -0.5f, h));
            ringBuffer[ring * 5 + 1] = part.TransformPoint(new Vector3(0.5f, -0.5f, h));
            ringBuffer[ring * 5 + 2] = part.TransformPoint(new Vector3(0.5f, 0.5f, h));
            ringBuffer[ring * 5 + 3] = part.TransformPoint(new Vector3(-0.5f, 0.5f, h));
            ringBuffer[ring * 5 + 4] = ringBuffer[ring * 5 + 0];
        }
        line.SetPositions(ringBuffer);
    }

    // 상자의 모서리 12개를 한 붓 그리기로 잇는다 (점 16개)
    // 조각(기본 상자)의 꼭짓점 8개를 실제 위치로 바꿔서 쓰므로, 돌아간 물체도 정확한 모양이 나온다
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

        boxBuffer[0] = b0; boxBuffer[1] = b1; boxBuffer[2] = b2; boxBuffer[3] = b3; boxBuffer[4] = b0;
        boxBuffer[5] = t0; boxBuffer[6] = t1; boxBuffer[7] = t2; boxBuffer[8] = t3; boxBuffer[9] = t0;
        boxBuffer[10] = t1; boxBuffer[11] = b1; boxBuffer[12] = b2; boxBuffer[13] = t2; boxBuffer[14] = t3; boxBuffer[15] = b3;
        line.SetPositions(boxBuffer);
    }
}
