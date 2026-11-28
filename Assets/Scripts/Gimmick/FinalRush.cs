using UnityEngine;

// 종합 맵 마지막 몰아붙이기: 데이터를 threshold 개 모으면 모든 구역 GC 가 짧은 간격으로 돌고,
// 쉬고 있던 가운데 통로 GC 도 깨어난다 (더 이상 안전한 곳이 없다)
public class FinalRush : MonoBehaviour
{
    public int threshold = 3;
    public GarbageCollector[] zoneGcs = new GarbageCollector[0];
    public GarbageCollector corridorGc;
    public float rushInterval = 4f;
    public AudioClip alarmClip;
    private bool started;

    private void Update()
    {
        GameManager manager = GameManager.instance;
        if (started || manager == null || manager.isCleared || manager.FragmentsCollected < threshold)
        {
            return;
        }
        started = true;
        for (int i = 0; i < zoneGcs.Length; i++)
        {
            if (zoneGcs[i] != null) zoneGcs[i].Rush(rushInterval, 2.5f + i * 0.6f); // 조금씩 엇갈려 출발
        }
        if (corridorGc != null) corridorGc.Rush(rushInterval + 1f, 3f);
        manager.ShowNotice("[GC] 전체 스캔  ·  통로도 더 이상 안전하지 않다", new Color(1f, 0.3f, 0.3f));
        Sfx.Play(alarmClip);
        FirstPersonCamera.Shake(1.2f, 0.6f);
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.5f, 1f);
    }
}
