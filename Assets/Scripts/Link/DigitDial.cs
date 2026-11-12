using System;
using UnityEngine;
using UnityEngine.UI;

// 숫자 다이얼 한 칸. E 키로 올리고(0 → 1 → ... → 9 → 0), Q 키로 내린다
// 금고 비밀번호의 한 자리를 담당하며, 정답 판정은 SafeLock 이 한다
public class DigitDial : MonoBehaviour, IInteractable
{
    public int correctDigit;    // 이 칸의 정답 숫자
    public Text digitText;      // 현재 숫자를 보여주는 글자

    public int Value { get; private set; }                  // 현재 숫자
    public bool IsCorrect { get { return Value == correctDigit; } }
    public event Action onChanged;                          // 숫자가 바뀔 때 발동하는 이벤트

    private void Start()
    {
        Refresh();
    }

    // E 키: 한 칸 올린다 (9 다음은 0)
    public void Interact(PlayerController player)
    {
        Change(1);
    }

    // Q 키: 한 칸 내린다 (0 다음은 9)
    public void Decrease()
    {
        Change(-1);
    }

    private void Change(int delta)
    {
        Value = (Value + delta + 10) % 10;
        Refresh();

        if (onChanged != null)
        {
            onChanged();
        }
    }

    private void Refresh()
    {
        if (digitText != null)
        {
            digitText.text = Value.ToString();
        }
    }
}
