using System.Data.Common;
using Backend.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

[ApiController]
[Route("[controller]")]
public class HealthController(AppDbContext context, ILogger<HealthController> logger)
    : BaseController
{
    private readonly AppDbContext _context = context;
    private readonly ILogger<HealthController> _logger = logger;

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAsync(CancellationToken cancellationToken)
    {
        try
        {
            // Opening SQLite always succeeds, so read a table to prove the schema is there
            await _context.Users.AnyAsync(cancellationToken);
            return Ok(new { status = "Healthy", database = "Connected" });
        }
        catch (DbException ex)
        {
            _logger.LogError(ex, "Health check could not query the database");
            return StatusCode(503, new { status = "Unhealthy", database = "Unavailable" });
        }
    }
}
