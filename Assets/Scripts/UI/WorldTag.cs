using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 장치 위에 뜨는 HUD 표시 (사이버 콜아웃)
// 반사판·유리·센서·칸막이의 안내를 화면 가운데가 아니라 그 물체에 선으로 이어 붙여 보여 준다
//  모양: 물체 지점의 작은 마름모 → 45도 사선 → 가로 밑줄 위에 글자 (게임의 얇은 윤곽선 스타일과 같은 선)
//  - 물체를 보고 있을 때만 보인다 (화면 밖이면 숨김: 가장자리를 떠다니면 어지럽다는 피드백)
//  - 물체에 딱 붙어 움직인다 (따로 흔들리지 않는다)
//  - 글자는 빠르게 타자 치듯 나타나고, 처음에 살짝 지지직
//  - 같은 물체에 새 문구가 오면 바꿔 쓴다
public class WorldTag : MonoBehaviour
{
    private static Canvas canvas;
    private static RectTransform canvasRect;
    private static readonly Dictionary<Transform, WorldTag> tags = new Dictionary<Transform, WorldTag>();

    private const float MaxTextWidth = 380f;
    private const float Diagonal = 34f;   // 사선 길이 (가로·세로 각각)

    private Transform target;
    private Vector3 offset;
    private string title;
    private string message;
    private Color color;
    private float startTime;
    private float endTime;
    private float visibility; // 화면 안에 있을 때 1 로 서서히

    private RectTransform rect;
    private CanvasGroup group;
    private Text text;
    private Image node, diagonal, underline, back;
    private RectTransform textRect, backRect, underlineRect;
    private float labelWidth;

    // target 위에 문구를 띄운다. height = 물체 위로 얼마나 띄울지 (이 게임은 -Z 가 위)
    public static void Show(Transform target, string title, string message, Color color, float duration = 2.8f, float height = 0.9f)
    {
        if (target == null) return;
        if (!EnsureCanvas())
        {
            if (GameManager.instance != null) GameManager.instance.ShowNotice(message, color);
            return;
        }

        WorldTag tag;
        if (!tags.TryGetValue(target, out tag) || tag == null)
        {
            tag = Create();
            tags[target] = tag;
            tag.visibility = 0f;
        }
        tag.target = target;
        tag.offset = new Vector3(0f, 0f, -height);
        tag.title = title;
        tag.message = message;
        tag.color = color;
        tag.startTime = Time.unscaledTime;
        tag.endTime = Time.unscaledTime + duration;
        tag.Layout();
        tag.gameObject.SetActive(true);
    }

    private static bool EnsureCanvas()
    {
        if (canvas != null) return true;
        if (ViewCamera() == null) return false;
        GameObject canvasObject = new GameObject("World Tags");
        canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = canvasObject.GetComponent<RectTransform>();
        return true;
    }

    private static Camera cachedCamera; // 매 프레임 카메라를 찾지 않게 (씬이 바뀌면 다시 찾는다)
    private static Camera ViewCamera()
    {
        if (cachedCamera != null) return cachedCamera;
        cachedCamera = FindCamera();
        return cachedCamera;
    }

    private static Camera FindCamera()
    {
        if (FirstPersonCamera.instance != null)
        {
            Camera cam = FirstPersonCamera.instance.GetComponent<Camera>();
            if (cam == null) cam = FirstPersonCamera.instance.GetComponentInChildren<Camera>();
            if (cam != null) return cam;
        }
        return Camera.main;
    }

    private static Image Line(Transform parent, string name)
    {
        GameObject o = new GameObject(name, typeof(RectTransform));
        o.transform.SetParent(parent, false);
        Image image = o.AddComponent<Image>();
        image.raycastTarget = false;
        RectTransform r = o.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = Vector2.zero;
        return image;
    }

    private static WorldTag Create()
    {
        GameObject root = new GameObject("Tag", typeof(RectTransform));
        root.transform.SetParent(canvas.transform, false);
        WorldTag tag = root.AddComponent<WorldTag>();
        tag.rect = root.GetComponent<RectTransform>();
        tag.rect.anchorMin = tag.rect.anchorMax = new Vector2(0.5f, 0.5f);
        tag.rect.pivot = Vector2.zero;
        tag.rect.sizeDelta = Vector2.zero;
        tag.group = root.AddComponent<CanvasGroup>();
        tag.group.blocksRaycasts = false;
        tag.group.interactable = false;

        // 물체 지점: 작은 마름모
        tag.node = Line(root.transform, "Node");
        RectTransform nodeRect = tag.node.rectTransform;
        nodeRect.sizeDelta = new Vector2(7f, 7f);
        nodeRect.anchoredPosition = Vector2.zero;
        nodeRect.localRotation = Quaternion.Euler(0f, 0f, 45f);

        // 사선 (오른쪽 위로 45도)
        tag.diagonal = Line(root.transform, "Diagonal");
        RectTransform diagRect = tag.diagonal.rectTransform;
        diagRect.pivot = new Vector2(0f, 0.5f);
        diagRect.sizeDelta = new Vector2(Diagonal * 1.4142f, 1.5f);
        diagRect.anchoredPosition = Vector2.zero;
        diagRect.localRotation = Quaternion.Euler(0f, 0f, 45f);

        // 글자 뒤 아주 옅은 어둠 (글자만 읽히게. 판처럼 보이지 않게)
        tag.back = Line(root.transform, "Back");
        tag.back.color = new Color(0f, 0.01f, 0.02f, 0.55f);
        tag.backRect = tag.back.rectTransform;
        tag.backRect.pivot = Vector2.zero;

        // 가로 밑줄
        tag.underline = Line(root.transform, "Underline");
        tag.underlineRect = tag.underline.rectTransform;
        tag.underlineRect.pivot = new Vector2(0f, 0.5f);
        tag.underlineRect.anchoredPosition = new Vector2(Diagonal, Diagonal);

        // 글자
        GameObject textObject = new GameObject("Text", typeof(RectTransform));
        textObject.transform.SetParent(root.transform, false);
        tag.text = textObject.AddComponent<Text>();
        if (GameManager.instance != null && GameManager.instance.noticeText != null) tag.text.font = GameManager.instance.noticeText.font;
        if (tag.text.font == null) tag.text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tag.text.fontSize = 21;
        tag.text.lineSpacing = 1.05f;
        tag.text.supportRichText = true;
        tag.text.alignment = TextAnchor.LowerLeft;
        tag.text.horizontalOverflow = HorizontalWrapMode.Wrap;
        tag.text.verticalOverflow = VerticalWrapMode.Overflow;
        tag.text.raycastTarget = false;
        tag.textRect = textObject.GetComponent<RectTransform>();
        tag.textRect.anchorMin = tag.textRect.anchorMax = Vector2.zero;
        tag.textRect.pivot = Vector2.zero;
        tag.textRect.anchoredPosition = new Vector2(Diagonal + 8f, Diagonal + 6f);
        Shadow glow = textObject.AddComponent<Shadow>();
        glow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        glow.effectDistance = new Vector2(1f, -1f);
        return tag;
    }

