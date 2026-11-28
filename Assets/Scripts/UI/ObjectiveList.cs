using UnityEngine;
using UnityEngine.UI;

// 퀘스트 목록 (화면 오른쪽 위, 항상 보인다): 지금 해야 할 일 한 줄 + 데이터 조각 개수
//  - 지금 단계는 노란색, 끝낸 단계는 회색 [V] (최근 2개까지), 아직 남은 단계는 보여 주지 않는다
//  - 다른 스크립트가 ObjectiveList.Complete("키") 를 부르면 그 단계가 끝나고 다음 단계가 뜬다 (센서 작동, 유리 파괴, 데이터 회수 등)
//  - 단계가 바뀌면 글자가 잠깐 밝게 번쩍여서 눈에 띈다
// (예전에는 Tab 을 눌러야 보이는 힌트 창이었는데, 친구 테스트에서 Tab 을 거의 안 누른다는 피드백으로 항상 보이게 바꿨다)
public class ObjectiveList : MonoBehaviour
{
    public static ObjectiveList instance;

    public Text text;
    public string[] keys = new string[0];
    public string[] lines = new string[0];
    public AudioClip completeClip;

    private bool[] done;
    private int lastData = -1;
    private float flashUntil;

    private void Awake()
    {
        instance = this;
        done = new bool[keys.Length];
    }

    private void Start()
    {
        Refresh();
    }

    public static float LastProgressTime; // 마지막으로 무언가를 해낸 시각 (막혔는지 판단: ControlsOverlay 가 쓴다)

    public static void Complete(string key)
    {
        LastProgressTime = Time.time;
        if (instance == null || string.IsNullOrEmpty(key))
        {
            return;
        }
        for (int i = 0; i < instance.keys.Length; i++)
        {
            if (instance.keys[i] == key && !instance.done[i])
            {
                instance.done[i] = true;
                Sfx.Play(instance.completeClip, 0.6f);
                instance.flashUntil = Time.time + 0.6f;
                instance.Refresh();
            }
        }
    }

    private void Update()
    {
        GameManager manager = GameManager.instance;
        int data = manager != null ? manager.FragmentsCollected : 0;
        if (data != lastData)
        {
            if (lastData >= 0) flashUntil = Time.time + 0.6f;
            lastData = data;
            Refresh();
        }
        if (text != null)
        {
            // 단계가 바뀐 직후 잠깐 크게 → 원래 크기로
            float k = Mathf.Clamp01((flashUntil - Time.time) / 0.6f);
            text.rectTransform.localScale = Vector3.one * (1f + 0.06f * k);
        }
    }

    private void Refresh()
    {
        if (text == null)
        {
            return;
        }
        System.Text.StringBuilder builder = new System.Text.StringBuilder();
        builder.Append("<size=22><color=#5ED8DF>목표</color></size>\n");

        // 끝낸 단계는 최근 2개만 (목록이 길어지지 않게)
        int current = -1;
        for (int i = 0; i < lines.Length; i++)
        {
            if (!done[i]) { current = i; break; }
        }
        int firstShown = Mathf.Max(0, (current < 0 ? lines.Length : current) - 2);
        for (int i = firstShown; i < lines.Length; i++)
        {
            if (done[i])
            {
                builder.Append("<color=#6E7F78>[V] ").Append(lines[i]).Append("</color>\n");
            }
            else if (i == current)
            {
                builder.Append("<color=#FFE27A>> ").Append(lines[i]).Append("</color>\n");
                break;
            }
        }

        GameManager manager = GameManager.instance;
        if (manager != null && manager.fragmentsRequired > 0)
        {
            int got = manager.FragmentsCollected;
            string color = got >= manager.fragmentsRequired ? "#7DFF9A" : "#E4ECF0";
            builder.Append("<color=").Append(color).Append(">데이터 조각  ").Append(got).Append(" / ").Append(manager.fragmentsRequired).Append("</color>");
        }
        text.text = builder.ToString();
    }
}
