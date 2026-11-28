using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 엔딩 컷신: 인트로의 반대. 모니터 속에서 빠져나와 의자에 앉은 시점으로 돌아온다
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

    private IEnumerator Play()
    {
        // 1) 모니터 속(화면 바로 앞)에서 시작해 의자로 빠져나온다. 암전이 걷힌다
        Vector3 inside = Vector3.Lerp(seatPosition, screenPoint, 0.97f);
        Quaternion look = cam.transform.rotation;
        cam.transform.position = inside;
        cam.fieldOfView = 30f;
        screenText.text = "[SYSTEM] Renderer restored.";
        // 마지막 스테이지가 하얗게 번지며 끝났으므로, 하얀 화면에서 시작해 걷힌다
        Color fadeFrom = Color.white;
        blackout.color = fadeFrom;

        float pull = 2.8f;
        for (float t = 0f; t < pull; t += Time.deltaTime)
        {
            float k = t / pull;
            float ease = 1f - (1f - k) * (1f - k) * (1f - k); // 처음엔 확, 끝은 천천히 (인트로의 반대)
            cam.transform.position = Vector3.Lerp(inside, seatPosition, ease);
            cam.transform.rotation = look;
            cam.fieldOfView = Mathf.Lerp(30f, 60f, ease);
            blackout.color = new Color(fadeFrom.r, fadeFrom.g, fadeFrom.b, 1f - Mathf.InverseLerp(0f, 0.5f, k));
            if (GlitchOverlay.instance != null) GlitchOverlay.instance.dangerLevel = 1f - k;
            yield return null;
        }
        blackout.color = new Color(0f, 0f, 0f, 0f);
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.dangerLevel = 0f;

        // 2) 아침. 모니터에 빌드 성공
        yield return Say("...돌아왔다.", 2f);
        if (successClip != null) AudioSource.PlayClipAtPoint(successClip, cam.transform.position);
        yield return TypeScreen("[SYSTEM] Renderer restored.\n> Build succeeded.  0 errors, 0 warnings\n", 1.2f);
        if (GameProgress.MemosFound >= GameProgress.MemoCount) yield return Say("메모를 전부 찾았다. ...마감 사흘 전의 나에게, 수고했다.", 3f);
        yield return Say("창밖이 밝아 온다. 빌드는 성공했다.", 2.5f);

        // 3) 완성된 게임의 제목과 만든 사람
        yield return TypeScreen("[SYSTEM] Renderer restored.\n> Build succeeded.  0 errors, 0 warnings\n> Hidden memos: " + GameProgress.MemosFound + " / " + GameProgress.MemoCount
            + "\n> Claps: " + PlaytestLog.totalClaps + "   Time: " + Mathf.FloorToInt(PlaytestLog.totalTime / 60f) + ":" + Mathf.FloorToInt(PlaytestLog.totalTime % 60f).ToString("00")
            + "\n\n        E C H O\n\n   " + credit, 1.5f);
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
