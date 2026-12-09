using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using System.Security.Claims;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Faculty,Administrator")]
public class FacultyController : Controller
{
    private readonly IFacultyService _facultyService;

    public FacultyController(IFacultyService facultyService)
    {
        _facultyService = facultyService;
    }

    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null) return Unauthorized();

        var courses = await _facultyService.GetAssignedCoursesAsync(userId);
        return View(courses);
    }

    public async Task<IActionResult> ClassList(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null) return Unauthorized();

        var course = await _facultyService.GetCourseByIdAsync(id);
        if (course == null) return NotFound();

        if (!User.IsInRole("Administrator") &&
            !(await _facultyService.GetAssignedCoursesAsync(userId)).Any(c => c.Id == id))
            return Forbid();

        ViewBag.CourseTitle = course.Title;
        ViewBag.CourseCode = course.Code;
        return View(await _facultyService.GetCourseGradesAsync(id));
    }

    public async Task<IActionResult> CourseGrades(Guid id)
    {
        if (!await CanManageCourse(id)) return Forbid();
        var course = await _facultyService.GetCourseByIdAsync(id);
        if (course == null) return NotFound();

        var grades = await _facultyService.GetCourseGradesAsync(id);
        
        ViewBag.CourseTitle = course.Title;
        ViewBag.CourseCode = course.Code;
        ViewBag.CourseId = course.Id;

        return View(grades);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveGrades(Guid courseId, List<CourseGradeUpdateDto> updates)
    {
        if (!await CanManageCourse(courseId)) return Forbid();
        var allowed = (await _facultyService.GetCourseGradesAsync(courseId)).Select(e => e.EnrollmentId).ToHashSet();
        if (updates.Any(u => !allowed.Contains(u.EnrollmentId) ||
            (u.Grade.HasValue && (!double.IsFinite(u.Grade.Value) || u.Grade.Value < 0 || u.Grade.Value > 10))))
            return BadRequest("Invalid grade or student.");
        if (ModelState.IsValid)
        {
            await _facultyService.UpdateGradesAsync(updates);
            TempData["SuccessMessage"] = "Grades saved successfully!";
        }
        else
        {
            TempData["ErrorMessage"] = "Failed to save grades. Please check your inputs.";
        }

        return RedirectToAction(nameof(CourseGrades), new { id = courseId });
    }

    private async Task<bool> CanManageCourse(Guid id)
    {
        if (User.IsInRole("Administrator")) return true;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return userId != null && (await _facultyService.GetAssignedCoursesAsync(userId)).Any(c => c.Id == id);
    }
}
