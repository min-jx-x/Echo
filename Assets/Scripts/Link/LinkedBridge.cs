using UnityEngine;

// 반전 연결된 다리 (구덩이 위에 놓인다)
// 켜짐(true) = 실체화: 밟고 건널 수 있다 / 꺼짐(false) = 사라짐: 그 자리는 그냥 구덩이
// 짝은 항상 반대 상태이므로, 내 세계 다리가 생기면 평행세계의 짝 다리는 사라진다
// 실제로 떨어질지 말지는 Pit 이 이 다리의 IsOn 을 보고 판단한다
public class LinkedBridge : LinkedObject
{
    private SpriteRenderer bridgeRenderer;

    private void Awake()
    {
        bridgeRenderer = GetComponent<SpriteRenderer>();
    }

    protected override void ApplyState(bool on)
    {
        // 사라진 다리도 아주 희미하게 남겨서 "여기에 무언가 있다"는 정도만 알려 준다
        Color color = bridgeRenderer.color;
        color.a = on ? 1f : 0.08f;
        bridgeRenderer.color = color;
    }
}
