using UnityEngine;

// 물체마다 다른 반향음: 손뼉 소리가 닿으면 재질에 맞는 소리가 그 자리에서 울린다
//  금속(서버랙, 반사판) "탱" / 나무(책상, 의자) "톡" / 유리 "팅"
//  소리는 음파가 실제로 닿는 순간 나므로, 멀리 있는 물체일수록 늦게 울린다 (진짜 메아리처럼)
public class SurfaceSound : MonoBehaviour
{
    public AudioClip clip;
    public float volume = 0.6f;

    private int lastClap = -1;
    private static int playedThisClap;
    private static int playedClapId = -1;
    private const int MaxPerClap = 6;   // 손뼉 한 번에 너무 많이 울리지 않게

    // clapId: 몇 번째 손뼉인지. 같은 손뼉에 같은 물체는 한 번만 울린다
    public void Ring(Vector2 point, int clapId, float pitch)
    {
        if (clip == null || clapId == lastClap)
        {
            return;
        }
        if (playedClapId != clapId)
        {
            playedClapId = clapId;
            playedThisClap = 0;
        }
        if (playedThisClap >= MaxPerClap)
        {
            return;
        }
        lastClap = clapId;
        playedThisClap++;

        GameObject soundObject = new GameObject("Surface Sound");
        soundObject.transform.position = new Vector3(point.x, point.y, -0.8f);
        AudioSource source = soundObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch * Random.Range(0.95f, 1.05f);
        source.spatialBlend = 1f;           // 3D: 왼쪽/오른쪽, 거리가 들린다
        source.minDistance = 1.5f;
        source.maxDistance = 14f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.Play();
        Destroy(soundObject, clip.length / Mathf.Max(0.5f, source.pitch) + 0.1f);
    }
}
