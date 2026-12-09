using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SIMS.Domain.Entities;

namespace SIMS.Web.Controllers;

[AllowAnonymous]
public class GoogleLoginController(SignInManager<AppUser> signIn, UserManager<AppUser> users) : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start()
    {
        if (!(await signIn.GetExternalAuthenticationSchemesAsync()).Any(s => s.Name == "Google"))
            return BadRequest("Google OAuth is not configured. Contact your administrator.");
        return Challenge(signIn.ConfigureExternalAuthenticationProperties("Google", Url.Action(nameof(Callback))), "Google");
    }

    [HttpGet]
    public async Task<IActionResult> Callback(string? remoteError = null)
    {
        var info = await signIn.GetExternalLoginInfoAsync();
        if (remoteError != null || info == null || info.LoginProvider != "Google" ||
            !string.Equals(info.Principal.FindFirstValue("google:email_verified"), "true", StringComparison.OrdinalIgnoreCase))
            return await Failed("Google has not verified the email or sign-in was cancelled.");
        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        var user = email == null ? null : await users.FindByEmailAsync(email);
        if (user == null || !user.IsActive) return await Failed("No account is assigned to this Google email, or the account is locked.");
        var linked = await users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
        if (linked != null && linked.Id != user.Id) return await Failed("This Google account is already linked to another account.");
        if (linked == null)
        {
            var added = await users.AddLoginAsync(user, info);
            if (!added.Succeeded) return await Failed("Unable to link the Google account.");
        }
        var result = await signIn.ExternalLoginSignInAsync("Google", info.ProviderKey, false, bypassTwoFactor: false);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        if (result.RequiresTwoFactor) return Redirect("/Identity/Account/LoginWith2fa");
        if (!result.Succeeded) return await Failed("This account is not allowed to sign in.");
        return RedirectToAction("Index", "Home");
    }

    private async Task<IActionResult> Failed(string message)
    {
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        return View("Error", message);
    }
}
