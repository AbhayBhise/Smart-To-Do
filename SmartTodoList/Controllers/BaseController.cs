using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using SmartTodoList.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace SmartTodoList.Controllers
{
    public abstract class BaseController : Controller
    {
        protected readonly AppDbContext _context;

        protected BaseController(AppDbContext context)
        {
            _context = context;
        }

        protected Guid CurrentUserId
        {
            get
            {
                var claim = User?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (Guid.TryParse(claim, out var guid))
                {
                    return guid;
                }
                return Guid.Empty;
            }
        }

        public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            // Skip validation for AllowAnonymous actions (like Login/Register)
            var hasAllowAnonymous = context.ActionDescriptor.EndpointMetadata
                .Any(em => em is Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute);

            if (hasAllowAnonymous)
            {
                await next();
                return;
            }

            if (User.Identity?.IsAuthenticated == true)
            {
                var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (Guid.TryParse(userIdString, out var userId))
                {
                    var userExists = await _context.Users.AnyAsync(u => u.Id == userId);
                    if (!userExists)
                    {
                        // User exists in cookie but not in DB (likely DB refresh)
                        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        context.Result = RedirectToAction("Login", "Account");
                        return;
                    }
                }
            }

            await next();
        }
    }
}
