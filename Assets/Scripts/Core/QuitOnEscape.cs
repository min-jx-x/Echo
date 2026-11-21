using UnityEngine;
using UnityEngine.InputSystem;

// 타이틀·스토리·컷신에서 Esc = 게임 종료 (스테이지에서는 PauseMenu 가 메뉴를 연다) (게임이 시작될 때 자동으로 하나 만들어져 씬이 바뀌어도 남는다)
public class QuitOnEscape : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        GameObject quitObject = new GameObject("Quit On Escape");
        DontDestroyOnLoad(quitObject);
        quitObject.AddComponent<QuitOnEscape>();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame || PauseMenu.instance != null)
        {
            return; // 스테이지에서는 Esc 가 일시정지 메뉴를 연다 (타이틀·스토리·컷신에서만 바로 종료)
        }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false; // 에디터에서는 Play 모드 종료
#else
        Application.Quit();
#endif
    }
}
