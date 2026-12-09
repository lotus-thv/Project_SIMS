using Microsoft.EntityFrameworkCore;
using SIMS.Application.DTOs;
using SIMS.Application.Services;

namespace SIMS.Tests.Integration;

[Trait("Category", "Integration")]
public class StudentServiceIntegrationTests : ServiceIntegrationTest
{
    private StudentService Service => new(Unit);

    [Fact]
    public async Task GetAll_JoinsUserAndDepartment_ExcludesDeletedStudents()
    {
        var deleted = await Db.Students.FindAsync(OtherStudent.Id);
        deleted!.IsDeleted = true;
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        var dto = Assert.Single(await Service.GetAllStudentsAsync());
        Assert.Equal(Student.Id, dto.Id);
        Assert.Equal(Student.StudentId, dto.StudentId);
        Assert.Equal(StudentUser.FirstName, dto.FirstName);
        Assert.Equal(StudentUser.LastName, dto.LastName);
        Assert.Equal(StudentUser.Email, dto.Email);
        Assert.Equal(Department.Name, dto.DepartmentName);
        Assert.Equal(Student.Address, dto.Address);
        Assert.Equal(Student.DateOfBirth, dto.DateOfBirth);
    }

    [Fact]
    public async Task Create_PersistsAllFields_AndCanBeReadById()
    {
        var before = DateTime.UtcNow;
        Assert.True(await Service.CreateStudentAsync(new CreateStudentDto { UserId = StudentUser.Id,
            StudentId = "SE003", Address = "Hue", DateOfBirth = new DateTime(2004, 2, 3), DepartmentId = Department.Id }));
        await using var verify = OpenContext();
        var saved = await verify.Students.SingleAsync(s => s.StudentId == "SE003");
        Assert.Equal(StudentUser.Id, saved.UserId);
        Assert.Equal("Hue", saved.Address);
        Assert.Equal(new DateTime(2004, 2, 3), saved.DateOfBirth);
        Assert.Equal(Department.Id, saved.DepartmentId);
        Assert.InRange(saved.EnrollmentDate, before, DateTime.UtcNow);
        Db.ChangeTracker.Clear();
        var dto = await Service.GetStudentByIdAsync(saved.Id);
        Assert.NotNull(dto);
        Assert.Equal(saved.StudentId, dto.StudentId);
        Assert.Equal(saved.Address, dto.Address);
        Assert.Equal(saved.DateOfBirth, dto.DateOfBirth);
        Assert.Equal(saved.DepartmentId, dto.DepartmentId);
    }

    [Fact]
    public async Task Update_PersistsChanges_PreservesIdentity()
    {
        Assert.True(await Service.UpdateStudentAsync(new UpdateStudentDto { Id = Student.Id,
            Address = "Da Nang", DateOfBirth = new DateTime(2005, 3, 4), DepartmentId = OtherDepartment.Id }));
        await using var verify = OpenContext();
        var saved = await verify.Students.SingleAsync(s => s.Id == Student.Id);
        Assert.Equal("Da Nang", saved.Address);
        Assert.Equal(new DateTime(2005, 3, 4), saved.DateOfBirth);
        Assert.Equal(OtherDepartment.Id, saved.DepartmentId);
        Assert.Equal(Student.StudentId, saved.StudentId);
        Assert.Equal(Student.UserId, saved.UserId);
    }

    [Fact]
    public async Task Delete_RemovesStudent_PreservesUserAndOtherStudents()
    {
        Assert.True(await Service.DeleteStudentAsync(Student.Id));
        await using var verify = OpenContext();
        Assert.False(await verify.Students.IgnoreQueryFilters().AnyAsync(s => s.Id == Student.Id));
        Assert.True(await verify.Users.AnyAsync(u => u.Id == StudentUser.Id));
        Assert.True(await verify.Students.AnyAsync(s => s.Id == OtherStudent.Id));
    }

    [Fact]
    public async Task MissingStudent_ReturnsNullOrFalse_WithoutChangingRows()
    {
        var id = Guid.NewGuid();
        Assert.Null(await Service.GetStudentByIdAsync(id));
        Assert.False(await Service.UpdateStudentAsync(new UpdateStudentDto { Id = id }));
        Assert.False(await Service.DeleteStudentAsync(id));
        await using var verify = OpenContext();
        Assert.Equal(2, await verify.Students.CountAsync());
    }

    [Fact]
    public async Task GetDepartments_ExcludesSoftDeletedRows()
    {
        (await Db.Departments.FindAsync(OtherDepartment.Id))!.IsDeleted = true;
        await Db.SaveChangesAsync();
        Assert.Equal(Department.Id, Assert.Single(await Service.GetDepartmentsAsync()).Id);
    }

    [Fact]
    public async Task Create_WithInvalidDepartment_EnforcesForeignKey()
    {
        await Assert.ThrowsAsync<DbUpdateException>(() => Service.CreateStudentAsync(new CreateStudentDto
            { UserId = StudentUser.Id, StudentId = "INVALID", DepartmentId = Guid.NewGuid() }));
        await using var verify = OpenContext();
        Assert.Equal(2, await verify.Students.CountAsync());
    }
}
