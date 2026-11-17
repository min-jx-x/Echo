using UnityEngine;

// 손뼉을 치면 발밑 바닥에 퍼지는 동심원 (연출용, 판정에는 쓰이지 않는다)
// 원 하나 = LineRenderer 하나. 반경이 음파 속도로 커지면서 점점 옅어진다
// 벽에 닿으면 그 방향의 점은 벽면을 타고 위로 올라간다 (바닥에서 벽으로 이어지는 물결)
//  - 생길 때 방향마다 한 번씩 2D 레이캐스트로 벽까지 거리를 재 둔다
//  - 반경이 벽까지 거리보다 커지면, 넘친 만큼 벽면 위로 올린다 (최대 climbHeight)
public class EchoRipple : MonoBehaviour
{
    public float speed = 6f;          // 커지는 속도 (음파와 같게)
    public float lifetime = 1.2f;     // 사라지기까지 걸리는 시간
    public float delay = 0f;          // 여러 겹을 시간차로 띄울 때
    public float climbHeight = 2f;    // 벽을 타고 올라가는 최대 높이 (벽 높이보다 조금 낮게)
    public Color color = new Color(0.4f, 0.75f, 1f);

    private const int Segments = 96;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private LineRenderer line;
    private MaterialPropertyBlock block;
    private float age;
    private Vector3 origin;
    private Vector2[] directions;
    private float[] wallDistance;     // 방향별 벽까지 거리 (벽이 없으면 아주 큰 값)
    private Vector2[] wallPoint;      // 방향별 벽에 닿는 지점

    public static void Spawn(Vector2 center, Material material, Color color, float speed, int rings)
    {
        for (int i = 0; i < rings; i++)
        {
            GameObject ringObject = new GameObject("Echo Ripple");
            ringObject.transform.position = new Vector3(center.x, center.y, -0.02f); // 바닥 바로 위
            EchoRipple ripple = ringObject.AddComponent<EchoRipple>();
            ripple.speed = speed;
            ripple.delay = i * 0.12f;
            ripple.color = color;
            ripple.Init(material, center);
        }
    }

    private void Init(Material material, Vector2 center)
    {
        origin = transform.position;

        // 방향마다 벽까지 거리 재기 (트리거·플레이어는 무시)
        directions = new Vector2[Segments];
        wallDistance = new float[Segments];
        wallPoint = new Vector2[Segments];
        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = false;
        RaycastHit2D[] hits = new RaycastHit2D[8];
        float maxDistance = speed * lifetime + 0.5f;

        for (int i = 0; i < Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            wallDistance[i] = float.MaxValue;

            int count = Physics2D.Raycast(center, directions[i], filter, hits, maxDistance);
            for (int h = 0; h < count; h++)
            {
                if (hits[h].distance < 0.01f || hits[h].collider.GetComponent<PlayerController>() != null)
                {
                    continue;
                }
                if (hits[h].distance < wallDistance[i])
                {
                    wallDistance[i] = hits[h].distance;
                    wallPoint[i] = hits[h].point;
                }
            }
        }

        block = new MaterialPropertyBlock();
        line = gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = Segments;
        line.widthMultiplier = 0.018f;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = age - delay;
        if (t < 0f)
        {
            return;
        }
        if (t >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        float radius = 0.2f + speed * t;
        for (int i = 0; i < Segments; i++)
        {
            Vector3 point;
            if (radius < wallDistance[i])
            {
                // 아직 바닥: 원 그대로
                point = new Vector3(origin.x + directions[i].x * radius, origin.y + directions[i].y * radius, origin.z);
            }
            else
            {
                // 벽에 닿았다: 벽 지점에서 넘친 만큼 위로 (위 = -Z)
                float climb = Mathf.Min(radius - wallDistance[i], climbHeight);
                Vector2 p = wallPoint[i] - directions[i] * 0.03f; // 벽면에 묻히지 않게 살짝 앞으로
                point = new Vector3(p.x, p.y, origin.z - climb);
            }
            line.SetPosition(i, point);
        }

        float fade = 1f - t / lifetime;
        Color c = color;
        c.a = fade * fade * 0.8f;
        line.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        line.SetPropertyBlock(block);
        line.enabled = true;
    }
}
