using System;
using System.Collections.Generic;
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
    /// - 인벤토리는 쓰지 않는다. 조각 3개를 모두 주우면 교실 문이 열리고, 문을 열면 탈출.
    ///   문 잠금 판정은 ClassroomDoorUnlock 이 이 클래스의 KeyPieceCount 를 보고 한다.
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

        [SerializeField, Required, LabelText("점프스케어"), BoxGroup("참조")]
        private JumpscareView _jumpscare;
        #endregion

        #region Setting
        [SerializeField, Required, LabelText("재시작 위치 (칠판 앞)"), BoxGroup("설정")]
        private Transform _respawnPoint;

        [SerializeField, LabelText("재시작 시선 (x: 좌우, y: 상하)"), BoxGroup("설정")]
        [Tooltip("UHFPS LookController 기준. x = 좌우 회전(yaw), y = 위아래(pitch).")]
        private Vector2 _respawnLook;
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

        private readonly List<Locker> _slotCandidates = new List<Locker>();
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
            // 연출은 JumpscareView 가 담당합니다. 입력 잠금은 DieAsync 가 이미 걸어 둔 상태입니다.
            await _jumpscare.PlayAsync(token);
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

            // 3. 조각을 다시 켜고 사물함에 랜덤으로 둡니다.
            foreach (KeyPiece piece in _keyPieces)
            {
                if (piece != null)
                {
                    piece.ResetState();
                }
            }

            PlaceKeyPiecesRandomly();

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
        /// 열쇠 조각을 서로 다른 사물함에 랜덤으로 놓습니다. 열쇠 자리가 없는 사물함은 제외합니다.
        /// 기획: 판이 시작될 때마다(재시작 포함) 조각 위치가 바뀐다.
        /// </summary>
        private void PlaceKeyPiecesRandomly()
        {
            _slotCandidates.Clear();

            foreach (Locker locker in _lockers)
            {
                if (locker != null && locker.KeySlot != null)
                {
                    _slotCandidates.Add(locker);
                }
            }

            // Fisher-Yates 셔플: 앞에서부터 조각 수만큼 쓰면 서로 다른 사물함이 고르게 뽑힙니다.
            for (int i = _slotCandidates.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (_slotCandidates[i], _slotCandidates[j]) = (_slotCandidates[j], _slotCandidates[i]);
            }

            int count = Mathf.Min(_keyPieces.Length, _slotCandidates.Count);

            if (count < _keyPieces.Length)
            {
                Debug.LogWarning($"[RoomFlowManager] : 열쇠 자리가 있는 사물함({_slotCandidates.Count}개)이 조각 수({_keyPieces.Length}개)보다 적습니다.");
            }

            for (int i = 0; i < count; i++)
            {
                if (_keyPieces[i] != null)
                {
                    _keyPieces[i].PlaceAt(_slotCandidates[i].KeySlot);
                }
            }

#if UNITY_EDITOR
            string placed = "";

            for (int i = 0; i < count; i++)
            {
                // Locker 는 문(Door)에 붙어 있으므로 부모가 사물함 루트입니다.
                placed += _slotCandidates[i].transform.parent.name + " ";
            }

            Debug.Log($"[RoomFlowManager] : 열쇠 조각 배치 → {placed}");
#endif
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
