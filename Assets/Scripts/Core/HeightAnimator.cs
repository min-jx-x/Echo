using UnityEngine;

// 물체의 "보이는 높이"를 부드럽게 바꾼다 (문이 바닥으로 스르륵 내려가거나 솟아오르는 연출)
// 움직임은 처음엔 빠르고 끝으로 갈수록 느려진다 (Ease-Out)
// 충돌 판정(2D 콜라이더)은 따로 켜고 끄며, 이 스크립트는 보이는 모습만 담당한다
public class HeightAnimator : MonoBehaviour
{
    public Transform visual;            // 높이를 바꿀 3D 모델 (자식)
    public float fullHeight = 0.8f;     // 솟아 있을 때 높이
    public float loweredHeight = 0.03f; // 내려갔을 때 높이 (바닥에 얇게 남는다)
    public float sharpness = 10f;       // 클수록 빨리 도착한다

    private float current = -1f; // 현재 높이 (-1 = 아직 정해지지 않음)
    private float target;

    // raised: 솟아오를지 / instant: 애니메이션 없이 바로 바꿀지
    public void SetRaised(bool raised, bool instant)
    {
        target = raised ? fullHeight : loweredHeight;

        // 처음 정해질 때는 애니메이션 없이 바로 그 상태로 시작한다
        if (instant || current < 0f)
        {
            current = target;
            ApplyHeight();
        }
    }

    private void Update()
    {
        if (current < 0f || Mathf.Abs(current - target) < 0.001f)
        {
            return;
        }

        // 남은 거리의 일정 비율씩 다가간다 → 처음엔 빠르고 점점 느려짐
        current = Mathf.Lerp(current, target, 1f - Mathf.Exp(-sharpness * Time.deltaTime));
        ApplyHeight();
    }

    // 바닥(z = 0)에 붙은 채로 높이만 바뀌도록 크기와 위치를 같이 조정한다
    // (이 게임은 바닥이 XY 평면이고, 카메라 쪽(-Z)이 위쪽이다)
    private void ApplyHeight()
    {
        Vector3 scale = visual.localScale;
        scale.z = current;
        visual.localScale = scale;

        Vector3 position = visual.localPosition;
        position.z = -current / 2f;
        visual.localPosition = position;
    }
}
