using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;
using SIMS.Web.Models;
using System.Security.Claims;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Administrator,Faculty,Student")]
public class HomeController : Controller
{
    private readonly IUnitOfWork _unitOfWork;

    public HomeController(IUnitOfWork unitOfWork) => _unitOfWork = unitOfWork;

    public async Task<IActionResult> Index()
    {
        var model = new DashboardViewModel();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Challenge();

        // Choose a role before loading data; personal dashboards never load school-wide enrollments.
        if (User.IsInRole("Administrator"))
            await BuildAdminAsync(model);
        else if (User.IsInRole("Faculty"))
            await BuildFacultyAsync(model, userId);
        else if (User.IsInRole("Student"))
            await BuildStudentAsync(model, userId);
        else
            return Forbid();
        return View(model.Role, model);
    }

    private async Task BuildAdminAsync(DashboardViewModel model)
    {
        model.Role = "Administrator";
        model.Subtitle = "Institution Management Overview";
        var students = (await _unitOfWork.Repository<Student>().FindAsync(s => !s.IsDeleted)).ToList();
        var courses = (await _unitOfWork.Repository<Course>().FindAsync(c => !c.IsDeleted)).ToList();
        var faculties = (await _unitOfWork.Repository<Faculty>().FindAsync(f => !f.IsDeleted)).ToList();
        var departments = (await _unitOfWork.Repository<Department>().FindAsync(d => !d.IsDeleted)).ToList();
        var enrollments = (await _unitOfWork.Repository<Enrollment>().FindAsync(e => !e.IsDeleted)).ToList();
        var semesters = (await _unitOfWork.Repository<Semester>().FindAsync(s => !s.IsDeleted)).ToDictionary(s => s.Id);
        model.Metrics.AddRange(new[] {
            new DashboardMetric("Students", students.Count.ToString()),
            new DashboardMetric("Courses", courses.Count.ToString()),
            new DashboardMetric("Faculty", faculties.Count.ToString()),
            new DashboardMetric("Enrollments", enrollments.Count.ToString())
        });
        model.Links.AddRange(new[] {
            new DashboardLink("Student Management", "Students", "Index"),
            new DashboardLink("Course Management", "Courses", "Index")
        });
        model.Departments = departments.OrderBy(d => d.Name)
            .Select(d => new DepartmentSummary(d.Name, students.Count(s => s.DepartmentId == d.Id))).ToList();
        model.Enrollments = enrollments.OrderByDescending(e => e.EnrollmentDate).Take(10).Select(e =>
            new DashboardEnrollment(students.FirstOrDefault(s => s.Id == e.StudentId)?.StudentId ?? "Unknown",
                courses.FirstOrDefault(c => c.Id == e.CourseId)?.Title ?? "Unknown",
                semesters.GetValueOrDefault(e.SemesterId)?.Name ?? "Unknown", e.EnrollmentDate, e.Grade)).ToList();
    }

    private async Task BuildFacultyAsync(DashboardViewModel model, string userId)
    {
        model.Role = "Faculty";
        model.Subtitle = "Your Teaching Overview (All Semesters)";
        model.Links.Add(new DashboardLink("Assigned Courses and Grading", "Faculty", "Index"));
        var faculty = (await _unitOfWork.Repository<Faculty>().FindAsync(f => f.UserId == userId && !f.IsDeleted)).FirstOrDefault();
        if (faculty == null)
        {
            model.Notice = "Your account is not linked to a faculty profile. Contact your administrator.";
            return;
        }
        var courses = (await _unitOfWork.Repository<Course>().FindAsync(c => c.AssignedFacultyId == faculty.Id && !c.IsDeleted)).ToList();
        var ids = courses.Select(c => c.Id).ToList();
        var enrollments = (await _unitOfWork.Repository<Enrollment>().FindAsync(e => ids.Contains(e.CourseId) && !e.IsDeleted)).ToList();
        model.Metrics.AddRange(new[] {
            new DashboardMetric("Assigned Courses", courses.Count.ToString()),
            new DashboardMetric("Assigned Students", enrollments.Select(e => e.StudentId).Distinct().Count().ToString()),
            new DashboardMetric("Ungraded Enrollments", enrollments.Count(e => !e.Grade.HasValue).ToString()),
            new DashboardMetric("Graded Enrollments", enrollments.Count(e => e.Grade.HasValue).ToString())
        });
        model.Courses = courses.OrderBy(c => c.Code).Select(c => new DashboardCourse(c.Id, c.Code, c.Title, c.Credits,
            enrollments.Where(e => e.CourseId == c.Id).Select(e => e.StudentId).Distinct().Count(),
            enrollments.Count(e => e.CourseId == c.Id && !e.Grade.HasValue))).ToList();
    }

