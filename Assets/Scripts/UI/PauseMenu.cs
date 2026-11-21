using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 일시정지 메뉴 (스테이지에서 Esc): 게임이 멈추고 키보드로 고른다
//  W/S 또는 ↑↓ 이동 · A/D 또는 ←→ 값 조절 · Enter/Space 선택 · Esc 닫기
//  계속하기 / 이 스테이지 다시 시작 / 소리 크기 / 마우스 감도 / 화면(전체·창) / 게임 종료
//  소리 크기와 감도는 PlayerPrefs 에 저장되어 다음 실행에도 유지된다
public class PauseMenu : MonoBehaviour
{
    public static PauseMenu instance;
    public static bool IsPaused;
    public static float SensitivityScale = 1f;

    public GameObject panel;
    public Text text;

    private int index;
    private static readonly string[] Items = { "계속하기", "이 스테이지 다시 시작", "소리 크기", "마우스 감도", "화면", "게임 종료" };

    private void Awake()
    {
        instance = this;
        IsPaused = false;
        AudioListener.volume = PlayerPrefs.GetFloat("echo_volume", 1f);
        SensitivityScale = PlayerPrefs.GetFloat("echo_sensitivity", 1f);
        if (panel != null) panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            Resume(); // 씬이 바뀔 때 멈춘 상태가 남지 않게
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            if (IsPaused) Resume(); else Pause();
            return;
        }
        if (!IsPaused)
        {
            return;
        }

        if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame) index = (index + Items.Length - 1) % Items.Length;
        if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame) index = (index + 1) % Items.Length;
        int adjust = (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame ? 1 : 0)
                   - (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame ? 1 : 0);
        if (adjust != 0 && index == 2)
        {
            AudioListener.volume = Mathf.Clamp01(Mathf.Round((AudioListener.volume + adjust * 0.1f) * 10f) / 10f);
            PlayerPrefs.SetFloat("echo_volume", AudioListener.volume);
        }
        if (adjust != 0 && index == 3)
        {
            SensitivityScale = Mathf.Clamp(Mathf.Round((SensitivityScale + adjust * 0.1f) * 10f) / 10f, 0.3f, 2f);
            PlayerPrefs.SetFloat("echo_sensitivity", SensitivityScale);
        }
        if (adjust != 0 && index == 4)
        {
            ToggleFullscreen();
        }
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
        {
            switch (index)
            {
                case 0: Resume(); return;
                case 1: Resume(); PlaytestLog.Restart(); SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); return;
                case 4: ToggleFullscreen(); break;
                case 5: Quit(); return;
            }
        }
        Render();
    }

    private void Pause()
    {
        IsPaused = true;
        index = 0;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        if (panel != null)
        {
            panel.SetActive(true);
            panel.transform.SetAsLastSibling(); // 다른 UI 보다 위에 보이게
        }
        Render();
    }

    private void Resume()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (panel != null) panel.SetActive(false);
    }

    private void Render()
    {
        if (text == null) return;
        System.Text.StringBuilder builder = new System.Text.StringBuilder();
        for (int i = 0; i < Items.Length; i++)
        {
            string label = Items[i];
            if (i == 2) label += "     <  " + Mathf.RoundToInt(AudioListener.volume * 100f) + "%  >";
            if (i == 3) label += "     <  " + SensitivityScale.ToString("0.0") + "  >";
            if (i == 4) label += "     <  " + (Screen.fullScreen ? "전체 화면" : "창 모드") + "  >";
            builder.Append(i == index ? "<color=#ffe27a>>  " + label + "</color>" : "<color=#ffffffaa>    " + label + "</color>");
            builder.Append('\n');
        }
        builder.Append("\n<size=20><color=#ffffff66>W/S 이동  ·  A/D 조절  ·  Enter 선택  ·  Esc 닫기</color></size>");
        text.text = builder.ToString();
    }

    // 전체 화면 ↔ 창 모드 (창 모드는 1280 x 720)
    private void ToggleFullscreen()
    {
        if (Screen.fullScreen)
        {
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        }
        else
        {
            Resolution native = Screen.currentResolution;
            Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
        }
        fullscreenPending = 2; // 바뀐 상태는 다음 프레임에 반영되므로 잠시 뒤 다시 그린다
    }

    private int fullscreenPending;

    private void LateUpdate()
    {
        if (fullscreenPending > 0 && --fullscreenPending == 0 && IsPaused) Render();
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
