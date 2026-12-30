using System.Collections.Generic;
using System.Linq;

namespace WindowsGSM.DiscordBot
{
    // who may control which server, for text and slash commands
    public static class Permissions
    {
        // every server in a server list, every user in the admin list
        public const string ALL = "0";

        // Server IDs the user may control. The entry for everyone doesn't count in DMs.
        public static List<string> GetServerIds(string userId, bool isDirectMessage)
        {
            var adminIds = Configs.GetBotAdminIds();
            if (adminIds.Contains(userId))
            {
                return Configs.GetServerIdsByAdminId(userId);
            }

            return adminIds.Contains(ALL) && !isDirectMessage ? Configs.GetServerIdsByAdminId(ALL) : new List<string>();
        }

        // an empty server list is still an admin, check and stats work
        public static bool IsAdmin(string userId, bool isDirectMessage)
        {
            var adminIds = Configs.GetBotAdminIds();
            return adminIds.Contains(userId) || (adminIds.Contains(ALL) && !isDirectMessage);
        }

        public static bool CanControlAll(IEnumerable<string> serverIds) => serverIds.Contains(ALL);

        // "0" is no server, must not slip through as a server ID
        public static bool CanControl(IEnumerable<string> serverIds, string serverId) =>
            CanControlAll(serverIds) || (serverId != ALL && serverIds.Contains(serverId));
    }
}
