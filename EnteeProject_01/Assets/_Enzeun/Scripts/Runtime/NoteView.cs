using System.Threading;
using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using TMPro;
using UHFPS.Input;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 쪽지 읽기 화면만 담당합니다. 입력 잠금과 소등은 RoomFlowManager 가 한다.
    /// 기획: 쪽지를 주우면 바로 글이 뜨고, 상호작용 키(E)를 다시 누르면 닫힌다.
    /// UHFPS 조사 모드를 쓰지 않는 이유: "읽기"를 누르지 않고 나갈 수 있어 이야기를 놓칠 수 있고, 닫는 순간을 잡기 어렵다.
    /// 씬 설정: Screen Space Overlay 캔버스 (재시작 검은 화면보다 아래). 기본 TMP 폰트에 한글이 없어서 쪽지는 영어로 쓴다.
    /// </summary>
    public class NoteView : MonoBehaviour
    {
        #region Reference
        [SerializeField, Required, LabelText("캔버스 그룹"), BoxGroup("참조")]
        private CanvasGroup _group;

        [SerializeField, Required, LabelText("본문 글자"), BoxGroup("참조")]
        private TMP_Text _bodyLabel;

        [SerializeField, LabelText("넘기는 소리"), BoxGroup("참조")]
        private AudioSource _audioSource;

        [SerializeField, LabelText("종이 소리"), BoxGroup("참조")]
        private AudioClip _paperClip;
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("읽는 중")]
        public bool IsOpen { get; private set; }
        #endregion

        #region Lifecycle
        private void Awake()
        {
            SetVisible(false);
        }
        #endregion

        #region Read
        /// <summary>
        /// 쪽지를 보여 주고, 플레이어가 닫을 때까지 기다립니다. 취소(파괴)되어도 finally 에서 반드시 닫습니다.
        /// </summary>
        public async UniTask ReadAsync(string text, CancellationToken token)
        {
            IsOpen = true;
            _bodyLabel.text = text;
            SetVisible(true);
            PlayPaperSound();

            try
            {
                // 쪽지를 연 E 키를 아직 누르고 있으면 바로 닫히므로, 한 번 뗄 때까지 기다립니다.
                while (InputManager.ReadButton(Controls.USE))
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }

                while (!InputManager.ReadButton(Controls.USE))
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }

                PlayPaperSound();
            }
            finally
            {
                SetVisible(false);
                IsOpen = false;
            }
        }

        private void PlayPaperSound()
        {
            if (_audioSource != null && _paperClip != null)
            {
                _audioSource.PlayOneShot(_paperClip);
            }
        }

        private void SetVisible(bool visible)
        {
            if (visible)
            {
                _group.alpha = 1f;
            }
            else
            {
                _group.alpha = 0f;
            }

            _group.blocksRaycasts = false;
            _group.interactable = false;
        }
        #endregion
    }
}
