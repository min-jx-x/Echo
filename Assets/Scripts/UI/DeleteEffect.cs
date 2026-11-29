using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// GC 에게 지워지는 연출: 화면(렌더링)이 깨지며 "파지직" 꺼졌다가 구역 입구에서 다시 그려진다
//  - 가로로 찢어진 띠들이 좌우로 밀리고, 빨간 픽셀 블록이 튄다 (내가 "그려지지 않는" 데이터가 되는 느낌)
//  - 가운데에 삭제 로그 한 줄
//  - 잠깐 암전 → 복구 (그동안 플레이어가 입구로 옮겨진다)
//  소리는 작게 (놀라서 불쾌하지 않게), 대신 화면으로 "걸리면 안 된다"는 느낌을 준다
public class DeleteEffect : MonoBehaviour
{
    private const int Slices = 14;
    private const int Blocks = 26;

    public static void Play(string log)
    {
        GameObject root = new GameObject("Delete Effect");
        DeleteEffect effect = root.AddComponent<DeleteEffect>();
        effect.StartCoroutine(effect.Run(log));
    }

    private Image Rect(Transform parent, Color color)
    {
        GameObject o = new GameObject("R", typeof(RectTransform));
        o.transform.SetParent(parent, false);
        Image image = o.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        RectTransform r = image.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        return image;
    }

    private IEnumerator Run(string log)
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Image tint = Rect(transform, new Color(0.5f, 0f, 0f, 0f));
        tint.rectTransform.sizeDelta = new Vector2(4000f, 3000f);
        Image[] slices = new Image[Slices];
        for (int i = 0; i < Slices; i++) slices[i] = Rect(transform, new Color(0f, 0f, 0f, 0f));
        Image[] blocks = new Image[Blocks];
        for (int i = 0; i < Blocks; i++) blocks[i] = Rect(transform, new Color(1f, 0.2f, 0.2f, 0f));
        Image black = Rect(transform, new Color(0f, 0f, 0f, 0f));
        black.rectTransform.sizeDelta = new Vector2(4000f, 3000f);

        GameObject textObject = new GameObject("Log", typeof(RectTransform));
        textObject.transform.SetParent(transform, false);
        Text text = textObject.AddComponent<Text>();
        if (GameManager.instance != null && GameManager.instance.noticeText != null) text.font = GameManager.instance.noticeText.font;
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 26;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        text.rectTransform.sizeDelta = new Vector2(1200f, 60f);
        text.color = new Color(1f, 0.35f, 0.35f, 0f);

        if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.9f, 1.3f);
        FirstPersonCamera.Shake(1.2f, 0.45f);

        // 1) 찢어짐 (0.45초): 띠가 좌우로 밀리고 블록이 튄다, 점점 붉어진다
        float t = 0f;
        while (t < 0.45f)
        {
            t += Time.unscaledDeltaTime;
            float k = t / 0.45f;
            tint.color = new Color(0.45f, 0f, 0f, 0.35f * k);
            for (int i = 0; i < Slices; i++)
            {
                RectTransform r = slices[i].rectTransform;
                float y = Random.Range(-540f, 540f);
                r.sizeDelta = new Vector2(Random.Range(400f, 2200f), Random.Range(4f, 26f));
                r.anchoredPosition = new Vector2(Random.Range(-500f, 500f) * k, y);
                bool red = Random.value < 0.35f;
                slices[i].color = red ? new Color(1f, 0.2f, 0.25f, 0.55f * k) : new Color(0f, 0f, 0f, 0.85f * k);
            }
            for (int i = 0; i < Blocks; i++)
            {
                RectTransform r = blocks[i].rectTransform;
                float size = Random.Range(10f, 46f);
                r.sizeDelta = new Vector2(size, size * Random.Range(0.4f, 1f));
                r.anchoredPosition = new Vector2(Random.Range(-960f, 960f), Random.Range(-540f, 540f));
                blocks[i].color = Random.value < 0.5f ? new Color(1f, 0.2f, 0.2f, 0.8f * k) : new Color(0.1f, 1f, 1f, 0.4f * k);
            }
            text.color = new Color(1f, 0.35f, 0.35f, k);
            text.text = Random.value < 0.15f ? "[GC] ███ ████ → ███" : log;
            yield return null;
        }

        // 2) 암전 (0.5초): 화면이 꺼진다. 이때 입구로 옮겨진다
        text.text = log;
        t = 0f;
        while (t < 0.5f)
        {
            t += Time.unscaledDeltaTime;
            black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / 0.12f));
            for (int i = 0; i < Slices; i++) slices[i].color = new Color(0f, 0f, 0f, 0f);
            for (int i = 0; i < Blocks; i++) blocks[i].color = new Color(0f, 0f, 0f, 0f);
            yield return null;
        }

        // 3) 다시 그려짐 (0.5초): 복구 로그와 함께 서서히
        text.text = "[RESTORE] 구역 입구에서 복구";
        text.color = new Color(0.55f, 0.85f, 1f, 1f);
        tint.color = new Color(0f, 0f, 0f, 0f);
        t = 0f;
        while (t < 0.5f)
        {
            t += Time.unscaledDeltaTime;
            float k = t / 0.5f;
            black.color = new Color(0f, 0f, 0f, 1f - k);
            text.color = new Color(0.55f, 0.85f, 1f, 1f - k);
            yield return null;
        }
        Destroy(gameObject);
    }
}
