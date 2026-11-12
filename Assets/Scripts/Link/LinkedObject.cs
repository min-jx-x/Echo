using System;
using UnityEngine;

// 평행세계의 짝과 "반전 연결"된 물체의 뼈대
// 내 상태가 켜짐(true)이 되면 짝은 꺼짐(false)이 되고, 그 반대도 마찬가지다
// 문, 조명 등은 이 클래스를 상속해서 ApplyState()만 구현하면 된다
public abstract class LinkedObject : MonoBehaviour
{
    public LinkedObject pair;    // 다른 세계에 있는 짝
    public bool startOn = false; // 시작 상태 (짝과 반대로 설정해야 한다)

    public bool IsOn { get; private set; }      // 현재 상태
    public event Action<bool> onStateChanged;   // 상태가 바뀔 때 발동하는 이벤트

    protected virtual void Start()
    {
        if (pair != null && pair.startOn == startOn)
        {
            Debug.LogWarning(name + ": 짝과 시작 상태가 같습니다. 반대로 설정하세요.");
        }

        ChangeState(startOn);
    }

    // 현재 상태를 뒤집는다
    public void Toggle()
    {
        SetState(!IsOn);
    }

    // 내 상태를 바꾸고, 짝은 반대 상태로 바꾼다 (반전 연결의 핵심)
    public void SetState(bool on)
    {
        ChangeState(on);

        if (pair != null)
        {
            pair.ChangeState(!on);
        }
    }

    // 자기 자신의 상태만 바꾼다 (짝에게 다시 전달하지 않아 무한 반복을 막는다)
    private void ChangeState(bool on)
    {
        IsOn = on;
        ApplyState(on);

        if (onStateChanged != null)
        {
            onStateChanged(on);
        }
    }

    // 상태에 따라 실제로 무엇이 달라지는지는 자식 클래스가 구현
    protected abstract void ApplyState(bool on);
}
