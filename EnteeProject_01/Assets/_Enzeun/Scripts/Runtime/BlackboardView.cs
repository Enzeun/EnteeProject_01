using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 칠판 연출만 담당합니다.
    /// 기획 원문 규칙:
    /// - 시작 두 줄은 항상 보인다 (이 컴포넌트가 관리하지 않음, 씬에 그냥 둔다).
    /// - 죽을 때마다 경고가 한 줄씩 늘어난다. 순서 고정, 4줄까지.
    /// - 죽을 때마다 바를 정(正) 자가 한 획씩 늘어난다.
    /// - 새 줄이나 획이 생기면 분필 소리로 눈길을 끈다.
    /// 사망 횟수 n 이면 경고 줄 앞에서 n 개, 획 앞에서 n 개를 켠다.
    /// </summary>
    public class BlackboardView : MonoBehaviour
    {
        #region Reference
        [SerializeField, Required, LabelText("방 흐름"), BoxGroup("참조")]
        private RoomFlowManager _flow;

        [SerializeField, LabelText("죽을 때 생기는 경고 줄 (순서대로)"), BoxGroup("칠판")]
        private GameObject[] _deathLines;

        [SerializeField, LabelText("바를 정 획 (순서대로)"), BoxGroup("칠판")]
        private GameObject[] _tallyStrokes;

        [SerializeField, LabelText("분필 소리"), BoxGroup("소리")]
        private AudioSource _chalkAudio;
        #endregion

        #region Lifecycle
        private void OnEnable()
        {
            _flow.OnDeathCountChanged += HandleDeathCountChanged;
            Refresh(_flow.DeathCount);
        }

        private void OnDisable()
        {
            _flow.OnDeathCountChanged -= HandleDeathCountChanged;
        }
        #endregion

        #region Board
        private void HandleDeathCountChanged(int prev, int next)
        {
            Refresh(next);

            if (next > prev && _chalkAudio != null)
            {
                _chalkAudio.Play();
            }
        }

        private void Refresh(int deathCount)
        {
            SetVisibleCount(_deathLines, deathCount);
            SetVisibleCount(_tallyStrokes, deathCount);

            if (_tallyStrokes != null && deathCount > _tallyStrokes.Length)
            {
                Debug.LogWarning($"[BlackboardView] : 사망 횟수 {deathCount} 가 준비된 획 {_tallyStrokes.Length}개보다 많습니다.");
            }
        }

        /// <summary>
        /// 배열 앞에서부터 count 개를 켜고 나머지는 끕니다.
        /// </summary>
        private static void SetVisibleCount(GameObject[] items, int count)
        {
            if (items == null)
            {
                return;
            }

            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] != null)
                {
                    items[i].SetActive(i < count);
                }
            }
        }
        #endregion
    }
}
