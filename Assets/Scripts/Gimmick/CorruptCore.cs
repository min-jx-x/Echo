using UnityEngine;

// 가짜 코어 (손상된 데이터): 진짜 코어와 비슷한 소리를 내지만 지직거린다
// 밟으면 에코가 강제로 과부하되고, GC 가 곧바로 삭제 직전까지 다가온다
public class CorruptCore : MonoBehaviour
{
    public EchoSystem echo;
    public GarbageCollector gc;

    private bool triggered;

    // 진짜 코어와 똑같이 깜빡이지만, 가끔 한 박자 늦게 붉은빛으로 일그러진다 (자세히 보면 구별할 수 있다)
    public Color glitchColor = new Color(1f, 0.25f, 0.35f);
    private EchoRevealable revealable;
    private float nextGlitch;

    private void Start()
    {
        revealable = GetComponent<EchoRevealable>();
        nextGlitch = Time.time + Random.Range(1f, 3f);
        // 데이터 신호 읽기: 씬에 하나만 만든다 (진짜·가짜 데이터 위에 HUD 문구)
        if (FindAnyObjectByType<DataSignalReader>() == null) new GameObject("Data Signal Reader").AddComponent<DataSignalReader>();
    }

    public bool Triggered { get { return triggered; } }

    private void Update()
    {
        if (revealable == null || Time.time < nextGlitch)
        {
            return;
        }
        nextGlitch = Time.time + Random.Range(1.8f, 3.2f); // 진짜 코어(2.5초 고정)와 달리 불규칙하다
        revealable.Reveal(transform.position, glitchColor, 1f, 0.35f, 0.75f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (triggered || other.GetComponent<PlayerController>() == null)
        {
            return;
        }
        triggered = true;

        if (echo != null) echo.ForceOverload();
        if (gc != null) gc.Corrupt(echo != null ? echo.overloadDuration + 1.5f : 2f);
        if (GameManager.instance != null) GameManager.instance.ShowNotice("[CORRUPTED] 손상된 데이터였다");
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.8f, 1f);
        gameObject.SetActive(false);
    }
}
