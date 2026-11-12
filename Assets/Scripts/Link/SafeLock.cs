using System;
using UnityEngine;

// 금고 잠금장치
// 모든 다이얼이 정답이 되면 금고 문(SafeGate)들을 열고, 한 번 열리면 다시 잠기지 않는다
// 다이얼의 onChanged 이벤트를 받아서 판정한다
public class SafeLock : MonoBehaviour
{
    public DigitDial[] dials;   // 양쪽 세계의 다이얼 전부
    public SafeGate[] gates;    // 열어야 하는 금고 문들

    public bool IsUnlocked { get; private set; }
    public event Action onUnlocked;

    private void Start()
    {
        foreach (DigitDial dial in dials)
        {
            dial.onChanged += CheckAnswer;
        }
    }

    private void OnDestroy()
    {
        foreach (DigitDial dial in dials)
        {
            if (dial != null)
            {
                dial.onChanged -= CheckAnswer;
            }
        }
    }

    private void CheckAnswer()
    {
        if (IsUnlocked)
        {
            return;
        }

        foreach (DigitDial dial in dials)
        {
            if (!dial.IsCorrect)
            {
                return;
            }
        }

        IsUnlocked = true;
        foreach (SafeGate gate in gates)
        {
            gate.Open();
        }

        if (onUnlocked != null)
        {
            onUnlocked();
        }
    }
}
