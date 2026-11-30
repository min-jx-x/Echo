using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 작성자 서명 잠금 (종합 맵 마지막 보안)
//
// 의도: 이 게임은 "내가 만들던 게임"이고, 마지막 빌드는 작성자만 승인할 수 있다.
//  게임 안에서 나는 몸도 얼굴도 없고 소리로만 존재한다 (소리를 내야 GC 에게 지워지지 않는다).
//  그래서 작성자 서명도 소리로 한다: 서명은 되찾은 내 학번(끝 4자리)으로 만들어진 세 소리의 순서다.
//   (내부 규칙: 0·3·6·9 = 발 구르기 / 1·4·7 = 손뼉 / 2·5·8 = 손가락 튕기기. 4058 → 손뼉·발·튕기기·튕기기)
//   플레이어에게 이 규칙을 풀게 하지는 않는다. 잠금이 먼저 들려주고, 플레이어는 같은 순서로 따라 친다
//   (숫자 암호로 보이면 "왜 4가 손뼉?"이 되므로 화면에는 작성자 이름·학번과 소리 색·키만 보여 준다)
//  서명 중에는 보안 드론들이 모여든다 (지우지는 않음). 서명이 맞으면 내가 심어 둔 보안 장치가 작성자를 알아보고 꺼진다
//
// 진행: 버튼(잠금)이 서명을 메아리로 한 번 들려준다 → 따라 친다 (1·2·3 으로 바꾸고 클릭, 평소 조작 그대로)
//  순서가 맞아야 하고, 박자는 들려준 것과 비슷하면 된다. 두 번 틀리면 박자는 보지 않고 순서만 본다
// 표시: 버튼 위에 빌드 로그처럼 뜨는 작은 단말 창 (게임의 HUD 표시와 같은 스타일). 소리를 낼 때마다 버튼에서 메아리가 퍼진다
public class SoundLock : MonoBehaviour
{
    public EchoSystem echo;
    public AudioClip tickClip;
    public AudioClip okClip;
    public AudioClip failClip;
    public AudioClip alarmClip;
    public AudioClip droneOffClip; // 보안 드론이 꺼지는 소리 (없으면 소리 없이 꺼진다)   // 서명을 시작하면 울리는 보안 경보 (드론이 모여든다)
    public string authorName = "";
    public string studentId = "";
    public float tolerance = 0.4f;

    public bool Running { get; private set; }
    public bool Passed { get; private set; }

    private SoundFrequency[] notes;
    private float[] times;
    private string digits;

    private ExitButton button;
    private Camera viewCamera;
    private AudioSource voice;
    private int fails;
    private bool listening;
    private float inputStart;
    private int nextIndex;
    private readonly List<int> results = new List<int>();

    // 화면
    private Canvas canvas;
    private RectTransform canvasRect, box, anchorRect, leader;
    private Image node;
    private Text logText, stateText;
    private readonly List<Image> marks = new List<Image>();
    private readonly List<Text> keyTexts = new List<Text>();
    private Color amber = new Color(1f, 0.85f, 0.4f);

    private static SoundFrequency FromDigit(char c)
    {
        int d = c - '0';
        if (d % 3 == 0) return SoundFrequency.Low;
        if (d % 3 == 1) return SoundFrequency.Mid;
        return SoundFrequency.High;
    }

    private void BuildPattern()
    {
        string id = string.IsNullOrEmpty(studentId) ? "4058" : studentId;
        digits = id.Length > 4 ? id.Substring(id.Length - 4) : id;
        notes = new SoundFrequency[digits.Length];
        times = new float[digits.Length];
        float t = 0f;
        for (int i = 0; i < digits.Length; i++)
        {
            notes[i] = FromDigit(digits[i]);
            if (i > 0) t += notes[i] == notes[i - 1] ? 0.55f : 1.0f; // 같은 소리는 빠르게, 바꿀 때는 여유 있게
            times[i] = t;
        }
    }

    private Color ColorOf(SoundFrequency f)
    {
        if (echo == null) return Color.white;
        return f == SoundFrequency.Low ? echo.lowColor : f == SoundFrequency.High ? echo.highColor : echo.midColor;
    }

