// Made by PapaGordon
using System;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// Games whose server can no longer be downloaded. A server that exists keeps running and can be imported,
    /// a new one is not offered, because its installation can only fail.
    /// </summary>
    public static class RetiredGames
    {
        // Risk of Rain 2: last server update in May 2022, and Steam now sends an empty package for it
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
