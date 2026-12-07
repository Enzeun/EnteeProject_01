using System;
using System.Collections.Generic;
using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// "그것"의 위치와 이동을 관리합니다.
    /// 기획 원문 규칙:
    /// - 불이 켜져 있으면 움직이지 않는다. 불이 꺼져 있으면 일정 간격으로 다른 사물함(전체 중 랜덤)으로 옮긴다.
    ///   (1.0 은 인접 사물함으로만 이동했음. 2026-12-07 전체 랜덤으로 변경. Locker.Neighbors 는 지금 쓰지 않음)
    /// - 조각을 하나 집을 때마다 이동 간격이 짧아진다.
    /// - 어둠 속에 제한 시간보다 오래 있으면 "그것"이 나온다(사망).
    /// 구현: 불이 꺼져 있을 때만 enabled = true. 켜져 있을 땐 Update 비용이 0이고, "켜져 있으면 안 움직인다"가 구조로 보장된다.
    /// </summary>
    public class CreatureManager : MonoBehaviour
    {
        #region Setting
        [SerializeField, Required, LabelText("설정 데이터"), BoxGroup("참조")]
        private CreatureData _data;

        [SerializeField, Required, LabelText("조명"), BoxGroup("참조")]
        private RoomLightManager _light;

        [SerializeField, Required, LabelText("사물함 전체"), BoxGroup("참조")]
        private Locker[] _lockers;

        [SerializeField, LabelText("시드 고정"), BoxGroup("디버그")]
        private bool _useFixedSeed;

        [SerializeField, LabelText("시드"), BoxGroup("디버그"), ShowIf(nameof(_useFixedSeed))]
        private int _seed;
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("현재 사물함")]
        public Locker CurrentLocker { get; private set; }

        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("단계 (모은 조각 수)")]
        public int Stage { get; private set; }

        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("이동 타이머")]
        public float MoveTimer { get; private set; }

        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("어둠 누적 시간")]
        public float DarkTime { get; private set; }

        /// <summary>
        /// 위치가 실제로 바뀔 때만 발생합니다. (이전, 다음)
        /// </summary>
        public event Action<Locker, Locker> OnMoved;

        /// <summary>
        /// 어둠 제한 시간을 넘겼을 때 한 번 발생합니다.
        /// </summary>
        public event Action OnDarkTimeout;

        private System.Random _random;
        private readonly List<Locker> _candidates = new List<Locker>();
        #endregion

        #region Lifecycle
        // enabled 를 불 상태로 켜고 끄기 때문에 OnEnable/OnDisable 이 아니라 Awake/OnDestroy 에서 구독합니다.
        private void Awake()
        {
            if (_useFixedSeed)
            {
                _random = new System.Random(_seed);
            }
            else
            {
                _random = new System.Random();
            }

            _light.OnLightChanged += HandleLightChanged;
            enabled = false;
        }

        private void OnDestroy()
        {
            if (_light != null)
            {
                _light.OnLightChanged -= HandleLightChanged;
            }
        }

        private void Update()
        {
            DarkTime += Time.deltaTime;

            if (DarkTime >= _data.DarkTimeLimit)
            {
                enabled = false;
                OnDarkTimeout?.Invoke();
                return;
            }

            MoveTimer += Time.deltaTime;

            if (MoveTimer >= _data.GetMoveInterval(Stage))
            {
                MoveTimer = 0f;
                MoveToRandomLocker();
            }
        }
        #endregion

        #region Move
        private void HandleLightChanged(LightState prev, LightState next)
        {
            // 불이 켜지면 멈추고, 다시 꺼질 때 타이머를 새로 셉니다.
            MoveTimer = 0f;
            DarkTime = 0f;
            enabled = next == LightState.Dark;
        }

        /// <summary>
        /// 현재 사물함을 뺀 나머지 닫힌 사물함 중 하나로 옮깁니다. 갈 곳이 없으면 그대로 있습니다.
        /// </summary>
        private void MoveToRandomLocker()
        {
            _candidates.Clear();

            foreach (Locker locker in _lockers)
            {
                if (locker != null && locker != CurrentLocker && locker.State == LockerState.Normal)
                {
                    _candidates.Add(locker);
                }
            }

            if (_candidates.Count == 0)
            {
                return;
            }

            SetLocker(_candidates[_random.Next(_candidates.Count)]);
        }

        private void SetLocker(Locker next)
        {
            if (CurrentLocker == next)
            {
                return;
            }

            Locker prev = CurrentLocker;
            CurrentLocker = next;
            OnMoved?.Invoke(prev, next);

#if UNITY_EDITOR
            string prevName = "없음";

            if (prev != null)
            {
                prevName = prev.name;
            }

            Debug.Log($"[CreatureManager] : 이동 {prevName} → {next.name}");
#endif
        }

        [Button("테스트: 지금 이동"), BoxGroup("테스트")]
        private void DebugMoveNow()
        {
            MoveToRandomLocker();
        }
        #endregion

        #region Stage
        /// <summary>
        /// 모은 조각 수를 단계로 씁니다. 단계가 오르면 이동 간격이 짧아집니다.
        /// </summary>
        public void SetStage(int stage)
        {
            Stage = Mathf.Max(0, stage);
        }
        #endregion

        #region Reset
        /// <summary>
        /// 재시작용. 첫 시작 금지가 아닌 사물함 중 하나에서 다시 시작합니다.
        /// RoomLightManager.ResetState 뒤에 불러야 합니다. (불이 켜진 상태라 멈춰 있어야 한다)
        /// </summary>
        public void ResetState()
        {
            enabled = false;
            Stage = 0;
            MoveTimer = 0f;
            DarkTime = 0f;

            _candidates.Clear();

            foreach (Locker locker in _lockers)
            {
                if (locker != null && !locker.IsSafeStart)
                {
                    _candidates.Add(locker);
                }
            }

            if (_candidates.Count == 0)
            {
                Debug.LogWarning("[CreatureManager] : 시작할 수 있는 사물함이 없습니다. 사물함 목록과 첫 시작 금지 설정을 확인하세요.");
                return;
            }

            SetLocker(_candidates[_random.Next(_candidates.Count)]);
        }
        #endregion
    }
}
