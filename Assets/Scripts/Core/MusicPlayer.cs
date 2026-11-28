using UnityEngine;

// 배경음악 재생기 (씬이 바뀌어도 사라지지 않는다)
//  - 씬마다 SceneMusic 이 "이 씬의 곡"을 알려 준다. 같은 곡이면 끊지 않고 이어서 틀고, 다른 곡이면 부드럽게 바꾼다
//    (스테이지 0 → 4 를 넘어가도 플레이 음악이 처음부터 다시 시작하지 않는다)
//  - 손뼉을 치면 잠깐 작아진다 (메아리가 잘 들리게)
public class MusicPlayer : MonoBehaviour
{
    private static MusicPlayer instance;

    private AudioSource source;
    private AudioClip targetClip;
    private float targetVolume;
    private float fadeSpeed = 1f;    // 초당 볼륨 변화
    private float duckUntil;
    private float duckLevel = 1f;

    public static void Request(AudioClip clip, float volume, float fadeSeconds)
    {
        if (instance == null)
        {
            if (clip == null) return;
            GameObject musicObject = new GameObject("Music Player");
            DontDestroyOnLoad(musicObject);
            instance = musicObject.AddComponent<MusicPlayer>();
            instance.source = musicObject.AddComponent<AudioSource>();
            instance.source.loop = true;
            instance.source.spatialBlend = 0f;
            instance.source.playOnAwake = false;
            instance.source.volume = 0f;
        }
        instance.targetClip = clip;
        instance.targetVolume = clip != null ? volume : 0f;
        instance.fadeSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
    }

    // 손뼉: 1.2초 동안 30% 로 줄였다가 돌아온다
    public static void Duck()
    {
        if (instance != null) instance.duckUntil = Time.unscaledTime + 1.2f;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        duckLevel = Mathf.MoveTowards(duckLevel, Time.unscaledTime < duckUntil ? 0.3f : 1f, dt * (Time.unscaledTime < duckUntil ? 6f : 1.2f));

        if (source.clip != targetClip)
        {
            // 다른 곡: 지금 곡을 줄여서 끈 뒤 새 곡으로 바꾼다
            source.volume = Mathf.MoveTowards(source.volume, 0f, dt * fadeSpeed);
            if (source.volume <= 0.001f)
            {
                source.Stop();
                source.clip = targetClip;
                if (targetClip != null) source.Play();
            }
            return;
        }
        // 작아질 때(손뼉 더킹)는 빠르게, 커질 때는 씬이 정한 속도로 천천히 (새 곡이 갑자기 튀어나오지 않게)
        bool falling = source.volume > targetVolume * duckLevel;
        float rate = falling ? Mathf.Max(fadeSpeed, 3f) : (Time.unscaledTime < duckUntil + 1.5f ? 1.5f : fadeSpeed);
        source.volume = Mathf.MoveTowards(source.volume, targetVolume * duckLevel, dt * rate);
    }
}
