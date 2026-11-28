using UnityEngine;
using UnityEngine.UI;

// 화면 글리치: 가끔 화면이 지직거린다 ("게임 속 세계가 버그로 망가지고 있다"는 느낌)
//  - 색 띠: 가로로 얇은 청록/자홍 띠가 번쩍인다
//  - 픽셀 깨짐: 작은 사각 블록들이 여기저기 튄다
//  - 화면 끊김: 카메라 화면이 위아래로 아주 조금 튀었다 돌아온다
// - 평소에는 아주 드물게
// - 위험할수록 자주 (GC 경고, 컷신이 dangerLevel 을 올린다)
// - 게임 오버, 시스템 문구 같은 순간에는 Burst() 로 직접 크게 일으킨다
public class GlitchOverlay : MonoBehaviour
{
    public static GlitchOverlay instance; // 어디서든 Burst() 를 부를 수 있게 (씬마다 하나)

    public Image[] bars;                  // 번쩍이는 색 띠들
    public Image[] blocks;                // 픽셀이 깨진 듯한 작은 블록들
    public Camera[] cameras;              // 위아래로 튀게 할 카메라들
    public float jitterAmount = 0.006f;   // 화면이 튀는 정도 (화면 높이 대비 비율, 작을수록 약하게)
    public float baseChancePerSecond = 0.15f;  // 평소 1초당 글리치가 일어날 확률 (약 7초에 한 번)
    public float dangerChancePerSecond = 3f;   // 위험도 1일 때 더해지는 확률

    public bool burstOnStart;             // 씬이 시작될 때 한 번 번쩍일지 (스테이지에 "로딩"되는 느낌)

    [HideInInspector] public float dangerLevel; // 0 ~ 1, GC 경고와 컷신이 정한다

    private static readonly Color[] GlitchColors =
    {
        new Color(0.2f, 1f, 1f),   // 청록
        new Color(1f, 0.2f, 0.9f), // 자홍
        new Color(1f, 1f, 1f),     // 흰색
    };

    private float burstTimer;
    private float strength;
    private Rect[] baseRects; // 카메라의 원래 화면 영역

    private void Awake()
    {
        instance = this;

        baseRects = new Rect[cameras != null ? cameras.Length : 0];
        for (int i = 0; i < baseRects.Length; i++)
        {
            baseRects[i] = cameras[i].rect;
        }

        HideBars();
    }

    private void Start()
    {
        if (burstOnStart)
        {
            Burst(0.3f, 0.7f);
        }
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    // duration 동안 글리치를 일으킨다. power 가 클수록 띠가 많고 진하다
    public void Burst(float duration, float power = 1f)
    {
        burstTimer = Mathf.Max(burstTimer, duration);
        strength = Mathf.Max(strength, power);
    }

    private void Update()
    {
        if (burstTimer > 0f)
        {
            burstTimer -= Time.deltaTime;
            Flicker();
            if (burstTimer <= 0f)
            {
                strength = 0f;
                HideBars();
            }
            return;
        }

        float chance = (baseChancePerSecond + dangerLevel * dangerChancePerSecond) * Time.deltaTime;
        if (Random.value < chance)
        {
            Burst(Random.Range(0.06f, 0.18f), 0.4f + dangerLevel * 0.6f);
        }
    }

    // 매 프레임 띠, 블록, 화면 위치를 무작위로 바꾼다
    private void Flicker()
    {
        // 화면 끊김: 카메라 화면 전체가 위아래로 살짝 튄다 (프레임마다 튀거나 제자리)
        for (int i = 0; i < baseRects.Length; i++)
        {
            Rect rect = baseRects[i];
            if (Random.value < 0.5f)
            {
                rect.y += Random.Range(-jitterAmount, jitterAmount) * (0.5f + strength);
            }
            cameras[i].rect = rect;
        }

        // 픽셀 깨짐: 작은 사각 블록들
        foreach (Image block in blocks)
        {
            bool show = Random.value < 0.2f + strength * 0.3f;
            block.enabled = show;
            if (!show)
            {
                continue;
            }

            RectTransform rect = block.rectTransform;
            Vector2 anchor = new Vector2(Random.value, Random.value);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            float size = Random.Range(12f, 50f);
            rect.sizeDelta = new Vector2(size * Random.Range(1f, 4f), size); // 가로로 긴 블록이 더 "깨진" 느낌

            Color color = Random.value < 0.5f ? new Color(0f, 0f, 0f) : GlitchColors[Random.Range(0, GlitchColors.Length)];
            color.a = Random.Range(0.15f, 0.35f + strength * 0.25f);
            block.color = color;
        }

        foreach (Image bar in bars)
        {
            bool show = Random.value < 0.35f + strength * 0.4f;
            bar.enabled = show;
            if (!show)
            {
                continue;
            }

            RectTransform rect = bar.rectTransform;
            float y = Random.value;
            float height = Random.Range(0.005f, 0.03f + strength * 0.05f);
            rect.anchorMin = new Vector2(0f, y);
            rect.anchorMax = new Vector2(1f, Mathf.Min(1f, y + height));
            rect.anchoredPosition = new Vector2(Random.Range(-40f, 40f) * strength, 0f);

            Color color = GlitchColors[Random.Range(0, GlitchColors.Length)];
            color.a = Random.Range(0.08f, 0.2f + strength * 0.25f);
            bar.color = color;
        }
    }

    // 글리치를 끝내고 원래대로 돌려놓는다
    private void HideBars()
    {
        foreach (Image bar in bars)
        {
            bar.enabled = false;
        }

        foreach (Image block in blocks)
        {
            block.enabled = false;
        }

        for (int i = 0; i < baseRects.Length; i++)
        {
            cameras[i].rect = baseRects[i];
        }
    }
}
