using Sirenix.OdinInspector;
using UHFPS.Runtime;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 교실 문 잠금 판정입니다.
    /// 기획: 인벤토리 없이, 열쇠 조각 3개를 모두 주우면 문이 열린다.
    /// 문을 열려고 할 때마다 RoomFlowManager 의 조각 수를 확인한다. 재시작하면 조각 수가 0 이 되므로 다시 잠글 필요가 없다.
    /// 씬 설정: 문 DynamicObject 의 dynamicStatus = Locked, statusChange = CustomScript, unlockScript = 이 컴포넌트.
    /// 문이 열리면 DynamicObject.useEvent1 에서 RoomFlowManager.Escape 를 부른다.
    /// </summary>
    public class ClassroomDoorUnlock : MonoBehaviour, IDynamicUnlock
    {
        [SerializeField, Required, LabelText("방 흐름"), BoxGroup("참조")]
        private RoomFlowManager _flow;

        [SerializeField, LabelText("필요한 조각 수"), BoxGroup("설정"), MinValue(1)]
        private int _requiredPieces = 3;

        public void OnTryUnlock(DynamicObject dynamicObject)
        {
            bool canUnlock = _flow.KeyPieceCount >= _requiredPieces;
            dynamicObject.TryUnlockResult(canUnlock);

#if UNITY_EDITOR
            Debug.Log($"[ClassroomDoorUnlock] : 조각 {_flow.KeyPieceCount}/{_requiredPieces}, 열림 {canUnlock}");
#endif
        }
    }
}
