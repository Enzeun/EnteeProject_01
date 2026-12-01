using Sirenix.OdinInspector;
using UHFPS.Runtime;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 사물함 안의 열쇠 조각입니다.
    /// 기획: 조각을 집으면 RoomFlowManager 가 조각 수를 올리고 강제로 불을 끈다.
    /// 조각은 판이 시작될 때마다 서로 다른 사물함에 랜덤으로 놓인다 (RoomFlowManager 가 PlaceAt 호출).
    /// 인벤토리는 쓰지 않는다. 조각 3개를 모두 주우면 교실 문이 열린다 (ClassroomDoorUnlock).
    /// 씬 설정: InteractableItem 은 GenericItem 타입 + DisableType Deactivate. GenericItem 은 인벤토리에 넣지 않고 OnTakeEvent 만 발생시킨다.
    /// 이 컴포넌트는 "주웠다"는 순간만 RoomFlowManager 에 알린다.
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

        /// <summary>
        /// 재시작용. 사물함의 열쇠 자리로 옮깁니다. 크기는 그대로 둡니다.
        /// </summary>
        public void PlaceAt(Transform slot)
        {
            transform.SetParent(slot, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }
        #endregion
    }
}