    private async Task BuildStudentAsync(DashboardViewModel model, string userId)
    {
        model.Role = "Student";
        model.Subtitle = "Your Academic Overview";
        model.Links.AddRange(new[] {
            new DashboardLink("My Profile", "StudentPortal", "Profile"),
            new DashboardLink("Course Registration", "StudentPortal", "Registration"),
            new DashboardLink("Detailed Transcript", "StudentPortal", "MyGrades")
        });
        var student = (await _unitOfWork.Repository<Student>().FindAsync(s => s.UserId == userId && !s.IsDeleted)).FirstOrDefault();
        if (student == null)
        {
            model.Notice = "Your account is not linked to a student profile. Contact your administrator.";
            return;
        }
        var enrollments = (await _unitOfWork.Repository<Enrollment>().FindAsync(e => e.StudentId == student.Id && !e.IsDeleted)).ToList();
        var ids = enrollments.Select(e => e.CourseId).Distinct().ToList();
        var courses = (await _unitOfWork.Repository<Course>().FindAsync(c => ids.Contains(c.Id) && !c.IsDeleted)).ToDictionary(c => c.Id);
        var semesters = (await _unitOfWork.Repository<Semester>().FindAsync(s => !s.IsDeleted)).ToDictionary(s => s.Id);
        var active = enrollments.Where(e => semesters.GetValueOrDefault(e.SemesterId)?.IsActive == true).ToList();
        var graded = enrollments.Where(e => e.Grade.HasValue && courses.ContainsKey(e.CourseId)).ToList();
        var gradedCredits = graded.Sum(e => courses[e.CourseId].Credits);
        var average = gradedCredits > 0 ? (graded.Sum(e => e.Grade!.Value * courses[e.CourseId].Credits) / gradedCredits).ToString("0.00") : "Not Graded";
        model.Metrics.AddRange(new[] {
            new DashboardMetric("Courses Registered in Open Semesters", active.Count.ToString()),
            new DashboardMetric("Credits Registered in Open Semesters", active.Sum(e => courses.GetValueOrDefault(e.CourseId)?.Credits ?? 0).ToString()),
            new DashboardMetric("Graded Enrollments", graded.Count.ToString()),
            new DashboardMetric("Credit-Weighted Average (10-Point Scale)", average)
        });
        var activeNames = semesters.Values.Where(s => s.IsActive).OrderBy(s => s.StartDate).Select(s => s.Name).ToList();
        model.Subtitle = $"Student ID: {student.StudentId} · Open Semesters: {(activeNames.Count > 0 ? string.Join(", ", activeNames) : "None")}";
        model.Enrollments = enrollments.OrderByDescending(e => e.EnrollmentDate).Select(e => new DashboardEnrollment(
            student.StudentId, courses.TryGetValue(e.CourseId, out var course) ? $"{course.Code} - {course.Title}" : "Unknown",
            semesters.GetValueOrDefault(e.SemesterId)?.Name ?? "Unknown", e.EnrollmentDate, e.Grade)).ToList();
    }
}
