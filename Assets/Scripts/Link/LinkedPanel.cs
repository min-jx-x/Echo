using UnityEngine;
using UnityEngine.UI;

// 반전 연결된 힌트 패널
// 켜짐(true) = 힌트 숫자가 보인다 / 꺼짐(false) = "? ? ? ?" 로 가려진다
// 한쪽 세계의 힌트가 보이면 다른 쪽 세계의 힌트는 가려진다 (반전 연결)
public class LinkedPanel : LinkedObject
{
    public Text label;                          // 패널 위에 표시되는 글자
    public string shownText = "1 2 3 4";        // 켜졌을 때 보이는 힌트
    public string hiddenText = "? ? ? ?";       // 꺼졌을 때 보이는 글자

    protected override void ApplyState(bool on)
    {
        if (label != null)
        {
            label.text = on ? shownText : hiddenText;
        }
    }
}
