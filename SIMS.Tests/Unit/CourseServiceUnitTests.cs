using Moq;
using SIMS.Application.DTOs;
using SIMS.Application.Services;
using SIMS.Domain.Entities;

namespace SIMS.Tests.Unit;

[Trait("Category", "Unit")]
public class CourseServiceUnitTests : ServiceUnitTest
{
    private CourseService Service => new(Unit.Object);

    [Fact]
    public async Task GetAll_MapsFields_AndHandlesMissingRelationships()
    {
        var department = new Department { Name = "IT" };
        var faculty = new Faculty { UserId = "teacher", FacultyId = "F1" };
        var course = new Course { Code = "CS1", Title = "Programming", Credits = 3,
            DepartmentId = department.Id, AssignedFacultyId = faculty.Id };
        var unassigned = new Course();
        var missingFaculty = new Course { AssignedFacultyId = Guid.NewGuid() };
        Repository(course, unassigned, missingFaculty);
        Repository(department); Repository(faculty);
        Repository(new AppUser { Id = "teacher", FirstName = "An", LastName = "Tran" });
        var rows = (await Service.GetAllCoursesAsync()).ToList();
        Assert.Equal(3, rows.Count);
        var dto = Assert.Single(rows, c => c.Id == course.Id);
        Assert.Equal(course.Code, dto.Code);
        Assert.Equal(course.Title, dto.Title);
        Assert.Equal(course.Credits, dto.Credits);
        Assert.Equal("IT", dto.DepartmentName);
        Assert.Equal("An Tran (F1)", dto.AssignedFacultyName);
        Assert.Equal(string.Empty, Assert.Single(rows, c => c.Id == unassigned.Id).AssignedFacultyName);
        var fallback = Assert.Single(rows, c => c.Id == missingFaculty.Id);
        Assert.Equal("N/A", fallback.DepartmentName);
        Assert.Equal("Faculty member not found", fallback.AssignedFacultyName);
        NotSaved();
    }

    [Fact]
    public async Task GetAll_EmptyRepository_ReturnsEmpty()
    {
        Repository<Course>(); Repository<Faculty>(); Repository<AppUser>(); Repository<Department>();
        Assert.Empty(await Service.GetAllCoursesAsync());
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

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task Create_MapsEveryField_AndReturnsSaveOutcome(int saved, bool expected)
    {
        var repo = Repository<Course>();
        Unit.Setup(u => u.CompleteAsync()).ReturnsAsync(saved);
        Course? added = null;
        repo.Setup(r => r.AddAsync(It.IsAny<Course>())).Callback<Course>(c => added = c).Returns(Task.CompletedTask);
        var dto = new CreateCourseDto { Code = "CS1", Title = "Title", Description = "Description", Credits = 4,
            DepartmentId = Guid.NewGuid(), AssignedFacultyId = Guid.NewGuid(), PrerequisiteCourseId = Guid.NewGuid() };
        Assert.Equal(expected, await Service.CreateCourseAsync(dto));
        Assert.NotNull(added);
        Assert.NotEqual(Guid.Empty, added.Id);
        Assert.Equal(dto.Code, added.Code);
        Assert.Equal(dto.Title, added.Title);
        Assert.Equal(dto.Description, added.Description);
        Assert.Equal(dto.Credits, added.Credits);
        Assert.Equal(dto.DepartmentId, added.DepartmentId);
        Assert.Equal(dto.AssignedFacultyId, added.AssignedFacultyId);
        Assert.Equal(dto.PrerequisiteCourseId, added.PrerequisiteCourseId);
        repo.Verify(r => r.AddAsync(It.IsAny<Course>()), Times.Once);
        SavedOnce();
    }

    [Theory]
    [InlineData(1, true, false)]
    [InlineData(0, false, false)]
    [InlineData(1, true, true)]
    public async Task Update_MapsFields_PreservesCode_HandlesNullRelationships(int saved, bool expected, bool clear)
    {
        var course = new Course { Code = "CS1", AssignedFacultyId = Guid.NewGuid(), PrerequisiteCourseId = Guid.NewGuid() };
        var repo = Repository(course);
        Unit.Setup(u => u.CompleteAsync()).ReturnsAsync(saved);
        var dto = new UpdateCourseDto { Id = course.Id, Title = "New", Description = "New description", Credits = 5,
            DepartmentId = Guid.NewGuid(), AssignedFacultyId = clear ? null : Guid.NewGuid(),
            PrerequisiteCourseId = clear ? null : Guid.NewGuid() };
        Assert.Equal(expected, await Service.UpdateCourseAsync(dto));
        Assert.Equal("CS1", course.Code);
        Assert.Equal(dto.Title, course.Title);
        Assert.Equal(dto.Description, course.Description);
        Assert.Equal(dto.Credits, course.Credits);
        Assert.Equal(dto.DepartmentId, course.DepartmentId);
        Assert.Equal(dto.AssignedFacultyId, course.AssignedFacultyId);
        Assert.Equal(dto.PrerequisiteCourseId, course.PrerequisiteCourseId);
        repo.Verify(r => r.Update(course), Times.Once);
        SavedOnce();
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task Delete_RemovesRequestedEntity_AndReturnsSaveOutcome(int saved, bool expected)
    {
        var course = new Course();
        var repo = Repository(course);
        Unit.Setup(u => u.CompleteAsync()).ReturnsAsync(saved);
        Assert.Equal(expected, await Service.DeleteCourseAsync(course.Id));
        repo.Verify(r => r.Remove(course), Times.Once);
        SavedOnce();
    }

    [Fact]
    public async Task UpdateAndDelete_MissingCourse_DoNotMutateOrSave()
    {
        var repo = Repository<Course>();
        Assert.False(await Service.UpdateCourseAsync(new UpdateCourseDto { Id = Guid.NewGuid() }));
        Assert.False(await Service.DeleteCourseAsync(Guid.NewGuid()));
        NotMutated(repo);
        NotSaved();
    }

    [Theory]
    [InlineData("An", "Tran", "An Tran (F1)")]
    [InlineData("", "Tran", "Tran (F1)")]
    [InlineData(" ", " ", "F1")]
    [InlineData(null, null, "F1")]
    public async Task GetFaculties_FormatsNames_OrFallsBackToCode(string? first, string? last, string expected)
    {
        var faculty = new Faculty { UserId = "teacher", FacultyId = "F1" };
        Repository(faculty);
        Repository(first == null ? Array.Empty<AppUser>() : new[] { new AppUser { Id = "teacher", FirstName = first, LastName = last! } });
        var dto = Assert.Single(await Service.GetFacultiesAsync());
        Assert.Equal(faculty.Id, dto.Id);
        Assert.Equal(expected, dto.DisplayName);
        NotSaved();
    }

    [Fact]
    public async Task GetDepartments_ReturnsRepositoryRows()
    {
        var department = new Department();
        Repository(department);
        Assert.Same(department, Assert.Single(await Service.GetDepartmentsAsync()));
        NotSaved();
    }

    [Fact]
    public async Task Create_WhenSaveFails_PropagatesException()
    {
        var repo = Repository<Course>();
        var error = new InvalidOperationException("Save failed");
        Unit.Setup(u => u.CompleteAsync()).ThrowsAsync(error);
        Assert.Same(error, await Assert.ThrowsAsync<InvalidOperationException>(() => Service.CreateCourseAsync(new())));
        repo.Verify(r => r.AddAsync(It.IsAny<Course>()), Times.Once);
        SavedOnce();
    }
}
