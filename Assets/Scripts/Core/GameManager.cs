using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 게임 진행 상태를 관리하는 게임 매니저 (싱글턴)
// - 두 세계의 플레이어가 모두 출구에 도착했는지 확인
// - 스테이지 클리어 처리, 다음 스테이지로 이동, R 키 재시작
public class GameManager : MonoBehaviour
{
    public static GameManager instance; // 싱글턴 접근용 변수

    public GameObject clearUI;      // 클리어 시 켜줄 UI
    public string nextSceneName;    // 클리어 후 넘어갈 씬 이름 (비어 있으면 마지막 스테이지)
    public Text noticeText;         // 잠깐 떴다 사라지는 알림 문구
    public RoomTransition transition; // 클리어 후 다음 방으로 이어지는 연출 (있으면 Enter 없이 자동으로 넘어간다)
    public int requiredArrivals = 2;  // 출구에 도착해야 하는 플레이어 수 (세계가 하나면 1)

    private Coroutine noticeRoutine;

    public bool isCleared { get; private set; } // 스테이지 클리어 여부
    public bool isGameOver { get; private set; } // 잡혀서 다시 시작을 기다리는 중인지

    // 각 세계의 플레이어가 출구에 도착해 있는지 (0 = 내 세계, 1 = 평행세계)
    private bool[] arrived = new bool[2];

    private void Awake()
    {
        // 씬에 게임 매니저가 하나만 존재하도록 보장
        if (instance == null)
        {
            instance = this;
        }
        else
        {
            Debug.LogWarning("씬에 두 개 이상의 게임 매니저가 존재합니다!");
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        if (clearUI != null)
        {
            clearUI.SetActive(false);
        }
        if (noticeText != null)
        {
            noticeText.text = "";
        }

        // 1인칭: 마우스 커서를 화면 가운데에 잠그고 숨긴다
        LockCursor(true);
    }

    private void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    // 화면 가운데에 알림 문구를 잠깐 보여 준다 (예: 추락했을 때)
    public void ShowNotice(string message)
    {
        if (noticeText == null)
        {
            return;
        }

        if (noticeRoutine != null)
        {
            StopCoroutine(noticeRoutine);
        }
        noticeRoutine = StartCoroutine(NoticeRoutine(message));
    }

    private IEnumerator NoticeRoutine(string message)
    {
        noticeText.text = message;
        yield return new WaitForSeconds(1.5f);
        noticeText.text = "";
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        // Esc: 커서 풀기 / 화면 클릭: 다시 잠그기
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            LockCursor(false);
        }
        if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            LockCursor(true);
        }

        // R 키를 누르면 현재 스테이지를 처음부터 다시 시작 (다음 방으로 넘어가는 중에는 막는다)
        if (keyboard.rKey.wasPressedThisFrame && !(isCleared && transition != null))
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }

        // 클리어한 상태에서 Enter 키를 누르면 다음 스테이지로 이동
        if (transition == null && isCleared && keyboard.enterKey.wasPressedThisFrame && !string.IsNullOrEmpty(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
        }
    }

    // 귀신 등에게 잡혔을 때: 문구를 보여 주고 잠시 뒤 스테이지를 처음부터 다시 시작
    public void GameOver(string message)
    {
        if (isCleared || isGameOver)
        {
            return;
        }

        isGameOver = true;
        ShowNotice(message);

        // 시스템이 강제 종료되는 느낌: 큰 글리치
        if (GlitchOverlay.instance != null)
        {
            GlitchOverlay.instance.Burst(1.5f, 1f);
        }
        StartCoroutine(RestartRoutine());
    }

    private IEnumerator RestartRoutine()
    {
        yield return new WaitForSeconds(1.5f);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // 출구(ExitZone)가 호출: 해당 세계의 플레이어가 출구에 들어왔는지/나갔는지 기록
    public void SetArrived(int worldIndex, bool value)
    {
        arrived[worldIndex] = value;

        // 두 세계 모두 출구에 도착해 있으면 클리어
        bool allArrived = arrived[0] && (requiredArrivals < 2 || arrived[1]);
        if (!isCleared && !isGameOver && allArrived)
        {
            StageClear();
        }
    }

    private void StageClear()
    {
        isCleared = true;

        // 방 연출이 있으면 문이 열리며 다음 방으로 이어진다
        if (transition != null)
        {
            transition.Play();
            return;
        }

        if (clearUI != null)
        {
            clearUI.SetActive(true);
        }
    }
}
