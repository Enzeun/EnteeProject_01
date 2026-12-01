using System.Threading;
using Cysharp.Threading.Tasks;
using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 소리 단서 연출만 담당합니다. 판정 로직은 없습니다.
    /// 기획 원문 규칙:
    /// - 불이 꺼져 있을 때만 "그것"이 있는 사물함에서 소리가 난다. 소리는 들렸다 안 들렸다 한다.
    /// - 마지막으로 들은 소리가 지금 위치라는 보장이 없어야 한다.
    /// 씬 설정: AudioSource 는 Spatial Blend 1(3D). 방향이 분명해야 운 게임이 되지 않는다.
    /// </summary>
    public class ClueView : MonoBehaviour
    {
        #region Reference
        [SerializeField, Required, LabelText("조명"), BoxGroup("참조")]
        private RoomLightManager _light;

        [SerializeField, Required, LabelText("그것"), BoxGroup("참조")]
        private CreatureManager _creature;

        [SerializeField, Required, LabelText("설정 데이터"), BoxGroup("참조")]
        private CreatureData _data;

        [SerializeField, Required, LabelText("3D 오디오 소스"), BoxGroup("소리")]
        private AudioSource _audioSource;

        [SerializeField, LabelText("단서 소리 (긁기, 숨결, 두드림)"), BoxGroup("소리")]
        private AudioClip[] _clips;
        #endregion

        #region State
        private CancellationTokenSource _loopCts;

        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("재생 루프 중")]
        public bool IsLooping => _loopCts != null;
        #endregion

        #region Lifecycle
        private void OnEnable()
        {
            _light.OnLightChanged += HandleLightChanged;
            _creature.OnMoved += HandleMoved;
        }

        private void OnDisable()
        {
            _light.OnLightChanged -= HandleLightChanged;
            _creature.OnMoved -= HandleMoved;
            StopLoop();
        }
        #endregion

        #region Clue
        private void HandleLightChanged(LightState prev, LightState next)
        {
            if (next == LightState.Dark)
            {
                StartLoop();
            }
            else
            {
                StopLoop();
            }
        }

        private void HandleMoved(Locker prev, Locker next)
        {
            if (next != null)
            {
                _audioSource.transform.position = next.transform.position;
            }
        }

        private void StartLoop()
        {
            StopLoop();
            _loopCts = new CancellationTokenSource();
            PlayLoopAsync(_loopCts.Token).Forget();
        }

        private void StopLoop()
        {
            if (_loopCts != null)
            {
                _loopCts.Cancel();
                _loopCts.Dispose();
                _loopCts = null;
            }

            if (_audioSource != null)
            {
                _audioSource.Stop();
            }
        }

        private async UniTaskVoid PlayLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                Vector2 range = _data.SoundIntervalRange;
                float wait = Random.Range(range.x, range.y);

                bool canceled = await UniTask.Delay(System.TimeSpan.FromSeconds(wait), cancellationToken: token).SuppressCancellationThrow();

                if (canceled)
                {
                    return;
                }

                PlayRandomClip();
            }
        }

        private void PlayRandomClip()
        {
            if (_clips == null || _clips.Length == 0 || _creature.CurrentLocker == null)
            {
                return;
            }

            _audioSource.transform.position = _creature.CurrentLocker.transform.position;
            _audioSource.PlayOneShot(_clips[Random.Range(0, _clips.Length)]);
        }
        #endregion
    }
}
