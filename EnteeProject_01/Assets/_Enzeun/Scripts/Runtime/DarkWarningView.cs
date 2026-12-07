using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Serialization;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 어둠 제한 시간이 얼마 남지 않았을 때 빨간 화면 경고를 보여 줍니다. 연출만 담당하고 판정은 CreatureManager 가 한다.
    /// 기획 원문 규칙:
    /// - 제한 시간이 5초 남았을 때부터 빨간색이 화면 바깥에서 안쪽으로 들어온다.
    /// - 불을 켜면(타이머 초기화) 바로 사라진다.
    /// 구현: RetroDither 셰이더의 전역 값(_EnteeWarnAmount, _EnteeWarnColor)을 0~1 로 움직인다. 0초에 가까울수록 진해지고 빠르게 맥동한다.
    /// Volume(Vignette)은 색을 곱하는 방식이라 검은 화면에서 보이지 않아서, 셰이더에서 빨강을 더하는 방식으로 바꿨다.
    /// 머티리얼 에셋이 아니라 전역 값을 쓰므로 Play 중 값이 에셋에 저장되지 않는다.
    /// </summary>
    public class DarkWarningView : MonoBehaviour
    {
        #region Reference
        [SerializeField, Required, LabelText("그것"), BoxGroup("참조")]
        private CreatureManager _creature;

        [SerializeField, Required, LabelText("설정 데이터"), BoxGroup("참조")]
        private CreatureData _data;
        #endregion

        #region Setting
        [SerializeField, LabelText("경고 색"), BoxGroup("설정")]
        private Color _color = new Color(0.8f, 0.02f, 0.02f);

        [SerializeField, LabelText("경고 시작 (남은 초)"), BoxGroup("설정"), MinValue(0.1f)]
        private float _warningSeconds = 5f;

        [SerializeField, LabelText("최대 세기"), BoxGroup("설정"), Range(0f, 1f)]
        [FormerlySerializedAs("_maxWeight")]
        private float _maxAmount = 1f;

        [SerializeField, LabelText("맥동 폭"), BoxGroup("설정"), Range(0f, 1f)]
        [Tooltip("0 이면 맥동 없이 일정하게 진해지고, 1 이면 박동마다 크게 출렁입니다.")]
        private float _pulseDepth = 0.35f;

        [SerializeField, LabelText("맥동 속도 (시작, 끝 Hz)"), BoxGroup("설정"), MinMaxSlider(0.5f, 6f, true)]
        private Vector2 _pulseRate = new Vector2(1.2f, 3f);
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("경고 진행도 (0~1)")]
        public float Progress { get; private set; }

        private float _pulsePhase;

        private static readonly int WarnAmountId = Shader.PropertyToID("_EnteeWarnAmount");
        private static readonly int WarnColorId = Shader.PropertyToID("_EnteeWarnColor");
        #endregion

        #region Lifecycle
        private void OnEnable()
        {
            ResetState();
        }

        private void OnDisable()
        {
            ResetState();
        }

        private void Update()
        {
            // "그것"은 불이 꺼져 있을 때만 enabled 이다. 켜져 있거나 사망 처리 중이면 경고를 끈다.
            if (!_creature.enabled)
            {
                if (Progress > 0f)
                {
                    ResetState();
                }

                return;
            }

            float remaining = _data.DarkTimeLimit - _creature.DarkTime;

            if (remaining > _warningSeconds)
            {
                if (Progress > 0f)
                {
                    ResetState();
                }

                return;
            }

            Progress = Mathf.Clamp01(1f - remaining / _warningSeconds);

            float rate = Mathf.Lerp(_pulseRate.x, _pulseRate.y, Progress);
            _pulsePhase += rate * Time.deltaTime;

            // 0~1 사이 박동 값. 진행도가 높을수록 기본 세기도 올라간다.
            float beat = 0.5f + 0.5f * Mathf.Sin(_pulsePhase * Mathf.PI * 2f);
            float pulse = 1f - _pulseDepth * beat;

            Shader.SetGlobalColor(WarnColorId, _color);
            Shader.SetGlobalFloat(WarnAmountId, _maxAmount * Progress * pulse);
        }
        #endregion

        #region Warning
        /// <summary>
        /// 경고를 끄고 맥동을 처음부터 다시 셉니다.
        /// </summary>
        public void ResetState()
        {
            Progress = 0f;
            _pulsePhase = 0f;

            // 전역 값은 Play 가 끝나도 에디터에 남으므로, 끌 때 반드시 0 으로 되돌린다.
            Shader.SetGlobalFloat(WarnAmountId, 0f);
        }
        #endregion

        #region Test
        [Button("테스트: 경고 미리보기"), BoxGroup("테스트")]
        private void DebugPreview(float amount = 0.7f)
        {
            Shader.SetGlobalColor(WarnColorId, _color);
            Shader.SetGlobalFloat(WarnAmountId, Mathf.Clamp01(amount));
        }

        [Button("테스트: 미리보기 끄기"), BoxGroup("테스트")]
        private void DebugClear()
        {
            Shader.SetGlobalFloat(WarnAmountId, 0f);
        }
        #endregion
    }
}
