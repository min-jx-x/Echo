using UnityEngine;

// 전시용 소품 (미로 막다른 길): 가까이 가면 스스로 은은하게 윤곽이 켜져서 무슨 물건인지 바로 알 수 있다
// 기믹(하늘색, 일정한 깜빡임)과 헷갈리지 않게 따뜻한 회색으로, 플레이어가 가까울 때만 빛난다
public class ShowcaseProp : MonoBehaviour
{
    public float range = 2.6f;
    public float interval = 1.4f;
    public Color color = new Color(0.95f, 0.88f, 0.75f);

    private EchoRevealable revealable;
    private PlayerController player;
    private float nextTime;

    private void Start()
    {
        revealable = GetComponent<EchoRevealable>();
        player = FindAnyObjectByType<PlayerController>();
    }

    private void Update()
    {
        if (revealable == null || player == null || Time.time < nextTime)
        {
            return;
        }
        if (Vector2.Distance(player.transform.position, transform.position) > range)
        {
            return;
        }
        nextTime = Time.time + interval;
        revealable.Reveal(transform.position, color, 1.5f, interval + 0.6f, 0.8f);
    }
}
