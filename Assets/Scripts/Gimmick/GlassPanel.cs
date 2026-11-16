using UnityEngine;

// 유리벽: 평소에는 소리를 튕겨 내는 단단한 벽이지만, 고음(High) 손뼉에 맞으면 깨진다
public class GlassPanel : MonoBehaviour, ISoundReceiver
{
    public EchoSystem echo;
    public AudioClip breakClip; // AI 로 만든 유리 깨지는 소리

    private bool broken;

    public void OnSoundHit(SoundHit hit)
    {
        if (broken || !hit.strong || hit.frequency != SoundFrequency.High)
        {
            return;
        }
        broken = true;

        // 충돌을 끄고 보이는 조각도 숨긴다 (지나갈 수 있게)
        foreach (Collider2D wallCollider in GetComponents<Collider2D>())
        {
            wallCollider.enabled = false;
        }
        foreach (Renderer part in GetComponentsInChildren<Renderer>())
        {
            part.enabled = false;
        }

        if (breakClip != null) AudioSource.PlayClipAtPoint(breakClip, transform.position);
        if (echo != null) echo.Emit(hit.point, 36, 0.6f); // 깨지는 소리가 주변을 비춘다
        if (GameManager.instance != null) GameManager.instance.ShowNotice("쨍그랑! 유리가 깨졌다", new Color(0.85f, 1f, 1f));
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.25f, 0.7f);
    }
}
