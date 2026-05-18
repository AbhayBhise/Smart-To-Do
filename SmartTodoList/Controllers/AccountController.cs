using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartTodoList.Data;
using SmartTodoList.Models;

using Microsoft.Extensions.Options;
using SmartTodoList.Services;

namespace SmartTodoList.Controllers
{
    [Authorize]
    public class AccountController : BaseController
    {
        private readonly IEmailService _emailService;
        private readonly IForgotPasswordRateLimiter _rateLimiter;
        private readonly EmailSettings _emailSettings;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            AppDbContext context, 
            IEmailService emailService, 
            IForgotPasswordRateLimiter rateLimiter, 
            IOptions<EmailSettings> emailSettings,
            ILogger<AccountController> logger) : base(context)
        {
            _emailService = emailService;
            _rateLimiter = rateLimiter;
            _emailSettings = emailSettings.Value;
            _logger = logger;
        }

        private void SetNoCacheHeaders()
        {
            Response.Headers.Append("Cache-Control", "no-store, no-cache, must-revalidate");
            Response.Headers.Append("Pragma", "no-cache");
            Response.Headers.Append("Expires", "0");
        }

        // GET: Account/Login
        [AllowAnonymous]
        public IActionResult Login()
        {
            SetNoCacheHeaders();
            if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Todo");
            return View();
        }

        // POST: Account/Login
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            SetNoCacheHeaders();
            if (ModelState.IsValid)
            {
                var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == model.UsernameOrEmail || u.Username == model.UsernameOrEmail);
                if (user != null && BCrypt.Net.BCrypt.Verify(model.Password, user.PasswordHash))
                {
                    var claims = new List<Claim>
                    {
                        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                        new Claim(ClaimTypes.Name, user.Username),
                        new Claim(ClaimTypes.Email, user.Email),
                        new Claim("ThemePreference", user.ThemePreference ?? "dark")
                    };

                    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                    var principal = new ClaimsPrincipal(identity);

                    await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, new AuthenticationProperties
                    {
                        IsPersistent = model.RememberMe
                    });

