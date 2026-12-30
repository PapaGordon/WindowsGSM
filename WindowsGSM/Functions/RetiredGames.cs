// Made by PapaGordon
using System;

namespace WindowsGSM.Functions
{
    // Games whose server can't be downloaded anymore. An existing server keeps running and can be imported,
    // a new one isn't offered, the install can only fail.
    public static class RetiredGames
    {
        // Risk of Rain 2: last server update May 2022, and Steam sends an empty package for it now
        private static readonly string[] Names =
        {
            "Risk of Rain 2 Dedicated Server"
        };

        public static bool Contains(string game)
        {
            return game != null && Array.IndexOf(Names, game.Trim()) >= 0;
        }
    }
}
