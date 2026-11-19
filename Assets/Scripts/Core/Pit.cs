using UnityEngine;

// 구덩이: 플레이어의 중심이 구덩이 위에 있고, 발밑에 실체화된 다리가 없으면 떨어진다
// 떨어지는 처리(시작점 복귀, 반대편에 충격)는 PlayerController.Fall() 이 담당한다
public class Pit : MonoBehaviour
{
    // 발밑 판정 반경: 중심이 다리 끝에서 이만큼 벗어나도 아직 다리 위로 본다
    // (몸이 반쯤 걸쳐 있는데 떨어지는 억울한 상황 방지)
    public float footRadius = 0.25f;

    private Collider2D pitCollider;

    private void Awake()
    {
        pitCollider = GetComponent<Collider2D>();
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null || player.IsFalling || player.IsAirborne) // 점프 중에는 떨어지지 않는다
        {
            return;
        }

        // 몸 일부만 구덩이에 걸친 상태는 무시하고, 중심이 구덩이 안에 들어왔을 때만 판정한다
        Vector2 center = player.transform.position;
        if (!pitCollider.OverlapPoint(center))
        {
            return;
        }

        if (!IsSupported(center))
        {
            Debug.Log(player.name + " 추락: 위치 " + center + ", 발밑에 켜진 다리 없음");
            player.Fall();
        }
    }

    // 발밑(중심 주변의 작은 원)에 켜져 있는(실체화된) 다리가 있는지 확인
    private bool IsSupported(Vector2 center)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, footRadius);
        foreach (Collider2D hit in hits)
        {
            // 다리, 굳은 소리 발판 등 IFloorSupport 를 가진 것이 받쳐 주고 있으면 안 떨어진다
            IFloorSupport support = hit.GetComponent<IFloorSupport>();
            if (support != null && support.IsSupporting)
            {
                return true;
            }
        }
        return false;
    }
}
