using System.Linq.Expressions;
using Moq;
using SIMS.Application.Services;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;

namespace SIMS.Tests;

public class StudentPortalServiceTests
{
    private readonly Mock<IUnitOfWork> _unit = new();

    private Mock<IGenericRepository<T>> SetRepository<T>(params T[] rows) where T : class
    {
        var repository = new Mock<IGenericRepository<T>>();
        repository.Setup(r => r.GetAllAsync()).ReturnsAsync(rows);
        repository.Setup(r => r.FindAsync(It.IsAny<Expression<Func<T, bool>>>()))
            .ReturnsAsync((Expression<Func<T, bool>> predicate) => rows.Where(predicate.Compile()).ToArray());
        _unit.Setup(u => u.Repository<T>()).Returns(repository.Object);
        return repository;
    }

    [Fact]
    public async Task AvailableCourses_OnlyStudentDepartment_WithAssignedTeacherAndEnrollment()
    {
        var department = Guid.NewGuid();
        var student = new Student { UserId = "student", DepartmentId = department };
        var teacher = new Faculty { UserId = "teacher", FacultyId = "GV001" };
        var course = new Course { DepartmentId = department, AssignedFacultyId = teacher.Id };
        var semester = new Semester { IsActive = true };
        SetRepository(student);
        SetRepository(course, new Course { DepartmentId = Guid.NewGuid() });
        SetRepository(teacher);
        SetRepository(new AppUser { Id = "teacher", FirstName = "Nguyen", LastName = "An" });
        SetRepository(new Department { Id = department, Name = "IT" });
        SetRepository(semester);
        SetRepository(new Enrollment { StudentId = student.Id, CourseId = course.Id, SemesterId = semester.Id });

        var result = Assert.Single(await new StudentPortalService(_unit.Object).GetAvailableCoursesAsync("student"));

        Assert.Equal(course.Id, result.CourseId);
        Assert.Equal("Nguyen An", result.AssignedFacultyName);
        Assert.True(result.IsEnrolled);
    }

    [Fact]
    public async Task Enroll_RejectsCourseOutsideStudentDepartment()
    {
        SetRepository(new Student { UserId = "student", DepartmentId = Guid.NewGuid() });
        var course = new Course { DepartmentId = Guid.NewGuid() };
        var repository = SetRepository(course);
        repository.Setup(r => r.GetByIdAsync(course.Id)).ReturnsAsync(course);

        Assert.False(await new StudentPortalService(_unit.Object).EnrollInCourseAsync("student", course.Id));
        _unit.Verify(u => u.CompleteAsync(), Times.Never);
    }
}
