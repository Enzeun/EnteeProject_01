using System.Threading;
using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using UHFPS.Runtime;
using UHFPS.Tools;
using UnityEngine;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 게임 시작 전 타이틀 화면. 씬을 따로 두지 않고 MainScene 위에 Overlay 로 얹는다. (빌드 씬은 MainScene 하나)
    /// 기획 원문 규칙:
    /// - 메뉴는 Start Game / Options / Quit. 헤드폰 사용 안내 문구를 보여 준다.
    /// - 타이틀 뒤로 실제 교실(칠판)이 보인다.
    /// UHFPS 연동:
    /// - PlayerPresenceManager.PlayerUnlockType 을 Manually 로 둔다. 시작 시 플레이어는 얼어 있고(PlayerIsUnlocked = false 라 일시정지도 막힘),
    ///   Start Game 에서 UnlockPlayer() 로 푼다. (InputLockManager 의 잠금과는 별개인 UHFPS 시작 잠금)
    /// - Options 는 일시정지 메뉴의 Options 버튼을 그대로 눌러 UHFPS 옵션 화면을 재사용하고, 옵션의 Back 버튼에서 타이틀로 돌아온다.
    /// </summary>
    public class TitleView : MonoBehaviour
    {
        #region Reference
        [SerializeField, Required, LabelText("타이틀 묶음"), BoxGroup("참조")]
        private CanvasGroup _group;

        [SerializeField, Required, LabelText("Start Game 버튼"), BoxGroup("참조")]
        private Button _startButton;

        [SerializeField, Required, LabelText("Options 버튼"), BoxGroup("참조")]
        private Button _optionsButton;

        [SerializeField, Required, LabelText("일시정지 메뉴 Options 버튼 (UHFPS)"), BoxGroup("참조")]
        private Button _pauseOptionsButton;

        [SerializeField, Required, LabelText("옵션 Back 버튼 (UHFPS)"), BoxGroup("참조")]
        private Button _optionsBackButton;
        #endregion

        #region Setting
        [SerializeField, LabelText("사라지는 시간 (초)"), BoxGroup("설정"), MinValue(0f)]
        private float _fadeOutDuration = 1.2f;
        #endregion

        #region State
        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("타이틀 표시 중")]
        public bool IsShowing { get; private set; }

        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("옵션 열림")]
        public bool IsOptionsOpen { get; private set; }
        #endregion

        #region Lifecycle
        private void OnEnable()
        {
            _startButton.onClick.AddListener(HandleStart);
            _optionsButton.onClick.AddListener(HandleOptions);
            _optionsBackButton.onClick.AddListener(HandleOptionsBack);
        }

        private void OnDisable()
        {
            _startButton.onClick.RemoveListener(HandleStart);
            _optionsButton.onClick.RemoveListener(HandleOptions);
            _optionsBackButton.onClick.RemoveListener(HandleOptionsBack);
        }

        private void Start()
        {
            IsShowing = true;
            IsOptionsOpen = false;
            SetGroup(1f, true);

            // UHFPS 시작 검은 배경을 걷어 타이틀 뒤로 교실이 보이게 합니다. (Manually 라 자동으로 걷히지 않음)
            PlayerPresenceManager.Instance.FadeBackground(true, null);
            HideGameHud();
        }

        private void Update()
        {
            // LookController.Start 등이 커서를 다시 잠글 수 있어서, 타이틀이 떠 있는 동안 계속 보이게 둡니다.
            if (IsShowing && (Cursor.lockState != CursorLockMode.None || !Cursor.visible))
            {
                GameTools.ShowCursor(false, true);
            }
        }
        #endregion

        #region Menu
        private void HandleStart()
        {
            if (!IsShowing || IsOptionsOpen)
            {
                return;
            }

            StartGameAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid StartGameAsync(CancellationToken token)
        {
            IsShowing = false;
            _group.interactable = false;
            _group.blocksRaycasts = false;

            // 커서를 먼저 잠가 페이드 중 클릭이 다른 UI 로 새지 않게 합니다.
            GameTools.ShowCursor(true, false);

            float startAlpha = _group.alpha;
            float time = 0f;

            while (time < _fadeOutDuration)
            {
                time += Time.unscaledDeltaTime;
                _group.alpha = Mathf.Lerp(startAlpha, 0f, time / _fadeOutDuration);
                bool canceled = await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow();

                if (canceled)
                {
                    return;
                }
            }

            SetGroup(0f, false);
            GameManager.Instance.ShowPanel(GameManager.PanelType.GamePanel);
            PlayerPresenceManager.Instance.UnlockPlayer();

#if UNITY_EDITOR
            Debug.Log("[TitleView] : 게임 시작");
#endif
        }

        private void HandleOptions()
        {
            if (!IsShowing || IsOptionsOpen)
            {
                return;
            }

            IsOptionsOpen = true;
            SetGroup(0f, false);

            // 일시정지 메뉴의 Options 버튼과 같은 순서(메뉴 끄기 → 옵션 켜기 → 탭 선택)를 그대로 씁니다.
            GameManager.Instance.ShowPanel(GameManager.PanelType.PausePanel);
            _pauseOptionsButton.onClick.Invoke();
        }

        private void HandleOptionsBack()
        {
            // 게임 중 일시정지 메뉴에서 연 옵션이면 UHFPS 원래 동작(일시정지 메뉴로 복귀)을 그대로 둡니다.
            if (!IsOptionsOpen)
            {
                return;
            }

            IsOptionsOpen = false;

            // Back 의 기본 동작이 일시정지 메뉴를 켜 두므로, 일시정지 패널 전체를 숨기고 타이틀을 다시 보입니다.
            GameManager.Instance.ShowPanel(GameManager.PanelType.GamePanel);
            HideGameHud();
            SetGroup(1f, true);
        }
        #endregion

        #region Helper
        private void SetGroup(float alpha, bool interactable)
        {
            _group.alpha = alpha;
            _group.interactable = interactable;
            _group.blocksRaycasts = interactable;
        }

        private static void HideGameHud()
        {
            // 조준점 등 게임 HUD 가 타이틀 위로 비치지 않게 합니다. 시작할 때 ShowPanel(GamePanel) 로 되돌아옵니다.
            GameManager.Instance.GamePanel.alpha = 0f;
        }
        #endregion
    }
}
