namespace SIMS.Web.Models;

public class DashboardViewModel
{
    public string Role { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string? Notice { get; set; }
    public List<DashboardMetric> Metrics { get; set; } = new();
    public List<DashboardLink> Links { get; set; } = new();
    public List<DepartmentSummary> Departments { get; set; } = new();
    public List<DashboardCourse> Courses { get; set; } = new();
    public List<DashboardEnrollment> Enrollments { get; set; } = new();
}

public record DashboardMetric(string Label, string Value);
public record DashboardLink(string Label, string Controller, string Action);
public record DepartmentSummary(string Name, int Students);
public record DashboardCourse(Guid Id, string Code, string Title, int Credits, int Students, int PendingGrades);
public record DashboardEnrollment(string Student, string Course, string Semester, DateTime Date, double? Grade);
