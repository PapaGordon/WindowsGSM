using Discord;
using Discord.Interactions;
using System;
using System.Threading.Tasks;

namespace WindowsGSM.DiscordBot.Preconditions
{
    /// <summary>Only for admins who may control the server in this parameter</summary>
    public class RequireServerAccessAttribute : ParameterPreconditionAttribute
    {
        public override Task<PreconditionResult> CheckRequirementsAsync(IInteractionContext context, IParameterInfo parameterInfo, object value, IServiceProvider services)
        {
            var serverIds = Permissions.GetServerIds(context.User.Id.ToString(), context.Interaction.IsDMInteraction);
            return Task.FromResult(Permissions.CanControl(serverIds, value?.ToString())
                ? PreconditionResult.FromSuccess()
                : PreconditionResult.FromError("You don't have permission to control this server."));
        }
    }
}
