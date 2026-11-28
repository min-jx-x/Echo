using UnityEngine;
using UnityEngine.UI;

// 글자를 delay 초 뒤에 서서히 나타나게 하고, 그대로 남겨 둔다 (스테이지 팁 한 줄)
public class DelayedFadeIn : MonoBehaviour
{
    public Text target;
    public float delay = 4.8f;      // 시작 독백이 끝난 뒤
    public float fadeTime = 1f;

    private float targetAlpha;
    private float elapsed;

    private void Start()
    {
        targetAlpha = target.color.a;
        SetAlpha(0f);
    }

    private void Update()
    {
        if (elapsed > delay + fadeTime)
        {
            return;
        }
        elapsed += Time.deltaTime;
        SetAlpha(targetAlpha * Mathf.Clamp01((elapsed - delay) / fadeTime));
    }

    private void SetAlpha(float alpha)
    {
        Color color = target.color;
        color.a = alpha;
        target.color = color;
    }
}
