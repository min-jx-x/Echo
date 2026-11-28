using UnityEngine;

// 물체(자식 포함)의 색을 정하는 컴포넌트 (3D 모델, 2D 스프라이트 모두 가능)
// 머티리얼은 모든 물체가 하나를 같이 쓰고, 색만 물체마다 다르게 입힌다 (MaterialPropertyBlock)
// 문, 스위치처럼 색이 바뀌는 스크립트는 SpriteRenderer 대신 이 컴포넌트의 Color 를 바꾼다
// [ExecuteAlways]: 플레이하지 않은 에디터 화면에서도 색이 보이게 한다
[ExecuteAlways]
public class Tint : MonoBehaviour
{
    [SerializeField] private Color color = Color.white;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock block;

    public Color Color
    {
        get { return color; }
        set
        {
            color = value;
            Apply();
        }
    }

    private void OnEnable()
    {
        Apply();
    }

    private void OnValidate()
    {
        Apply();
    }

    public void Apply()
    {
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }

        // 자식의 렌더러에 적용. 파티클은 제외
        // 2D 스프라이트면 SpriteRenderer.color 를, 3D 모델이면 머티리얼의 _BaseColor 를 바꾼다
        // (같은 스크립트를 2D 버전과 3D 버전에서 함께 쓸 수 있게)
        foreach (Renderer target in GetComponentsInChildren<Renderer>(true))
        {
            if (target is ParticleSystemRenderer)
            {
                continue;
            }

            SpriteRenderer sprite = target as SpriteRenderer;
            if (sprite != null)
            {
                sprite.color = color;
                continue;
            }

            target.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            target.SetPropertyBlock(block);
        }
    }
}
