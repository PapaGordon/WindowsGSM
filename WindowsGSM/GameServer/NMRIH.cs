namespace WindowsGSM.GameServer
{
    class NMRIH : Engine.Source
    {
        public const string FullName = "No More Room in Hell Dedicated Server";
        public string WarnCommand = "say {message}"; // Tells the players about a planned restart. Tested with a real server.
        public override string Defaultmap { get { return "nmo_broadway"; } }
        public override string Game { get { return "nmrih"; } }
        public override string AppId { get { return "317670"; } }

        // Its own set stops the start with "Entry Point Not Found" in steamclient.dll
        protected override bool NeedsSteamClientFiles { get { return true; } }

        public NMRIH(Functions.ServerConfig serverData) : base(serverData)
        {
            base.serverData = serverData;
        }
    }
}
