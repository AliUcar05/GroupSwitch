using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace GroupSwitch.Api.Hubs
{
    [Authorize(Roles = "Coordinator,Student")]
    public class NotificationHub : Hub
    {
        public override async Task OnConnectedAsync()
        {
            // Récupérer l'utilisateur connecté
            var user = Context.User;

            if (user?.IsInRole("Coordinator") == true)
            {
                // Ajouter le coordinateur à son groupe
                await Groups.AddToGroupAsync(
                    Context.ConnectionId,
                    "coordinators");
            }
            else if (user?.IsInRole("Student") == true)
            {
                // Récupérer l'identifiant étudiant depuis le JWT
                var claim = user.FindFirst("studentId")?.Value;

                if (!int.TryParse(claim, out int studentId))
                {
                    Context.Abort();
                    return;
                }

                // Ajouter l'étudiant à son groupe personnel
                await Groups.AddToGroupAsync(
                    Context.ConnectionId,
                    $"student-{studentId}");
            }

            await base.OnConnectedAsync();
        }
    }
}