using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using NgoDonation.Services.Implementations;
using NgoDonation.Services.Interfaces;
using NgoDonation.Web.Models;
using System.Security.Claims;

namespace NgoDonation.Web.Controllers;

public class AuthController : Controller
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
            return View(model);

        var (user, error) = await _authService.AuthenticateAsync(model.Email, model.Password);

        if (user == null)
        {
            ModelState.AddModelError(string.Empty, error ?? "Invalid login attempt.");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim("UserId", user.UserId.ToString()),
            new Claim(ClaimTypes.Role, user.Role.RoleName)
        };

        var claimsIdentity = new ClaimsIdentity(
            claims, CookieAuthenticationDefaults.AuthenticationScheme);

        var authProperties = new AuthenticationProperties
        {
            IsPersistent = model.RememberMe
        };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(claimsIdentity),
            authProperties);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Login", "Auth");
    }

    [HttpGet]
    public IActionResult ForgotPassword() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(string email)
    {
        // Generate token (in real app, send email with link)
        var token = await _authService.GeneratePasswordResetTokenAsync(email);

        // Log to console (mock email — no SMTP configured)
        if (token != null)
            Console.WriteLine($"[PASSWORD RESET] Token for {email}: {token}");

        // Always redirect to confirmation page (don't reveal if email exists)
        TempData["ForgotPasswordSuccess"] = true;
        return RedirectToAction("ForgotPasswordConfirmation");
    }

    [HttpGet]
    public IActionResult ForgotPasswordConfirmation() => View();

    [HttpGet]
    public IActionResult ResetPassword(string token)
    {
        ViewData["Token"] = token;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string token, string newPassword, string confirmPassword)
    {
        if (newPassword != confirmPassword)
        {
            ModelState.AddModelError("", "Passwords do not match.");
            ViewData["Token"] = token;
            return View();
        }

        if (!AuthService.IsPasswordStrong(newPassword))
        {
            ModelState.AddModelError("", "Password must be at least 8 characters with uppercase, lowercase, number and special character.");
            ViewData["Token"] = token;
            return View();
        }

        bool success = await _authService.ResetPasswordAsync(token, newPassword);
        if (!success)
        {
            ModelState.AddModelError("", "Invalid or expired reset link.");
            ViewData["Token"] = token;
            return View();
        }

        TempData["ResetSuccess"] = true;
        return RedirectToAction("Login");
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();
}
