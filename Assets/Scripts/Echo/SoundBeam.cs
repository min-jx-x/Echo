using System.Collections.Generic;
using UnityEngine;

// 반사판이 꺾은 소리의 "길"을 보여 주는 빛줄기 (연출 + 판정)
// 손뼉 소리가 반사판에 닿으면, 반사판 가운데에서 꺾인 방향으로 곧게 뻗는 줄기를 계산한다
//  - 방향은 45도 단위로 맞춘다 (반사판이 45도씩 돌아가므로, 각도를 맞추면 줄기가 정확히 다음 반사판 가운데를 지난다)
//  - 다음 반사판에 닿으면 또 꺾이고, 센서(ISoundReceiver)에 닿으면 "반사판을 몇 번 거쳤는지"를 알려 준다
//  - 음파(밝은 머리 + 물결 모양 파면)가 경로를 따라 날아가며 반사판에서 꺾이는 모습이 보인다
public class SoundBeam : MonoBehaviour
{
    public float lifetime = 1.6f;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private LineRenderer line;
    private MaterialPropertyBlock block;
    private Color color;
    private float age;

    // start 반사판에서 incoming 방향으로 들어온 소리를 꺾어 줄기를 만든다
    // notify = false 이면 미리보기 (센서에 알리지 않고 길만 보여 준다)
    // frequency: 꺾인 소리도 원래 높낮이를 그대로 가진다 (저음 줄기는 보라 칸막이를 지나고, 고음 줄기는 유리를 깬다)
    //  → 고음은 손뼉으로는 짧게 퍼지지만, 반사판 줄기로 보내면 멀리까지 간다 (스테이지 4 의 핵심)
    // 돌려주는 값: 줄기가 마지막으로 닿은 물체 (미리보기가 센서에 닿았는지 확인할 때 쓴다)
    // visual = false 이면 아무것도 그리지 않고 길만 계산한다 (반사판 여러 개가 이어졌는지 확인용)
    public static int LastReflections; // 마지막 Fire 에서 줄기가 거친 반사판 수
    private static readonly Dictionary<Collider2D, float> wallHintTime = new Dictionary<Collider2D, float>();

    public static Collider2D Fire(SoundReflector start, Vector2 incoming, Material material, Color color, bool notify = true,
        SoundFrequency frequency = SoundFrequency.Mid, bool visual = true)
    {
        if (!visual) notify = false;
        pendingReceiver = null;
        List<Vector3> points = new List<Vector3>();
        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = false;
        RaycastHit2D[] hits = new RaycastHit2D[8];

        SoundReflector current = start;
        Vector2 direction = incoming;
        int reflections = 0;
        Collider2D last = null;

        for (int step = 0; step < 6 && current != null; step++)
        {
            // 반사판 가운데에서 꺾는다. 판의 법선 = 판의 위쪽(로컬 Y) 방향
            Vector2 origin = current.transform.position;
            Vector2 normal = current.transform.up;
            direction = Snap45(Vector2.Reflect(direction, normal));
            reflections++;
            points.Add(new Vector3(origin.x, origin.y, -0.6f));

            // 곧게 뻗어 처음 닿는 단단한 물체 찾기 (지금 반사판 자신은 건너뛴다)
            int count = Physics2D.Raycast(origin, direction, filter, hits, 30f);
            RaycastHit2D nearest = new RaycastHit2D();
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.GetComponent<SoundReflector>() == current || hits[i].collider.GetComponent<PlayerController>() != null)
                {
                    continue;
                }
                if (frequency == SoundFrequency.Low && hits[i].collider.GetComponent<SoundPermeable>() != null)
                {
                    continue; // 저음 줄기는 얇은 칸막이를 통과한다
                }
                if (!found || hits[i].distance < nearest.distance)
                {
                    nearest = hits[i];
                    found = true;
                }
            }
            if (!found)
            {
                break;
            }

            SoundReflector next = nearest.collider.GetComponent<SoundReflector>();
            if (next != null)
            {
                current = next; // 다음 반사판에서 또 꺾인다
                continue;
            }

            points.Add(new Vector3(nearest.point.x, nearest.point.y, -0.6f));
            last = nearest.collider;

