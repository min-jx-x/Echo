using System.Collections.Generic;
using UnityEngine;

// 반사판이 꺾은 소리의 "길"을 보여 주는 빛줄기 (연출 + 판정)
// 손뼉 소리가 반사판에 닿으면, 반사판 가운데에서 꺾인 방향으로 곧게 뻗는 줄기를 계산한다
//  - 방향은 45도 단위로 맞춘다 (반사판이 45도씩 돌아가므로, 각도를 맞추면 줄기가 정확히 다음 반사판 가운데를 지난다)
//  - 다음 반사판에 닿으면 또 꺾이고, 센서(ISoundReceiver)에 닿으면 "반사판을 몇 번 거쳤는지"를 알려 준다
//  - 줄기는 밝게 보였다가 서서히 사라져서, 플레이어가 소리가 어디로 갔는지 눈으로 확인할 수 있다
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
    public static Collider2D Fire(SoundReflector start, Vector2 incoming, Material material, Color color, bool notify = true,
        SoundFrequency frequency = SoundFrequency.Mid)
    {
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

            // 미리보기 줄기가 센서에 닿으면 초록색: "이 방향이 맞다"
            if (!notify && last.GetComponent<SoundSensor>() != null)
            {
                color = new Color(0.45f, 1f, 0.55f);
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
                receiver.OnSoundHit(hit);
            }

            // 줄기가 닿은 벽도 드러난다
            EchoRevealable revealable = nearest.collider.GetComponent<EchoRevealable>();
            if (revealable != null)
            {
                revealable.Reveal(nearest.point, color, 0.6f, 1.5f);
            }
            current = null;
        }

        if (points.Count < 2)
        {
            return last;
        }

        GameObject beamObject = new GameObject("Sound Beam");
        SoundBeam beam = beamObject.AddComponent<SoundBeam>();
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

    private void Init(List<Vector3> points, Material material, Color beamColor)
    {
        color = beamColor;
        block = new MaterialPropertyBlock();
        line = gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = true;
        line.positionCount = points.Count;
        line.SetPositions(points.ToArray());
        line.widthMultiplier = 0.05f;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        Apply(1f);
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }
        float fade = 1f - age / lifetime;
        Apply(fade * fade);
    }

    private void Apply(float alpha)
    {
        Color c = color;
        c.a = alpha;
        line.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        line.SetPropertyBlock(block);
    }
}
