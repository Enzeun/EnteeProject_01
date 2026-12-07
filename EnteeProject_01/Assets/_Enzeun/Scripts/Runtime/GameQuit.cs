using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 일시정지 메뉴의 Quit 버튼에서 게임을 바로 끝냅니다.
    /// UHFPS 원본 Quit 은 GameManager.MainMenu() 로 UHFPS MainMenu 씬을 불러오는데,
    /// 이 게임은 MainScene 하나만 빌드에 넣으므로 그 씬이 없어 암전된 채 멈춘다. 그래서 대신 쓴다.
    /// 씬 설정: Quit 버튼 오브젝트에 붙이고, Button.OnClick 을 GameQuit.Quit 으로 연결한다.
    /// </summary>
    public class GameQuit : MonoBehaviour
    {
        #region Quit
        /// <summary>
        /// 게임을 종료합니다. 에디터에서는 Play 모드를 끝냅니다.
        /// </summary>
        public void Quit()
        {
#if UNITY_EDITOR
            Debug.Log("[GameQuit] : Quit 버튼으로 종료합니다.");
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        #endregion
    }
}
