using UnityEngine;
using UnityEngine.InputSystem;

// 조작법 창: Tab 을 누르고 있는 동안 보인다
// 튜토리얼에서는 시작하자마자 몇 초 동안 자동으로 보여 준다 (Tab 을 한 번 누르면 자동 표시는 끝)
public class ControlsOverlay : MonoBehaviour
{
    public GameObject panel;
    public float showOnStartSeconds = 0f;
    public float autoShowDelay = 0f;     // 자동 표시를 시작하기 전 기다리는 시간 (시작 독백이 끝난 뒤에 뜨도록)
    public float stuckSeconds = 30f;     // 이 시간 동안 아무 진행이 없으면 힌트 창을 저절로 잠깐 보여 준다 (Tab 을 모르는 사람용)
    public float stuckShowSeconds = 5f;
    private float stuckHideTime;

    private float autoShowTime;
    private float autoHideTime;

    private void Start()
    {
        autoShowTime = Time.time + autoShowDelay;
        ObjectiveList.LastProgressTime = Time.time;
        autoHideTime = showOnStartSeconds > 0f ? autoShowTime + showOnStartSeconds : 0f;
        panel.SetActive(false);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        bool tabHeld = keyboard != null && keyboard.tabKey.isPressed;
        if (keyboard != null && keyboard.tabKey.wasPressedThisFrame) PlaytestLog.Hint();
        if (tabHeld)
        {
            autoHideTime = 0f; // 직접 Tab 을 쓰기 시작하면 자동 표시는 그만
            ObjectiveList.LastProgressTime = Time.time; // 힌트를 직접 봤으면 다시 30초를 센다
        }

        // 막힘 감지: 30초 동안 퀘스트가 하나도 진행되지 않으면 힌트를 5초 보여 주고, 다시 30초를 센다
        if (stuckSeconds > 0f && !StageMonologue.IsReading && Time.time - ObjectiveList.LastProgressTime >= stuckSeconds)
        {
            ObjectiveList.LastProgressTime = Time.time;
            stuckHideTime = Time.time + stuckShowSeconds;
        }
        panel.SetActive(tabHeld || (Time.time >= autoShowTime && Time.time < autoHideTime) || Time.time < stuckHideTime);
    }
}
