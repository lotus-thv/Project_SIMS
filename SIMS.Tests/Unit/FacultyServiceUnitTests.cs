using Moq;
using SIMS.Application.DTOs;
using SIMS.Application.Services;
using SIMS.Domain.Entities;

namespace SIMS.Tests.Unit;

[Trait("Category", "Unit")]
public class FacultyServiceUnitTests : ServiceUnitTest
{
    private FacultyService Service => new(Unit.Object);

    [Fact]
    public async Task AssignedCourses_UsesMatchingUserAndFaculty()
    {
        var faculty = new Faculty { UserId = "teacher" };
        var other = new Faculty { UserId = "other" };
        var course = new Course { AssignedFacultyId = faculty.Id };
        Repository(other, faculty);
        Repository(new Course { AssignedFacultyId = other.Id }, new Course(), course);
        Assert.Same(course, Assert.Single(await Service.GetAssignedCoursesAsync("teacher")));
        NotSaved();
    }

    [Fact]
    public async Task AssignedCourses_MissingFaculty_ReturnsEmptyWithoutQueryingCourses()
    {
        Repository<Faculty>();
        Assert.Empty(await Service.GetAssignedCoursesAsync("missing"));
        Unit.Verify(u => u.Repository<Course>(), Times.Never);
        NotSaved();
    }

    [Fact]
    public async Task AssignedCourses_FacultyWithoutCourses_ReturnsEmpty()
    {
        Repository(new Faculty { UserId = "teacher" }); Repository<Course>();
        Assert.Empty(await Service.GetAssignedCoursesAsync("teacher"));
        NotSaved();
    }

    [Fact]
    public async Task GetById_ReturnsMatchingEntity_OrNull()
    {
        var course = new Course();
        Repository(course);
        Assert.Same(course, await Service.GetCourseByIdAsync(course.Id));
        Assert.Null(await Service.GetCourseByIdAsync(Guid.NewGuid()));
        NotSaved();
    }

    [Fact]
    public async Task GetGrades_JoinsMatchingRows_FiltersCourse_SkipsMissingStudent()
    {
        var courseId = Guid.NewGuid();
        var student = new Student { UserId = "s", StudentId = "SE1" };
        var semester = new Semester { Name = "Fall" };
        var enrollment = new Enrollment { CourseId = courseId, StudentId = student.Id, SemesterId = semester.Id, Grade = 8.5 };
        Repository(enrollment, new Enrollment { CourseId = Guid.NewGuid(), StudentId = student.Id },
            new Enrollment { CourseId = courseId, StudentId = Guid.NewGuid() });
        Repository(student);
        Repository(new AppUser { Id = "wrong", FirstName = "Wrong" }, new AppUser { Id = "s", FirstName = "An", LastName = "Tran" });
        Repository(semester);
        var dto = Assert.Single(await Service.GetCourseGradesAsync(courseId));
        Assert.Equal(enrollment.Id, dto.EnrollmentId);
        Assert.Equal(student.Id, dto.StudentId);
        Assert.Equal("SE1", dto.StudentCode);
        Assert.Equal("An Tran", dto.StudentName);
        Assert.Equal("Fall", dto.SemesterName);
        Assert.Equal(8.5, dto.Grade);
        NotSaved();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetGrades_MissingOrBlankUserAndMissingSemester_UsesFallbacks(bool userExists)
    {
        var student = new Student { UserId = "s", StudentId = "SE1" };
        var enrollment = new Enrollment { StudentId = student.Id, CourseId = Guid.NewGuid() };
        Repository(student); Repository(enrollment); Repository<Semester>();
        Repository(userExists ? new[] { new AppUser { Id = "s", FirstName = " ", LastName = " " } } : Array.Empty<AppUser>());
        var dto = Assert.Single(await Service.GetCourseGradesAsync(enrollment.CourseId));
        Assert.Equal("SE1", dto.StudentName);
        Assert.Empty(dto.SemesterName);
        Assert.Null(dto.Grade);
        NotSaved();
    }

    [Fact]
    public async Task GetGrades_NoEnrollments_ReturnsEmpty()
    {
        Repository<Enrollment>(); Repository<Student>(); Repository<AppUser>(); Repository<Semester>();
        Assert.Empty(await Service.GetCourseGradesAsync(Guid.NewGuid()));
        NotSaved();
    }

    [Fact]
    public async Task UpdateGrades_UpdatesOnlyMatchingEnrollments_IncludingNull_AndSavesBatchOnce()
    {
        var first = new Enrollment { Grade = 1 };
        var second = new Enrollment { Grade = 5 };
        var untouched = new Enrollment { Grade = 7 };
        var repo = Repository(first, second, untouched);
        await Service.UpdateGradesAsync(new[] {
            new CourseGradeUpdateDto { EnrollmentId = first.Id, Grade = 9 },
            new CourseGradeUpdateDto { EnrollmentId = second.Id, Grade = null },
            new CourseGradeUpdateDto { EnrollmentId = Guid.NewGuid(), Grade = 2 }
        });
        Assert.Equal(9d, first.Grade);
        Assert.Null(second.Grade);
        Assert.Equal(7d, untouched.Grade);
        repo.Verify(r => r.Update(first), Times.Once);
        repo.Verify(r => r.Update(second), Times.Once);
        repo.Verify(r => r.Update(It.IsAny<Enrollment>()), Times.Exactly(2));
        repo.Verify(r => r.AddAsync(It.IsAny<Enrollment>()), Times.Never);
        repo.Verify(r => r.Remove(It.IsAny<Enrollment>()), Times.Never);
        SavedOnce();
    }

    [Fact]
    public async Task UpdateGrades_EmptyBatch_SavesOnceWithoutAccessingRepository()
    {
        await Service.UpdateGradesAsync(Array.Empty<CourseGradeUpdateDto>());
        Unit.Verify(u => u.Repository<Enrollment>(), Times.Never);
        SavedOnce();
    }

    [Fact]
    public async Task UpdateGrades_AllIdsMissing_DoesNotUpdateEntities()
    {
        var repo = Repository<Enrollment>();
        await Service.UpdateGradesAsync(new[] { new CourseGradeUpdateDto { EnrollmentId = Guid.NewGuid(), Grade = 5 } });
        NotMutated(repo);
        SavedOnce();
    }

    [Fact]
    public async Task UpdateGrades_RepositoryFailure_PropagatesWithoutSaving()
    {
        var repo = Repository<Enrollment>();
        var error = new InvalidOperationException("Lookup failed");
        repo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ThrowsAsync(error);
        Assert.Same(error, await Assert.ThrowsAsync<InvalidOperationException>(() => Service.UpdateGradesAsync(
            new[] { new CourseGradeUpdateDto { EnrollmentId = Guid.NewGuid() } })));
        NotMutated(repo);
        NotSaved();
    }
}
