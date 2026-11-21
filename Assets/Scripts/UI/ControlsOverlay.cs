using UnityEngine;
using UnityEngine.InputSystem;

// 조작법 창: Tab 을 누르고 있는 동안 보인다
// 튜토리얼에서는 시작하자마자 몇 초 동안 자동으로 보여 준다 (Tab 을 한 번 누르면 자동 표시는 끝)
public class ControlsOverlay : MonoBehaviour
{
    public GameObject panel;
    public float showOnStartSeconds = 0f;
    public float autoShowDelay = 0f;     // 자동 표시를 시작하기 전 기다리는 시간 (시작 독백이 끝난 뒤에 뜨도록)

    private float autoShowTime;
    private float autoHideTime;

    private void Start()
    {
        autoShowTime = Time.time + autoShowDelay;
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
        }
        panel.SetActive(tabHeld || (Time.time >= autoShowTime && Time.time < autoHideTime));
    }
}
