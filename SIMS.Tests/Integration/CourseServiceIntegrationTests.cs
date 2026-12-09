using Microsoft.EntityFrameworkCore;
using SIMS.Application.DTOs;
using SIMS.Application.Services;

namespace SIMS.Tests.Integration;

[Trait("Category", "Integration")]
public class CourseServiceIntegrationTests : ServiceIntegrationTest
{
    private CourseService Service => new(Unit);

    [Fact]
    public async Task GetAll_MapsDepartmentAndFaculty_AndUnassignedCourse()
    {
        var rows = (await Service.GetAllCoursesAsync()).ToList();
        Assert.Equal(2, rows.Count);
        var dto = Assert.Single(rows, c => c.Id == Course.Id);
        Assert.Equal(Course.Code, dto.Code);
        Assert.Equal(Course.Title, dto.Title);
        Assert.Equal(Course.Credits, dto.Credits);
        Assert.Equal(Department.Name, dto.DepartmentName);
        Assert.Equal("Binh Tran (F001)", dto.AssignedFacultyName);
        Assert.Equal(string.Empty, Assert.Single(rows, c => c.Id == OtherCourse.Id).AssignedFacultyName);
    }

    [Fact]
    public async Task Create_PersistsRelationships_AndCanBeReadById()
    {
        Assert.True(await Service.CreateCourseAsync(new CreateCourseDto { Code = "CS201", Title = "Advanced",
            Description = "Advanced programming", Credits = 5, DepartmentId = Department.Id,
            AssignedFacultyId = Faculty.Id, PrerequisiteCourseId = Course.Id }));
        await using var verify = OpenContext();
        var saved = await verify.Courses.SingleAsync(c => c.Code == "CS201");
        Assert.Equal("Advanced", saved.Title);
        Assert.Equal("Advanced programming", saved.Description);
        Assert.Equal(5, saved.Credits);
        Assert.Equal(Department.Id, saved.DepartmentId);
        Assert.Equal(Faculty.Id, saved.AssignedFacultyId);
        Assert.Equal(Course.Id, saved.PrerequisiteCourseId);
        Db.ChangeTracker.Clear();
        Assert.Equal(saved.Code, (await Service.GetCourseByIdAsync(saved.Id))!.Code);
    }

    [Fact]
    public async Task Update_PersistsFieldsAndRelationships_ThenClearsOptionalRelationships()
    {
        var dto = new UpdateCourseDto { Id = OtherCourse.Id, Title = "Updated", Description = "New description",
            Credits = 6, DepartmentId = Department.Id, AssignedFacultyId = Faculty.Id, PrerequisiteCourseId = Course.Id };
        Assert.True(await Service.UpdateCourseAsync(dto));
        await using (var verify = OpenContext())
        {
            var saved = await verify.Courses.SingleAsync(c => c.Id == OtherCourse.Id);
            Assert.Equal("Updated", saved.Title);
            Assert.Equal("New description", saved.Description);
            Assert.Equal(6, saved.Credits);
            Assert.Equal(Department.Id, saved.DepartmentId);
            Assert.Equal(Faculty.Id, saved.AssignedFacultyId);
            Assert.Equal(Course.Id, saved.PrerequisiteCourseId);
            Assert.Equal(OtherCourse.Code, saved.Code);
        }
        dto.AssignedFacultyId = null;
        dto.PrerequisiteCourseId = null;
        Assert.True(await Service.UpdateCourseAsync(dto));
        await using var after = OpenContext();
        var cleared = await after.Courses.SingleAsync(c => c.Id == dto.Id);
        Assert.Null(cleared.AssignedFacultyId);
        Assert.Null(cleared.PrerequisiteCourseId);
    }

    [Fact]
    public async Task Delete_RemovesOnlyRequestedCourse()
    {
        Assert.True(await Service.DeleteCourseAsync(Course.Id));
        await using var verify = OpenContext();
        Assert.False(await verify.Courses.IgnoreQueryFilters().AnyAsync(c => c.Id == Course.Id));
        Assert.Equal(OtherCourse.Id, (await verify.Courses.SingleAsync()).Id);
    }

    [Fact]
    public async Task MissingCourse_ReturnsNullOrFalse()
    {
        var id = Guid.NewGuid();
        Assert.Null(await Service.GetCourseByIdAsync(id));
        Assert.False(await Service.UpdateCourseAsync(new UpdateCourseDto { Id = id }));
        Assert.False(await Service.DeleteCourseAsync(id));
        await using var verify = OpenContext();
        Assert.Equal(2, await verify.Courses.CountAsync());
    }

    [Fact]
    public async Task Lookups_MapNames_AndRespectSoftDeleteFilters()
    {
        Assert.Equal(2, (await Service.GetDepartmentsAsync()).Count());
        var option = Assert.Single(await Service.GetFacultiesAsync());
        Assert.Equal(Faculty.Id, option.Id);
        Assert.Equal("Binh Tran (F001)", option.DisplayName);
        var user = await Db.Users.FindAsync(TeacherUser.Id);
        user!.FirstName = "";
        user.LastName = "";
        await Db.SaveChangesAsync();
        Assert.Equal("F001", Assert.Single(await Service.GetFacultiesAsync()).DisplayName);
        (await Db.Faculties.FindAsync(Faculty.Id))!.IsDeleted = true;
        (await Db.Courses.FindAsync(OtherCourse.Id))!.IsDeleted = true;
        (await Db.Departments.FindAsync(OtherDepartment.Id))!.IsDeleted = true;
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        Assert.Empty(await Service.GetFacultiesAsync());
        Assert.Equal(Department.Id, Assert.Single(await Service.GetDepartmentsAsync()).Id);
        Assert.Equal("Faculty member not found", Assert.Single(await Service.GetAllCoursesAsync()).AssignedFacultyName);
    }

    [Fact]
    public async Task DeleteEnrolledCourse_IsRejectedByDatabase()
    {
        await Enroll();
        await Assert.ThrowsAsync<DbUpdateException>(() => Service.DeleteCourseAsync(Course.Id));
        await using var verify = OpenContext();
        Assert.True(await verify.Courses.AnyAsync(c => c.Id == Course.Id));
        Assert.Single(await verify.Enrollments.ToListAsync());
    }
}