            // 미리보기 줄기가 센서에 닿고, 거친 반사판 수도 충분하면 초록색: "이 방향이 맞다"
            SoundSensor hitSensor = last.GetComponent<SoundSensor>();
            if (!notify && hitSensor != null && reflections >= hitSensor.requiredReflections)
            {
                color = new Color(0.45f, 1f, 0.55f);
            }

            // 꺾인 손뼉·손가락 튕기기가 보라 칸막이에 막혔다: 아무 반응이 없으면 버그 같으므로 칸막이 위에 알려 준다
            if (notify && frequency != SoundFrequency.Low && last.GetComponent<SoundPermeable>() != null)
            {
                float hintAt;
                if (!wallHintTime.TryGetValue(last, out hintAt) || Time.time >= hintAt)
                {
                    wallHintTime[last] = Time.time + 2.5f;
                    WorldTag.Show(last.transform, "칸막이", "소리가 막혔다. 틈 사이로 무언가는 지나갈 것 같다", new Color(0.8f, 0.5f, 1f), 2.6f, 1.0f);
                }
            }

            // 센서 등 소리를 듣는 물체: 반사판을 몇 번 거쳤는지 알려 준다
            ISoundReceiver receiver = nearest.collider.GetComponent<ISoundReceiver>();
            if (receiver != null && notify)
            {
                SoundHit hit = new SoundHit();
                hit.strong = true;
                hit.viaReflector = true;
                hit.reflections = reflections;
                hit.frequency = frequency;
                hit.point = nearest.point;
                pendingReceiver = receiver; // 음파가 실제로 도착하는 순간에 알린다 (아래 Init 에서 줄기에 넘김)
                pendingHit = hit;
            }

