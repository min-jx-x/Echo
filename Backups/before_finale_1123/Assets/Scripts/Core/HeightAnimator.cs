using UnityEngine;

// 물체의 "보이는 높이"를 부드럽게 바꾼다 (문이 바닥으로 스르륵 내려가거나 솟아오르는 연출)
// 상자 문: 처음엔 빠르고 끝으로 갈수록 느려진다 (Ease-Out)
// 3D 문 모델: 정해진 시간 동안 천천히 출발해 천천히 멈추는 부드러운 곡선으로 위(천장 속)로 올라간다 (셔터 문)
// 충돌 판정(2D 콜라이더)은 따로 켜고 끄며, 이 스크립트는 보이는 모습만 담당한다
public class HeightAnimator : MonoBehaviour
{
    public Transform visual;            // 높이를 바꿀 3D 모델 (자식)
    public float fullHeight = 0.8f;     // 솟아 있을 때 높이
    public float loweredHeight = 0.03f; // 내려갔을 때 높이 (바닥에 얇게 남는다)
    public float sharpness = 10f;       // 클수록 빨리 도착한다
    public Transform sinkModel;         // 3D 문 모델 (있으면 찌그러뜨리지 않고 통째로 움직인다)
    public float liftHeight = 0f;       // > 0 이면 문 모델이 이만큼 위로 올라가며 열린다 (천장 속으로)
    public float openDuration = 0.9f;   // 문 모델이 다 열리는 데 걸리는 시간

    private float current = -1f; // 현재 높이 (-1 = 아직 정해지지 않음)
    private float target;
    private float openProgress = -1f; // 문 모델: 0 닫힘 ~ 1 열림
    private float openTarget;
    private EchoRevealable outline;
    private float nextGlowTime;
    private static readonly Color MovingGlow = new Color(0.85f, 0.95f, 1f);

    // raised: 솟아오를지 / instant: 애니메이션 없이 바로 바꿀지
    public void SetRaised(bool raised, bool instant)
    {
        target = raised ? fullHeight : loweredHeight;
        openTarget = raised ? 0f : 1f;

        // 처음 정해질 때는 애니메이션 없이 바로 그 상태로 시작한다
        if (instant || current < 0f)
        {
            current = target;
            openProgress = openTarget;
            ApplyHeight();
            ApplyModel();
        }
    }

    // 처음 상태를 아무도 정해 주지 않으면 "닫힘(솟아 있음)"으로 시작한다
    // (예전에는 출구 문이 처음 받는 명령이 "열려라"여서, 애니메이션 없이 한순간에 열려 문이 그냥 사라져 보였다)
    private void Start()
    {
        if (current < 0f)
        {
            SetRaised(true, true);
        }
    }

    private void Update()
    {
        if (current < 0f)
        {
            return;
        }
        if (Mathf.Abs(current - target) >= 0.001f)
        {
            // 남은 거리의 일정 비율씩 다가간다 → 처음엔 빠르고 점점 느려짐
            current = Mathf.Lerp(current, target, 1f - Mathf.Exp(-sharpness * Time.deltaTime));
            ApplyHeight();
        }
        if (sinkModel != null && !Mathf.Approximately(openProgress, openTarget))
        {
            // 움직이기 시작하는 순간과 끝나는 순간: 묵직한 "쿵" 흔들림
            if (Mathf.Approximately(openProgress, 0f) || Mathf.Approximately(openProgress, 1f))
            {
                FirstPersonCamera.Shake(0.35f, 0.25f);
            }
            openProgress = Mathf.MoveTowards(openProgress, openTarget, Time.deltaTime / Mathf.Max(0.05f, openDuration));
            ApplyModel();
            if (Mathf.Approximately(openProgress, openTarget)) FirstPersonCamera.Shake(0.5f, 0.3f); // 끝까지 가서 철컥

            // 움직이는 동안 문 윤곽을 계속 밝힌다 (이 게임은 빛이 닿은 윤곽만 보여서, 안 밝히면 문이 그냥 사라져 보인다)
            if (Time.time >= nextGlowTime)
            {
                nextGlowTime = Time.time + 0.06f;
                if (outline == null) outline = GetComponent<EchoRevealable>();
                if (outline != null) outline.Reveal(transform.position, MovingGlow, 3f, 0.6f, 1f);
            }
        }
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

    private void ApplyModel()
    {
        if (sinkModel == null)
        {
            return;
        }
        float t = Mathf.Clamp01(openProgress);
        Vector3 position = sinkModel.localPosition;
        if (liftHeight > 0f)
        {
            // 묵직한 셔터: 처음 15% 동안 잠금이 풀리며 살짝 내려앉았다가(덜컥), 나머지 동안 천천히 출발해 천천히 멈추며 올라간다
            const float unlock = 0.15f;
            if (t < unlock)
            {
                position.z = 0.04f * Mathf.Sin(t / unlock * Mathf.PI); // +Z = 아래로 살짝
            }
            else
            {
                float k = (t - unlock) / (1f - unlock);
                float eased = k * k * k * (k * (6f * k - 15f) + 10f); // smootherstep
                position.z = -liftHeight * eased; // -Z = 위
            }
        }
        else
        {
            float eased = t * t * (3f - 2f * t);
            position.z = (fullHeight - loweredHeight) * eased; // 바닥 아래로
        }
        sinkModel.localPosition = position;
    }
}
