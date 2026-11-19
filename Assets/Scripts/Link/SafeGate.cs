using UnityEngine;

// 금고 문. 평소에는 출구 앞을 막고 있다가 SafeLock 이 풀리면 바닥으로 내려간다
// LinkedDoor 와 달리 짝이 없다 (한 번 열리면 계속 열려 있다)
public class SafeGate : MonoBehaviour
{
    public AudioClip moveClip;      // 문이 움직이는 소리 (AI 효과음)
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

    // 다시 닫기 (시간제한 센서가 사용)
    public void Close()
    {
        gateCollider.enabled = true;
        gateHeight.SetRaised(true, false);
        if (moveClip != null) AudioSource.PlayClipAtPoint(moveClip, transform.position);
    }
}
