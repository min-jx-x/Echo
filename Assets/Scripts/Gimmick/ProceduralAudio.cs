using UnityEngine;

// AI 로 만든 소리 파일이 아직 없을 때 쓰는 임시 소리를 코드로 만든다
// (Assets/Audio 에 파일을 넣으면 빌더가 그 파일을 대신 연결한다)
public static class ProceduralAudio
{
    private const int SampleRate = 44100;

    // 데이터 코어의 소리: 낮은 웅웅 소리 + 0.5초마다 "삑" 하는 짧은 신호음
    // 짧게 끊기는 소리가 섞여 있어야 사람이 방향을 더 잘 알아챈다
    public static AudioClip CoreHum()
    {
        int length = SampleRate * 2; // 2초 (반복 재생해도 이음매가 없도록 정수 주기)
        float[] data = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float hum = 0.25f * Mathf.Sin(2f * Mathf.PI * 110f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * 220f * t);
            float local = t % 0.5f;
            float blip = local < 0.09f ? Mathf.Sin(2f * Mathf.PI * 880f * t) * (1f - local / 0.09f) * 0.5f : 0f;
            data[i] = hum + blip;
        }
        AudioClip clip = AudioClip.Create("Core Hum (임시)", length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 가짜 코어의 소리: 진짜와 같은 틀이지만 신호음이 불규칙하게 끊기고 지직거린다
    public static AudioClip CorruptHum()
    {
        int length = SampleRate * 2;
        float[] data = new float[length];
        System.Random random = new System.Random(7);
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float hum = 0.25f * Mathf.Sin(2f * Mathf.PI * 110f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * 233f * t);
            float local = t % 0.5f;
            bool dropout = ((int)(t * 8f) % 3) == 1; // 신호음이 가끔 빠진다
            float blip = local < 0.09f && !dropout ? Mathf.Sin(2f * Mathf.PI * 830f * t) * (1f - local / 0.09f) * 0.5f : 0f;
            float crackle = random.NextDouble() < 0.004 ? (float)(random.NextDouble() * 2 - 1) * 0.6f : 0f;
            data[i] = hum + blip + crackle;
        }
        AudioClip clip = AudioClip.Create("Corrupt Hum (임시)", length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // GC 경고음: 짧고 높은 전자음
    public static AudioClip Beep()
    {
        int length = (int)(SampleRate * 0.12f);
        float[] data = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            data[i] = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 1200f * t)) * 0.15f * (1f - (float)i / length);
        }
        AudioClip clip = AudioClip.Create("GC Beep (임시)", length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
