using UnityEngine;
using UnityEngine.UI;

// 스테이지 제목 카드: 시작할 때 화면 가운데에 "STAGE 3 / 꺾이는 소리"가 떴다가 사라진다
// 스테이지마다 소리의 다른 성질을 쓴다는 것을 한눈에 보여 준다
public class TitleCard : MonoBehaviour
{
    public Text text;
    public float delay = 0.6f;
    public float fadeIn = 0.5f;
    public float hold = 1.8f;
    public float fadeOut = 0.8f;

    private float startTime;
    private Color baseColor;

    private void Start()
    {
        startTime = Time.time;
        baseColor = text.color;
        SetAlpha(0f);
    }

    private void Update()
    {
        float t = Time.time - startTime - delay;
        float alpha;
        if (t < 0f) alpha = 0f;
        else if (t < fadeIn) alpha = t / fadeIn;
        else if (t < fadeIn + hold) alpha = 1f;
        else if (t < fadeIn + hold + fadeOut) alpha = 1f - (t - fadeIn - hold) / fadeOut;
        else { SetAlpha(0f); enabled = false; return; }
        SetAlpha(alpha);
        text.rectTransform.localScale = Vector3.one * (1f + 0.04f * Mathf.Clamp01(t / (fadeIn + hold + fadeOut))); // 아주 천천히 다가온다
    }

    private void SetAlpha(float alpha)
    {
        Color c = baseColor;
        c.a = baseColor.a * alpha;
        text.color = c;
    }
}
