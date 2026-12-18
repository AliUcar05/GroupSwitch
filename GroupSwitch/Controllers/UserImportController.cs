using System.Text;
using GroupSwitch.Business.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers;

[ApiController]
[Route("api/Csv/import/users")]
[Authorize(Roles = "Coordinator")]
public class UserImportController : ControllerBase
{
    private const long MaxFileSize = 2 * 1024 * 1024;
    private readonly IUserImportService _service;
    private readonly IConfiguration _configuration;

    public UserImportController(IUserImportService service, IConfiguration configuration)
    {
        _service = service;
        _configuration = configuration;
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ImportUsers(IFormFile file)
    {
        if (file == null || file.Length == 0 || file.Length > MaxFileSize ||
            !Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Select a CSV file no larger than 2 MB." });

        var temporaryPassword = _configuration["UserImport:TemporaryPassword"];
        if (string.IsNullOrWhiteSpace(temporaryPassword))
            return StatusCode(503, new { message = "The temporary password is not configured on the server." });

        try
        {
            await using var stream = file.OpenReadStream();
            var result = await _service.ImportStudentUsersAsync(stream, temporaryPassword);
            return Ok(result);
        }
        catch (DecoderFallbackException)
        {
            return BadRequest(new { message = "The CSV file must be UTF-8 encoded." });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