    private AudioClip ClipOf(SoundFrequency f)
    {
        if (echo == null) return null;
        AudioClip clip = f == SoundFrequency.Low ? echo.humClip : f == SoundFrequency.High ? echo.whistleClip : echo.clapClip;
        return clip != null ? clip : echo.clapClip;
    }

    public void Begin(ExitButton owner)
    {
        if (Running || Passed) return;
        button = owner;
        Running = true;
        BuildPattern();
        if (voice == null)
        {
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
        }
        BuildUi();
        canvas.gameObject.SetActive(true);
        // 보안 경보: 스캔은 멈추고(지우지 않는다) 드론들이 서명하는 곳으로 모여든다 → 압박감은 주되 억울한 삭제는 없다
        GarbageCollector.BeginConverge(transform.position);
        if (alarmClip != null) voice.PlayOneShot(alarmClip, 0.6f);
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.dangerLevel = 0.25f;
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        yield return Type("> 빌드 최종 단계: 작성자 서명 확인\n> 작성자: " + authorName + " · " + studentId);
        while (!Passed)
        {
            // 1) 잠금이 서명을 메아리로 들려준다
            ResetMarks(false);
            stateText.text = "서명을 들려준다. 잘 들어라";
            yield return new WaitForSeconds(0.8f);
            float start = Time.time;
            for (int i = 0; i < notes.Length; i++)
            {
                while (Time.time - start < times[i]) yield return null;
                Speak(notes[i], 1f);
                Mark(i, ColorOf(notes[i]), true);
                keyTexts[i].enabled = true; // 들려준 소리의 키(1·2·3)가 칸 아래 나타난다
            }
            yield return new WaitForSeconds(0.9f);

            // 2) 박자 세 번
            ResetMarks(false);
            for (int c = 3; c >= 1; c--)
            {
                stateText.text = "같은 순서로 서명하라  " + new string('·', c);
                if (tickClip != null) voice.PlayOneShot(tickClip, 0.7f);
                yield return new WaitForSeconds(0.55f);
            }
            stateText.text = "입력 중";

            // 3) 따라 치기
            results.Clear();
            for (int i = 0; i < notes.Length; i++) results.Add(0);
            nextIndex = 0;
            bool orderOnly = fails >= 2;
            float window = tolerance + (fails >= 1 ? 0.15f : 0f);
            float oldCooldown = echo != null ? echo.cooldown : 0.8f;
            bool oldOverload = echo != null && echo.useOverload;
            if (echo != null) { echo.cooldown = 0.2f; echo.useOverload = false; }
            inputStart = Time.time;
            listening = true;
            EchoSystem.PlayerSound += OnPlayerSound;
            float limit = orderOnly ? 8f : times[times.Length - 1] + window + 0.15f;
            while (Time.time - inputStart < limit && nextIndex < notes.Length && !results.Contains(-1))
            {
                if (!orderOnly && Time.time - inputStart > times[nextIndex] + window)
                {
                    results[nextIndex] = -1;
                    Mark(nextIndex, new Color(1f, 0.3f, 0.3f), true);
                    stateText.text = "박자를 놓쳤다";
                }
                yield return null;
            }
            EchoSystem.PlayerSound -= OnPlayerSound;
            listening = false;
            if (echo != null) { echo.cooldown = oldCooldown; echo.useOverload = oldOverload; }

            if (nextIndex >= notes.Length && !results.Contains(-1))
            {
                Passed = true;
                if (okClip != null) voice.PlayOneShot(okClip);
                stateText.text = "";
                // 내가 심어 둔 보안 장치가 작성자를 알아본다
                //  1) 서명 일치 → 2) 시점이 뒤로 돌아 등 뒤에 모여 있던 드론들을 본다 → 3) 충격파와 함께 드론이 꺼지며 떨어진다
                if (GlitchOverlay.instance != null) GlitchOverlay.instance.dangerLevel = 0f;
                yield return Type("> 서명 일치\n> 작성자 확인 중...");
                yield return new WaitForSeconds(0.5f);
                canvas.gameObject.SetActive(false); // 드론을 돌아볼 때는 서명 창을 치운다
                FirstPersonCamera cam = FirstPersonCamera.instance;
                if (cam != null)
                {
                    FirstPersonCamera.Cinematic = true;
                    Vector2 from = cam.transform.position;
                    Vector2 toDrones = (GarbageCollector.ConvergePoint + new Vector2(0f, -3.2f)) - from;
                    float targetYaw = Mathf.Atan2(toDrones.y, toDrones.x) * Mathf.Rad2Deg;
                    float turnTime = 0f;
                    while (turnTime < 1.1f)
                    {
                        turnTime += Time.deltaTime;
                        cam.yaw = Mathf.MoveTowardsAngle(cam.yaw, targetYaw, 200f * Time.deltaTime);
                        cam.pitch = Mathf.MoveTowards(cam.pitch, 12f, 40f * Time.deltaTime); // 떠 있는 드론을 살짝 올려다본다
                        yield return null;
                    }
                }
                yield return new WaitForSeconds(0.3f);
                GarbageCollector.ShutdownClip = droneOffClip;
                GarbageCollector.Converging = false;
                GarbageCollector.ShutDown = true;
                if (echo != null)
                {
                    if (echo.rippleMaterial != null) EchoRipple.Spawn(transform.position, echo.rippleMaterial, new Color(0.45f, 1f, 0.6f), 12f, 4);
                    echo.Emit(transform.position, 120, 1.6f, false, 12f, 2);
                    echo.Flash(transform.position, 14f, new Color(0.45f, 1f, 0.6f), 2f);
                }
                FirstPersonCamera.Shake(1.0f, 0.4f);
                if (GameManager.instance != null) GameManager.instance.ShowNotice("[SECURITY] 작성자 확인  ·  보안 드론 해제", new Color(0.45f, 1f, 0.6f));
                yield return new WaitForSeconds(2.2f); // 드론들이 꺼져 떨어지는 걸 다 보고 나서 탈출
                FirstPersonCamera.Cinematic = false;
            }
            else
            {
                fails++;
                if (failClip != null) voice.PlayOneShot(failClip);
                if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.3f, 0.6f);
                stateText.text = fails >= 2 ? "서명 불일치 · 다시 (이제 순서만 맞으면 된다)" : "서명 불일치 · 다시 들려준다";
                yield return new WaitForSeconds(1.6f);
            }
        }

