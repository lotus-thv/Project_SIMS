using Moq;
using SIMS.Application.Services;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;

namespace SIMS.Tests.Unit;

[Trait("Category", "Unit")]
public class StudentPortalServiceUnitTests : ServiceUnitTest
{
    private StudentPortalService Service => new(Unit.Object);
    private readonly Student _student = new() { UserId = "student", StudentId = "SE1", DepartmentId = Guid.NewGuid(),
        Address = "Hue", DateOfBirth = new DateTime(2001, 2, 3) };
    private readonly Semester _active = new() { Name = "Fall", IsActive = true };
    private readonly Semester _previous = new() { Name = "Summer" };

    [Fact]
    public async Task StudentLookup_FiltersByUserId_ReturnsNullWhenMissing()
    {
        Repository(new Student { UserId = "other" }, _student);
        Assert.Same(_student, await Service.GetStudentEntityByUserIdAsync("student"));
        Assert.Null(await Service.GetStudentEntityByUserIdAsync("missing"));
        NotSaved();
    }

    [Theory]
    [InlineData(true, "IT")]
    [InlineData(false, "N/A")]
    public async Task Profile_MapsStudentAndDepartment_HandlesMissingDepartment(bool exists, string expected)
    {
        Repository(_student);
        Repository(exists ? new[] { new Department { Id = _student.DepartmentId, Name = "IT" } } : Array.Empty<Department>());
        var dto = await Service.GetMyProfileAsync("student");
        Assert.NotNull(dto);
        Assert.Equal(_student.StudentId, dto.StudentId);
        Assert.Equal(_student.Address, dto.Address);
        Assert.Equal(_student.DateOfBirth, dto.DateOfBirth);
        Assert.Equal(expected, dto.DepartmentName);
        // Account identity is deliberately filled by the controller, not this service.
        Assert.Equal("Name is mapped in Controller", dto.FullName);
        Assert.Equal("Email is mapped in Controller", dto.Email);
        NotSaved();
    }

    [Fact]
    public async Task MissingStudent_AllOperationsReturnEmptyOrFalse_WithoutAccessingOtherRepositories()
    {
        Repository<Student>();
        Assert.Null(await Service.GetMyProfileAsync("missing"));
        Assert.Empty(await Service.GetAvailableCoursesAsync("missing"));
        Assert.Empty(await Service.GetMyGradesAsync("missing"));
        Assert.False(await Service.EnrollInCourseAsync("missing", Guid.NewGuid()));
        Assert.False(await Service.DropCourseAsync("missing", Guid.NewGuid()));
        Unit.Verify(u => u.Repository<Course>(), Times.Never);
        Unit.Verify(u => u.Repository<Enrollment>(), Times.Never);
        Unit.Verify(u => u.Repository<Department>(), Times.Never);
        Unit.Verify(u => u.Repository<Semester>(), Times.Never);
        NotSaved();
    }

    [Theory]
    [InlineData("current", true)]
    [InlineData("previous", false)]
    [InlineData("other-student", false)]
    [InlineData("other-course", false)]
    [InlineData("no-active-semester", false)]
    public async Task AvailableCourses_MapsFields_FiltersDepartment_AndScopesEnrollment(string scenario, bool expected)
    {
        var faculty = new Faculty { UserId = "teacher", FacultyId = "F1" };
        var course = new Course { Code = "CS1", Title = "Programming", Credits = 3,
            DepartmentId = _student.DepartmentId, AssignedFacultyId = faculty.Id };
        Repository(_student); Repository(course, new Course { DepartmentId = Guid.NewGuid() });
        Repository(faculty); Repository(new AppUser { Id = "teacher", FirstName = "An", LastName = "Tran" });
        Repository(new Department { Id = _student.DepartmentId, Name = "IT" });
        Repository(scenario == "no-active-semester" ? new[] { _previous } : new[] { _previous, _active });
        var enrollments = Repository(new Enrollment {
            StudentId = scenario == "other-student" ? Guid.NewGuid() : _student.Id,
            CourseId = scenario == "other-course" ? Guid.NewGuid() : course.Id,
            SemesterId = scenario == "previous" ? _previous.Id : _active.Id });
        var dto = Assert.Single(await Service.GetAvailableCoursesAsync("student"));
        Assert.Equal(course.Id, dto.CourseId);
        Assert.Equal(course.Code, dto.Code);
        Assert.Equal(course.Title, dto.Title);
        Assert.Equal(course.Credits, dto.Credits);
        Assert.Equal("IT", dto.DepartmentName);
        Assert.Equal("An Tran", dto.AssignedFacultyName);
        Assert.Equal(expected, dto.IsEnrolled);
        if (scenario == "no-active-semester") Unit.Verify(u => u.Repository<Enrollment>(), Times.Never);
        NotMutated(enrollments);
        NotSaved();
    }

