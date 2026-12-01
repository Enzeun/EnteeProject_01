using Sirenix.OdinInspector;
using UHFPS.Runtime;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 사물함 안의 열쇠 조각입니다.
    /// 기획: 조각을 집으면 RoomFlowManager 가 조각 수를 올리고 강제로 불을 끈다.
    /// 조각 3개는 인벤토리에서 Combine 으로 열쇠 1개로 합친다 (조각 A·B·C → 반쪽 열쇠 → 열쇠).
    /// 씬 설정: InteractableItem 은 InventoryItem 타입 + DisableType Deactivate. 조각마다 다른 아이템(A, B, C)을 지정한다.
    /// 같은 아이템이면 한 칸에 쌓여서 서로 Combine 할 수 없다.
    /// 이 컴포넌트는 "주웠다"는 순간만 RoomFlowManager 에 알린다. 인벤토리 정리는 RoomFlowManager 가 한다.
    /// </summary>
    [RequireComponent(typeof(InteractableItem))]
    public class KeyPiece : MonoBehaviour
    {
        #region Reference
        [SerializeField, Required, LabelText("방 흐름"), BoxGroup("참조")]
        private RoomFlowManager _flow;

        private InteractableItem _item;
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("주웠음")]
        public bool IsTaken { get; private set; }
        #endregion

        #region Lifecycle
        private void Awake()
        {
            _item = GetComponent<InteractableItem>();
        }

        // 주우면 UHFPS 가 오브젝트를 끄고, 재시작 때 다시 켜므로 OnEnable/OnDisable 에서 대칭으로 구독합니다.
        private void OnEnable()
        {
            _item.OnTakeEvent.AddListener(HandleTaken);
        }

        private void OnDisable()
        {
            _item.OnTakeEvent.RemoveListener(HandleTaken);
        }
        #endregion

        #region Take
        private void HandleTaken()
        {
            if (IsTaken)
            {
                return;
            }

            IsTaken = true;
            _flow.HandleKeyPieceTaken(this);
        }

        /// <summary>
        /// 재시작용. 조각을 다시 사물함 안에 둡니다.
        /// 확인 필요: Deactivate 로 주울 때 SaveGameManager.RemoveSaveable 이 불리는데, 다시 켜도 문제없는지.
        /// </summary>
        public void ResetState()
        {
            IsTaken = false;
            gameObject.SetActive(true);
        }
        #endregion
    }
}