        canvas.gameObject.SetActive(false);
        Running = false; // GC 는 꺼진 채로 둔다 (Paused 유지)
        if (button != null) button.Press();
    }

    private void OnPlayerSound(SoundFrequency f)
    {
        if (!listening || nextIndex >= notes.Length) return;
        bool orderOnly = fails >= 2;
        float t = Time.time - inputStart;
        float window = tolerance + (fails >= 1 ? 0.15f : 0f);
        if (!orderOnly && Mathf.Abs(t - times[nextIndex]) > window)
        {
            results[nextIndex] = -1; // 너무 이르다
            Mark(nextIndex, new Color(1f, 0.3f, 0.3f), true);
            stateText.text = "박자가 이르다";
            return;
        }
        if (notes[nextIndex] != f)
        {
            results[nextIndex] = -1;
            Mark(nextIndex, new Color(1f, 0.3f, 0.3f), true);
            stateText.text = "다른 소리다";
            return;
        }
        results[nextIndex] = 1;
        Mark(nextIndex, new Color(0.45f, 1f, 0.6f), true);
        Speak(f, 0f); // 맞은 소리는 잠금 쪽에서 메아리로 되돌아온다 (소리는 이미 내가 냈으므로 무음)
        nextIndex++;
    }

    // 잠금이 메아리를 낸다: 그 소리 색으로 버튼에서 파동이 퍼지고 주변이 드러난다
    private void Speak(SoundFrequency f, float volume)
    {
        AudioClip clip = ClipOf(f);
        if (clip != null && volume > 0f) voice.PlayOneShot(clip, volume);
        if (echo == null) return;
        if (echo.rippleMaterial != null) EchoRipple.Spawn(transform.position, echo.rippleMaterial, ColorOf(f), 6f, 1);
        echo.Emit(transform.position, 36, 0.7f);
        echo.Flash(transform.position, 1.0f, ColorOf(f), 0.6f);
    }

    private IEnumerator Type(string text)
    {
        for (int i = 1; i <= text.Length; i++)
        {
            logText.text = text.Substring(0, i) + "_";
            yield return new WaitForSeconds(0.018f);
        }
        logText.text = text;
    }

    private void LateUpdate()
    {
        if (canvas == null || !canvas.gameObject.activeSelf) return;
        if (viewCamera == null) viewCamera = FirstPersonCamera.instance != null ? FirstPersonCamera.instance.GetComponentInChildren<Camera>() : Camera.main;
        Camera cam = viewCamera;
        if (cam == null) return;
        // 버튼에 선으로 붙어 있다. 버튼이 화면 밖이면 선 없이 화면 아래쪽에 (지시를 놓치지 않게)
        Vector3 screen = cam.WorldToScreenPoint(transform.position + new Vector3(0f, 0f, -0.6f));
        bool inView = screen.z > 0.2f && screen.x > 0f && screen.x < Screen.width && screen.y > 0f && screen.y < Screen.height;
        Vector2 local;
        Vector2 half = canvasRect.rect.size * 0.5f;
        if (inView)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out local);
            local.x = Mathf.Clamp(local.x, -half.x + 40f, half.x - 660f);
            local.y = Mathf.Clamp(local.y, -half.y + 120f, half.y - 300f);
            local.x = Mathf.Round(local.x);
            local.y = Mathf.Round(local.y);
        }
        else
        {
            local = new Vector2(-330f, -half.y + 140f);
        }
        anchorRect.anchoredPosition = local;
        node.enabled = inView;
        leader.gameObject.SetActive(inView);
    }

    // ---------- 화면: 빌드 로그 단말 (어두운 판 + 왼쪽 호박색 막대 + 서명 칸 4개) ----------
    private void BuildUi()
    {
        if (canvas != null) return;
        canvas = new GameObject("Signature Lock UI").AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45;
        CanvasScaler scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = canvas.GetComponent<RectTransform>();

        // 물체 지점(버튼)에 붙는 HUD 콜아웃: 마름모 → 사선 → 밑줄 위 글자 (장치 말풍선과 같은 스타일)
        GameObject anchorObject = new GameObject("Anchor", typeof(RectTransform));
        anchorObject.transform.SetParent(canvas.transform, false);
        anchorRect = anchorObject.GetComponent<RectTransform>();
        anchorRect.sizeDelta = Vector2.zero;

        GameObject nodeObject = new GameObject("Node", typeof(RectTransform));
        nodeObject.transform.SetParent(anchorObject.transform, false);
        node = nodeObject.AddComponent<Image>();
        node.color = amber;
        node.rectTransform.sizeDelta = new Vector2(8f, 8f);
        node.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        GameObject leaderObject = new GameObject("Leader", typeof(RectTransform));
        leaderObject.transform.SetParent(anchorObject.transform, false);
        leaderObject.AddComponent<Image>().color = new Color(amber.r, amber.g, amber.b, 0.9f);
        leader = leaderObject.GetComponent<RectTransform>();
        leader.pivot = new Vector2(0f, 0.5f);
        leader.sizeDelta = new Vector2(56f * 1.4142f, 1.5f);
        leader.localRotation = Quaternion.Euler(0f, 0f, 45f);

        GameObject boxObject = new GameObject("Terminal", typeof(RectTransform));
        boxObject.transform.SetParent(anchorObject.transform, false);
        boxObject.AddComponent<Image>().color = new Color(0f, 0.01f, 0.02f, 0.5f); // 글자만 읽히는 옅은 어둠
        box = boxObject.GetComponent<RectTransform>();
        box.pivot = new Vector2(0f, 0f);
        box.anchoredPosition = new Vector2(56f, 56f);
        box.sizeDelta = new Vector2(540f, 218f);

        GameObject bar = new GameObject("Underline", typeof(RectTransform));
        bar.transform.SetParent(boxObject.transform, false);
        bar.AddComponent<Image>().color = new Color(amber.r, amber.g, amber.b, 0.9f);
        RectTransform barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0f, 0f);
        barRect.anchorMax = new Vector2(1f, 0f);
        barRect.pivot = new Vector2(0f, 0.5f);
        barRect.sizeDelta = new Vector2(0f, 1.5f);
        barRect.anchoredPosition = Vector2.zero;

        MakeText(boxObject.transform, "[ 작성자 서명 · BUILD AUTH ]", 15, new Vector2(20f, -12f), new Vector2(500f, 20f), amber, TextAnchor.UpperLeft);
        logText = MakeText(boxObject.transform, "", 21, new Vector2(20f, -36f), new Vector2(500f, 60f), new Color(0.88f, 0.94f, 1f), TextAnchor.UpperLeft);
        stateText = MakeText(boxObject.transform, "", 20, new Vector2(20f, -182f), new Vector2(500f, 28f), amber, TextAnchor.UpperLeft);

        // 조작 안내 한 줄 (처음 보는 사람도 바로 따라 할 수 있게). 키 색 = 소리 색
        string legend = "<color=#" + ColorUtility.ToHtmlStringRGB(ColorOf(SoundFrequency.Low)) + ">1 발 구르기</color>   "
            + "<color=#" + ColorUtility.ToHtmlStringRGB(ColorOf(SoundFrequency.Mid)) + ">2 손뼉</color>   "
            + "<color=#" + ColorUtility.ToHtmlStringRGB(ColorOf(SoundFrequency.High)) + ">3 손가락 튕기기</color>   (바꾸고 클릭)";
        MakeText(boxObject.transform, legend, 16, new Vector2(20f, -154f), new Vector2(500f, 22f), Color.white, TextAnchor.UpperLeft);

        BuildPattern();
        for (int i = 0; i < notes.Length; i++)
        {
            float x = 70f + i * 110f;
            GameObject m = new GameObject("Slot", typeof(RectTransform));
            m.transform.SetParent(boxObject.transform, false);
            Image img = m.AddComponent<Image>();
            RectTransform mr = m.GetComponent<RectTransform>();
            mr.anchorMin = mr.anchorMax = new Vector2(0f, 1f);
            mr.sizeDelta = new Vector2(16f, 16f);
            mr.anchoredPosition = new Vector2(x, -112f);
            mr.localRotation = Quaternion.Euler(0f, 0f, 45f);
            marks.Add(img);
            // 칸 아래: 그 소리의 키 (1 발 구르기 / 2 손뼉 / 3 손가락 튕기기). 숫자 암호처럼 보이지 않게 학번 숫자는 칸에 쓰지 않는다
            string[] keys = { "1", "2", "3" };
            Text key = MakeText(boxObject.transform, keys[(int)notes[i]], 20, new Vector2(x - 20f, -126f), new Vector2(40f, 26f), ColorOf(notes[i]), TextAnchor.UpperCenter);
            key.enabled = false; // 들려줄 때 나타난다
            keyTexts.Add(key);
        }
        ResetMarks(false);
    }

    private Text MakeText(Transform parent, string content, int size, Vector2 position, Vector2 boxSize, Color color, TextAnchor anchor)
    {
        GameObject o = new GameObject("Text", typeof(RectTransform));
        o.transform.SetParent(parent, false);
        Text text = o.AddComponent<Text>();
        if (GameManager.instance != null && GameManager.instance.noticeText != null) text.font = GameManager.instance.noticeText.font;
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.alignment = anchor;
        text.color = color;
        text.text = content;
        text.supportRichText = true;
        text.raycastTarget = false;
        RectTransform r = o.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
        r.pivot = new Vector2(0f, 1f);
        r.sizeDelta = boxSize;
        r.anchoredPosition = position;
        return text;
    }

    private void ResetMarks(bool lit)
    {
        for (int i = 0; i < marks.Count; i++)
        {
            Color c = ColorOf(notes[i]);
            c.a = lit ? 1f : 0.3f;
            marks[i].color = c;
        }
    }

    private void Mark(int i, Color color, bool on)
    {
        if (i < 0 || i >= marks.Count) return;
        color.a = on ? 1f : 0.3f;
        marks[i].color = color;
    }

    private void OnDestroy()
    {
        EchoSystem.PlayerSound -= OnPlayerSound;
        FirstPersonCamera.Cinematic = false;
    }
}
