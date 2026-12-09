namespace SurvivalGame.Trials
{
    /// <summary>What a tunnel does right now.</summary>
    public enum TunnelMode : byte
    {
        /// <summary>The corner sends you back out of the entrance.</summary>
        Loop,
        /// <summary>The corner is open, the entrance is open, the far exit is shut.</summary>
        Open,
        /// <summary>The entrance is walled up, the far exit is still shut.</summary>
        Locked,
        /// <summary>The entrance is walled up and the far exit is open.</summary>
        Through,
    }
}
