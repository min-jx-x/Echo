using UnityEngine;
using UnityEngine.InputSystem;

// 타이틀 화면: Enter 를 누르면 제목을 숨기고 도입 이야기를 시작한다
public class TitleScreen : MonoBehaviour
{
    public GameObject titlePanel;   // 제목, 이름·학번, "Enter: 시작"
    public StorySequence intro;     // 도입 이야기 (끝나면 첫 스테이지로)

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (titlePanel.activeSelf && keyboard != null && keyboard.enterKey.wasPressedThisFrame)
        {
            titlePanel.SetActive(false);
            intro.Begin();
        }
    }
}