                    // Redirect to ReturnUrl if it exists, otherwise to Index
                    var returnUrl = Request.Query["ReturnUrl"].ToString();
                    if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    {
                        return Redirect(returnUrl);
                    }
                    return RedirectToAction("Index", "Todo");
                }
                ModelState.AddModelError(string.Empty, "Invalid username or password.");
            }
            return View(model);
        }

        // GET: Account/Register
        [AllowAnonymous]
        public IActionResult Register()
        {
            SetNoCacheHeaders();
            if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Todo");
            return View();
        }

        // POST: Account/Register
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            SetNoCacheHeaders();
            if (ModelState.IsValid)
            {
                if (await _context.Users.AnyAsync(u => u.Username == model.Username))
                {
                    ModelState.AddModelError("Username", "Username is already taken.");
                }
                if (await _context.Users.AnyAsync(u => u.Email == model.Email))
                {
                    ModelState.AddModelError("Email", "Email is already registered.");
                }

                if (!ModelState.IsValid) return View(model);

                try
                {
                    var user = new User
                    {
                        Username = model.Username,
                        Email = model.Email,
                        PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password)
                    };

                    _context.Users.Add(user);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Registration successful! You can now log in.";
                    return RedirectToAction(nameof(Login));
                }
                catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
                {
                    _logger.LogError(ex, "Database save failure registering user {Username}.", model.Username);
                    ModelState.AddModelError(string.Empty, "We are currently experiencing database connectivity issues. Your changes were not saved. Please try again.");
                    TempData["Error"] = "Registration failed due to a database connection error.";
                }
            }
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }


        // GET: Account/Profile
        public async Task<IActionResult> Profile()
        {
            var user = await _context.Users.FindAsync(CurrentUserId);
            if (user == null) return NotFound();

            var model = new ProfileViewModel
            {
                Username = user.Username,
                Email = user.Email,
                ProfilePictureUrl = user.ProfilePictureUrl,
                ThemePreference = user.ThemePreference
            };

            return View(model);
        }

        // POST: Account/Profile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfileViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _context.Users.FindAsync(CurrentUserId);
            if (user == null) return NotFound();

            // Check if username/email already taken by someone else
            if (user.Username != model.Username && await _context.Users.AnyAsync(u => u.Username == model.Username))
            {
                ModelState.AddModelError("Username", "Username is already taken.");
            }
            if (user.Email != model.Email && await _context.Users.AnyAsync(u => u.Email == model.Email))
            {
                ModelState.AddModelError("Email", "Email is already registered.");
            }

            if (!ModelState.IsValid) return View(model);

            try
            {
                user.Username = model.Username;
                user.Email = model.Email;
                user.ProfilePictureUrl = model.ProfilePictureUrl;
                user.ThemePreference = model.ThemePreference;

                if (!string.IsNullOrEmpty(model.NewPassword))
                {
                    user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.NewPassword);
                }

                _context.Users.Update(user);
                await _context.SaveChangesAsync();

                // Refresh authentication ticket to reflect changed claims (username/email/theme)
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim(ClaimTypes.Name, user.Username),
                    new Claim(ClaimTypes.Email, user.Email),
                    new Claim("ThemePreference", user.ThemePreference)
                };

                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var principal = new ClaimsPrincipal(identity);

                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

                TempData["Success"] = "Profile updated successfully!";
                return RedirectToAction(nameof(Profile));
            }
            catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
            {
                _logger.LogError(ex, "Database save failure updating profile for user {UserId}.", CurrentUserId);
                ModelState.AddModelError(string.Empty, "We are currently experiencing database connectivity issues. Your changes were not saved. Please try again.");
                TempData["Error"] = "Failed to update profile: Database connection error.";
            }
            return View(model);
        }

        // POST: Account/SetTheme
        [HttpPost]
        public async Task<IActionResult> SetTheme(string theme)
        {
            if (string.IsNullOrEmpty(theme)) return BadRequest("Theme cannot be empty");
            var user = await _context.Users.FindAsync(CurrentUserId);
            if (user == null) return NotFound("User not found");

            try
            {
                user.ThemePreference = theme.ToLower();
                _context.Users.Update(user);
                await _context.SaveChangesAsync();

                // Refresh authentication ticket
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim(ClaimTypes.Name, user.Username),
                    new Claim(ClaimTypes.Email, user.Email),
                    new Claim("ThemePreference", user.ThemePreference)
                };

                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var principal = new ClaimsPrincipal(identity);

                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

                return Json(new { success = true });
            }
            catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
            {
                _logger.LogError(ex, "Database save failure setting theme {Theme} for user {UserId}.", theme, CurrentUserId);
                return StatusCode(500, new { success = false, message = "A database connectivity issue occurred. Theme could not be saved." });
            }
        }

        // GET: Account/ForgotPassword
        [AllowAnonymous]
        public IActionResult ForgotPassword()
        {
            if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Todo");
            return View();
        }

        // POST: Account/ForgotPassword
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (ModelState.IsValid)
            {
                // 1. IP & Email based rate limiting (sliding window: 5 requests / 15 minutes)
                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                if (!_rateLimiter.IsAllowed(ipAddress, model.Email))
                {
                    ModelState.AddModelError(string.Empty, "Too many recovery requests. Please try again in 15 minutes.");
                    return View(model);
                }

                var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == model.Email);
                if (user != null)
                {
                    try
                    {
                        // 2. Generate token and secure short-lived expiry (30 minutes)
                        user.ResetToken = Guid.NewGuid().ToString();
                        user.ResetTokenExpiry = DateTime.UtcNow.AddMinutes(30);
                        await _context.SaveChangesAsync();

                        // 3. Generate secure HTTPS reset link
                        var resetLink = Url.Action("ResetPassword", "Account", new { token = user.ResetToken, email = user.Email }, "https");
                        
                        // Only populate for on-screen simulation if real SMTP is NOT configured
                        if (string.IsNullOrEmpty(_emailSettings.SmtpServer))
                        {
                            TempData["ResetLink"] = resetLink; 
                        }

                        // 4. Send actual recovery email with elegant design
                        string subject = "Smart Todo List - Reset Your Password";
                        string body = $@"
                            <div style='font-family: sans-serif; max-width: 600px; margin: 0 auto; padding: 25px; border: 1px solid rgba(243, 239, 252, 0.08); border-radius: 12px; background-color: #1e1c29; color: #f3effc;'>
                                <div style='text-align: center; margin-bottom: 20px;'>
                                    <span style='font-size: 2.5rem; color: #aca3ff;'>🔑</span>
                                </div>
                                <h2 style='color: #aca3ff; text-align: center; margin-top: 0; font-weight: 700;'>Reset Your Password</h2>
                                <p style='color: #f3effc; font-size: 0.95rem; line-height: 1.6;'>Hello <strong>{user.Username}</strong>,</p>
                                <p style='color: #f3effc; font-size: 0.95rem; line-height: 1.6;'>We received a request to reset the password for your Smart Todo List account. Click the button below to secure your account and set a new password:</p>
                                <div style='text-align: center; margin: 35px 0;'>
                                    <a href='{resetLink}' style='background: linear-gradient(135deg, #7c3aed, #aca3ff); color: #ffffff; padding: 14px 28px; text-decoration: none; border-radius: 8px; font-weight: 600; font-size: 0.95rem; display: inline-block; box-shadow: 0 4px 15px rgba(124, 58, 237, 0.35);'>Reset Password</a>
                                </div>
                                <p style='color: #a4a1b5; font-size: 0.85rem; line-height: 1.5; text-align: center; border-top: 1px solid rgba(243, 239, 252, 0.05); padding-top: 20px;'>
                                    This secure link will automatically expire in 30 minutes.<br/>
                                    If you did not request this change, you can safely ignore this email.
                                </p>
                            </div>";

                        await _emailService.SendEmailAsync(user.Email, subject, body);
                    }
                    catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
                    {
                        _logger.LogError(ex, "Database save failure inside ForgotPassword request for {Email}.", model.Email);
                        ModelState.AddModelError(string.Empty, "We are currently experiencing database connectivity issues. Please try again.");
                        return View(model);
                    }
                }

                // 5. Always redirect to same confirmation page to prevent user enumeration
                return RedirectToAction(nameof(ForgotPasswordConfirmation));
            }
            return View(model);
        }

        [AllowAnonymous]
        public IActionResult ForgotPasswordConfirmation()
        {
            return View();
        }

        // GET: Account/ResetPassword
        [AllowAnonymous]
        public IActionResult ResetPassword(string? token = null, string? email = null)
        {
            if (token == null || email == null)
            {
                return RedirectToAction(nameof(Login));
            }

            var model = new ResetPasswordViewModel { Token = token, Email = email };
            return View(model);
        }

        // POST: Account/ResetPassword
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == model.Email && u.ResetToken == model.Token);
            if (user == null || user.ResetTokenExpiry < DateTime.UtcNow)
            {
                ModelState.AddModelError(string.Empty, "Invalid or expired token.");
                return View(model);
            }

            try
            {
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password);
                user.ResetToken = null;
                user.ResetTokenExpiry = null;
                await _context.SaveChangesAsync();

                TempData["Success"] = "Password has been reset successfully. You can now log in.";
                return RedirectToAction(nameof(Login));
            }
            catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
            {
                _logger.LogError(ex, "Database save failure during ResetPassword for user {Email}.", model.Email);
                ModelState.AddModelError(string.Empty, "We are currently experiencing database connectivity issues. Your changes were not saved. Please try again.");
            }
            return View(model);
        }
    }
}
