using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 엔딩 컷신: 인트로의 반대. 모니터가 나를 뱉어내 의자로 떨어진다
// 실습실에는 아침 햇살, 모니터에는 "Build succeeded" 와 완성된 게임의 제목, 만든 사람
public class EndingCutscene : MonoBehaviour
{
    public Camera cam;
    public Vector3 seatPosition;        // 의자에 앉은 눈 위치 (돌아올 곳)
    public Vector3 screenPoint;         // 모니터 화면 가운데 (빠져나오는 곳)
    public Text screenText;
    public Text subtitle;
    public Image blackout;
    public string credit;               // 모니터에 마지막으로 뜨는 이름 · 학번
    public string nextScene;
    public AudioClip successClip;       // AI 효과음 (없으면 무음)
    public AudioClip whooshClip;        // 모니터가 뱉어낼 때 바람 소리
    public AudioClip thudClip;          // 의자로 떨어질 때 쿵
    public AudioClip clapClip;          // 마지막에 습관처럼 쳐 보는 손뼉

    private bool leaving;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        StartCoroutine(Play());
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
        {
            Leave();
        }
    }

    private const string Clock = "[ 06:12 AM ]\n"; // 모니터 구석 시계: 인트로 03:00 → 밤새 갇혀 있었다

    private IEnumerator Play()
    {
        // 1) 모니터가 나를 뱉어낸다: 하얀 화면 속, 화면 바로 앞에서 → 의자 뒤까지 확 튕겨 나왔다가 → 의자로 쿵
        Vector3 inside = Vector3.Lerp(seatPosition, screenPoint, 0.97f);
        Vector3 away = seatPosition - screenPoint;
        Vector3 overshoot = seatPosition + away.normalized * 0.35f + Vector3.back * 0.25f; // 의자보다 살짝 뒤, 살짝 위 (-Z 가 위)
        Quaternion look = cam.transform.rotation;
        cam.transform.position = inside;
        cam.fieldOfView = 140f;
        screenText.text = Clock + "[SYSTEM] Ejecting user...";
        blackout.color = Color.white;
        yield return new WaitForSeconds(0.35f);

        if (whooshClip != null) AudioSource.PlayClipAtPoint(whooshClip, cam.transform.position, 0.8f);
        float spit = 0.55f;
        for (float t = 0f; t < spit; t += Time.deltaTime)
        {
            float k = t / spit;
            float ease = 1f - (1f - k) * (1f - k) * (1f - k) * (1f - k); // 확 튀어나온다
            cam.transform.position = Vector3.Lerp(inside, overshoot, ease);
            cam.transform.rotation = look * Quaternion.Euler(0f, 0f, 25f * (1f - ease));
            cam.fieldOfView = Mathf.Lerp(140f, 60f, ease);
            blackout.color = new Color(1f, 1f, 1f, 1f - Mathf.InverseLerp(0f, 0.6f, k));
            if (GlitchOverlay.instance != null) GlitchOverlay.instance.dangerLevel = 1f - k;
            yield return null;
        }
        // 의자로 떨어진다
        for (float t = 0f; t < 0.18f; t += Time.deltaTime)
        {
            float k = t / 0.18f;
            cam.transform.position = Vector3.Lerp(overshoot, seatPosition, k * k);
            yield return null;
        }
        cam.transform.position = seatPosition;
        cam.transform.rotation = look;
        cam.fieldOfView = 60f;
        blackout.color = new Color(0f, 0f, 0f, 0f);
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.dangerLevel = 0f;
        if (thudClip != null) AudioSource.PlayClipAtPoint(thudClip, cam.transform.position);
        screenText.text = Clock + "[SYSTEM] Renderer restored.";
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            float amount = 0.06f * (1f - t / 0.45f);
            cam.transform.position = seatPosition + (Vector3)Random.insideUnitCircle * amount + Vector3.forward * amount * Random.Range(-1f, 1f);
            yield return null;
        }
        cam.transform.position = seatPosition;
        yield return new WaitForSeconds(0.6f);

        // 2) 아침. 모니터에 빌드 성공
        yield return Say("...돌아왔다.", 2f);
        if (successClip != null) AudioSource.PlayClipAtPoint(successClip, cam.transform.position);
        yield return TypeScreen(Clock + "[SYSTEM] Renderer restored.\n> Build succeeded.  0 errors, 0 warnings\n", 1.2f);
        // (메모를 다 찾았는지는 모니터의 Hidden memos 줄로 보여 준다. 대사로는 말하지 않는다)
        yield return Say("꿈이었을까.", 2.2f);

        // 3) 완성된 게임의 제목과 만든 사람
        yield return TypeScreen(Clock + "[SYSTEM] Renderer restored.\n> Build succeeded.  0 errors, 0 warnings\n> Hidden memos: " + GameProgress.MemosFound + " / " + GameProgress.MemoCount
            + "\n> Claps: " + PlaytestLog.totalClaps + "   Time: " + Mathf.FloorToInt(PlaytestLog.totalTime / 60f) + ":" + Mathf.FloorToInt(PlaytestLog.totalTime % 60f).ToString("00")
            + "\n\n        E C H O\n\n   " + credit, 1.5f);

        // 3-1) 이상한 경험의 여운: 습관처럼 손뼉을 한 번 쳐 본다. 실습실은 그냥 실습실이다
        yield return new WaitForSeconds(1.2f);
        if (clapClip != null) AudioSource.PlayClipAtPoint(clapClip, cam.transform.position, 0.7f);
        yield return new WaitForSeconds(0.9f);
        yield return Say("...손바닥이 아직 얼얼하다.", 2.8f);

        // 3-2) 진짜 마지막 인사
        yield return new WaitForSeconds(0.5f);
        yield return Say("플레이해 주셔서 감사합니다", 3.5f);

        // 4) 암전 → 타이틀
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            blackout.color = new Color(0f, 0f, 0f, t / 1.2f);
            yield return null;
        }
        Leave();
    }

    private IEnumerator Say(string line, float seconds)
    {
        subtitle.text = line;
        yield return new WaitForSeconds(seconds);
        subtitle.text = "";
    }

    // 앞부분은 그대로 두고 새로 늘어난 글자만 한 글자씩 친다
    private IEnumerator TypeScreen(string full, float seconds)
    {
        int start = Mathf.Min(screenText.text.Length, full.Length);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            int count = start + Mathf.FloorToInt((full.Length - start) * (t / seconds));
            screenText.text = full.Substring(0, count);
            yield return null;
        }
        screenText.text = full;
    }

    private void Leave()
    {
        if (leaving)
        {
            return;
        }
        leaving = true;
        SceneManager.LoadScene(nextScene);
    }
}
