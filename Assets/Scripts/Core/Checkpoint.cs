using UnityEngine;

// 체크포인트: 플레이어가 지나가면 그 자리가 새 복귀 지점이 된다 (종합 맵: 구역 입구마다)
//  처음 들어올 때 한 번 안내 문구를 띄운다 (이 구역에 필요한 소리)
public class Checkpoint : MonoBehaviour
{
    public string message = "";
    public Color messageColor = new Color(0.8f, 0.92f, 1f);
    private bool shown;

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null || player.IsFalling)
        {
            return;
        }
        player.SetSpawn(transform.position);
        if (!shown && message != "" && GameManager.instance != null)
        {
            shown = true;
            GameManager.instance.ShowNotice(message, messageColor);
        }
    }
}
