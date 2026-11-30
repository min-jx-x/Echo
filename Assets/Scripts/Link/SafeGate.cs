using UnityEngine;

// 노란 문: 평소에는 길을 막고 있다가 센서(SoundSensor)가 열면 바닥으로 내려간다
// 시간 제한 센서는 Close() 로 다시 닫는다
public class SafeGate : MonoBehaviour
{
    public AudioClip moveClip;      // 문이 움직이는 소리 (AI 효과음)
    public Rect keepOpenArea;       // 이 영역(월드 좌표) 안에 플레이어가 있으면 닫히지 않고 계속 열린다
    private bool stayOpen;
    private Collider2D gateCollider;
    private HeightAnimator gateHeight;

    private void Awake()
    {
        gateCollider = GetComponent<Collider2D>();
        gateHeight = GetComponent<HeightAnimator>();
    }

    public void Open()
    {
        gateCollider.enabled = false;
        gateHeight.SetRaised(false, false);
        if (moveClip != null) AudioSource.PlayClipAtPoint(moveClip, transform.position);
    }

    // 다시 닫기 (시간제한 센서가 사용). 실제로 닫혔으면 true, 안쪽에 사람이 있어서 열어 뒀으면 false
    public bool Close()
    {
        if (stayOpen) return false;
        // 시간 제한 문인데 플레이어가 이미 안쪽에 들어갔으면 계속 열어 둔다 (갇히지 않게)
        if (keepOpenArea.width > 0f)
        {
            PlayerController player = FindAnyObjectByType<PlayerController>();
            if (player != null && keepOpenArea.Contains((Vector2)player.transform.position))
            {
                stayOpen = true;
                return false;
            }
        }
        gateCollider.enabled = true;
        gateHeight.SetRaised(true, false);
        if (moveClip != null) AudioSource.PlayClipAtPoint(moveClip, transform.position);
        return true;
    }
}
