using Sirenix.OdinInspector;
using UHFPS.Runtime;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 사물함 안의 쪽지 한 장입니다. 3장을 모두 읽으면 교실 문이 열린다.
    /// 기획: 쪽지를 읽으며 숨바꼭질 이야기를 알게 된다. 쪽지를 닫는 순간 형광등이 탁 꺼진다.
    /// 어떤 쪽지를 먼저 줍든 이야기 순서는 지켜지도록, 내용은 읽는 순서대로 RoomFlowManager 가 정한다.
    /// 이 컴포넌트는 상호작용 순간만 RoomFlowManager 에 알린다. 읽기 화면과 소등은 RoomFlowManager 가 한다.
    /// 씬 설정: Interact 레이어 + 콜라이더. UHFPS InteractableItem 은 붙이지 않는다 (조사 모드를 쓰지 않음).
    /// </summary>
    public class StoryNote : MonoBehaviour, IInteractStart, IInteractTitle
    {
        #region Reference
        [SerializeField, Required, LabelText("방 흐름"), BoxGroup("참조")]
        private RoomFlowManager _flow;

        [SerializeField, LabelText("상호작용 이름"), BoxGroup("설정")]
        private string _title = "Note";

        [SerializeField, LabelText("버튼 이름"), BoxGroup("설정")]
        private string _actionName = "Read";
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("읽었음")]
        public bool IsRead { get; private set; }
        #endregion

        #region Interact
        public void InteractStart()
        {
            if (IsRead)
            {
                return;
            }

            _flow.HandleNoteInteract(this);
        }

        public TitleParams InteractTitle()
        {
            return new TitleParams
            {
                title = _title,
                button1 = _actionName
            };
        }

        /// <summary>
        /// 읽기 화면을 닫은 뒤 RoomFlowManager 가 부릅니다. 쪽지를 치웁니다.
        /// </summary>
        public void MarkRead()
        {
            IsRead = true;
            gameObject.SetActive(false);
        }
        #endregion

        #region Reset
        /// <summary>
        /// 재시작용. 쪽지를 다시 사물함 안에 둡니다.
        /// </summary>
        public void ResetState()
        {
            IsRead = false;
            gameObject.SetActive(true);
        }

        /// <summary>
        /// 재시작용. 사물함의 쪽지 자리로 옮깁니다. 크기는 그대로 둡니다.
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
