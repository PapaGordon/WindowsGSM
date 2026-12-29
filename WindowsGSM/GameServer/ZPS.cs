namespace WindowsGSM.GameServer
{
    class ZPS : Engine.Source
    {
        public const string FullName = "Zombie Panic Source Dedicated Server";
        public override string Defaultmap { get { return "zps_cinema"; } }
        public override string Game { get { return "zps"; } }
        public override string AppId { get { return "17505"; } }

        // Without them the server says "Unable to load Steam support library" and only runs in LAN mode
        protected override bool NeedsSteamClientFiles { get { return true; } }

        public ZPS(Functions.ServerConfig serverData) : base(serverData)
        {
            base.serverData = serverData;
        }
    }
}