            // 줄기가 닿은 벽도 드러난다
            EchoRevealable revealable = visual ? nearest.collider.GetComponent<EchoRevealable>() : null;
            if (revealable != null)
            {
                revealable.Reveal(nearest.point, color, 0.6f, 1.5f);
            }
            current = null;
        }

        LastReflections = reflections;
        if (!visual)
        {
            pendingReceiver = null;
            return last;
        }
        if (points.Count < 2)
        {
            if (pendingReceiver != null) pendingReceiver.OnSoundHit(pendingHit);
            pendingReceiver = null;
            return last;
        }

        GameObject beamObject = new GameObject("Sound Beam");
        SoundBeam beam = beamObject.AddComponent<SoundBeam>();
        beam.receiver = pendingReceiver;
        beam.receiverHit = pendingHit;
        pendingReceiver = null;
        beam.Init(points, material, color);
        return last;
    }

    // 45도 단위로 맞추기 (0, 45, 90, ... 315도)
    private static Vector2 Snap45(Vector2 direction)
    {
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        angle = Mathf.Round(angle / 45f) * 45f * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    // ---------- 연출: 음파가 경로를 따라 실제로 날아간다 ----------
    //  - 머리(밝은 짧은 줄) + 머리 앞뒤로 진행 방향에 수직인 파면 3개(소리의 물결)가 경로를 따라 이동하고, 반사판에서 꺾인다
    //  - 지나간 길은 희미한 가는 선으로 잠깐 남는다
    //  - 센서 알림은 음파가 끝에 도착하는 순간에 보낸다 (빛과 소리가 어긋나지 않게)
    public float speed = 9f;          // 음파가 날아가는 속도 (초당)
    public float headLength = 0.9f;   // 밝은 머리 길이
    public float trailFade = 0.9f;    // 도착 뒤 사라지는 시간
    private static ISoundReceiver pendingReceiver;
    private static SoundHit pendingHit;
    private ISoundReceiver receiver;
    private SoundHit receiverHit;
    private Vector3[] path;
    private float[] distances;        // 경로 각 점까지의 누적 거리
    private float totalLength;
    private LineRenderer trail;       // 지나간 길 (희미하게)
    private LineRenderer[] crests;    // 파면 3개
    private MaterialPropertyBlock trailBlock;
    private MaterialPropertyBlock crestBlock;

    private void Init(List<Vector3> points, Material material, Color beamColor)
    {
        color = beamColor;
        path = points.ToArray();
        distances = new float[path.Length];
        for (int i = 1; i < path.Length; i++)
        {
            distances[i] = distances[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        }
        totalLength = distances[path.Length - 1];
        lifetime = totalLength / speed + trailFade;

        block = new MaterialPropertyBlock();
        trailBlock = new MaterialPropertyBlock();
        crestBlock = new MaterialPropertyBlock();
        line = CreateLine("Head", material, 0.05f);
        trail = CreateLine("Trail", material, 0.015f);
        crests = new LineRenderer[3];
        for (int i = 0; i < crests.Length; i++)
        {
            crests[i] = CreateLine("Crest", material, 0.025f);
            crests[i].positionCount = 2;
        }
        UpdateWave();
    }

    private LineRenderer CreateLine(string name, Material material, float width)
    {
        GameObject lineObject = new GameObject(name);
        lineObject.transform.SetParent(transform, false);
        LineRenderer renderer = lineObject.AddComponent<LineRenderer>();
        renderer.sharedMaterial = material;
        renderer.useWorldSpace = true;
        renderer.widthMultiplier = width;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.positionCount = 0;
        return renderer;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (receiver != null && age * speed >= totalLength)
        {
            receiver.OnSoundHit(receiverHit); // 음파가 센서에 도착
            receiver = null;
        }
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }
        UpdateWave();
    }

    private void UpdateWave()
    {
        float head = Mathf.Min(age * speed, totalLength);
        float arrived = Mathf.Clamp01((age - totalLength / speed) / trailFade); // 도착 뒤 0 → 1
        float fade = 1f - arrived;

        // 지나간 길: 처음부터 머리까지 희미하게
        SetSubPath(trail, 0f, head);
        SetAlpha(trail, trailBlock, 0.3f * fade);

        // 밝은 머리
        SetSubPath(line, Mathf.Max(0f, head - headLength), head);
        SetAlpha(line, block, fade * fade);

        // 파면: 머리 위치와 그 뒤 0.3, 0.6 지점에 진행 방향과 수직인 짧은 줄 (뒤로 갈수록 희미하고 짧게)
        for (int i = 0; i < crests.Length; i++)
        {
            float d = head - i * 0.3f;
            if (d <= 0f)
            {
                crests[i].enabled = false;
                continue;
            }
            Vector3 direction;
            Vector3 point = PointAt(d, out direction);
            Vector3 side = new Vector3(-direction.y, direction.x, 0f);
            float half = 0.22f - i * 0.05f;
            crests[i].enabled = true;
            crests[i].SetPosition(0, point - side * half);
            crests[i].SetPosition(1, point + side * half);
            SetAlpha(crests[i], crestBlock, (1f - i * 0.3f) * fade);
        }
    }

    // 경로 위 거리 d 의 점과 그 구간의 방향
    private Vector3 PointAt(float d, out Vector3 direction)
    {
        for (int i = 1; i < path.Length; i++)
        {
            if (d <= distances[i] || i == path.Length - 1)
            {
                float segment = Mathf.Max(0.0001f, distances[i] - distances[i - 1]);
                direction = (path[i] - path[i - 1]) / segment;
                return Vector3.Lerp(path[i - 1], path[i], Mathf.Clamp01((d - distances[i - 1]) / segment));
            }
        }
        direction = Vector3.right;
        return path[0];
    }

    // 경로의 from ~ to 구간만 선으로 그린다 (반사판에서 꺾인 모서리 포함)
    private static readonly List<Vector3> subPoints = new List<Vector3>(16); // 매 프레임 새 배열을 만들지 않게 재사용

    private void SetSubPath(LineRenderer target, float from, float to)
    {
        subPoints.Clear();
        Vector3 unused;
        subPoints.Add(PointAt(from, out unused));
        for (int i = 1; i < path.Length - 1; i++)
        {
            if (distances[i] > from && distances[i] < to) subPoints.Add(path[i]);
        }
        subPoints.Add(PointAt(to, out unused));
        target.positionCount = subPoints.Count;
        for (int i = 0; i < subPoints.Count; i++) target.SetPosition(i, subPoints[i]);
    }

    private void SetAlpha(LineRenderer target, MaterialPropertyBlock propertyBlock, float alpha)
    {
        Color c = color;
        c.a = Mathf.Clamp01(alpha);
        target.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(BaseColorId, c);
        target.SetPropertyBlock(propertyBlock);
    }
}
