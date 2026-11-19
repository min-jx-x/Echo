using UnityEngine;

// 회전 반사판: E 로 45도씩 돌릴 수 있는 얇은 판
// 소리 줄기는 이 판에 부딪히면 입사각 = 반사각으로 꺾인다 (EchoSystem 의 Vector2.Reflect)
// 판의 2D 콜라이더가 함께 돌아가므로, 돌린 각도에 따라 소리가 꺾이는 방향이 바뀐다
// 이 판에서 꺾인 소리만 센서(SoundSensor)를 작동시킬 수 있다
public class SoundReflector : MonoBehaviour, IInteractable
{
    public float angle = 135f;      // 지금 각도 (바닥 평면 위에서, 도 단위)
    public float step = 45f;        // E 한 번에 돌아가는 각도
    public float turnSpeed = 360f;  // 돌아가는 애니메이션 속도 (초당 각도)
    public AudioClip turnClip;      // 돌리는 소리 (AI 효과음)

    private float shownAngle;       // 화면에 보이는 각도 (목표 각도까지 부드럽게 따라간다)

    private void Start()
    {
        shownAngle = angle;
        ApplyRotation();
    }

    public void Interact(PlayerController player)
    {
        angle = Mathf.Repeat(angle + step, 180f); // 판은 앞뒤가 같으므로 180도마다 같은 모양
        if (turnClip != null) AudioSource.PlayClipAtPoint(turnClip, transform.position);
    }

    private void Update()
    {
        if (Mathf.Abs(Mathf.DeltaAngle(shownAngle, angle)) > 0.01f)
        {
            shownAngle = Mathf.MoveTowardsAngle(shownAngle, angle, turnSpeed * Time.deltaTime);
            ApplyRotation();
        }
    }

    // 바닥 평면(XY) 위에서 돌린다 = Z 축 회전 (2D 콜라이더도 함께 돈다)
    private void ApplyRotation()
    {
        transform.rotation = Quaternion.Euler(0f, 0f, shownAngle);
    }
}
