using System.Collections.Generic;
using UnityEngine;

// 데이터 코어: 어둠 속에서 계속 소리를 내는 물체 (3D 입체 음향)
// AudioSource 의 spatialBlend = 1 이라서 왼쪽/오른쪽, 가까이/멀리에 따라 소리가 달라진다 → 소리만 듣고 찾아간다
// 손뼉을 치면 잠깐 작아진다 (내 소리에 묻힌다) → "들으려면 조용히, 살아남으려면 소리를" 의 긴장감
[RequireComponent(typeof(AudioSource))]
public class SoundCore : MonoBehaviour
{
    public AudioClip humClip;          // AI 로 만든 웅웅 소리 (반복). 없으면 코드로 만든 임시 소리 (삑 소리 포함)
    public AudioClip pingClip;         // AI 로 만든 "삑" 한 번. 박자는 코드가 맞춘다 (방향을 알아듣는 핵심)
    public float pingInterval = 0.5f;  // (예전 방식) 삑 간격
    public float cycle = 1.1f;         // 선율 한 번이 반복되는 주기
    public float noteGap = 0.16f;      // 선율 안의 음 간격
    // 선율: 삑 소리를 음높이만 바꿔 세 번 (도-미-솔 비슷한 간격). 코어마다 pitch 가 달라 서로 다른 노래처럼 들린다
    private static readonly float[] Melody = { 1f, 1.26f, 1.5f };
    private int noteIndex;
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
    private AudioSource pingSource;    // 삑 소리 전용 (웅웅 소리와 같은 3D 설정)
    private float duckUntil;
    private float nextPingTime;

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

        if (pingClip != null)
        {
            pingSource = gameObject.AddComponent<AudioSource>();
            pingSource.playOnAwake = false;
            pingSource.spatialBlend = 1f;
            pingSource.rolloffMode = AudioRolloffMode.Linear;
            pingSource.minDistance = source.minDistance;
            pingSource.maxDistance = maxDistance;
            pingSource.dopplerLevel = 0f;
            nextPingTime = Time.time + Random.Range(0f, cycle); // 코어끼리 박자가 겹치지 않게
        }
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

        if (pingSource != null && Time.time >= nextPingTime)
        {
            float loudness = source.volume / Mathf.Max(0.01f, volume); // 손뼉 직후에는 같이 작아진다
            bool lastNote = noteIndex == Melody.Length - 1;
            if (!corrupted)
            {
                // 진짜 코어: 정확한 박자, 정확한 음의 짧은 선율 (삑-삑-삑, 쉼)
                pingSource.pitch = pitch * Melody[noteIndex];
                pingSource.PlayOneShot(pingClip, loudness);
                nextPingTime += lastNote ? cycle - noteGap * (Melody.Length - 1) : noteGap;
            }
            else
            {
                // 가짜 코어: 같은 선율이지만 음이 어긋나고, 가끔 빠지고, 박자가 흔들린다 (= 귀로 구분하는 단서)
                if (Random.value > 0.25f)
                {
                    pingSource.pitch = pitch * Melody[noteIndex] * Random.Range(0.88f, 1.06f);
                    pingSource.PlayOneShot(pingClip, loudness);
                }
                nextPingTime += (lastNote ? cycle - noteGap * (Melody.Length - 1) : noteGap) * Random.Range(0.7f, 1.4f);
            }
            noteIndex = (noteIndex + 1) % Melody.Length;
        }
    }
}
