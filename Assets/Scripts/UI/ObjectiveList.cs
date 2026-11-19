using UnityEngine;
using UnityEngine.UI;

// 힌트 목록 (Tab 을 누르고 있을 때만 보인다): 막혔을 때 다음 단계의 실마리만 준다
//  - 지금 단계는 노란색, 끝낸 단계는 회색 [V], 아직 남은 단계는 보여 주지 않는다
//  - 다른 스크립트가 ObjectiveList.Complete("키") 를 부르면 그 단계가 끝난다 (센서 작동, 유리 파괴, 데이터 회수 등)
public class ObjectiveList : MonoBehaviour
{
    public static ObjectiveList instance;

    public Text text;
    public string[] keys = new string[0];
    public string[] lines = new string[0];
    public AudioClip completeClip;

    private bool[] done;

    private void Awake()
    {
        instance = this;
        done = new bool[keys.Length];
    }

    private void Start()
    {
        Refresh();
    }

    public static void Complete(string key)
    {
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
                instance.Refresh();
            }
        }
    }

    private void Refresh()
    {
        if (text == null)
        {
            return;
        }
        System.Text.StringBuilder builder = new System.Text.StringBuilder();
        bool currentShown = false;
        for (int i = 0; i < lines.Length; i++)
        {
            if (done[i])
            {
                builder.Append("<color=#7a8a7a>[V] ").Append(lines[i]).Append("</color>\n");
            }
            else if (!currentShown)
            {
                currentShown = true;
                builder.Append("<color=#ffe27a>[ ] ").Append(lines[i]).Append("</color>\n");
            }
            // 아직 남은 단계는 보여 주지 않는다 (답을 미리 알려 주지 않도록)
        }
        text.text = builder.ToString();
    }
}
