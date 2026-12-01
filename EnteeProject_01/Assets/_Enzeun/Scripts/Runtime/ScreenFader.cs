using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 재시작 전환용 검은 화면입니다.
    /// 기획: 점프스케어가 끝나면 화면이 검은 채로 방을 되돌리고 플레이어를 칠판 앞으로 옮긴 뒤, 천천히 밝아진다.
    /// 순간이동과 리셋 장면이 플레이어에게 보이지 않게 한다.
    /// 씬 설정: Screen Space Overlay 캔버스. 정렬은 게임 UI 보다 위, 점프스케어보다 아래.
    /// 그래서 점프스케어가 떠 있는 동안 미리 검게 해 두면, 점프스케어가 사라질 때 검은 화면만 남는다.
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        #region Setting
        [SerializeField, Required, LabelText("검은 화면"), BoxGroup("참조")]
        private CanvasGroup _group;

        [SerializeField, LabelText("검은 채로 유지 (초)"), BoxGroup("연출"), MinValue(0f)]
        private float _holdDuration = 0.4f;

        [SerializeField, LabelText("밝아지는 시간 (초)"), BoxGroup("연출"), MinValue(0.05f)]
        private float _fadeInDuration = 1f;
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("검은 화면")]
        public bool IsBlack => _group != null && _group.alpha > 0f;
        #endregion

        #region Lifecycle
        private void Awake()
        {
            _group.blocksRaycasts = false;
            _group.interactable = false;
            SetClear();
        }

        private void OnDestroy()
        {
            _group.DOKill();
        }
        #endregion

        #region Fade
        /// <summary>
        /// 즉시 검게 합니다.
        /// </summary>
        public void SetBlack()
        {
            _group.DOKill();
            _group.alpha = 1f;
        }

        /// <summary>
        /// 즉시 밝게 합니다.
        /// </summary>
        public void SetClear()
        {
            _group.DOKill();
            _group.alpha = 0f;
        }

        /// <summary>
        /// 잠시 검은 채로 있다가 천천히 밝아집니다.
        /// </summary>
        public async UniTask FadeInAsync(CancellationToken token)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(_holdDuration), cancellationToken: token);

            // 페이드는 연출이라 기다리지 않습니다. 시간은 Delay 가 정합니다.
            _group.DOFade(0f, _fadeInDuration).SetEase(Ease.OutQuad);
            await UniTask.Delay(TimeSpan.FromSeconds(_fadeInDuration), cancellationToken: token);

            SetClear();
        }
        #endregion
    }
}
