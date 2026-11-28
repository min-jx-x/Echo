using UnityEngine;
using UnityEngine.UI;

// 스테이지가 시작될 때 화면 가운데에 잠깐 떠오르는 한 줄 독백
// holdTime 동안 보였다가 fadeTime 동안 서서히 사라진다 (조작은 막지 않는다)
// eerie(서늘함)가 켜져 있으면: 글자가 가끔 깨지고(글리치), 떨리고, 깜빡인다 → GC 가 나오는 마지막 스테이지용
public class StageMonologue : MonoBehaviour
{
    public Text monologueText;
    public bool eerie;
    public float holdTime = 3.5f;
    public float fadeTime = 1f;
    public float startDelay = 0f;   // 이만큼 기다렸다가 나타난다 (튜토리얼: 조작법 창이 먼저)

    private const string GlitchChars = "#%@&?/";

    private string original;
    private Vector2 basePosition;
    private float elapsed;

    private void Start()
    {
        original = monologueText.text;
        basePosition = monologueText.rectTransform.anchoredPosition;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed < startDelay)
        {
            monologueText.color = new Color(monologueText.color.r, monologueText.color.g, monologueText.color.b, 0f);
            return;
        }
        float shown = elapsed - startDelay;
        float alpha = shown < holdTime ? 1f : 1f - (shown - holdTime) / fadeTime;
        if (alpha <= 0f)
        {
            gameObject.SetActive(false);
            return;
        }

        if (eerie)
        {
            // 가끔 몇 글자가 깨지고 위치가 살짝 튄다
            bool glitch = Random.value < 0.07f;
            monologueText.text = glitch ? Corrupt(original) : original;
            monologueText.rectTransform.anchoredPosition = basePosition + (glitch ? Random.insideUnitCircle * 6f : Vector2.zero);

            // 아주 가끔 확 어두워진다 (깜빡임)
            if (Random.value < 0.04f)
            {
                alpha *= 0.25f;
            }
        }

        Color color = monologueText.color;
        color.a = alpha;
        monologueText.color = color;
    }

    // 문자열의 몇 글자를 무작위 기호로 바꾼다
    private string Corrupt(string text)
    {
        char[] chars = text.ToCharArray();
        for (int i = 0; i < 3; i++)
        {
            int k = Random.Range(0, chars.Length);
            if (chars[k] != ' ' && chars[k] != '\n')
            {
                chars[k] = GlitchChars[Random.Range(0, GlitchChars.Length)];
            }
        }
        return new string(chars);
    }
}
