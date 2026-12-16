using Backend.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

public class BaseController : ControllerBase
{
    protected Guid GetUserId() => ClaimsHelper.GetUserId(User);
}
