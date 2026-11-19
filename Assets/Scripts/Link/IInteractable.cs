// 플레이어가 E 키로 상호작용할 수 있는 물체들이 공통으로 가져야 하는 인터페이스
public interface IInteractable
{
    // player: 상호작용을 시도한 플레이어
    void Interact(PlayerController player);

    // 가까이 가서 바라보면 화면에 뜨는 안내 문구 (예: "E  반사판 돌리기")
    string PromptText { get; }
}
