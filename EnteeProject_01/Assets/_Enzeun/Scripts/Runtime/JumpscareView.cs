using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 점프스케어 연출만 담당합니다. 판정과 입력 잠금은 RoomFlowManager 가 한다.
    /// 기획: "그것"의 모습은 점프스케어에서만 보여 준다. 픽셀 아트 이미지가 화면 가득 튀어나오며 흔들린다.
    /// UHFPS JumpscareTrigger 는 1회용(리셋 불가)이라 재시작이 있는 이 게임에서는 쓰지 않는다.
    /// 씬 설정: Screen Space Overlay 캔버스(가장 위 정렬) 아래 검은 배경 + 이미지. 평소에는 CanvasGroup alpha 0.
    /// </summary>
    public class JumpscareView : MonoBehaviour
    {
        #region Reference
        [SerializeField, Required, LabelText("캔버스 그룹"), BoxGroup("참조")]
        private CanvasGroup _canvasGroup;

        [SerializeField, Required, LabelText("괴물 이미지"), BoxGroup("참조")]
        private Image _image;

        [SerializeField, LabelText("비명 오디오"), BoxGroup("참조")]
        private AudioSource _audioSource;

        [SerializeField, LabelText("비명 소리"), BoxGroup("참조")]
        private AudioClip _screamClip;
        #endregion

        #region Setting
        [SerializeField, LabelText("보여 주는 시간 (초)"), BoxGroup("연출"), MinValue(0.1f)]
        private float _duration = 1.2f;

        [SerializeField, LabelText("시작 크기"), BoxGroup("연출"), MinValue(0.1f)]
        private float _startScale = 0.8f;

        [SerializeField, LabelText("끝 크기"), BoxGroup("연출"), MinValue(0.1f)]
        [Tooltip("시작 크기에서 이 크기로 확 다가온다")]
        private float _endScale = 1.15f;

        [SerializeField, LabelText("다가오는 시간 (초)"), BoxGroup("연출"), MinValue(0.01f)]
        private float _punchTime = 0.15f;

        [SerializeField, LabelText("흔들림 세기 (픽셀)"), BoxGroup("연출"), MinValue(0f)]
        private float _shakeStrength = 25f;
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("재생 중")]
        public bool IsPlaying { get; private set; }

        private RectTransform _imageRect;
        private Vector2 _imageBasePosition;
        #endregion

        #region Lifecycle
        private void Awake()
        {
            _imageRect = _image.rectTransform;
            _imageBasePosition = _imageRect.anchoredPosition;
            Hide();
        }

        private void OnDestroy()
        {
            KillTweens();
        }
        #endregion

        #region Play
        /// <summary>
        /// 점프스케어를 보여 주고, 끝나면 숨깁니다. 취소(파괴)되어도 finally 에서 반드시 숨깁니다.
        /// </summary>
        public async UniTask PlayAsync(CancellationToken token)
        {
            IsPlaying = true;
            Show();

            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(_duration), cancellationToken: token);
            }
            finally
            {
                Hide();
                IsPlaying = false;
            }
        }

        [Button("테스트: 재생"), BoxGroup("테스트")]
        private void DebugPlay()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[JumpscareView] : Play 모드에서만 테스트할 수 있습니다.");
                return;
            }

            PlayAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void Show()
        {
            KillTweens();

            _canvasGroup.alpha = 1f;
            _imageRect.anchoredPosition = _imageBasePosition;
            _imageRect.localScale = Vector3.one * _startScale;

            // 다가오는 움직임과 흔들림은 연출이라 기다리지 않습니다. 시간은 PlayAsync 의 Delay 가 정합니다.
            _imageRect.DOScale(_endScale, _punchTime).SetEase(Ease.OutExpo);
            _imageRect.DOShakeAnchorPos(_duration, _shakeStrength, 30, 90f, false, false);

            if (_audioSource != null && _screamClip != null)
            {
                _audioSource.PlayOneShot(_screamClip);
            }
        }

        private void Hide()
        {
            KillTweens();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;

            if (_imageRect != null)
            {
                _imageRect.anchoredPosition = _imageBasePosition;
                _imageRect.localScale = Vector3.one;
            }
        }

        private void KillTweens()
        {
            if (_imageRect != null)
            {
                _imageRect.DOKill();
            }
        }
        #endregion
    }
}
