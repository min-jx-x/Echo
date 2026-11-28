using UnityEngine;

// 굳은 소리 발판 (음파 동결)
// 손뼉 소리가 퍼지는 도중 우클릭을 하면, 그 순간 소리 줄기들이 있던 자리마다 이 발판이 생긴다
// 발판은 스스로 빛나서 보이고(소리가 굳은 것), duration 동안 구덩이 위에서 밟을 수 있다
// 사라지기 직전에는 깜빡여서 곧 사라진다는 걸 알려 준다
public class SoundPlatform : MonoBehaviour, IFloorSupport
{
    public float duration = 6f;     // 버티는 시간
    public Color color = new Color(0.4f, 0.9f, 1f);
    public float warningTime = 1.5f; // 이 시간이 남으면 깜빡이기 시작

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private float remaining;
    private Renderer platformRenderer;
    private MaterialPropertyBlock block;

    public bool IsSupporting { get { return remaining > 0f; } }

    private void Awake()
    {
        remaining = duration;
        platformRenderer = GetComponentInChildren<Renderer>(); // 보이는 상자는 자식에 있다
        block = new MaterialPropertyBlock();
    }

    private void Start()
    {
        remaining = duration; // 빌더가 아닌 코드에서 duration 을 바꾼 뒤 시작해도 맞도록
    }

    private void Update()
    {
        remaining -= Time.deltaTime;
        if (remaining <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        // 처음엔 또렷하게, 남은 시간이 적으면 깜빡임
        float alpha = 0.55f;
        if (remaining < warningTime && Mathf.Repeat(Time.time * 8f, 1f) < 0.5f)
        {
            alpha = 0.12f;
        }

        Color current = color;
        current.a = alpha;
        platformRenderer.GetPropertyBlock(block);
        block.SetColor(BaseColorId, current);
        platformRenderer.SetPropertyBlock(block);
    }
}
