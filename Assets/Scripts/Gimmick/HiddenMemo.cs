using UnityEngine;

// 숨은 개발자 메모 (선택 수집): 길에서 벗어난 구석에 하나씩 있다. 클리어에는 필요 없다
// 밟으면 마감에 쫓기던 개발자의 메모가 화면에 잠깐 뜨고, 엔딩에서 몇 개 찾았는지 보여 준다
// 비콘(스스로 깜빡임)이 없어서 소리를 내 탐험해야 찾을 수 있다
public class HiddenMemo : MonoBehaviour
{
    public int index;
    [TextArea] public string text;
    public MemoPanel panel;
    public AudioClip pickupClip;

    private bool collected;
    private EchoSystem echo;
    private PlayerController player;
    private EchoRevealable revealable;
    private Color color;
    private float lastSeenClap = -1f;

    private void Start()
    {
        if (GameProgress.memoFound[index])
        {
            gameObject.SetActive(false); // 이미 찾은 메모 (다시 시작한 경우)
            return;
        }
        echo = FindAnyObjectByType<EchoSystem>();
        player = FindAnyObjectByType<PlayerController>();
        revealable = GetComponent<EchoRevealable>();
        Tint tint = GetComponent<Tint>();
        color = tint != null ? tint.Color : Color.yellow;
        if (echo != null) lastSeenClap = echo.LastClapTime;
    }

    // 7 안에서 손뼉을 치면, 소리가 닿을 즈음 메모가 3초 동안 또렷하게 빛난다
    private void Update()
    {
        if (echo == null || player == null || revealable == null || echo.LastClapTime <= lastSeenClap)
        {
            return;
        }
        float distance = Vector2.Distance(player.transform.position, transform.position);
        if (distance > 7f)
        {
            lastSeenClap = echo.LastClapTime;
            return;
        }
        if (Time.time >= echo.LastClapTime + distance / 6f) // 소리가 실제로 닿는 시간만큼 늦게
        {
            lastSeenClap = echo.LastClapTime;
            revealable.Reveal(transform.position, color, 1f, 3f, 1f);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected || other.GetComponent<PlayerController>() == null)
        {
            return;
        }
        collected = true;
        GameProgress.memoFound[index] = true;
        Sfx.Play(pickupClip, 1f);
        if (panel != null)
        {
            // 위에 작게 "숨은 메모 n / 3" (무엇을 주웠는지, 몇 개 남았는지), 아래에 메모 내용
            panel.Show("<size=18><color=#ffe9a099>숨은 메모  " + (index + 1) + " / " + GameProgress.MemoCount + "</color></size>\n" + text);
        }
        gameObject.SetActive(false);
    }
}
