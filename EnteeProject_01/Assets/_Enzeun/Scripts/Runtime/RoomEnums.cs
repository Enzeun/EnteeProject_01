namespace Enzeun.Runtime
{
    /// <summary>
    /// 교실 조명 상태. Normal = 불 켜짐.
    /// </summary>
    public enum LightState
    {
        Normal,
        Dark
    }

    /// <summary>
    /// 사물함 상태. Normal = 닫힘. 한 번 열리면 재시작 전까지 닫히지 않는다.
    /// </summary>
    public enum LockerState
    {
        Normal,
        Open
    }

    /// <summary>
    /// 방 진행 상태. Normal = 플레이 중.
    /// </summary>
    public enum RoomState
    {
        Normal,
        Dead,
        Escaped
    }
}
