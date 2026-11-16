using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Tab 키로 조작할 세계(플레이어)를 전환
// 조작 중이 아닌 세계는 어둡게 덮어서 어느 쪽을 조작 중인지 보여준다
// 거울 모드(mirrorMode)에서는 Tab 이 잠기고, 두 플레이어가 동시에 움직인다 (평행세계는 좌우 반대)
public class PlayerSwitcher : MonoBehaviour
{
    public PlayerController[] players; // [0] = 내 세계, [1] = 평행세계
    public GameObject[] dimOverlays;   // 각 세계를 어둡게 덮는 판 (1인칭에서는 쓰지 않음)
    public Camera[] cameras;           // 각 세계의 1인칭 카메라 (조작 중인 쪽만 켠다 = 화면 전체가 그 세계)
    public Text controlText;           // "조작 중: ..." 표시용 텍스트
    public bool mirrorMode;            // 거울 이동 스테이지인지

    private int currentIndex = 0; // 현재 조작 중인 세계

    private void Start()
    {
        Apply();
    }

    private void Update()
    {
        if (mirrorMode)
        {
            return; // 거울 모드에서는 Tab 을 쓰지 않는다
        }

        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            // 0 -> 1, 1 -> 0
            currentIndex = 1 - currentIndex;
            Apply();

            // 세계가 바뀌는 순간 짧은 글리치
            if (GlitchOverlay.instance != null)
            {
                GlitchOverlay.instance.Burst(0.15f, 0.5f);
            }
        }
    }

    // 현재 순번의 플레이어만 조작 가능하게 하고, 나머지 세계는 어둡게
    // 거울 모드면 둘 다 조작하고, 평행세계 쪽은 좌우 입력을 뒤집는다
    private void Apply()
    {
        for (int i = 0; i < players.Length; i++)
        {
            bool isCurrent = mirrorMode || i == currentIndex;
            players[i].isControlled = isCurrent;
            players[i].mirrorX = mirrorMode && i == 1;

            if (dimOverlays != null && i < dimOverlays.Length && dimOverlays[i] != null)
            {
                dimOverlays[i].SetActive(!isCurrent);
            }

            // 1인칭: 조작 중인 세계의 카메라만 화면에 그린다. 소리도 그 카메라로 듣는다
            if (cameras != null && i < cameras.Length && cameras[i] != null)
            {
                cameras[i].enabled = isCurrent;
                AudioListener listener = cameras[i].GetComponent<AudioListener>();
                if (listener != null)
                {
                    listener.enabled = isCurrent;
                }
            }
        }

        if (controlText != null)
        {
            if (mirrorMode)
            {
                controlText.text = "거울 이동: 두 세계의 내가 함께 움직인다 (Tab 잠김)";
            }
            else
            {
                controlText.text = currentIndex == 0 ? "조작 중: 내 세계" : "조작 중: 평행세계";
            }
        }
    }
}
