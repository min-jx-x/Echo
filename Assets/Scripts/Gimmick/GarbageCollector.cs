using UnityEngine;
using UnityEngine.UI;

// 가비지 컬렉터(GC) 압박: 일정 시간 동안 손뼉(일부러 낸 소리)이 없으면
// "참조되지 않는 객체"로 판정되어 플레이어가 삭제된다 → 스테이지 재시작
// 실제 C# 의 GC 가 아무도 참조하지 않는 객체를 메모리에서 지우는 것을 게임 규칙으로 바꾼 것
public class GarbageCollector : MonoBehaviour
{
    public EchoSystem echo;
    public float warnAfter = 5.5f;     // 이 시간만큼 조용하면 경고 시작
    public float deleteAfter = 9f;     // 이 시간만큼 조용하면 삭제
    public Text warningText;
    public AudioClip warningClip;      // AI 로 만든 경고음 (없으면 임시 소리)

    private float startTime;
    private float corruptTime = -999f;   // 가짜 코어를 밟은 시각
    private float corruptRemain;         // 그때 남겨 줄 시간
    private AudioSource beep;
    private float nextBeepTime;

    private void Start()
    {
        startTime = Time.time + 3f; // 시작 직후 독백을 읽을 시간 3초
        beep = gameObject.AddComponent<AudioSource>();
        beep.spatialBlend = 0f; // 머릿속에서 울리는 시스템 소리 (방향 없음)
        beep.playOnAwake = false;
        beep.clip = warningClip != null ? warningClip : ProceduralAudio.Beep();
        SetWarning(false, 0f);
    }

    private void Update()
    {
        GameManager manager = GameManager.instance;
        if (echo == null || manager == null || manager.isCleared || manager.isGameOver)
        {
            SetWarning(false, 0f);
            return;
        }

        float silent = Time.time - Mathf.Max(startTime, echo.LastClapTime);
        if (corruptTime > echo.LastClapTime)
        {
            // 가짜 코어를 밟은 뒤 아직 손뼉을 못 쳤다: 삭제까지 corruptRemain 초만 남은 상태로 당겨진다
            silent = Mathf.Max(silent, deleteAfter - corruptRemain + (Time.time - corruptTime));
        }
        if (silent < warnAfter)
        {
            SetWarning(false, 0f);
            return;
        }

        float danger = Mathf.InverseLerp(warnAfter, deleteAfter, silent); // 0 → 1
        float remain = Mathf.Max(0f, deleteAfter - silent);
        SetWarning(true, danger);
        warningText.text = "[GC] 참조되지 않는 객체 감지  ·  삭제까지 " + remain.ToString("0.0") + "초\n소리를 내서 존재를 알려라";

        // 남은 시간이 줄수록 경고음이 빨라진다
        if (Time.time >= nextBeepTime)
        {
            beep.Play();
            nextBeepTime = Time.time + Mathf.Lerp(0.6f, 0.15f, danger);
        }

        if (silent >= deleteAfter)
        {
            manager.GameOver("[GC] 객체가 삭제되었다");
        }
    }

    // 가짜 코어가 호출: 다음 손뼉 전까지 삭제까지 remain 초만 남는다
    public void Corrupt(float remain)
    {
        corruptTime = Time.time;
        corruptRemain = remain;
    }

    private void SetWarning(bool on, float danger)
    {
        if (warningText != null) warningText.gameObject.SetActive(on);
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.dangerLevel = danger;
    }
}
