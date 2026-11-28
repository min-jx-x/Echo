using UnityEngine;

// 짧은 효과음을 어디서든 한 줄로 재생하기 위한 도우미 (2D = 방향 없이 머릿속에서 들리는 소리)
// 씬마다 "SFX" 오브젝트 하나를 처음 쓸 때 만들어 재사용한다. clip 이 없으면 아무것도 하지 않는다
public static class Sfx
{
    private static AudioSource source;

    public static void Play(AudioClip clip, float volume = 1f)
    {
        if (clip == null)
        {
            return;
        }
        if (source == null) // 씬이 바뀌면 이전 오브젝트는 사라지므로 다시 만든다
        {
            GameObject sfxObject = new GameObject("SFX");
            source = sfxObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }
        source.PlayOneShot(clip, volume);
    }
}
