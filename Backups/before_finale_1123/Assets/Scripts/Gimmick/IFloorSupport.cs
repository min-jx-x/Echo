// 구덩이 위에서 플레이어를 받쳐 주는 것 (다리, 굳은 소리 발판 등)
// Pit 은 플레이어 발밑에 이 인터페이스를 가진 물체가 있고 IsSupporting 이 true 면 떨어뜨리지 않는다
// 좀비 실습의 IItem, IDamageable 처럼 "종류가 달라도 같은 방법으로 다루기" 위한 인터페이스
public interface IFloorSupport
{
    bool IsSupporting { get; }
}
