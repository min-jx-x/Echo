using UnityEngine;
using UnityEngine.InputSystem;

// 타이틀 화면: Enter 를 누르면 제목을 숨기고 도입 이야기를 시작한다
public class TitleScreen : MonoBehaviour
{
    public GameObject titlePanel;   // 제목, 이름·학번, "Enter: 시작"
    public StorySequence intro;     // 도입 이야기 (끝나면 첫 스테이지로)
    public AudioClip startClip;     // Enter: 시작 차임
    public TitleEmblem emblem;      // Enter 를 누르면 손뼉 파동처럼 퍼진다

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (titlePanel.activeSelf && keyboard != null && keyboard.enterKey.wasPressedThisFrame)
        {
            if (emblem != null) emblem.Burst(); // 제목 판을 끄기 전에 (엠블럼을 캔버스로 옮긴다)
            titlePanel.SetActive(false);
            Sfx.Play(startClip);
            GameProgress.Reset(); // 새 게임: 숨은 메모 기록 초기화
            PlaytestLog.NewGame();
            intro.Begin();
        }
    }
}
