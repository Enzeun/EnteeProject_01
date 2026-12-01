using Sirenix.OdinInspector;
using UHFPS.Runtime;
using UnityEngine;
using UnityEngine.Serialization;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 교실 문 잠금 판정입니다.
    /// 기획: 사물함 안의 쪽지 3장을 모두 읽으면 문이 열린다.
    /// 문을 열려고 할 때마다 RoomFlowManager 의 쪽지 수를 확인한다. 재시작하면 쪽지 수가 0 이 되므로 다시 잠글 필요가 없다.
    /// 씬 설정: 문 DynamicObject 의 dynamicStatus = Locked, statusChange = CustomScript, unlockScript = 이 컴포넌트.
    /// 문이 열리면 DynamicObject.useEvent1 에서 RoomFlowManager.Escape 를 부른다.
    /// </summary>
    public class ClassroomDoorUnlock : MonoBehaviour, IDynamicUnlock
    {
        [SerializeField, Required, LabelText("방 흐름"), BoxGroup("참조")]
        private RoomFlowManager _flow;

        [SerializeField, LabelText("필요한 쪽지 수"), BoxGroup("설정"), MinValue(1)]
        [FormerlySerializedAs("_requiredPieces")]
        private int _requiredNotes = 3;

        public void OnTryUnlock(DynamicObject dynamicObject)
        {
            bool canUnlock = _flow.NoteCount >= _requiredNotes;
            dynamicObject.TryUnlockResult(canUnlock);

#if UNITY_EDITOR
            Debug.Log($"[ClassroomDoorUnlock] : 쪽지 {_flow.NoteCount}/{_requiredNotes}, 열림 {canUnlock}");
#endif
        }
    }
}
