using UnityEngine;

// 가짜 코어 (손상된 데이터): 진짜 코어와 비슷한 소리를 내지만 지직거린다
// 밟으면 에코가 강제로 과부하되고, GC 가 곧바로 삭제 직전까지 다가온다
public class CorruptCore : MonoBehaviour
{
    public EchoSystem echo;
    public GarbageCollector gc;

    private bool triggered;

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
