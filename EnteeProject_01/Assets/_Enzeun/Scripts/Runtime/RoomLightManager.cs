using System;
using Sirenix.OdinInspector;
using UHFPS.Runtime;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 교실 조명 상태의 유일한 기준입니다.
    /// 기획: 불 켜짐 = "그것" 멈춤, 사물함 열 수 있음. 불 꺼짐 = "그것" 이동, 소리 단서.
    /// 주의: InteractableLight.SetLightState 는 UHFPS 의 OnLightOn/OnLightOff 를 발생시키지 않는다.
    /// 그래서 다른 시스템은 UHFPS 이벤트가 아니라 이 클래스의 OnLightChanged 만 구독한다.
    /// 씬 설정: 전등 오브젝트는 Interact 레이어에서 빼서 플레이어가 직접 끄고 켜지 못하게 한다. 스위치만 상호작용한다.
    /// </summary>
    public class RoomLightManager : MonoBehaviour
    {
        #region Reference
        [SerializeField, Required, LabelText("교실 전등"), BoxGroup("참조")]
        private InteractableLight[] _lights;

        [SerializeField, Required, LabelText("스위치"), BoxGroup("참조")]
        private SimpleSwitcher _switcher;
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("현재 조명")]
        public LightState Current { get; private set; }

        /// <summary>
        /// 조명 상태가 실제로 바뀔 때만 발생합니다. (이전, 다음)
        /// </summary>
        public event Action<LightState, LightState> OnLightChanged;
        #endregion

        #region Lifecycle
        private void OnEnable()
        {
            if (_switcher != null)
            {
                _switcher.OnSwitch.AddListener(HandleSwitch);
            }
        }

        private void OnDisable()
        {
            if (_switcher != null)
            {
                _switcher.OnSwitch.RemoveListener(HandleSwitch);
            }
        }
        #endregion

        #region Light
        /// <summary>
        /// 조명 상태를 바꿉니다. 같은 상태면 아무것도 하지 않습니다.
        /// 강제 소등(조각 획득)도 이 메서드를 씁니다.
        /// </summary>
        public void SetLight(LightState next)
        {
            if (Current == next)
            {
                return;
            }

            LightState prev = Current;
            Current = next;
            ApplyVisual(next);
            OnLightChanged?.Invoke(prev, next);

#if UNITY_EDITOR
            Debug.Log($"[RoomLightManager] : 조명 {prev} → {next}");
#endif
        }

        [Button("테스트: 토글"), BoxGroup("테스트")]
        public void Toggle()
        {
            if (Current == LightState.Normal)
            {
                SetLight(LightState.Dark);
            }
            else
            {
                SetLight(LightState.Normal);
            }
        }

        /// <summary>
        /// 재시작용. 불을 켜고, 상태가 이미 켜짐이어도 전등과 스위치 모습을 다시 맞춥니다.
        /// </summary>
        public void ResetState()
        {
            SetLight(LightState.Normal);
            ApplyVisual(LightState.Normal);
        }

        private void HandleSwitch(bool isOn)
        {
            if (isOn)
            {
                SetLight(LightState.Normal);
            }
            else
            {
                SetLight(LightState.Dark);
            }
        }

        private void ApplyVisual(LightState state)
        {
            bool isOn = state == LightState.Normal;

            foreach (InteractableLight roomLight in _lights)
            {
                if (roomLight != null)
                {
                    roomLight.SetLightState(isOn);
                }
            }

            // SetSwitcherState 는 OnSwitch 를 발생시키지 않으므로 HandleSwitch 로 되돌아오지 않습니다.
            if (_switcher != null)
            {
                _switcher.SetSwitcherState(isOn);
            }
        }
        #endregion
    }
}
