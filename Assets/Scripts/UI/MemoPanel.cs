using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 메모 창: 숨은 메모를 찾으면 화면 아래쪽에 종이처럼 잠깐 떴다가 사라진다
public class MemoPanel : MonoBehaviour
{
    public CanvasGroup group;
    public Text text;
    public float showSeconds = 5f;

    private Coroutine routine;

    private void Start()
    {
        group.alpha = 0f;
    }

    public void Show(string message)
    {
        text.text = message;
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Play());
    }

    private IEnumerator Play()
    {
        for (float t = 0f; t < 0.3f; t += Time.deltaTime) { group.alpha = t / 0.3f; yield return null; }
        group.alpha = 1f;
        yield return new WaitForSeconds(showSeconds);
        for (float t = 0f; t < 0.6f; t += Time.deltaTime) { group.alpha = 1f - t / 0.6f; yield return null; }
        group.alpha = 0f;
    }
}
