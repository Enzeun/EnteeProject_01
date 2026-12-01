using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using UHFPS.Runtime;
using UnityEngine;
using UnityEngine.Serialization;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 교실 사물함 하나입니다.
    /// 기획 원문 규칙:
    /// - 불이 켜져 있을 때만 상호작용 한 번으로 바로 열린다(드래그 없음). 플레이어가 다시 닫을 수도 있다.
    /// - 불이 꺼지면 모든 사물함이 저절로 닫히고, 어두운 동안에는 열 수 없다.
    /// 판정("그것"이 있는지)은 이 클래스가 하지 않고 RoomFlowManager 에 알린다.
    /// 상태 추적: 열림은 상호작용 순간(InteractStart), 닫힘은 UHFPS 의 닫힘 이벤트(useEvent2)로 판단한다.
    /// 그래서 플레이어가 직접 닫거나 여는 도중에 되돌려도 상태가 어긋나지 않는다.
    /// 씬 설정: 같은 오브젝트의 DynamicObject 는 Openable + Dynamic 타입. 열리는 방향은 DynamicObject 인스펙터에서 정한다.
    /// UHFPS InteractController 는 DynamicObject(IInteractStartPlayer)를 먼저 부르고 이 클래스(IInteractStart)를 그다음에 부른다.
    /// </summary>
    [RequireComponent(typeof(DynamicObject))]
    public class Locker : MonoBehaviour, IInteractStart
    {
        #region Setting
        [SerializeField, Required, LabelText("방 흐름"), BoxGroup("참조")]
        private RoomFlowManager _flow;

        [SerializeField, LabelText("인접 사물함"), BoxGroup("설정")]
        [Tooltip("\"그것\"이 이 칸에서 옮겨 갈 수 있는 사물함")]
        private Locker[] _neighbors;

        [SerializeField, LabelText("첫 시작 위치 금지"), BoxGroup("설정")]
        [Tooltip("플레이어가 가장 먼저 열게 될 가까운 사물함. 재시작 때 \"그것\"이 여기서 시작하지 않는다.")]
        private bool _isSafeStart;

        [SerializeField, LabelText("닫힘 대기 최대 (초)"), BoxGroup("설정"), MinValue(0.5f)]
        [Tooltip("불이 꺼지거나 재시작할 때 열린 사물함이 닫히기를 기다리는 최대 시간")]
        private float _closeTimeout = 3f;

        [SerializeField, LabelText("쪽지 자리"), BoxGroup("설정")]
        [Tooltip("쪽지가 랜덤으로 놓일 위치. 문(회전)이 아니라 사물함 몸통 쪽 자식으로 둔다.")]
        [FormerlySerializedAs("_keySlot")]
        private Transform _noteSlot;

        public IReadOnlyList<Locker> Neighbors => _neighbors;
        public bool IsSafeStart => _isSafeStart;
        public Transform NoteSlot => _noteSlot;
        #endregion

        #region State
        private DynamicObject _dynamicObject;

        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("상태")]
        public LockerState State { get; private set; }

        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("열 수 있음")]
        public bool IsInteractable { get; private set; } = true;

        /// <summary>
        /// 상태가 실제로 바뀔 때만 발생합니다. (이전, 다음)
        /// </summary>
        public event Action<LockerState, LockerState> OnStateChanged;
        #endregion

        #region Lifecycle
        private void Awake()
        {
            _dynamicObject = GetComponent<DynamicObject>();
        }

        private void OnEnable()
        {
            _dynamicObject.useEvent2.AddListener(HandleClosed);
        }

        private void OnDisable()
        {
            _dynamicObject.useEvent2.RemoveListener(HandleClosed);
        }
        #endregion

        #region Interact
        /// <summary>
        /// UHFPS 가 상호작용 순간에 부릅니다. 닫혀 있던 사물함을 여는 순간에만 판정을 요청합니다.
        /// (useEvent1 은 문이 2% 움직였을 때라 판정 시점으로 쓰지 않는다)
        /// </summary>
        public void InteractStart()
        {
            if (!IsInteractable || State == LockerState.Open)
            {
                // 열린 사물함을 닫는 상호작용. 닫힘은 HandleClosed 에서 반영합니다.
                return;
            }

            SetState(LockerState.Open);
            _flow.HandleLockerOpened(this);
        }

        /// <summary>
        /// 불 상태에 따라 RoomFlowManager 가 부릅니다. 불이 꺼지면 열 수도, 닫을 수도 없습니다.
        /// </summary>
        public void SetInteractable(bool interactable)
        {
            IsInteractable = interactable;
            _dynamicObject.isInteractLocked = !interactable;
        }

        private void HandleClosed()
        {
            SetState(LockerState.Normal);
        }

        private void SetState(LockerState next)
        {
            if (State == next)
            {
                return;
            }

            LockerState prev = State;
            State = next;
            OnStateChanged?.Invoke(prev, next);
        }
        #endregion

        #region Close
        /// <summary>
        /// 열린 사물함을 닫고, 닫힘 애니메이션이 끝날 때까지 기다립니다. 불이 꺼질 때와 재시작 때 씁니다.
        /// UHFPS 에는 즉시 닫는 API 가 없고, 움직이는 중에는 SetCloseState 가 무시될 수 있어 닫힐 때까지 다시 요청합니다.
        /// isInteractLocked 는 플레이어 상호작용만 막고 SetCloseState 는 막지 않는다.
        /// </summary>
        public async UniTask CloseAsync(CancellationToken token)
        {
            float elapsed = 0f;

            while (_dynamicObject.IsOpened && elapsed < _closeTimeout)
            {
                _dynamicObject.SetCloseState();
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                elapsed += Time.deltaTime;
            }

            if (_dynamicObject.IsOpened)
            {
                Debug.LogWarning($"[Locker] : {name} 이(가) {_closeTimeout}초 안에 닫히지 않았습니다.");
            }

            SetState(LockerState.Normal);
        }

        /// <summary>
        /// 재시작용. 닫은 뒤 다시 열 수 있는 상태로 되돌립니다.
        /// </summary>
        public async UniTask ResetAsync(CancellationToken token)
        {
            await CloseAsync(token);
            SetInteractable(true);
        }
        #endregion
    }
}
