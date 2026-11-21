using UnityEngine;

// 이 씬에서 틀 배경음악 (빌더가 씬마다 붙인다). clip 이 비어 있으면 음악을 끈다
public class SceneMusic : MonoBehaviour
{
    public AudioClip clip;
    public float volume = 0.4f;
    public float fadeSeconds = 1.5f;

    private void Start()
    {
        MusicPlayer.Request(clip, volume, fadeSeconds);
    }
}
