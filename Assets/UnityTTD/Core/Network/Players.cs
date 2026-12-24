namespace UnityTTD.Core
{
    /// <summary>One person in a network game.</summary>
    public sealed class PlayerInfo
    {
        /// <summary>0 is the host.</summary>
        public int Id;
        public string Name = "";
        /// <summary>The company they run, or GameSession.Spectator.</summary>
        public int Company;
    }

    /// <summary>Who a chat message is for.</summary>
    public enum ChatTo : byte
    {
        Everyone,
        /// <summary>Those running the sender's company, or the other spectators.</summary>
        Company,
        /// <summary>One player, by id.</summary>
        Player,
    }
}
