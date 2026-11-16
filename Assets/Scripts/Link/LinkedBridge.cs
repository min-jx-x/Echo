using UnityEngine;

// 반전 연결된 다리 (구덩이 위에 놓인다)
// 켜짐(true) = 실체화: 밟고 건널 수 있다 / 꺼짐(false) = 사라짐: 그 자리는 그냥 구덩이
// 짝은 항상 반대 상태이므로, 내 세계 다리가 생기면 평행세계의 짝 다리는 사라진다
// 실제로 떨어질지 말지는 Pit 이 이 다리의 IsOn 을 보고 판단한다
public class LinkedBridge : LinkedObject, IFloorSupport
{
    // 켜져(실체화되어) 있을 때만 받쳐 준다
    public bool IsSupporting { get { return IsOn; } }

    protected override void ApplyState(bool on)
    {
        // 다리 모델(자식)을 보이거나 숨긴다
        foreach (Renderer bridgeRenderer in GetComponentsInChildren<Renderer>(true))
        {
            bridgeRenderer.enabled = on;
        }
    }
}
