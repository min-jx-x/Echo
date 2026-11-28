using UnityEngine;
using UnityEngine.UI;

// 첫 스테이지 전용: 독백이 끝난 뒤 첫 손뼉을 칠 때까지 화면 가운데 아래에 "클릭  손뼉"을 천천히 깜빡인다
// (어두운 곳에 떨어져서 무엇을 해야 할지 모르는 사람용. 한 번 치면 사라지고 다시 안 나온다)
public class FirstClapPrompt : MonoBehaviour
{
    public Text label;
    public EchoSystem echo;
    private float startTime;
    private bool done;

    private void Start()
    {
        startTime = Time.time;
        label.color = new Color(1f, 1f, 1f, 0f);
    }

    private void Update()
    {
        if (done || label == null || echo == null) return;
        if (echo.LastClapTime > startTime)
        {
            done = true;
            label.gameObject.SetActive(false);
            return;
        }
        bool waiting = StageMonologue.IsReading || Time.time - startTime < 1f;
        float alpha = waiting ? 0f : 0.45f + 0.35f * Mathf.Sin(Time.time * 3f);
        label.color = new Color(1f, 1f, 1f, alpha);
    }
}
