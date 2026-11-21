using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 스테이지 0 시작 연출: 모니터 속으로 빨려 들어와 낯선 세계에 "쿵" 떨어진다
//  1) 하얀 화면에서 시작 → 천장 위 높은 곳에서 화각이 아주 넓게 일그러진 채(130도), 비스듬히 기울어져 떨어진다
//  2) 떨어지는 동안 바람 소리가 커지고, 아래 바닥 윤곽이 점점 넓게 드러난다 (세계가 그려지는 중)
//  3) 닿는 순간: 저음 쿵 + 강한 흔들림 + 하얀 번쩍임 + 큰 소리 파동 → 고개를 들며 조작 시작
public class SpawnDrop : MonoBehaviour
{
    public PlayerController player;
    public FirstPersonCamera cam;
    public EchoSystem echo;
    public GameObject ceiling;         // 떨어지는 동안 위에서 방이 보이게 잠시 끈다
    public Image flash;                // 하얀 화면 (시작, 착지)
    public AudioClip whooshClip;
    public AudioClip thudClip;
    public float startHeight = 9f;
    public float fallTime = 1.25f;

    private IEnumerator Start()
    {
        if (player == null || cam == null)
        {
            yield break;
        }
        Camera view = cam.GetComponent<Camera>();
        float normalFov = view != null ? view.fieldOfView : 60f;
        player.isControlled = false;
        cam.extraHeight = startHeight;
        cam.pitch = -70f;                  // 발밑(떨어질 곳)을 내려다본다
        cam.extraRoll = 25f;
        if (view != null) view.fieldOfView = 130f;
        if (ceiling != null) ceiling.SetActive(false);
        SetFlash(1f);

        yield return new WaitForSeconds(0.15f);
        Sfx.Play(whooshClip);
        Color cyan = new Color(0.5f, 0.85f, 1f);
        float nextReveal = 0f;
        for (float t = 0f; t < fallTime; t += Time.deltaTime)
        {
            float k = t / fallTime;
            float ease = k * k;                                    // 중력처럼 점점 빨라진다
            cam.extraHeight = startHeight * (1f - ease);
            cam.extraRoll = Mathf.Lerp(25f, 0f, ease) + Mathf.Sin(t * 30f) * 1.5f * (1f - k);
            if (view != null) view.fieldOfView = Mathf.Lerp(130f, normalFov, ease);
            SetFlash(1f - Mathf.Clamp01(k * 3f));                  // 하얀 화면이 빠르게 걷힌다
            if (echo != null && t >= nextReveal)
            {
                nextReveal = t + 0.12f;                            // 아래 세계의 윤곽이 점점 넓게 그려진다
                echo.Flash(player.transform.position, 1f + k * 6f, cyan, 0.8f, 0.4f + 0.4f * k);
            }
            yield return null;
        }
        cam.extraHeight = 0f;
        cam.extraRoll = 0f;
        if (view != null) view.fieldOfView = normalFov;
        if (ceiling != null) ceiling.SetActive(true);

        // 쿵
        Sfx.Play(thudClip);
        FirstPersonCamera.Shake(3f, 0.6f);
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.3f, 0.9f);
        if (echo != null)
        {
            echo.Emit(player.transform.position, 120, 1.6f, false, 10f, 2); // 떨어진 충격이 첫 소리가 되어 방이 보인다
            if (echo.rippleMaterial != null) EchoRipple.Spawn(player.transform.position, echo.rippleMaterial, cyan, 10f, 4);
        }
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            SetFlash(0.6f * (1f - t / 0.35f));
            yield return null;
        }
        SetFlash(0f);

        // 고개를 들며 조작 시작
        yield return new WaitForSeconds(0.3f);
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            cam.pitch = Mathf.Lerp(-70f, 0f, Mathf.SmoothStep(0f, 1f, t / 0.6f));
            yield return null;
        }
        cam.pitch = 0f;
        player.isControlled = true;
    }

    private void SetFlash(float alpha)
    {
        if (flash != null) flash.color = new Color(1f, 1f, 1f, alpha);
    }
}
