using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 마지막 스테이지 클리어 연출: 스테이지 0 의 "떨어져 들어옴"을 거꾸로 돌린다
//  1) 탈출 버튼을 밟으면 하얀 파동이 퍼지고, GC 가 멈춘다
//  2) 시점이 위로 끌려 올라가며 화각이 넓게 일그러지고, 몸이 비틀린다 (점점 빨라짐)
//  3) 화면이 하얗게 덮이며 → 실습실 엔딩 (모니터가 나를 뱉어낸다)
public class FinalClear : MonoBehaviour
{
    public EchoSystem echo;
    public Camera cam;
    public Vector3 roomCenter;
    public GameObject ceiling;           // 끌려 올라가는 동안 방이 아래로 보이게 끈다
    public Image whiteout;               // 마지막에 화면을 덮는 흰 판
    public Text subtitle;
    public AudioClip successClip;
    public AudioClip whooshClip;         // 끌려 올라가는 바람 소리
    public string nextScene;
    public float riseHeight = 14f;
    public float riseTime = 2.4f;

    private bool playing;

    public void Play()
    {
        if (playing)
        {
            return;
        }
        playing = true;
        StartCoroutine(Sequence());
    }

    private IEnumerator Sequence()
    {
        PlayerController player = FindAnyObjectByType<PlayerController>();
        FirstPersonCamera fps = cam != null ? cam.GetComponent<FirstPersonCamera>() : null;
        Vector2 origin = player != null ? (Vector2)player.transform.position : (Vector2)roomCenter;
        Color white = new Color(0.85f, 0.95f, 1f);

        // GC 와 긴장감을 멈춘다
        foreach (GarbageCollector gc in FindObjectsByType<GarbageCollector>(FindObjectsSortMode.None))
        {
            gc.StopAllCoroutines();
            foreach (AudioSource source in gc.GetComponents<AudioSource>()) source.Stop();
            foreach (Transform drone in gc.drones)
            {
                if (drone == null) continue;
                AudioSource hum = drone.GetComponent<AudioSource>();
                if (hum != null) hum.Stop(); // 드론 비행음도 끈다
            }
            gc.enabled = false;
        }
        Ambience.tension = 0f;
        if (player != null) player.isControlled = false;
        HideHud();

        // 1) 탈출 경로가 열린다
        Say("탈출 경로 확보.");
        Sfx.Play(successClip);
        FirstPersonCamera.Shake(0.8f, 0.6f);
        if (echo != null) echo.RewardPulse(origin);
        for (float r = 0.5f; r <= 10f; r += 0.8f)
        {
            if (echo != null) echo.Flash(origin, r, white, 6f, 1f);
            yield return new WaitForSeconds(0.04f);
        }
        yield return new WaitForSeconds(0.5f);

        // 1-1) 잠깐 정적: 올라가기 전에 혼잣말을 읽을 시간
        Say("끝인가..?");
        yield return new WaitForSeconds(1.6f);

        // 2) 위로 끌려 올라간다 (SpawnDrop 의 반대: 처음엔 천천히, 끝에 확)
        if (ceiling != null) ceiling.SetActive(false);
        Sfx.Play(whooshClip);
        float startFov = cam != null ? cam.fieldOfView : 60f;
        float startPitch = fps != null ? fps.pitch : 0f;
        float nextReveal = 0f;
        for (float t = 0f; t < riseTime; t += Time.deltaTime)
        {
            float k = t / riseTime;
            float ease = k * k * k;
            if (fps != null)
            {
                fps.extraHeight = riseHeight * ease;
                fps.pitch = Mathf.Lerp(startPitch, -70f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 2.5f))); // 발밑으로 멀어지는 방을 내려다본다
                fps.extraRoll = 35f * ease + Mathf.Sin(t * 28f) * 2f * k;
            }
            if (cam != null) cam.fieldOfView = Mathf.Lerp(startFov, 140f, ease);
            if (GlitchOverlay.instance != null) GlitchOverlay.instance.dangerLevel = k * 0.6f;
            if (whiteout != null) whiteout.color = new Color(1f, 1f, 1f, Mathf.InverseLerp(0.55f, 1f, k));
            if (echo != null && t >= nextReveal)
            {
                nextReveal = t + 0.15f;
                echo.Flash(origin, 3f + k * 12f, white, 1.2f, 1f); // 아래 방 윤곽이 작아지며 빛난다
            }
            yield return null;
        }
        Say("");
        if (whiteout != null) whiteout.color = Color.white;
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.dangerLevel = 0f;
        yield return new WaitForSeconds(0.4f);
        SceneManager.LoadScene(nextScene);
    }

    // 탈출 순간 화면 글자(조작 안내, 1·2·3 소리, 퀘스트, LOAD, 구역 이름 등)를 전부 지운다. 자막과 흰 화면만 남긴다
    private void HideHud()
    {
        if (echo != null)
        {
            echo.allowFrequency = false; // 매 프레임 소리 표시를 다시 켜지 않게
            echo.useOverload = false;    // LOAD 게이지도
        }
        Transform canvas = subtitle != null ? subtitle.canvas.transform : null;
        if (canvas == null) return;
        foreach (Transform child in canvas)
        {
            if (child == subtitle.transform || (whiteout != null && child == whiteout.transform)) continue;
            child.gameObject.SetActive(false);
        }
    }

    private void Say(string line)
    {
        if (subtitle != null) subtitle.text = line;
    }
}
