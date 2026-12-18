using GroupSwitch.Api.Hyperplanning;
using GroupSwitch.Api.Services;
using GroupSwitch.Data.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Coordinator")]
    public class HyperplanningController : ControllerBase
    {
        private readonly GroupSwitchDbContext _context;
        private readonly HyperplanningSyncCoordinator _coordinator;

        public HyperplanningController(
            GroupSwitchDbContext context,
            HyperplanningSyncCoordinator coordinator)
        {
            _context = context;
            _coordinator = coordinator;
        }

        // Liste des semaines synchronisées via le scraping Hyperplanning.
        [HttpGet("sync")]
        public async Task<IActionResult> GetSync()
        {
            var items = await _context.HyperplanningSyncs.AsNoTracking()
                .OrderBy(s => s.Promotion)
                .ThenBy(s => s.Week)
                .Select(s => new
                {
                    s.AcademicYear,
                    s.Promotion,
                    s.Week,
                    s.EventCount,
                    s.ImportedAtUtc
                })
                .ToListAsync();

            return Ok(items);
        }

        // Lance la récupération automatique des horaires sur Hyperplanning.
        // L'utilisateur ne doit pas importer de fichier JSON.
        [HttpPost("synchronize")]
        public IActionResult Synchronize([FromBody] HyperplanningSyncRequest? request)
        {
            request ??= new HyperplanningSyncRequest();
            string[] allowed = ["IODA B1", "IODA B2", "IODA B3"];

            if (request.Promotions is null || request.Promotions.Length is < 1 or > 3 ||
                request.Promotions.Any(p => !allowed.Contains(p)) ||
                request.Promotions.Distinct().Count() != request.Promotions.Length ||
                request.FromWeek < 1 || request.ToWeek > 14 ||
                request.ToWeek < request.FromWeek)
            {
                return BadRequest(new
                {
                    message = "Allowed promotions: IODA B1/B2/B3; weeks 1 to 14."
                });
            }

            if (!_coordinator.TryStart(request))
            {
                return Conflict(new
                {
                    message = "A synchronization is already in progress."
                });
            }

            return Accepted(new
            {
                message = "Hyperplanning synchronization started in the API.",
                checkStatus = "/api/Hyperplanning/synchronize/status"
            });
        }

        // Statut de la synchronisation automatique.
        [HttpGet("synchronize/status")]
        public IActionResult GetSynchronizationStatus()
        {
            return Ok(_coordinator.GetStatus());
        }
    }
}
