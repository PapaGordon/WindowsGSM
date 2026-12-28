using System.Collections.Generic;
using System.Linq;

namespace WindowsGSM.DiscordBot
{
    /// <summary>Who may control which server, shared by text and slash commands</summary>
    public static class Permissions
    {
        /// <summary>Stands for every server in a server list and for every user in the admin list</summary>
        public const string ALL = "0";

        /// <summary>Server IDs the user may control. The entry for everyone doesn't count in direct messages.</summary>
        public static List<string> GetServerIds(string userId, bool isDirectMessage)
        {
            var adminIds = Configs.GetBotAdminIds();
            if (adminIds.Contains(userId))
            {
                return Configs.GetServerIdsByAdminId(userId);
            }

            return adminIds.Contains(ALL) && !isDirectMessage ? Configs.GetServerIdsByAdminId(ALL) : new List<string>();
        }

        /// <summary>A user with an empty server list is still an admin and may use check and stats</summary>
        public static bool IsAdmin(string userId, bool isDirectMessage)
        {
            var adminIds = Configs.GetBotAdminIds();
            return adminIds.Contains(userId) || (adminIds.Contains(ALL) && !isDirectMessage);
        }

        public static bool CanControlAll(IEnumerable<string> serverIds) => serverIds.Contains(ALL);

        // "0" is no server, so it must not slip through as a server ID
        public static bool CanControl(IEnumerable<string> serverIds, string serverId) =>
            CanControlAll(serverIds) || (serverId != ALL && serverIds.Contains(serverId));
    }
}
