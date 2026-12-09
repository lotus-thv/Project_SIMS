using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using System.Security.Claims;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Student")]
public class StudentPortalController : Controller
{
    private readonly IStudentPortalService _studentPortalService;
    private readonly UserManager<AppUser> _userManager;
    private readonly IWebHostEnvironment _environment;

    public StudentPortalController(IStudentPortalService studentPortalService, UserManager<AppUser> userManager, IWebHostEnvironment environment)
    {
        _studentPortalService = studentPortalService;
        _userManager = userManager;
        _environment = environment;
    }

    private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    public async Task<IActionResult> Profile()
    {
        var profile = await _studentPortalService.GetMyProfileAsync(GetUserId());
        if (profile == null) return NotFound("Student profile not found.");

        var appUser = await _userManager.FindByIdAsync(GetUserId());
        if (appUser != null)
        {
            profile.FullName = $"{appUser.FirstName} {appUser.LastName}";
            profile.Email = appUser.Email ?? "";
        }

        if (System.IO.File.Exists(GetAvatarPath()))
            profile.AvatarUrl = Url.Action(nameof(Avatar), new { v = System.IO.File.GetLastWriteTimeUtc(GetAvatarPath()).Ticks });
        return View(profile);
    }

    private string GetAvatarPath()
    {
        var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(GetUserId())));
        return Path.Combine(_environment.ContentRootPath, "App_Data", "avatars", key + ".img");
    }

    private static string? GetImageContentType(byte[] bytes)
    {
        if (bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return "image/png";
        if (bytes.Length >= 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255) return "image/jpeg";
        return null;
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Avatar()
    {
        var path = GetAvatarPath();
        if (!System.IO.File.Exists(path)) return NotFound();
        var bytes = await System.IO.File.ReadAllBytesAsync(path);
        var contentType = GetImageContentType(bytes);
        if (contentType == null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(bytes, contentType);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> UpdateAvatar(IFormFile? avatar)
    {
        if (await _studentPortalService.GetStudentEntityByUserIdAsync(GetUserId()) == null) return NotFound();
        if (avatar == null || avatar.Length == 0 || avatar.Length > 2 * 1024 * 1024)
        {
            TempData["ErrorMessage"] = "Select a PNG or JPG image up to 2 MB.";
            return RedirectToAction(nameof(Profile));
        }
        using var stream = new MemoryStream();
        await avatar.CopyToAsync(stream);
        var bytes = stream.ToArray();
        if (GetImageContentType(bytes) == null)
        {
            TempData["ErrorMessage"] = "Invalid image format. Select a PNG or JPG image.";
            return RedirectToAction(nameof(Profile));
        }
        var path = GetAvatarPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            await System.IO.File.WriteAllBytesAsync(temporaryPath, bytes);
            System.IO.File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (System.IO.File.Exists(temporaryPath)) System.IO.File.Delete(temporaryPath);
        }
        TempData["SuccessMessage"] = "Profile picture updated successfully!";
        return RedirectToAction(nameof(Profile));
    }

    public async Task<IActionResult> Registration()
    {
        var courses = await _studentPortalService.GetAvailableCoursesAsync(GetUserId());
        return View(courses);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(Guid courseId)
    {
        var success = await _studentPortalService.EnrollInCourseAsync(GetUserId(), courseId);
        if (success) TempData["SuccessMessage"] = "Course registration successful!";
        else TempData["ErrorMessage"] = "Registration failed. The course is outside your department, you are already registered, or no semester is open.";
        
        return RedirectToAction(nameof(Registration));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Drop(Guid courseId)
    {
        var success = await _studentPortalService.DropCourseAsync(GetUserId(), courseId);
        if (success) TempData["SuccessMessage"] = "Course registration cancelled successfully!";
        else TempData["ErrorMessage"] = "Cancellation failed. Registration not found.";
        
        return RedirectToAction(nameof(Registration));
    }

    public async Task<IActionResult> MyGrades()
    {
        var grades = await _studentPortalService.GetMyGradesAsync(GetUserId());
        return View(grades);
    }
}
