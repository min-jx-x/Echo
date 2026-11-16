using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 이야기 문장을 한 줄씩 보여 준다 (도입, 엔딩)
// 글자가 타자 치듯 하나씩 나타나고, Enter / Space 를 누르면
//   - 아직 글자가 나오는 중이면: 그 줄을 바로 다 보여 주고
//   - 다 나왔으면: 다음 줄로 넘어간다
// 마지막 줄 다음에는 nextScene 으로 이동한다
public class StorySequence : MonoBehaviour
{
    [TextArea] public string[] lines;   // 보여 줄 문장들
    public Text lineText;               // 문장이 나오는 글자
    public Text promptText;             // "Enter" 안내
    public string nextScene;            // 다 보여 준 뒤 이동할 씬
    public bool playOnStart = true;     // 씬이 시작되자마자 보여 줄지 (타이틀에서는 false)
    public float charsPerSecond = 26f;  // 글자가 나타나는 속도
    public Color normalColor = new Color(0.92f, 0.92f, 1f);
    public Color systemColor = new Color(0.35f, 1f, 0.6f); // "[" 로 시작하는 줄 = 시스템 메시지 (초록, 빠르게, 글리치)

    private int index = -1;
    private float shownChars;
    private bool playing;
    private int startFrame;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        lineText.text = "";
        if (promptText != null)
        {
            promptText.text = "";
        }

        if (playOnStart)
        {
            Begin();
        }
    }

    public void Begin()
    {
        playing = true;
        startFrame = Time.frameCount; // 시작한 프레임의 키 입력은 무시 (타이틀에서 누른 Enter 가 첫 줄을 건너뛰지 않게)
        index = -1;
        NextLine();
    }

    private void Update()
    {
        if (!playing)
        {
            return;
        }

        string line = lines[index];
        bool finished = shownChars >= line.Length;

        if (!finished)
        {
            // 시스템 메시지는 빠르게 찍힌다
            float speed = line.StartsWith("[") ? charsPerSecond * 2.5f : charsPerSecond;
            shownChars += speed * Time.deltaTime;
            lineText.text = line.Substring(0, Mathf.Min(line.Length, (int)shownChars));
        }

        if (promptText != null)
        {
            promptText.text = finished ? "Enter" : "";
        }

        Keyboard keyboard = Keyboard.current;
        bool pressed = keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame);
        if (!pressed || Time.frameCount == startFrame)
        {
            return;
        }

        if (!finished)
        {
            shownChars = line.Length;
            lineText.text = line;
        }
        else
        {
            NextLine();
        }
    }

    private void NextLine()
    {
        index++;
        if (index >= lines.Length)
        {
            playing = false;
            if (!string.IsNullOrEmpty(nextScene))
            {
                SceneManager.LoadScene(nextScene);
            }
            return;
        }

        shownChars = 0f;
        lineText.text = "";

        bool isSystem = lines[index].StartsWith("[");
        lineText.color = isSystem ? systemColor : normalColor;
        if (isSystem && GlitchOverlay.instance != null)
        {
            GlitchOverlay.instance.Burst(0.6f, 1f);
        }
    }
}
