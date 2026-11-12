// 플레이어가 E 키로 상호작용할 수 있는 물체들이 공통으로 가져야 하는 인터페이스
public interface IInteractable
{
    // player: 상호작용을 시도한 플레이어
    void Interact(PlayerController player);
}
