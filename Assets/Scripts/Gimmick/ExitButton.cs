using UnityEngine;

// 출구 버튼 (AI 3D 모델, 모든 스테이지의 출구 문 옆): E 로 누르면 출구 문이 열린다
//  - 데이터를 다 모으기 전에는 회색으로 꺼져 있고, 누르면 "아직 찾지 못한 데이터가 있다"
//  - 다 모으면 초록으로 켜진다. 종합 맵(glowWhenReady)에서는 스스로 빛나서 멀리서도 보인다
//    (미로 등 앞 스테이지는 출구를 찾는 것이 퍼즐이라 스스로 빛나지 않고, 소리가 닿아야 보인다)
public class ExitButton : MonoBehaviour, IInteractable
{
    public Color offColor = new Color(0.40f, 0.45f, 0.48f);
    public Color onColor = new Color(0.3f, 1f, 0.55f);
    public bool glowWhenReady = false;
    public float interval = 1.2f;
    public AudioClip pressClip;
    public SoundLock soundLock; // 있으면 누를 때 먼저 소리 잠금을 풀어야 한다 (종합 맵의 마지막 보안)

    private Tint tint;
    private EchoRevealable revealable;
    private bool on;
    private bool pressed;
    private float nextTime;

    // 탈출 조건(데이터)이 채워지기 전에는 안내도 뜨지 않고 눌리지도 않는다 (빈 문구 = 상호작용 없음)
    public string PromptText
    {
        get
        {
            if (!on || pressed) return "";
            if (soundLock != null && soundLock.Running) return "";
            if (soundLock != null && !soundLock.Passed) return "E  작성자 서명";
            return "E  출구 열기";
        }
    }

    private void Start()
    {
        tint = GetComponent<Tint>();
        revealable = GetComponent<EchoRevealable>(); // 빌더가 마지막에 붙인다
        if (tint != null) tint.Color = offColor;
    }

    private void Update()
    {
        GameManager manager = GameManager.instance;
        if (manager == null) return;

        if (!on && manager.FragmentsCollected >= manager.fragmentsRequired)
        {
            on = true;
            if (tint != null) tint.Color = onColor;
            if (glowWhenReady) manager.ShowNotice("탈출 버튼이 켜졌다  ·  북쪽 끝", onColor);
            nextTime = 0f;
        }
        if (on && glowWhenReady && !pressed && revealable != null && Time.time >= nextTime)
        {
            nextTime = Time.time + interval;
            revealable.Reveal(transform.position, onColor, 1.4f, 1.0f, 0.8f);
        }
    }

    public void Interact(PlayerController player)
    {
        GameManager manager = GameManager.instance;
        if (manager == null || !on || pressed || manager.isCleared) return; // 꺼져 있으면 아무 일도 없다
        if (soundLock != null && !soundLock.Passed)
        {
            if (!soundLock.Running)
            {
                Sfx.Play(pressClip);
                soundLock.Begin(this);
            }
            return;
        }
        Press();
    }

    // 잠금이 풀리면 SoundLock 이 부른다
    public void Press()
    {
        GameManager manager = GameManager.instance;
        if (manager == null || pressed || manager.isCleared) return;
        Sfx.Play(pressClip);
        if (revealable != null) revealable.Reveal(transform.position, onColor, 1.4f, 0.8f, 1f);
        pressed = true;
        manager.SetArrived(0, true);
    }
}
