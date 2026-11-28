using UnityEngine;

// 기믹 표시: 게임 진행에 필요한 물체(데이터 등)는 일정 간격으로 스스로 희미하게 깜빡인다
// → 손뼉을 치지 않아도 "저기 뭔가 중요한 게 있다"를 알 수 있고, 장식(책상, 서버)과 구별된다
// (장식은 절대 스스로 빛나지 않고, 소리가 닿을 때만 어둡게 윤곽이 보인다)
public class GimmickBeacon : MonoBehaviour
{
    public float interval = 2.5f;
    public float strength = 0.4f;   // 깜빡임 밝기 (소리가 직접 닿을 때 = 1)

    private EchoRevealable revealable;
    private Tint tint;
    private float nextTime;

    private void Start()
    {
        revealable = GetComponent<EchoRevealable>(); // 빌더가 마지막에 붙이므로 Start 에서 찾는다
        tint = GetComponent<Tint>();
        nextTime = Time.time + Random.Range(0.3f, interval);
    }

    private void Update()
    {
        if (revealable == null || Time.time < nextTime)
        {
            return;
        }
        nextTime = Time.time + interval;
        Color color = tint != null ? tint.Color : Color.white;
        color.a = 1f;
        revealable.Reveal(transform.position, color, 1f, 1.2f, strength);
    }
}
