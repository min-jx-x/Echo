using UnityEngine;

// 유리 파편: 깨진 자리에서 빛나는 작은 조각들이 튀어 올랐다가 바닥에 떨어지며 사라진다
// (물리 엔진 대신 직접 움직인다: 이 게임은 -Z 가 위이므로 "중력"은 +Z 방향)
public class GlassShard : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private Vector3 velocity;
    private Vector3 spin;
    private float age;
    private float lifetime;
    private Color color;
    private Renderer shardRenderer;
    private MaterialPropertyBlock block;

    public static void Burst(Bounds area, Vector2 hitPoint, Material material, Color color, int count)
    {
        if (material == null)
        {
            return;
        }
        for (int i = 0; i < count; i++)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(piece.GetComponent<Collider>());
            piece.name = "Glass Shard";
            Vector3 start = new Vector3(Random.Range(area.min.x, area.max.x), Random.Range(area.min.y, area.max.y), Random.Range(area.min.z, area.max.z));
            piece.transform.position = start;
            piece.transform.localScale = new Vector3(Random.Range(0.04f, 0.12f), Random.Range(0.01f, 0.03f), Random.Range(0.04f, 0.1f));
            piece.transform.rotation = Random.rotation;

            GlassShard shard = piece.AddComponent<GlassShard>();
            Vector2 away = (Vector2)start - hitPoint;
            if (away.sqrMagnitude < 0.01f) away = Random.insideUnitCircle;
            away = (away.normalized + Random.insideUnitCircle * 0.8f).normalized * Random.Range(1f, 3f);
            shard.velocity = new Vector3(away.x, away.y, -Random.Range(0.5f, 2f)); // -Z = 위로 튄다
            shard.spin = Random.insideUnitSphere * 720f;
            shard.lifetime = Random.Range(0.8f, 1.4f);
            shard.color = color;
            shard.shardRenderer = piece.GetComponent<Renderer>();
            shard.shardRenderer.sharedMaterial = material;
            shard.shardRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shard.block = new MaterialPropertyBlock();
            shard.Apply(1f);
        }
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }
        velocity.z += 9f * Time.deltaTime; // 중력 (+Z = 아래)
        Vector3 next = transform.position + velocity * Time.deltaTime;
        if (next.z > -0.01f) // 바닥에 닿으면 미끄러지며 멈춘다
        {
            next.z = -0.01f;
            velocity *= 0.5f;
            velocity.z = 0f;
            spin *= 0.5f;
        }
        transform.position = next;
        transform.Rotate(spin * Time.deltaTime);
        float fade = 1f - age / lifetime;
        Apply(fade);
    }

    private void Apply(float alpha)
    {
        Color c = color;
        c.a = alpha;
        shardRenderer.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        shardRenderer.SetPropertyBlock(block);
    }
}
