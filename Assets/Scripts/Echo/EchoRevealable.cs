using UnityEngine;

// 소리에 닿으면 모습이 드러나는 물체 (빛이 없는 평행세계용)
// 보이는 부분을 여러 조각(자식 렌더러)으로 가지고 있고,
// 소리가 닿은 지점 근처의 조각만 빛나게 했다가 서서히 사라지게 한다
//  → 소리가 퍼져 나가는 대로 벽과 바닥의 "형태"가 차례로 떠올랐다 사라진다
//
// 표현 방법: 조각마다 똑같은 모양의 "빛 껍데기"(Echo Glow)를 살짝 크게 겹쳐 두고,
// 평소에는 꺼 두었다가 소리가 닿으면 켜서 색과 투명도를 줄여 나간다
// 껍데기의 재질은 조명 영향을 받지 않는(Unlit) 반투명 재질이라 완전한 어둠에서도 보인다
public class EchoRevealable : MonoBehaviour
{
    public Material glowMaterial;   // 빛 껍데기 재질 (빌더가 지정: 에코 전용 Unlit 반투명 재질)
    public float intensity = 1.4f;  // 빛 세기 (1보다 크면 Bloom 으로 은은하게 번진다)

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private MeshRenderer[] glows;   // 조각마다 하나씩 만든 빛 껍데기
    private float[] levels;         // 조각별 밝기 (1 = 막 소리가 닿음, 0 = 사라짐)
    private float[] durations;      // 조각별 사라지는 데 걸리는 시간
    private Color[] colors;         // 조각별 색
    private MaterialPropertyBlock block;

    private void Awake()
    {
        block = new MaterialPropertyBlock();

        MeshRenderer[] parts = GetComponentsInChildren<MeshRenderer>(true);
        glows = new MeshRenderer[parts.Length];
        levels = new float[parts.Length];
        durations = new float[parts.Length];
        colors = new Color[parts.Length];

        for (int i = 0; i < parts.Length; i++)
        {
            glows[i] = CreateGlow(parts[i]);
        }
    }

    // 조각과 같은 모양의 껍데기를 조각의 자식으로 만든다 (살짝 크게 해서 조각을 덮는다)
    private MeshRenderer CreateGlow(MeshRenderer part)
    {
        GameObject glowObject = new GameObject("Echo Glow");
        glowObject.transform.SetParent(part.transform, false);
        glowObject.transform.localScale = Vector3.one * 1.02f;

        MeshFilter partFilter = part.GetComponent<MeshFilter>();
        glowObject.AddComponent<MeshFilter>().sharedMesh = partFilter != null ? partFilter.sharedMesh : null;

        MeshRenderer glow = glowObject.AddComponent<MeshRenderer>();
        glow.sharedMaterial = glowMaterial;
        glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        glow.receiveShadows = false;
        glow.enabled = false; // 평소에는 꺼 둔다
        return glow;
    }

    // point 에서 radius 안에 있는 조각을 color 로 빛나게 하고, duration 동안 서서히 사라지게 한다
    public void Reveal(Vector2 point, Color color, float radius, float duration)
    {
        for (int i = 0; i < glows.Length; i++)
        {
            // 조각의 영역(Bounds)과 소리 지점 사이의 바닥 평면 거리
            Bounds bounds = glows[i].transform.parent.GetComponent<Renderer>().bounds;
            float dx = Mathf.Max(bounds.min.x - point.x, 0f, point.x - bounds.max.x);
            float dy = Mathf.Max(bounds.min.y - point.y, 0f, point.y - bounds.max.y);
            if (dx * dx + dy * dy > radius * radius)
            {
                continue;
            }

            // 숨겨진 조각(예: 꺼진 다리)은 드러내지 않는다
            if (!glows[i].transform.parent.GetComponent<Renderer>().enabled)
            {
                continue;
            }

            levels[i] = 1f;
            durations[i] = Mathf.Max(0.1f, duration);
            colors[i] = color;
            glows[i].enabled = true;
            ApplyGlow(i);
        }
    }

    private void Update()
    {
        for (int i = 0; i < glows.Length; i++)
        {
            if (levels[i] <= 0f)
            {
                continue;
            }

            levels[i] = Mathf.Max(0f, levels[i] - Time.deltaTime / durations[i]);
            if (levels[i] <= 0f)
            {
                glows[i].enabled = false;
            }
            else
            {
                ApplyGlow(i);
            }
        }
    }

    // 밝기를 제곱해서 쓴다: 처음엔 또렷하고 끝으로 갈수록 빨리 옅어지는 잔상 느낌
    private void ApplyGlow(int i)
    {
        float fade = levels[i] * levels[i];
        Color color = colors[i] * intensity;
        color.a = fade;

        glows[i].GetPropertyBlock(block);
        block.SetColor(BaseColorId, color);
        glows[i].SetPropertyBlock(block);
    }
}
