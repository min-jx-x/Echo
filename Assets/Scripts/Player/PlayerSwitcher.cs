using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Tab 키로 조작할 세계(플레이어)를 전환
// 조작 중이 아닌 세계는 어둡게 덮어서 어느 쪽을 조작 중인지 보여준다
public class PlayerSwitcher : MonoBehaviour
{
    public PlayerController[] players; // [0] = 내 세계, [1] = 평행세계
    public GameObject[] dimOverlays;   // 각 세계를 어둡게 덮는 판
    public Text controlText;           // "조작 중: ..." 표시용 텍스트

    private int currentIndex = 0; // 현재 조작 중인 세계

    private void Start()
    {
        Apply();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            // 0 -> 1, 1 -> 0
            currentIndex = 1 - currentIndex;
            Apply();
        }
    }

    // 현재 순번의 플레이어만 조작 가능하게 하고, 나머지 세계는 어둡게
    private void Apply()
    {
        for (int i = 0; i < players.Length; i++)
        {
            bool isCurrent = (i == currentIndex);
            players[i].isControlled = isCurrent;

            if (i < dimOverlays.Length && dimOverlays[i] != null)
            {
                dimOverlays[i].SetActive(!isCurrent);
            }
        }

        if (controlText != null)
        {
            controlText.text = currentIndex == 0 ? "조작 중: 내 세계" : "조작 중: 평행세계";
        }
    }
}
