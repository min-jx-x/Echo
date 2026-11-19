using UnityEngine;

// 노란 문: 평소에는 길을 막고 있다가 센서(SoundSensor)나 스위치(WiredSwitch)가 열면 바닥으로 내려간다
// 시간 제한 센서는 Close() 로 다시 닫는다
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
