using System.Text;
using GroupSwitch.Business.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize(Roles = "Coordinator")]
public class CsvController : ControllerBase
{
    private const long MaxFileSize = 2 * 1024 * 1024;

    private readonly ICsvService _service;
    private readonly IGroupPdfService _pdfService;

    public CsvController(
        ICsvService service,
        IGroupPdfService pdfService)
    {
        _service = service;
        _pdfService = pdfService;
    }

    // ========================================
    // IMPORT STUDENTS
    // ========================================

    [HttpPost("import/students")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ImportStudents(IFormFile file)
    {
        if (!IsValid(file))
            return BadRequest(new
            {
                message = "Select a CSV file (maximum 2 MB)."
            });

        try
        {
            await using var stream = file.OpenReadStream();

            return Ok(await _service.ImportStudentsAsync(stream));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (DecoderFallbackException)
        {
            return BadRequest(new
            {
                message = "The file must be encoded in UTF-8."
            });
        }
    }

    // ========================================
    // IMPORT GROUPS
    // ========================================

    [HttpPost("import/groups")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ImportGroups(IFormFile file)
    {
        if (!IsValid(file))
            return BadRequest(new
            {
                message = "Select a CSV file (maximum 2 MB)."
            });

        try
        {
            await using var stream = file.OpenReadStream();

            return Ok(await _service.ImportGroupsAsync(stream));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (DecoderFallbackException)
        {
            return BadRequest(new
            {
                message = "The file must be encoded in UTF-8."
            });
        }
    }

    // ========================================
    // IMPORT ACTIVITIES
    // ========================================

    [HttpPost("import/activities")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ImportActivities(IFormFile file)
    {
        if (!IsValid(file))
            return BadRequest(new
            {
                message = "Select a CSV file (maximum 2 MB)."
            });

        try
        {
            await using var stream = file.OpenReadStream();

            return Ok(await _service.ImportActivitiesAsync(stream));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (DecoderFallbackException)
        {
            return BadRequest(new
            {
                message = "The file must be encoded in UTF-8."
            });
        }
    }

    // ========================================
    // IMPORT ASSIGNMENTS
    // ========================================

    [HttpPost("import/assignments")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ImportAssignments(IFormFile file)
    {
        if (!IsValid(file))
            return BadRequest(new
            {
                message = "Select a CSV file (maximum 2 MB)."
            });

        try
        {
            await using var stream = file.OpenReadStream();

            return Ok(await _service.ImportAssignmentsAsync(stream));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (DecoderFallbackException)
        {
            return BadRequest(new
            {
                message = "The file must be encoded in UTF-8."
            });
        }
    }

    // ========================================
    // IMPORT STUDENT ACTIVITIES
    // ========================================

    [HttpPost("import/student-activities")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ImportStudentActivities(IFormFile file)
    {
        if (!IsValid(file))
            return BadRequest(new
            {
                message = "Select a CSV file (maximum 2 MB)."
            });

        try
        {
            await using var stream = file.OpenReadStream();

            return Ok(await _service.ImportStudentActivitiesAsync(stream));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (DecoderFallbackException)
        {
            return BadRequest(new
            {
                message = "The file must be encoded in UTF-8."
            });
        }
    }

    // ========================================
    // EXPORT CSV
    // ========================================

    [HttpGet("export/groups")]
    public async Task<IActionResult> ExportGroups(
        [FromQuery] int studyBlockId,
        [FromQuery] int? groupId = null)
    {
        if (studyBlockId <= 0 || groupId is <= 0)
        {
            return BadRequest(new
            {
                message = "Invalid study block or group ID."
            });
        }

        try
        {
            var data = await _service.ExportGroupsAsync(
                studyBlockId,
                groupId);

            string name =
                $"groups_block_{studyBlockId}_" +
                $"{(groupId?.ToString() ?? "all")}_" +
                $"{DateTime.UtcNow:yyyyMMdd}.csv";

            return File(
                data,
                "text/csv; charset=utf-8",
                name);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // ========================================
    // EXPORT PDF
    // ========================================

    [HttpGet("export/groups/pdf")]
    public async Task<IActionResult> ExportGroupsPdf(
        [FromQuery] int studyBlockId,
        [FromQuery] int? groupId = null)
    {
        if (studyBlockId <= 0 || groupId is <= 0)
        {
            return BadRequest(new
            {
                message = "Invalid study block or group ID."
            });
        }

        try
        {
            var pdf = await _pdfService.ExportGroupsPdfAsync(
                studyBlockId,
                groupId);

            string name =
                $"groups_block_{studyBlockId}_" +
                $"{(groupId?.ToString() ?? "all")}_" +
                $"{DateTime.UtcNow:yyyyMMdd}.pdf";

            return File(
                pdf,
                "application/pdf",
                name);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // ========================================
    // VALIDATE CSV FILE
    // ========================================

    private static bool IsValid(IFormFile? file)
    {
        return file is not null
            && file.Length > 0
            && file.Length <= MaxFileSize
            && Path.GetExtension(file.FileName)
                .Equals(".csv", StringComparison.OrdinalIgnoreCase);
    }
}