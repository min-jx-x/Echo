using UnityEngine;

// 신호 빛줄기: 센서가 작동하면 센서에서 문(또는 다리)까지 빛이 "흘러가는" 연출
// 0.45초 동안 머리가 센서에서 목표로 달려가고, 도착하면 그 자리에서 작은 소리가 퍼지고, 줄은 서서히 사라진다
public class SignalLine : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private LineRenderer line;
    private MaterialPropertyBlock block;
    private Vector3 from;
    private Vector3 to;
    private Color color;
    private EchoSystem echo;
    private float age;
    private bool arrived;

    public float travelTime = 0.45f;
    public float fadeTime = 1.2f;

    public static void Send(Vector2 start, Vector2 end, Material material, Color color, EchoSystem echo)
    {
        if (material == null)
        {
            return;
        }
        GameObject lineObject = new GameObject("Signal Line");
        SignalLine signal = lineObject.AddComponent<SignalLine>();
        signal.from = new Vector3(start.x, start.y, -0.05f); // 바닥 바로 위를 따라 흐른다
        signal.to = new Vector3(end.x, end.y, -0.05f);
        signal.color = color;
        signal.echo = echo;
        signal.block = new MaterialPropertyBlock();
        signal.line = lineObject.AddComponent<LineRenderer>();
        signal.line.sharedMaterial = material;
        signal.line.useWorldSpace = true;
        signal.line.positionCount = 2;
        signal.line.widthMultiplier = 0.035f; // 센서 → 다리 신호선도 얇게
        signal.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        signal.line.receiveShadows = false;
        signal.line.SetPosition(0, signal.from);
        signal.line.SetPosition(1, signal.from);
        signal.Apply(1f);
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age < travelTime)
        {
            line.SetPosition(1, Vector3.Lerp(from, to, age / travelTime));
            return;
        }
        if (!arrived)
        {
            arrived = true;
            line.SetPosition(1, to);
            if (echo != null) echo.Emit(to, 24, 0.8f); // 도착한 자리에서 소리가 퍼진다
        }
        float fade = 1f - (age - travelTime) / fadeTime;
        if (fade <= 0f)
        {
            Destroy(gameObject);
            return;
        }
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
