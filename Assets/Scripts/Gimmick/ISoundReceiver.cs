// 소리(음파 줄기)에 맞았을 때 반응하는 물체 (센서 등)
// EchoSystem 이 음파가 단단한 물체에 부딪힐 때마다, 그 물체가 이 인터페이스를 가지고 있으면 알려 준다
//  strong       : 일부러 낸 큰 소리(손뼉)인지 (발소리는 false)
//  viaReflector : 그 소리가 반사판에서 꺾여 온 것인지
public interface ISoundReceiver
{
    void OnSoundHit(bool strong, bool viaReflector);
}
