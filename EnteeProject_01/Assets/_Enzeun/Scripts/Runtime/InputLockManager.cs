using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UHFPS.Runtime;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 플레이어 입력 잠금을 한 곳에서 판정합니다.
    /// 배경(1편 회고): UHFPS 의 FreezePlayer 는 bool 하나를 덮어써서 나중에 부른 쪽이 이긴다.
    /// 규칙: 잠금을 요청한 주인을 모아 두고, 하나라도 남아 있으면 잠근 상태를 유지한다.
    /// UHFPS 호출은 이 클래스의 ApplyToPlayer 한 곳에서만 한다. 다른 코드는 FreezePlayer 를 직접 부르지 않는다.
    /// </summary>
    public class InputLockManager : MonoBehaviour
    {
        #region State
        private readonly HashSet<object> _owners = new HashSet<object>();

        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("잠김")]
        public bool IsLocked => _owners.Count > 0;

        [ShowInInspector, ReadOnly, BoxGroup("상태"), LabelText("잠금 요청 수")]
        public int OwnerCount => _owners.Count;

        /// <summary>
        /// 잠김 여부가 실제로 바뀔 때만 발생합니다. (이전, 다음)
        /// </summary>
        public event Action<bool, bool> OnLockChanged;
        #endregion

        #region Lock
        /// <summary>
        /// owner 이름으로 잠금을 요청합니다. 같은 owner 가 여러 번 요청해도 한 번으로 셉니다.
        /// </summary>
        public void Request(object owner)
        {
            if (owner == null)
            {
                Debug.LogWarning("[InputLockManager] : owner 가 null 이라 잠금 요청을 무시합니다.");
                return;
            }

            bool prev = IsLocked;
            _owners.Add(owner);
            ApplyIfChanged(prev);
        }

        /// <summary>
        /// owner 의 잠금 요청을 해제합니다. 다른 요청이 남아 있으면 계속 잠겨 있습니다.
        /// </summary>
        public void Release(object owner)
        {
            if (owner == null)
            {
                return;
            }

            bool prev = IsLocked;
            _owners.Remove(owner);
            ApplyIfChanged(prev);
        }

        /// <summary>
        /// 모든 잠금 요청을 해제합니다. 씬 종료처럼 모든 주인이 사라질 때만 씁니다.
        /// </summary>
        public void ReleaseAll()
        {
            bool prev = IsLocked;
            _owners.Clear();
            ApplyIfChanged(prev);
        }

        private void ApplyIfChanged(bool prev)
        {
            bool next = IsLocked;

            if (prev == next)
            {
                return;
            }

            ApplyToPlayer(next);
            OnLockChanged?.Invoke(prev, next);

#if UNITY_EDITOR
            Debug.Log($"[InputLockManager] : 잠금 {prev} → {next} (요청 {_owners.Count}개)");
#endif
        }

        private void ApplyToPlayer(bool locked)
        {
            // 씬 종료 중이면 GameManager 가 먼저 파괴되었을 수 있습니다.
            if (!GameManager.HasReference)
            {
                return;
            }

            // lockInput = true 로 일시정지/인벤토리 키도 같이 막습니다.
            GameManager.Instance.FreezePlayer(locked, false, true);
        }
        #endregion

        #region Debug
        [Button("테스트: 잠금"), BoxGroup("테스트")]
        private void DebugLock()
        {
            Request(this);
        }

        [Button("테스트: 해제"), BoxGroup("테스트")]
        private void DebugUnlock()
        {
            Release(this);
        }
        #endregion
    }
}
