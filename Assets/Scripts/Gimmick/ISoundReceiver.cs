using UnityEngine;

// 소리의 높낮이 (스테이지 4부터 마우스 휠로 바꾼다)
//  Low  : 저음. 느리고 멀리 가며, 얇은 벽(SoundPermeable)을 통과하고 숨은 전선(HiddenWire)을 드러낸다
//  Mid  : 기본 손뼉
//  High : 고음. 빠르고 짧게 퍼지며, 유리(GlassPanel)를 깨뜨린다
public enum SoundFrequency { Low, Mid, High }

// 소리 한 줄기가 물체에 부딪혔을 때 전해지는 정보
public struct SoundHit
{
    public bool strong;               // 일부러 낸 큰 소리(손뼉)인지 (발소리는 false)
    public bool viaReflector;         // 바로 직전에 반사판에서 꺾여 온 소리인지
    public int reflections;           // 반사판을 연속으로 몇 번 거쳐 왔는지 (다른 벽에 튕기면 0)
    public SoundFrequency frequency;  // 소리의 높낮이
    public Vector2 point;             // 부딪힌 지점
}

// 소리(음파 줄기)에 맞았을 때 반응하는 물체 (센서, 유리 등)
// EchoSystem 이 음파가 단단한 물체에 부딪힐 때마다, 그 물체가 이 인터페이스를 가지고 있으면 알려 준다
public interface ISoundReceiver
{
    void OnSoundHit(SoundHit hit);
}