    private string FullText(int visibleChars)
    {
        string hex = ColorUtility.ToHtmlStringRGB(color);
        string body = visibleChars >= message.Length ? message : message.Substring(0, visibleChars) + "_";
        return "<size=15><color=#" + hex + ">[ " + title + " ]</color></size>\n<color=#DDE7EE>" + body + "</color>";
    }

    private void Layout()
    {
        Color line = new Color(color.r, color.g, color.b, 0.9f);
        node.color = line;
        diagonal.color = line;
        underline.color = line;

        text.text = FullText(message.Length);
        textRect.sizeDelta = new Vector2(MaxTextWidth, 10f);
        float width = Mathf.Min(MaxTextWidth, text.preferredWidth + 4f);
        textRect.sizeDelta = new Vector2(width, 10f);
        Canvas.ForceUpdateCanvases();
        float height = text.preferredHeight;
        textRect.sizeDelta = new Vector2(width, height);
        labelWidth = width + 16f;
        underlineRect.sizeDelta = new Vector2(labelWidth, 1.5f);
        backRect.anchoredPosition = new Vector2(Diagonal, Diagonal + 2f);
        backRect.sizeDelta = new Vector2(labelWidth, height + 10f);
        text.text = FullText(0);
    }

    private void LateUpdate()
    {
        float now = Time.unscaledTime;
        if (target == null || !target.gameObject.activeInHierarchy || now >= endTime)
        {
            gameObject.SetActive(false);
            return;
        }
        Camera cam = ViewCamera();
        if (cam == null) return;

        // 물체를 보고 있을 때만 (카메라 앞 + 화면 안쪽). 밖으로 나가면 서서히 사라진다
        Vector3 screen = cam.WorldToScreenPoint(target.position + offset);
        bool inView = screen.z > 0.2f && screen.x > 0f && screen.x < Screen.width && screen.y > 0f && screen.y < Screen.height;
        visibility = Mathf.MoveTowards(visibility, inView ? 1f : 0f, Time.unscaledDeltaTime * 6f);

        float age = now - startTime;
        int shown = Mathf.Min(message.Length, Mathf.FloorToInt(age * 55f));
        text.text = FullText(shown);
        float alpha = Mathf.Clamp01((endTime - now) / 0.4f) * visibility;
        if (age < 0.15f) alpha *= Random.value > 0.35f ? 1f : 0.3f;
        group.alpha = alpha;
        if (screen.z <= 0.2f) return;

        // 물체에 딱 붙는다. 글자가 오른쪽 화면 밖으로 나가면 왼쪽으로 뒤집는다
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out local);
        local.x = Mathf.Round(local.x);
        local.y = Mathf.Round(local.y);
        bool flip = local.x + Diagonal + labelWidth > canvasRect.rect.width * 0.5f - 20f;
        rect.localScale = new Vector3(1f, 1f, 1f);
        rect.anchoredPosition = local;
        SetSide(flip);
    }

    private bool flipped;
    private void SetSide(bool flip)
    {
        if (flip == flipped) return;
        flipped = flip;
        float s = flip ? -1f : 1f;
        diagonal.rectTransform.localRotation = Quaternion.Euler(0f, 0f, flip ? 135f : 45f);
        underlineRect.pivot = new Vector2(flip ? 1f : 0f, 0.5f);
        underlineRect.anchoredPosition = new Vector2(s * Diagonal, Diagonal);
        backRect.pivot = new Vector2(flip ? 1f : 0f, 0f);
        backRect.anchoredPosition = new Vector2(s * Diagonal, Diagonal + 2f);
        textRect.pivot = new Vector2(flip ? 1f : 0f, 0f);
        textRect.anchoredPosition = new Vector2(s * (Diagonal + 8f), Diagonal + 6f);
    }

    private void OnDestroy()
    {
        if (target != null && tags.ContainsKey(target) && tags[target] == this) tags.Remove(target);
    }
}
