using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;
using SIMS.Web.Controllers;
using SIMS.Web.Models;

namespace SIMS.Tests;

public class DashboardTests
{
    private readonly Mock<IUnitOfWork> unit = new(MockBehavior.Strict);

    private void Seed<T>(params T[] data) where T : class
    {
        var repo = new Mock<IGenericRepository<T>>(MockBehavior.Strict);
        repo.Setup(r => r.FindAsync(It.IsAny<Expression<Func<T, bool>>>()))
            .ReturnsAsync((Expression<Func<T, bool>> predicate) => data.Where(predicate.Compile()).ToList());
        unit.Setup(u => u.Repository<T>()).Returns(repo.Object);
    }

    private HomeController Controller(params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "current-user") };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return new HomeController(unit.Object) {
            ControllerContext = new ControllerContext {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) }
            }
        };
    }

    [Fact]
    public async Task StudentDashboardExcludesOtherStudentsAndUsesCreditWeightedGrades()
    {
        var student = new Student { UserId = "current-user", StudentId = "SV01" };
        var first = new Course { Title = "First", Credits = 3 };
        var second = new Course { Title = "Second", Credits = 1 };
        var semester = new Semester { IsActive = true };
        Seed(student, new Student { UserId = "other" });
        Seed(first, second);
        Seed(semester);
        Seed(new Enrollment { StudentId = student.Id, CourseId = first.Id, SemesterId = semester.Id, Grade = 8 },
            new Enrollment { StudentId = student.Id, CourseId = second.Id, SemesterId = semester.Id, Grade = 4 },
            new Enrollment { StudentId = Guid.NewGuid(), CourseId = first.Id, SemesterId = semester.Id, Grade = 10 },
            new Enrollment { StudentId = student.Id, CourseId = first.Id, IsDeleted = true });

        var result = Assert.IsType<ViewResult>(await Controller("Student").Index());
        var model = Assert.IsType<DashboardViewModel>(result.Model);
        Assert.Equal("Student", result.ViewName);
        Assert.Equal(2, model.Enrollments.Count);
        Assert.All(model.Enrollments, e => Assert.Equal("SV01", e.Student));
        Assert.Equal("7.00", model.Metrics.Last().Value.Replace(',', '.'));
        Assert.Empty(model.Departments);
        Assert.All(model.Links, link => Assert.Equal("StudentPortal", link.Controller));
    }

    [Fact]
    public async Task FacultyDashboardOnlyCountsAssignedCoursesAndTheirEnrollments()
    {
        var faculty = new Faculty { UserId = "current-user" };
        var mine = new Course { AssignedFacultyId = faculty.Id, Code = "MINE" };
        var other = new Course { AssignedFacultyId = Guid.NewGuid(), Code = "OTHER" };
        Seed(faculty);
        Seed(mine, other, new Course { AssignedFacultyId = faculty.Id, IsDeleted = true });
        Seed(new Enrollment { CourseId = mine.Id }, new Enrollment { CourseId = other.Id });

        var result = Assert.IsType<ViewResult>(await Controller("Faculty").Index());
        var model = Assert.IsType<DashboardViewModel>(result.Model);
        Assert.Equal("Faculty", result.ViewName);
        Assert.Equal("MINE", Assert.Single(model.Courses).Code);
        Assert.Equal(1, model.Courses[0].PendingGrades);
        Assert.Equal("1", model.Metrics[1].Value);
        Assert.Empty(model.Enrollments);
        Assert.Empty(model.Departments);
    }

    [Fact]
    public async Task AdminTakesPrecedenceAndUsesRealCountsAndRecentEnrollments()
    {
        var department = new Department { Name = "Khoa CNTT" };
        var student = new Student { StudentId = "SV01", DepartmentId = department.Id };
        Seed(student, new Student { IsDeleted = true });
        Seed(new Course());
        Seed(new Faculty());
        Seed(department);
        Seed(new Semester());
        Seed(Enumerable.Range(1, 12).Select(day => new Enrollment {
            StudentId = student.Id, EnrollmentDate = new DateTime(2026, 1, day)
        }).ToArray());

        var result = Assert.IsType<ViewResult>(await Controller("Administrator", "Student").Index());
        var model = Assert.IsType<DashboardViewModel>(result.Model);
        Assert.Equal("Administrator", result.ViewName);
        Assert.Equal("Administrator", model.Role);
        Assert.Equal("1", model.Metrics[0].Value);
        Assert.Equal(1, Assert.Single(model.Departments).Students);
        Assert.Equal(10, model.Enrollments.Count);
        Assert.Equal(12, model.Enrollments[0].Date.Day);
        Assert.DoesNotContain(model.Links, link => link.Controller == "Faculties");
    }

    [Theory]
    [InlineData("Faculty")]
    [InlineData("Student")]
    public async Task MissingProfileShowsNoticeWithoutLoadingSchoolData(string role)
    {
        Seed<Faculty>();
        Seed<Student>();
        var result = Assert.IsType<ViewResult>(await Controller(role).Index());
        var model = Assert.IsType<DashboardViewModel>(result.Model);
        Assert.NotNull(model.Notice);
        Assert.Empty(model.Metrics);
        Assert.Empty(model.Enrollments);
    }

    [Fact]
    public async Task UnknownRoleCannotLoadDashboardData()
    {
        Assert.IsType<ForbidResult>(await Controller("Unknown").Index());
    }
}
