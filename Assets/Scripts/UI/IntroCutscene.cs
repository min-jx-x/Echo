using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 인트로 컷신: 조명이 켜진 새벽 실습실 → 빌드 진행 → 렌더러 크래시 → 모니터 속으로 빨려 들어감
// 카메라는 플레이어의 눈 (책상 앞 의자에 앉아 모니터를 보는 1인칭). 조작은 없고 Enter/Space/Esc 로 건너뛸 수 있다
public class IntroCutscene : MonoBehaviour
{
    public Camera cam;
    public Vector3 screenPoint;          // 모니터 화면 가운데 (빨려 들어가는 목표)
    public Text screenText;              // 모니터에 나오는 빌드 로그
    public Image screenBackground;       // 모니터 화면 바탕
    public Text subtitle;                // 화면 아래 독백
    public Image blackout;               // 마지막에 화면을 덮는 검은 판
    public Light[] roomLights;           // 천장 조명 (크래시 때 깜빡이다 꺼진다)
    public Light screenLight;            // 모니터 빛
    public string nextScene;
    public AudioClip crashClip;          // AI 효과음 (없으면 무음)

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
            Leave(); // 건너뛰기
        }
    }

    private const string Clock = "[ 03:00 AM ]\n"; // 모니터 구석 시계 (엔딩에서는 06:12)

    private IEnumerator Play()
    {
        // 1) 빌드 버튼을 누른다
        screenText.text = Clock + "> Build Settings: EchoEscape (Windows x64)\n> Build";
        yield return Say("새벽 3시. 마감 사흘 전.", 2.2f);
        yield return Say("마지막 빌드 버튼을 눌렀다.", 1.5f);

        // 2) 빌드 진행 (약 4초)
        string header = Clock + "> Build Settings: EchoEscape (Windows x64)\n> Compiling scripts ............ done\n> Baking echo outlines ......... done\n";
        subtitle.text = "이번엔 제발 한 번에...";
        float duration = 4f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            int percent = Mathf.Min(97, Mathf.FloorToInt(t / duration * 100f));
            int filled = percent / 5;
            screenText.text = header + "> Building scenes " + Mathf.Min(5, percent / 19) + " / 5\n\n["
                + new string('#', filled) + new string('-', 20 - filled) + "]  " + percent + "%";
            yield return null;
        }
        subtitle.text = "";
        yield return new WaitForSeconds(0.8f); // 97% 에서 멈춘다

        // 3) 크래시: 화면이 빨개지고 조명이 깜빡인다
        if (crashClip != null) AudioSource.PlayClipAtPoint(crashClip, cam.transform.position);
        MusicPlayer.Request(null, 0f, 0.25f); // 크래시: 타이틀 음악이 뚝 끊긴다
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.5f, 1f);
        screenBackground.color = new Color(0.35f, 0.02f, 0.04f);
        screenLight.color = new Color(1f, 0.25f, 0.25f);
        string error = "[ERROR] Renderer crashed.\n\nNullReferenceException:\n  RenderPipeline.Execute()\n  at EchoEscape.Build()";
        subtitle.text = "...어?";
        for (float t = 0f; t < 1.8f; t += Time.deltaTime)
        {
            screenText.text = Corrupt(error, t / 1.8f * 0.25f);
            foreach (Light roomLight in roomLights)
            {
                roomLight.enabled = Random.value > 0.35f;
            }
            yield return null;
        }

        // 4) 모니터 속으로 빨려 들어간다: 카메라가 화면으로 다가가고 화각이 좁아지며, 조명이 하나씩 꺼진다
        subtitle.text = "어..어어..!!!";
        Vector3 startPosition = cam.transform.position;
        Vector3 endPosition = Vector3.Lerp(startPosition, screenPoint, 0.97f);
        float startFov = cam.fieldOfView;
        float pull = 2.6f;
        for (float t = 0f; t < pull; t += Time.deltaTime)
        {
            float k = t / pull;
            float ease = k * k * k; // 처음엔 천천히, 끝에 확
            cam.transform.position = Vector3.Lerp(startPosition, endPosition, ease);
            cam.fieldOfView = Mathf.Lerp(startFov, 30f, ease);
            for (int i = 0; i < roomLights.Length; i++)
            {
                roomLights[i].enabled = k < (i + 1f) / (roomLights.Length + 1f) && Random.value > 0.2f;
            }
            screenText.text = Corrupt(error, 0.25f + k * 0.6f);
            if (GlitchOverlay.instance != null) GlitchOverlay.instance.dangerLevel = k;
            blackout.color = new Color(0f, 0f, 0f, Mathf.InverseLerp(0.75f, 1f, k));
            yield return null;
        }

        blackout.color = Color.black;
        subtitle.text = "";
        yield return new WaitForSeconds(0.6f);
        Leave();
    }

    private IEnumerator Say(string line, float seconds)
    {
        subtitle.text = line;
        yield return new WaitForSeconds(seconds);
    }

    // 글자 일부를 깨진 문자로 바꾼다 (amount: 0 ~ 1)
    private static string Corrupt(string text, float amount)
    {
        const string noise = "#@%&*!?/\\|<>01";
        char[] chars = text.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] != '\n' && Random.value < amount)
            {
                chars[i] = noise[Random.Range(0, noise.Length)];
            }
        }
        return new string(chars);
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
