using Discord;
using Discord.Interactions;
using System;
using System.Threading.Tasks;

namespace WindowsGSM.DiscordBot.Preconditions
{
    /// <summary>Only for admins who may control every server</summary>
    public class RequireAllServersAttribute : PreconditionAttribute
    {
        public override Task<PreconditionResult> CheckRequirementsAsync(IInteractionContext context, ICommandInfo commandInfo, IServiceProvider services)
        {
            var serverIds = Permissions.GetServerIds(context.User.Id.ToString(), context.Interaction.IsDMInteraction);
            return Task.FromResult(Permissions.CanControlAll(serverIds)
                ? PreconditionResult.FromSuccess()
                : PreconditionResult.FromError("You don't have permission to use this command."));
        }
    }
}
