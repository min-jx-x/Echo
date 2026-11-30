using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 조작법 창: Tab 을 누르고 있는 동안 보인다
// 튜토리얼에서는 시작하자마자 몇 초 동안 자동으로 보여 준다 (Tab 을 한 번 누르면 자동 표시는 끝)
//
// 막힘 안내: 예전에는 30초 동안 진행이 없으면 힌트 창 전체를 5초 띄웠는데,
// 종합 맵처럼 원래 오래 걸리는 곳에서 30초마다 저절로 떠서 "Tab 이 자꾸 눌린다"는 버그처럼 보였다 (피드백)
// → 이제는 화면 아래에 작게 "[Tab] 힌트" 만 깜빡이고, 같은 퀘스트 단계에서는 한 번만 알린다
public class ControlsOverlay : MonoBehaviour
{
    public GameObject panel;
    public float showOnStartSeconds = 0f;
    public float autoShowDelay = 0f;     // 자동 표시를 시작하기 전 기다리는 시간 (시작 독백이 끝난 뒤에 뜨도록)
    public float stuckSeconds = 30f;     // 이 시간 동안 아무 진행이 없으면 아래 안내 줄의 "Tab 힌트"가 깜빡인다
    public float stuckShowSeconds = 8f;
    private float stuckHideTime;
    private float nudgedForProgress = -1f; // 이 진행 시점에 이미 안내했는지

    private float autoShowTime;
    private float autoHideTime;

    private void Start()
    {
        autoShowTime = Time.time + autoShowDelay;
        ObjectiveList.LastProgressTime = Time.time;
        autoHideTime = showOnStartSeconds > 0f ? autoShowTime + showOnStartSeconds : 0f;
        panel.SetActive(false);
        CreateNudge();
    }

    // 힌트 글이 창 밖으로 넘치지 않게: 본문 높이에 맞춰 창 크기를 늘린다 (힌트가 길어진 단계가 있어서)
    private void FitPanel()
    {
        Transform bodyTransform = panel.transform.Find("Body");
        Text body = bodyTransform != null ? bodyTransform.GetComponent<Text>() : null;
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        if (body == null || panelRect == null) return;
        RectTransform bodyRect = body.rectTransform;
        bodyRect.anchorMin = bodyRect.anchorMax = new Vector2(0.5f, 1f);
        bodyRect.pivot = new Vector2(0.5f, 1f);
        bodyRect.anchoredPosition = new Vector2(0f, -90f);
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.verticalOverflow = VerticalWrapMode.Overflow;
        bodyRect.sizeDelta = new Vector2(1000f, 10f);
        float height = Mathf.Max(60f, body.preferredHeight + 6f);
        bodyRect.sizeDelta = new Vector2(1000f, height);
        panelRect.sizeDelta = new Vector2(1100f, 90f + height + 40f);
    }

    // 막혔을 때: 화면 가운데에 새 글을 띄우지 않고, 화면 아래 조작 안내 줄의 "Tab 힌트" 글자만 색을 바꿔 깜빡인다
    private void CreateNudge()
    {
        Transform canvasTransform = panel != null ? panel.transform.parent : null;
        Transform guideTransform = canvasTransform != null ? canvasTransform.Find("Guide Text") : null;
        guide = guideTransform != null ? guideTransform.GetComponent<Text>() : null;
        if (guide != null)
        {
            guide.supportRichText = true;
            guideBase = guide.text;
        }
    }

    private Text guide;
    private string guideBase;
    private bool guideFlashing;

    private void UpdateGuideFlash(bool flash)
    {
        if (guide == null || string.IsNullOrEmpty(guideBase) || !guideBase.Contains("Tab 힌트")) return;
        if (!flash)
        {
            if (guideFlashing) { guide.text = guideBase; guideFlashing = false; }
            return;
        }
        guideFlashing = true;
        float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
        Color c = Color.Lerp(new Color(1f, 0.85f, 0.4f), new Color(1f, 1f, 1f), k);
        string hex = ColorUtility.ToHtmlStringRGB(c);
        guide.text = guideBase.Replace("Tab 힌트", "<b><color=#" + hex + ">Tab 힌트</color></b>");
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        bool tabHeld = keyboard != null && keyboard.tabKey.isPressed;
        if (keyboard != null && keyboard.tabKey.wasPressedThisFrame) PlaytestLog.Hint();
        if (tabHeld)
        {
            autoHideTime = 0f; // 직접 Tab 을 쓰기 시작하면 자동 표시는 그만
            stuckHideTime = 0f;
            nudgedForProgress = ObjectiveList.LastProgressTime; // 힌트를 직접 봤으면 이 단계에서는 다시 안내하지 않는다
        }

        // 막힘 감지: 같은 퀘스트 단계에서 한 번만
        bool sameStep = Mathf.Approximately(nudgedForProgress, ObjectiveList.LastProgressTime);
        if (stuckSeconds > 0f && !sameStep && !StageMonologue.IsReading && Time.time - ObjectiveList.LastProgressTime >= stuckSeconds)
        {
            nudgedForProgress = ObjectiveList.LastProgressTime;
            stuckHideTime = Time.time + stuckShowSeconds;
        }

        bool showPanel = tabHeld || (Time.time >= autoShowTime && Time.time < autoHideTime);
        panel.SetActive(showPanel);
        if (showPanel) FitPanel(); // 켜진 뒤에 재야 정확하다 (본문이 바뀌어도 맞춰진다)
        UpdateGuideFlash(!tabHeld && Time.time < stuckHideTime);
    }
}
