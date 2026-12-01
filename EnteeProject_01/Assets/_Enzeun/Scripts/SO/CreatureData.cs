using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.SO
{
    /// <summary>
    /// "그것"의 설정값. 런타임에 바뀌는 값(현재 위치, 타이머)은 여기에 두지 않는다.
    /// 기획: 조각을 하나 집을 때마다 이동 간격이 짧아진다. 수치는 플레이테스트로 조정한다.
    /// </summary>
    [CreateAssetMenu(fileName = "CreatureData", menuName = "Enzeun/CreatureData")]
    public class CreatureData : ScriptableObject
    {
        #region Move
        [SerializeField, LabelText("단계별 이동 간격 (초)"), BoxGroup("이동")]
        [Tooltip("인덱스 = 모은 조각 수. 범위를 넘으면 마지막 값을 쓴다.")]
        private float[] _moveIntervals = { 6f, 4.5f, 3f };

        /// <summary>
        /// 모은 조각 수에 맞는 이동 간격을 돌려줍니다.
        /// </summary>
        public float GetMoveInterval(int stage)
        {
            if (_moveIntervals == null || _moveIntervals.Length == 0)
            {
                Debug.LogWarning($"[CreatureData] : {name} 의 이동 간격이 비어 있어 기본값 5초를 씁니다.");
                return 5f;
            }

            int index = Mathf.Clamp(stage, 0, _moveIntervals.Length - 1);
            return _moveIntervals[index];
        }
        #endregion

        #region Danger
        [SerializeField, LabelText("어둠 제한 시간 (초)"), BoxGroup("위험"), MinValue(1f)]
        private float _darkTimeLimit = 20f;

        public float DarkTimeLimit => _darkTimeLimit;
        #endregion

        #region Sound
        [SerializeField, LabelText("소리 간격 (최소, 최대 초)"), BoxGroup("소리"), MinMaxSlider(0.5f, 10f, true)]
        private Vector2 _soundIntervalRange = new Vector2(1.5f, 4f);

        public Vector2 SoundIntervalRange => _soundIntervalRange;
        #endregion
    }
}
