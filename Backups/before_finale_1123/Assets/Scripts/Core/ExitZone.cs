using UnityEngine;

// 출구 영역 (트리거 콜라이더)
// 같은 세계의 플레이어가 들어오거나 나가면 게임 매니저에게 알린다
public class ExitZone : MonoBehaviour
{
    public int worldIndex; // 세계 번호 (이 게임은 0 하나)

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null && player.worldIndex == worldIndex)
        {
            GameManager.instance.SetArrived(worldIndex, true);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null && player.worldIndex == worldIndex && GameManager.instance != null)
        {
            GameManager.instance.SetArrived(worldIndex, false);
        }
    }
}
