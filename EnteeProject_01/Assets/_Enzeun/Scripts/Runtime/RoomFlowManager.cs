using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using UHFPS.Runtime;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 방 한 판의 흐름(조각, 사망, 재시작, 탈출)을 관리합니다.
    /// 기획 원문 규칙:
    /// - 조각을 집는 순간 형광등이 탁 꺼진다 (강제 소등).
    /// - 불이 꺼지면 열려 있던 사물함이 모두 닫히고, 어두운 동안에는 열 수 없다.
    /// - "그것"이 든 사물함을 열거나, 어둠 속에 제한 시간보다 오래 있으면: 점프스케어 → 칠판 앞에서 다시 시작.
    /// - 사망 횟수는 재시작해도 초기화하지 않는다. 칠판 문구와 획 수의 기준이다.
    /// - 조각 3개를 인벤토리에서 열쇠로 합쳐 교실 문을 열면 탈출.
    ///   문 잠금은 UHFPS 기본 기능(DynamicObject statusChange = InventoryItem, unlockItem = 열쇠)을 쓴다.
    /// UHFPS 연동: UHFPS 사망 처리(PlayerHealth)는 씬 리로드라 쓰지 않는다. 씬 안에서 가짜 사망과 재시작을 한다.
    /// 재시작 순서는 아래 ResetRoomAsync 에 명시적으로 쓴다. 순서가 중요해서 공통 인터페이스로 묶지 않는다.
    /// </summary>
    public class RoomFlowManager : MonoBehaviour
    {
        #region Reference
        [SerializeField, Required, LabelText("입력 잠금"), BoxGroup("참조")]
        private InputLockManager _inputLock;

        [SerializeField, Required, LabelText("조명"), BoxGroup("참조")]
        private RoomLightManager _light;

        [SerializeField, Required, LabelText("그것"), BoxGroup("참조")]
        private CreatureManager _creature;

        [SerializeField, Required, LabelText("사물함 전체"), BoxGroup("참조")]
        private Locker[] _lockers;

        [SerializeField, Required, LabelText("열쇠 조각 전체"), BoxGroup("참조")]
        private KeyPiece[] _keyPieces;
        #endregion

        #region Setting
        [SerializeField, Required, LabelText("재시작 위치 (칠판 앞)"), BoxGroup("설정")]
        private Transform _respawnPoint;

        [SerializeField, LabelText("재시작 시선 (x: 좌우, y: 상하)"), BoxGroup("설정")]
        [Tooltip("UHFPS LookController 기준. x = 좌우 회전(yaw), y = 위아래(pitch).")]
        private Vector2 _respawnLook;

        [SerializeField, LabelText("점프스케어 시간 (초)"), BoxGroup("설정"), MinValue(0.1f)]
        private float _jumpscareSeconds = 1.5f;

        [SerializeField, LabelText("재시작 때 인벤토리에서 지울 아이템"), BoxGroup("설정")]
        [Tooltip("조각 A, B, C, 반쪽 열쇠, 열쇠. 조합 중간 결과물까지 전부 넣는다.")]
        private ItemGuid[] _resetItems;
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("진행 상태")]
        public RoomState State { get; private set; }

        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("모은 조각")]
        public int KeyPieceCount { get; private set; }

        /// <summary>
        /// 재시작해도 초기화하지 않는 값입니다. 증가는 IncreaseDeathCount 에서만 합니다.
        /// </summary>
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("사망 횟수")]
        public int DeathCount { get; private set; }

        /// <summary> 진행 상태가 실제로 바뀔 때만 발생합니다. (이전, 다음) </summary>
        public event Action<RoomState, RoomState> OnStateChanged;

        /// <summary> 조각 수가 실제로 바뀔 때만 발생합니다. (이전, 다음) </summary>
        public event Action<int, int> OnKeyPieceCountChanged;

        /// <summary> 사망 횟수가 늘 때 발생합니다. (이전, 다음) </summary>
        public event Action<int, int> OnDeathCountChanged;
        #endregion

        #region Lifecycle
        private void OnEnable()
        {
            _light.OnLightChanged += HandleLightChanged;
            _creature.OnDarkTimeout += HandleDarkTimeout;
        }

        private void OnDisable()
        {
            _light.OnLightChanged -= HandleLightChanged;
            _creature.OnDarkTimeout -= HandleDarkTimeout;
        }

        private void Start()
        {
            StartRoomAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid StartRoomAsync(CancellationToken token)
        {
            // 처음 시작은 플레이어 위치를 옮기지 않습니다. (씬 배치 위치 그대로)
            await ResetRoomAsync(false, token);
        }
        #endregion

        #region Events
        private void HandleLightChanged(LightState prev, LightState next)
        {
            ApplyLockerInteractable(next);

            // 기획: 불이 꺼지면 열려 있던 사물함이 모두 저절로 닫힌다.
            if (next == LightState.Dark)
            {
                CloseAllLockers();
            }
        }

        private void CloseAllLockers()
        {
            CancellationToken token = this.GetCancellationTokenOnDestroy();

            foreach (Locker locker in _lockers)
            {
                if (locker != null && locker.State == LockerState.Open)
                {
                    locker.CloseAsync(token).Forget();
                }
            }
        }

        /// <summary>
        /// Locker 가 열린 순간 부릅니다.
        /// </summary>
        public void HandleLockerOpened(Locker locker)
        {
            if (State != RoomState.Normal)
            {
                return;
            }

            if (_creature.CurrentLocker == locker)
            {
                Die();
            }
        }

        /// <summary>
        /// KeyPiece 를 주운 순간 부릅니다. 조각 수를 올리고 강제로 불을 끕니다.
        /// </summary>
        public void HandleKeyPieceTaken(KeyPiece piece)
        {
            if (State != RoomState.Normal)
            {
                return;
            }

            SetKeyPieceCount(KeyPieceCount + 1);
            _creature.SetStage(KeyPieceCount);
            _light.SetLight(LightState.Dark);
        }

        private void HandleDarkTimeout()
        {
            Die();
        }

        private void ApplyLockerInteractable(LightState lightState)
        {
            bool interactable = lightState == LightState.Normal;

            foreach (Locker locker in _lockers)
            {
                if (locker != null)
                {
                    locker.SetInteractable(interactable);
                }
            }
        }
        #endregion

        #region Death
        [Button("테스트: 사망"), BoxGroup("테스트")]
        public void Die()
        {
            if (State != RoomState.Normal)
            {
                return;
            }

            SetState(RoomState.Dead);
            DieAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid DieAsync(CancellationToken token)
        {
            _inputLock.Request(this);

            try
            {
                await PlayJumpscareAsync(token);
                IncreaseDeathCount();
                await ResetRoomAsync(true, token);
                SetState(RoomState.Normal);
            }
            finally
            {
                // 정상 종료든 취소(파괴)든 이 매니저가 건 잠금은 반드시 풉니다.
                _inputLock.Release(this);
            }
        }

        private async UniTask PlayJumpscareAsync(CancellationToken token)
        {
            // TODO: "그것" 모델과 사운드 표시. UHFPS JumpscareTrigger 는 1회용이라 쓰지 않는다.
            await UniTask.Delay(TimeSpan.FromSeconds(_jumpscareSeconds), cancellationToken: token);
        }

        private void IncreaseDeathCount()
        {
            int prev = DeathCount;
            DeathCount++;
            OnDeathCountChanged?.Invoke(prev, DeathCount);

#if UNITY_EDITOR
            Debug.Log($"[RoomFlowManager] : 사망 횟수 {prev} → {DeathCount}");
#endif
        }
        #endregion

        #region Reset
        /// <summary>
        /// 방을 처음 상태로 되돌립니다. 사망 횟수는 건드리지 않습니다.
        /// 순서: 조명 → 사물함 → 열쇠 조각 → 그것 → 조각 수 → 사물함 상호작용 재판정 → 플레이어 위치.
        /// </summary>
        private async UniTask ResetRoomAsync(bool movePlayer, CancellationToken token)
        {
            // TODO: 눈 감김 연출 (1편 EyeBlinkController 이식 후). 리셋 장면이 보이지 않게 한다.

            // 1. 조명을 먼저 켭니다. "그것"이 리셋 중에 움직이지 않도록.
            _light.ResetState();

            // 2. 열린 사물함을 동시에 닫고 모두 닫힐 때까지 기다립니다.
            UniTask[] closeTasks = new UniTask[_lockers.Length];

            for (int i = 0; i < _lockers.Length; i++)
            {
                if (_lockers[i] != null)
                {
                    closeTasks[i] = _lockers[i].ResetAsync(token);
                }
                else
                {
                    closeTasks[i] = UniTask.CompletedTask;
                }
            }

            await UniTask.WhenAll(closeTasks);

            // 3. 인벤토리에서 조각과 조합 결과물을 지우고, 조각을 사물함 안에 다시 둡니다.
            RemoveResetItems();

            foreach (KeyPiece piece in _keyPieces)
            {
                if (piece != null)
                {
                    piece.ResetState();
                }
            }

            // 4. "그것"을 새 위치에서 시작합니다. (조명이 켜진 뒤라 멈춰 있다)
            _creature.ResetState();

            // 5. 조각 수.
            SetKeyPieceCount(0);

            // 6. 조명 이벤트가 오지 않았을 수 있으므로 사물함 상호작용을 현재 조명으로 다시 판정합니다.
            ApplyLockerInteractable(_light.Current);

            // 7. 플레이어를 칠판 앞으로. Teleport 가 Physics.SyncTransforms 까지 처리합니다.
            if (movePlayer && _respawnPoint != null)
            {
                PlayerPresenceManager.Instance.Teleport(_respawnPoint.position, _respawnLook);
            }

            // TODO: 눈 뜸 연출.
        }

        /// <summary>
        /// 재시작 대상 아이템을 인벤토리에서 모두 지웁니다.
        /// UHFPS 에는 전체 비우기 API 가 없고, RemoveItem(guid) 는 한 칸씩 지우므로 없을 때까지 반복합니다.
        /// </summary>
        private void RemoveResetItems()
        {
            if (_resetItems == null || !Inventory.HasReference)
            {
                return;
            }

            Inventory inventory = Inventory.Instance;

            foreach (ItemGuid item in _resetItems)
            {
                if (item == null)
                {
                    continue;
                }

                bool removed = inventory.RemoveItem(item);

                while (removed)
                {
                    removed = inventory.RemoveItem(item);
                }
            }
        }
        #endregion

        #region Escape
        /// <summary>
        /// 교실 문이 열렸을 때 부릅니다. (문 DynamicObject 의 useEvent1 에 연결)
        /// </summary>
        public void Escape()
        {
            if (State != RoomState.Normal)
            {
                return;
            }

            SetState(RoomState.Escaped);

            // TODO: 엔딩 연출. 글씨의 주인은 밝히지 않는다.
        }
        #endregion

        #region StateChange
        private void SetState(RoomState next)
        {
            if (State == next)
            {
                return;
            }

            RoomState prev = State;
            State = next;
            OnStateChanged?.Invoke(prev, next);
        }

        private void SetKeyPieceCount(int next)
        {
            if (KeyPieceCount == next)
            {
                return;
            }

            int prev = KeyPieceCount;
            KeyPieceCount = next;
            OnKeyPieceCountChanged?.Invoke(prev, next);
        }
        #endregion
    }
}
