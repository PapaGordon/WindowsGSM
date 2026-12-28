using Discord;
using Discord.Interactions;
using System;
using System.Threading.Tasks;

namespace WindowsGSM.DiscordBot.Preconditions
{
    /// <summary>Only for users in the admin list</summary>
    public class RequireAdminAttribute : PreconditionAttribute
    {
        public override Task<PreconditionResult> CheckRequirementsAsync(IInteractionContext context, ICommandInfo commandInfo, IServiceProvider services)
        {
            return Task.FromResult(Permissions.IsAdmin(context.User.Id.ToString(), context.Interaction.IsDMInteraction)
                ? PreconditionResult.FromSuccess()
                : PreconditionResult.FromError("You don't have permission to use this command."));
        }
    }
}
