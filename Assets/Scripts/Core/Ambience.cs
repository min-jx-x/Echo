using UnityEngine;

// 배경음: 서버실이 낮게 웅웅거리는 소리 (코드로 합성한 소리)
// 위험할수록(GC 스캔이 다가올수록) 커지고 살짝 높아진다 → 같은 퍼즐도 긴장감이 생긴다
public class Ambience : MonoBehaviour
{
    public AudioClip clip;
    public float baseVolume = 0.22f;
    public float dangerVolume = 0.55f;

    public static float tension;         // 0 ~ 1, GC 스캔이 다가올수록 커진다
    private AudioSource source;

    private void Start()
    {
        if (clip == null)
        {
            return;
        }
        source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = baseVolume;
        source.Play();
        tension = 0f;
    }

    private void Update()
    {
        if (source == null)
        {
            return;
        }
        float danger = tension;
        source.volume = Mathf.Lerp(source.volume, Mathf.Lerp(baseVolume, dangerVolume, danger), Time.deltaTime * 4f);
        source.pitch = Mathf.Lerp(source.pitch, 1f + danger * 0.15f, Time.deltaTime * 4f);
    }
}