    [Theory]
    [InlineData("unassigned", "Unassigned")]
    [InlineData("missing-faculty", "Unassigned")]
    [InlineData("missing-user", "F1")]
    [InlineData("blank-name", "F1")]
    [InlineData("partial-name", "Tran")]
    public async Task AvailableCourses_HandlesMissingRelatedRowsAndFacultyNames(string scenario, string expected)
    {
        var faculty = new Faculty { UserId = "teacher", FacultyId = "F1" };
        var course = new Course { DepartmentId = _student.DepartmentId,
            AssignedFacultyId = scenario == "unassigned" ? null : faculty.Id };
        Repository(_student); Repository(course); Repository<Department>(); Repository<Semester>();
        Repository(scenario == "missing-faculty" ? Array.Empty<Faculty>() : new[] { faculty });
        Repository(scenario == "missing-user" ? Array.Empty<AppUser>() : new[] {
            new AppUser { Id = "teacher", FirstName = " ", LastName = scenario == "partial-name" ? "Tran" : " " } });
        var dto = Assert.Single(await Service.GetAvailableCoursesAsync("student"));
        Assert.Equal("N/A", dto.DepartmentName);
        Assert.Equal(expected, dto.AssignedFacultyName);
        Assert.False(dto.IsEnrolled);
        NotSaved();
    }

    [Fact]
    public async Task AvailableCourses_NoCoursesInDepartment_ReturnsEmpty()
    {
        Repository(_student); Repository(new Course { DepartmentId = Guid.NewGuid() });
        Repository<Faculty>(); Repository<AppUser>(); Repository<Department>(); Repository<Semester>();
        Assert.Empty(await Service.GetAvailableCoursesAsync("student"));
        NotSaved();
    }

