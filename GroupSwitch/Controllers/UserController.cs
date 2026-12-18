using GroupSwitch.Api.DTOs;
using GroupSwitch.Business.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Coordinator")]
    public class UserController : ControllerBase
    {
        private readonly IUserService _userService;

        public UserController(IUserService userService)
        {
            _userService = userService;
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateUserDto request)
        {
            try
            {
                var user = await _userService.CreateAsync(
                    request.Username,
                    request.Password,
                    request.Role,
                    request.StudentId);

                return StatusCode(StatusCodes.Status201Created, new
                {
                    user.Id,
                    user.Username,
                    user.Role,
                    user.StudentId
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }
}