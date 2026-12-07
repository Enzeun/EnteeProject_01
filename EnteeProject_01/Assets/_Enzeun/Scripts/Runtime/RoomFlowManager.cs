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
    /// 방 한 판의 흐름(쪽지, 사망, 재시작, 탈출)을 관리합니다.
    /// 이야기: 숨바꼭질. 어릴 적 친구는 사물함에 숨었고, 술래였던 플레이어는 찾다 지쳐 불을 끄고 집에 갔다.
    /// 기획 원문 규칙:
    /// - 사물함 안의 쪽지 3장을 읽으며 이야기를 알게 된다. 어떤 쪽지를 먼저 줍든 내용은 읽는 순서대로 나온다.
    /// - 쪽지를 닫는 순간 형광등이 탁 꺼진다 (강제 소등).
    /// - 불이 꺼지면 열려 있던 사물함이 모두 닫히고, 어두운 동안에는 열 수 없다.
    /// - "그것"이 든 사물함을 열거나, 어둠 속에 제한 시간보다 오래 있으면: 점프스케어 → 칠판 앞에서 다시 시작.
    /// - 사망 횟수는 재시작해도 초기화하지 않는다. 칠판 문구와 획 수의 기준이다.
    /// - 쪽지 3장을 모두 읽으면 교실 문이 열리고, 문을 열면 탈출 (ClassroomDoorUnlock 이 NoteCount 를 본다).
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

        [SerializeField, Required, LabelText("쪽지 전체"), BoxGroup("참조")]
        [FormerlySerializedAs("_keyPieces")]
        private StoryNote[] _notes;

        [SerializeField, Required, LabelText("쪽지 읽기 화면"), BoxGroup("참조")]
        private NoteView _noteView;

        [SerializeField, Required, LabelText("점프스케어"), BoxGroup("참조")]
        private JumpscareView _jumpscare;

        [SerializeField, Required, LabelText("엔딩"), BoxGroup("참조")]
        private EndingView _ending;

        [SerializeField, Required, LabelText("재시작 검은 화면"), BoxGroup("참조")]
        private ScreenFader _screenFader;
        #endregion

        #region Setting
        [SerializeField, Required, LabelText("재시작 위치 (칠판 앞)"), BoxGroup("설정")]
        private Transform _respawnPoint;

        [SerializeField, LabelText("재시작 시선 (x: 좌우, y: 상하)"), BoxGroup("설정")]
        [Tooltip("UHFPS LookController 기준. x = 좌우 회전(yaw), y = 위아래(pitch).")]
        private Vector2 _respawnLook;

        [SerializeField, LabelText("재시작 전 암전 유지 (초)"), BoxGroup("설정"), MinValue(0f)]
        [Tooltip("점프스케어가 끝나고 방이 리셋된 뒤, 검은 화면을 이만큼 더 유지하고 밝아집니다.")]
        private float _restartBlackHold = 1f;

        [SerializeField, LabelText("쪽지 내용 (읽는 순서대로)"), BoxGroup("이야기"), TextArea(4, 10)]
        [Tooltip("첫 번째로 읽은 쪽지에 0번, 두 번째에 1번... 줍는 쪽지와 상관없이 이야기 순서가 지켜진다.")]
        private string[] _noteTexts;
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("진행 상태")]
        public RoomState State { get; private set; }

        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("읽은 쪽지")]
        public int NoteCount { get; private set; }

        /// <summary>
        /// 재시작해도 초기화하지 않는 값입니다. 증가는 IncreaseDeathCount 에서만 합니다.
        /// </summary>
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("사망 횟수")]
        public int DeathCount { get; private set; }

        /// <summary> 진행 상태가 실제로 바뀔 때만 발생합니다. (이전, 다음) </summary>
        public event Action<RoomState, RoomState> OnStateChanged;

        /// <summary> 읽은 쪽지 수가 실제로 바뀔 때만 발생합니다. (이전, 다음) </summary>
        public event Action<int, int> OnNoteCountChanged;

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

        #region Note
        /// <summary>
        /// StoryNote 를 상호작용한 순간 부릅니다. 읽기 화면을 띄우고, 닫히면 쪽지 수를 올리고 불을 끕니다.
        /// </summary>
        public void HandleNoteInteract(StoryNote note)
        {
            if (State != RoomState.Normal || _noteView.IsOpen)
            {
                return;
            }

            ReadNoteAsync(note, this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid ReadNoteAsync(StoryNote note, CancellationToken token)
        {
            // 읽는 동안 조작을 잠급니다. 잠금 주인은 읽기 화면입니다 (사망 처리의 잠금과 구분).
            _inputLock.Request(_noteView);

            try
            {
                await _noteView.ReadAsync(GetNoteText(NoteCount), token);
            }
            finally
            {
                _inputLock.Release(_noteView);
            }

            // 읽는 도중 상태가 바뀌었다면 (예: 사망) 반영하지 않습니다.
            if (State != RoomState.Normal)
            {
                return;
            }

            note.MarkRead();
            SetNoteCount(NoteCount + 1);
            _creature.SetStage(NoteCount);

            // 기획: 쪽지를 닫는 순간 형광등이 탁 꺼진다.
            _light.SetLight(LightState.Dark);
        }

        private string GetNoteText(int index)
        {
            if (_noteTexts == null || _noteTexts.Length == 0)
            {
                Debug.LogWarning("[RoomFlowManager] : 쪽지 내용이 비어 있습니다.");
                return "";
            }

            return _noteTexts[Mathf.Clamp(index, 0, _noteTexts.Length - 1)];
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
                // 점프스케어(더 위)에 가려 보이지 않다가, 점프스케어가 사라지면 검은 화면만 남습니다.
                _screenFader.SetBlack();

                await PlayJumpscareAsync(token);
                IncreaseDeathCount();
                await ResetRoomAsync(true, token);

                // 죽음의 여운: 검은 화면을 잠시 유지한 뒤 밝힙니다.
                if (_restartBlackHold > 0f)
                {
                    await UniTask.Delay(TimeSpan.FromSeconds(_restartBlackHold), cancellationToken: token);
                }

                // 검은 화면이 걷히면 새 줄이 생긴 칠판이 보입니다.
                await _screenFader.FadeInAsync(token);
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
        /// 순서: 조명 → 사물함 → 쪽지 → 그것 → 쪽지 수 → 사물함 상호작용 재판정 → 플레이어 위치.
        /// </summary>
        private async UniTask ResetRoomAsync(bool movePlayer, CancellationToken token)
        {
            // 사망 뒤 재시작이라면 DieAsync 가 ScreenFader 로 화면을 가린 상태입니다.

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

            // 3. 쪽지를 다시 켜고 사물함에 랜덤으로 둡니다.
            foreach (StoryNote note in _notes)
            {
                if (note != null)
                {
                    note.ResetState();
                }
            }

            PlaceNotesRandomly();

            // 4. "그것"을 새 위치에서 시작합니다. (조명이 켜진 뒤라 멈춰 있다)
            _creature.ResetState();

            // 5. 쪽지 수.
            SetNoteCount(0);

            // 6. 조명 이벤트가 오지 않았을 수 있으므로 사물함 상호작용을 현재 조명으로 다시 판정합니다.
            ApplyLockerInteractable(_light.Current);

            // 7. 플레이어를 칠판 앞으로. Teleport 가 Physics.SyncTransforms 까지 처리합니다.
            if (movePlayer && _respawnPoint != null)
            {
                PlayerPresenceManager.Instance.Teleport(_respawnPoint.position, _respawnLook);
            }
        }

        /// <summary>
        /// 쪽지를 서로 다른 사물함에 랜덤으로 놓습니다. 쪽지 자리가 없는 사물함은 제외합니다.
        /// 기획: 판이 시작될 때마다(재시작 포함) 쪽지 위치가 바뀐다.
        /// </summary>
        private void PlaceNotesRandomly()
        {
            _slotCandidates.Clear();

            foreach (Locker locker in _lockers)
            {
                if (locker != null && locker.NoteSlot != null)
                {
                    _slotCandidates.Add(locker);
                }
            }

            // Fisher-Yates 셔플: 앞에서부터 쪽지 수만큼 쓰면 서로 다른 사물함이 고르게 뽑힙니다.
            for (int i = _slotCandidates.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (_slotCandidates[i], _slotCandidates[j]) = (_slotCandidates[j], _slotCandidates[i]);
            }

            int count = Mathf.Min(_notes.Length, _slotCandidates.Count);

            if (count < _notes.Length)
            {
                Debug.LogWarning($"[RoomFlowManager] : 쪽지 자리가 있는 사물함({_slotCandidates.Count}개)이 쪽지 수({_notes.Length}개)보다 적습니다.");
            }

            for (int i = 0; i < count; i++)
            {
                if (_notes[i] != null)
                {
                    _notes[i].PlaceAt(_slotCandidates[i].NoteSlot);
                }
            }

#if UNITY_EDITOR
            string placed = "";

            for (int i = 0; i < count; i++)
            {
                // Locker 는 문(Door)에 붙어 있으므로 부모가 사물함 루트입니다.
                placed += _slotCandidates[i].transform.parent.name + " ";
            }

            Debug.Log($"[RoomFlowManager] : 쪽지 배치 → {placed}");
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
            EscapeAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid EscapeAsync(CancellationToken token)
        {
            // 엔딩 중에는 조작을 잠그고 풀지 않습니다. 엔딩이 끝나면 다음 씬으로 가거나 게임이 끝납니다.
            _inputLock.Request(this);
            await _ending.PlayAsync(token);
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

        private void SetNoteCount(int next)
        {
            if (NoteCount == next)
            {
                return;
            }

            int prev = NoteCount;
            NoteCount = next;
            OnNoteCountChanged?.Invoke(prev, next);
        }
        #endregion
    }
}
