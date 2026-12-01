using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 탈출 엔딩 연출만 담당합니다. 입력 잠금은 RoomFlowManager 가 한다.
    /// 기획 원문 규칙:
    /// - 교실 문이 열리는 순간 그냥 암전된다.
    /// - 검은 화면 가운데에 빨간 글씨로 "이제 네가 숨을 차례야" (게임 표기: Now it's your turn to hide.)
    /// - 그 뒤 제목과 크레딧을 보여 주고, 다음 씬으로 가거나 게임을 끝낸다.
    /// - "같은 글씨"의 주인은 밝히지 않는다.
    /// 씬 설정: Screen Space Overlay 캔버스 (점프스케어보다 위). 검은 배경, 대사, 제목·크레딧을 각각 CanvasGroup 으로 켜고 끈다.
    /// 주의: 기본 TMP 폰트에는 한글이 없어서 문구는 영어로 쓴다.
    /// </summary>
    public class EndingView : MonoBehaviour
    {
        #region Reference
        [SerializeField, Required, LabelText("검은 화면"), BoxGroup("참조")]
        private CanvasGroup _blackGroup;

        [SerializeField, Required, LabelText("대사 묶음"), BoxGroup("참조")]
        private CanvasGroup _lineGroup;

        [SerializeField, Required, LabelText("대사 글자"), BoxGroup("참조")]
        private TMP_Text _lineLabel;

        [SerializeField, Required, LabelText("제목·크레딧 묶음"), BoxGroup("참조")]
        private CanvasGroup _textGroup;

        [SerializeField, Required, LabelText("제목 글자"), BoxGroup("참조")]
        private TMP_Text _titleLabel;

        [SerializeField, Required, LabelText("크레딧 글자"), BoxGroup("참조")]
        private TMP_Text _creditLabel;

        [SerializeField, LabelText("오디오"), BoxGroup("참조")]
        private AudioSource _audioSource;

        [SerializeField, LabelText("대사 소리 (속삭임 등)"), BoxGroup("참조")]
        private AudioClip _lineClip;
        #endregion

        #region Setting
        [SerializeField, LabelText("마지막 대사"), BoxGroup("문구")]
        private string _line = "Now it's your turn to hide.";

        [SerializeField, LabelText("대사 색"), BoxGroup("문구")]
        private Color _lineColor = new Color(0.75f, 0.05f, 0.05f);

        [SerializeField, LabelText("제목"), BoxGroup("문구")]
        private string _title = "EnteeProject_01";

        [SerializeField, LabelText("크레딧"), BoxGroup("문구")]
        private string _credit = "A game by ENZEUN";

        [SerializeField, LabelText("문이 열린 뒤 암전까지 (초)"), BoxGroup("연출"), MinValue(0f)]
        private float _delayBeforeCut = 0.6f;

        [SerializeField, LabelText("암전 뒤 대사까지 (초)"), BoxGroup("연출"), MinValue(0f)]
        private float _delayBeforeLine = 1.2f;

        [SerializeField, LabelText("대사 유지 (초)"), BoxGroup("연출"), MinValue(0.1f)]
        private float _lineDuration = 3.5f;

        [SerializeField, LabelText("글자 나타나는 시간 (초)"), BoxGroup("연출"), MinValue(0.1f)]
        private float _textFadeDuration = 1.5f;

        [SerializeField, LabelText("제목 유지 (초)"), BoxGroup("연출"), MinValue(0f)]
        private float _holdDuration = 4f;

        [SerializeField, LabelText("다음 씬 (비우면 게임 종료)"), BoxGroup("연출")]
        private string _nextScene = "";
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("재생 중")]
        public bool IsPlaying { get; private set; }
        #endregion

        #region Lifecycle
        private void Awake()
        {
            _lineLabel.text = _line;
            _lineLabel.color = _lineColor;
            _titleLabel.text = _title;
            _creditLabel.text = _credit;
            SetGroup(_blackGroup, 0f);
            SetGroup(_lineGroup, 0f);
            SetGroup(_textGroup, 0f);
        }

        private void OnDestroy()
        {
            _lineGroup.DOKill();
            _textGroup.DOKill();
        }
        #endregion

        #region Play
        /// <summary>
        /// 엔딩을 끝까지 재생하고 다음 씬으로 가거나 게임을 끝냅니다.
        /// </summary>
        public async UniTask PlayAsync(CancellationToken token)
        {
            if (IsPlaying)
            {
                return;
            }

            IsPlaying = true;

            await UniTask.Delay(TimeSpan.FromSeconds(_delayBeforeCut), cancellationToken: token);

            // 1. 그냥 암전 (페이드 없이 한 번에)
            SetGroup(_blackGroup, 1f);
            await UniTask.Delay(TimeSpan.FromSeconds(_delayBeforeLine), cancellationToken: token);

            // 2. 빨간 대사
            SetGroup(_lineGroup, 1f);

            if (_audioSource != null && _lineClip != null)
            {
                _audioSource.PlayOneShot(_lineClip);
            }

            await UniTask.Delay(TimeSpan.FromSeconds(_lineDuration), cancellationToken: token);

            // 3. 대사가 사라지고 제목·크레딧 (페이드는 연출이라 기다리지 않고, 시간은 Delay 가 정합니다)
            _lineGroup.DOFade(0f, _textFadeDuration).SetEase(Ease.Linear);
            await UniTask.Delay(TimeSpan.FromSeconds(_textFadeDuration), cancellationToken: token);

            _textGroup.DOFade(1f, _textFadeDuration).SetEase(Ease.Linear);
            await UniTask.Delay(TimeSpan.FromSeconds(_textFadeDuration + _holdDuration), cancellationToken: token);

            Finish();
        }

        [Button("테스트: 재생"), BoxGroup("테스트")]
        private void DebugPlay()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[EndingView] : Play 모드에서만 테스트할 수 있습니다.");
                return;
            }

            PlayAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void Finish()
        {
            if (!string.IsNullOrEmpty(_nextScene))
            {
                SceneManager.LoadScene(_nextScene);
                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void SetGroup(CanvasGroup group, float alpha)
        {
            group.DOKill();
            group.alpha = alpha;
            group.blocksRaycasts = false;
            group.interactable = false;
        }
        #endregion
    }
}
