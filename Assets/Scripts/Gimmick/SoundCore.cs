using System.Collections.Generic;
using UnityEngine;

// 데이터 코어: 어둠 속에서 계속 소리를 내는 물체 (3D 입체 음향)
// AudioSource 의 spatialBlend = 1 이라서 왼쪽/오른쪽, 가까이/멀리에 따라 소리가 달라진다 → 소리만 듣고 찾아간다
// 손뼉을 치면 잠깐 작아진다 (내 소리에 묻힌다) → "들으려면 조용히, 살아남으려면 소리를" 의 긴장감
[RequireComponent(typeof(AudioSource))]
public class SoundCore : MonoBehaviour
{
    public AudioClip humClip;          // AI 로 만든 소리 (없으면 코드로 만든 임시 소리)
    public float volume = 0.8f;
    public float pitch = 1f;           // 코어마다 조금씩 다르게
    public float maxDistance = 11f;    // 이 거리 밖에서는 들리지 않는다
    public float duckVolume = 0.1f;    // 손뼉 직후의 볼륨 비율
    public float duckDuration = 1.2f;
    public bool corrupted;             // 가짜 코어: 지직거리는 소리

    private static readonly List<SoundCore> cores = new List<SoundCore>();
    private static AudioClip fallbackClip;
    private static AudioClip corruptFallbackClip;

    private AudioSource source;
    private float duckUntil;

    private void Awake()
    {
        if (humClip == null && corrupted)
        {
            if (corruptFallbackClip == null) corruptFallbackClip = ProceduralAudio.CorruptHum();
            humClip = corruptFallbackClip;
        }
        if (humClip == null)
        {
            if (fallbackClip == null) fallbackClip = ProceduralAudio.CoreHum();
            humClip = fallbackClip;
        }

        source = GetComponent<AudioSource>();
        source.clip = humClip;
        source.loop = true;
        source.playOnAwake = true;
        source.spatialBlend = 1f;                       // 완전한 3D 소리
        source.rolloffMode = AudioRolloffMode.Linear;   // 거리에 따라 일정하게 작아진다 (방향 감 잡기 쉽게)
        source.minDistance = 0.8f;
        source.maxDistance = maxDistance;
        source.dopplerLevel = 0f;
        source.pitch = pitch;
        source.volume = volume;
        source.Play();
    }

    private void OnEnable() { cores.Add(this); }
    private void OnDisable() { cores.Remove(this); } // 회수되면(비활성) 소리도 멈춘다

    // 플레이어가 손뼉을 치면 EchoSystem 이 호출
    public static void DuckAll()
    {
        foreach (SoundCore core in cores)
        {
            core.duckUntil = Time.time + core.duckDuration;
        }
    }

    private void Update()
    {
        float target = Time.time < duckUntil ? volume * duckVolume : volume;
        source.volume = Mathf.MoveTowards(source.volume, target, Time.deltaTime * 3f);
    }
}