    private (Course Course, Mock<IGenericRepository<Enrollment>> Enrollments) SetupEnrollment(params Enrollment[] rows)
    {
        var course = new Course { DepartmentId = _student.DepartmentId };
        Repository(_student); Repository(course); Repository(_previous, _active);
        return (course, Repository(rows));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task Enroll_CreatesEnrollmentForActiveSemester_AndReturnsSaveOutcome(int saved, bool expected)
    {
        var (course, repo) = SetupEnrollment();
        Unit.Setup(u => u.CompleteAsync()).ReturnsAsync(saved);
        Enrollment? added = null;
        repo.Setup(r => r.AddAsync(It.IsAny<Enrollment>())).Callback<Enrollment>(e => added = e).Returns(Task.CompletedTask);
        var before = DateTime.UtcNow;
        Assert.Equal(expected, await Service.EnrollInCourseAsync("student", course.Id));
        Assert.NotNull(added);
        Assert.Equal(_student.Id, added.StudentId);
        Assert.Equal(course.Id, added.CourseId);
        Assert.Equal(_active.Id, added.SemesterId);
        Assert.Null(added.Grade);
        Assert.InRange(added.EnrollmentDate, before, DateTime.UtcNow);
        repo.Verify(r => r.AddAsync(It.IsAny<Enrollment>()), Times.Once);
        repo.Verify(r => r.Remove(It.IsAny<Enrollment>()), Times.Never);
        repo.Verify(r => r.Update(It.IsAny<Enrollment>()), Times.Never);
        SavedOnce();
    }

    [Theory]
    [InlineData("missing-course")]
    [InlineData("other-department")]
    [InlineData("no-active-semester")]
    [InlineData("duplicate")]
    public async Task Enroll_InvalidRequest_DoesNotMutateOrSave(string scenario)
    {
        var (course, repo) = SetupEnrollment();
        if (scenario == "other-department") course.DepartmentId = Guid.NewGuid();
        if (scenario == "no-active-semester") _active.IsActive = false;
        if (scenario == "duplicate") repo = Repository(new Enrollment { StudentId = _student.Id,
            CourseId = course.Id, SemesterId = _active.Id });
        Assert.False(await Service.EnrollInCourseAsync("student", scenario == "missing-course" ? Guid.NewGuid() : course.Id));
        NotMutated(repo);
        NotSaved();
    }

    [Theory]
    [InlineData("previous")]
    [InlineData("other-student")]
    [InlineData("other-course")]
    public async Task Enroll_UnrelatedEnrollment_DoesNotBlockRegistration(string scenario)
    {
        var (course, _) = SetupEnrollment();
        var repo = Repository(new Enrollment {
            StudentId = scenario == "other-student" ? Guid.NewGuid() : _student.Id,
            CourseId = scenario == "other-course" ? Guid.NewGuid() : course.Id,
            SemesterId = scenario == "previous" ? _previous.Id : _active.Id });
        Assert.True(await Service.EnrollInCourseAsync("student", course.Id));
        repo.Verify(r => r.AddAsync(It.Is<Enrollment>(e => e.StudentId == _student.Id && e.CourseId == course.Id && e.SemesterId == _active.Id)), Times.Once);
        SavedOnce();
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task Drop_RemovesOnlyMatchingEnrollment_AndReturnsSaveOutcome(int saved, bool expected)
    {
        var (course, _) = SetupEnrollment();
        var matching = new Enrollment { StudentId = _student.Id, CourseId = course.Id, SemesterId = _active.Id };
        var repo = Repository(
            new Enrollment { StudentId = Guid.NewGuid(), CourseId = course.Id, SemesterId = _active.Id },
            new Enrollment { StudentId = _student.Id, CourseId = course.Id, SemesterId = _previous.Id },
            new Enrollment { StudentId = _student.Id, CourseId = Guid.NewGuid(), SemesterId = _active.Id }, matching);
        Unit.Setup(u => u.CompleteAsync()).ReturnsAsync(saved);
        Assert.Equal(expected, await Service.DropCourseAsync("student", course.Id));
        repo.Verify(r => r.Remove(matching), Times.Once);
        repo.Verify(r => r.Remove(It.IsAny<Enrollment>()), Times.Once);
        repo.Verify(r => r.AddAsync(It.IsAny<Enrollment>()), Times.Never);
        repo.Verify(r => r.Update(It.IsAny<Enrollment>()), Times.Never);
        SavedOnce();
    }

    [Theory]
    [InlineData("no-active-semester")]
    [InlineData("no-enrollment")]
    [InlineData("other-student")]
    [InlineData("previous")]
    [InlineData("other-course")]
    public async Task Drop_NoMatchingActiveEnrollment_DoesNotMutateOrSave(string scenario)
    {
        var (course, repo) = SetupEnrollment();
        if (scenario == "no-active-semester") _active.IsActive = false;
        if (scenario is "other-student" or "previous" or "other-course")
            repo = Repository(new Enrollment {
                StudentId = scenario == "other-student" ? Guid.NewGuid() : _student.Id,
                CourseId = scenario == "other-course" ? Guid.NewGuid() : course.Id,
                SemesterId = scenario == "previous" ? _previous.Id : _active.Id });
        Assert.False(await Service.DropCourseAsync("student", course.Id));
        NotMutated(repo);
        NotSaved();
    }

    [Fact]
    public async Task Grades_MapsCourseAndSemester_IncludesHistory_ExcludesOtherStudents()
    {
        var course = new Course { Code = "CS1", Title = "Programming", Credits = 3 };
        Repository(_student); Repository(course); Repository(_previous, _active);
        Repository(new Enrollment { StudentId = _student.Id, CourseId = course.Id, SemesterId = _previous.Id, Grade = 8.5 },
            new Enrollment { StudentId = _student.Id, CourseId = course.Id, SemesterId = _active.Id },
            new Enrollment { StudentId = Guid.NewGuid(), CourseId = course.Id, SemesterId = _active.Id, Grade = 2 });
        var rows = (await Service.GetMyGradesAsync("student")).ToList();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, dto => {
            Assert.Equal(course.Code, dto.CourseCode);
            Assert.Equal(course.Title, dto.CourseTitle);
            Assert.Equal(course.Credits, dto.Credits);
        });
        Assert.Equal(8.5, Assert.Single(rows, g => g.SemesterName == "Summer").Grade);
        Assert.Null(Assert.Single(rows, g => g.SemesterName == "Fall").Grade);
        NotSaved();
    }

    [Fact]
    public async Task Grades_MissingCourseAndSemester_UsesFallbacks()
    {
        Repository(_student); Repository<Course>(); Repository<Semester>();
        Repository(new Enrollment { StudentId = _student.Id, CourseId = Guid.NewGuid(), SemesterId = Guid.NewGuid(), Grade = 7 });
        var dto = Assert.Single(await Service.GetMyGradesAsync("student"));
        Assert.Equal("N/A", dto.CourseCode);
        Assert.Equal("N/A", dto.CourseTitle);
        Assert.Equal("N/A", dto.SemesterName);
        Assert.Equal(0, dto.Credits);
        Assert.Equal(7d, dto.Grade);
        NotSaved();
    }

    [Fact]
    public async Task Grades_NoEnrollments_ReturnsEmpty()
    {
        Repository(_student); Repository<Enrollment>(); Repository<Course>(); Repository<Semester>();
        Assert.Empty(await Service.GetMyGradesAsync("student"));
        NotSaved();
    }

    [Fact]
    public async Task Enroll_WhenAddFails_PropagatesWithoutSaving()
    {
        var (course, repo) = SetupEnrollment();
        var error = new InvalidOperationException("Add failed");
        repo.Setup(r => r.AddAsync(It.IsAny<Enrollment>())).ThrowsAsync(error);
        Assert.Same(error, await Assert.ThrowsAsync<InvalidOperationException>(() => Service.EnrollInCourseAsync("student", course.Id)));
        NotSaved();
    }
}
