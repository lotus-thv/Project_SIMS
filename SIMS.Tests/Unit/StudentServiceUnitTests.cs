using Moq;
using SIMS.Application.DTOs;
using SIMS.Application.Services;
using SIMS.Domain.Entities;

namespace SIMS.Tests.Unit;

[Trait("Category", "Unit")]
public class StudentServiceUnitTests : ServiceUnitTest
{
    private StudentService Service => new(Unit.Object);

    [Fact]
    public async Task GetAll_MapsEveryFieldFromMatchingRelationships()
    {
        var department = new Department { Name = "IT" };
        var student = new Student { UserId = "s", StudentId = "SE1", DepartmentId = department.Id,
            Address = "Hue", DateOfBirth = new DateTime(2000, 1, 2) };
        Repository(student);
        Repository(new Department { Name = "Wrong" }, department);
        Repository(new AppUser { Id = "wrong", FirstName = "Wrong" },
            new AppUser { Id = "s", FirstName = "An", LastName = "Tran", Email = "an@example.test" });
        var dto = Assert.Single(await Service.GetAllStudentsAsync());
        Assert.Equal(student.Id, dto.Id);
        Assert.Equal("SE1", dto.StudentId);
        Assert.Equal("An", dto.FirstName);
        Assert.Equal("Tran", dto.LastName);
        Assert.Equal("an@example.test", dto.Email);
        Assert.Equal(student.DateOfBirth, dto.DateOfBirth);
        Assert.Equal("Hue", dto.Address);
        Assert.Equal(department.Id, dto.DepartmentId);
        Assert.Equal("IT", dto.DepartmentName);
        NotSaved();
    }

    [Fact]
    public async Task GetAll_EmptyRepository_ReturnsEmpty()
    {
        Repository<Student>(); Repository<Department>(); Repository<AppUser>();
        Assert.Empty(await Service.GetAllStudentsAsync());
        NotSaved();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetAll_MissingRelationshipsOrNullEmail_UsesFallbacks(bool userExists)
    {
        var student = new Student { UserId = "s", StudentId = "SE1", DepartmentId = Guid.NewGuid() };
        Repository(student);
        Repository<Department>();
        Repository(userExists ? new[] { new AppUser { Id = "s", Email = null } } : Array.Empty<AppUser>());
        var dto = Assert.Single(await Service.GetAllStudentsAsync());
        Assert.Equal(student.Id, dto.Id);
        Assert.Equal(student.StudentId, dto.StudentId);
        Assert.Empty(dto.FirstName);
        Assert.Empty(dto.LastName);
        Assert.Empty(dto.Email);
        Assert.Equal("N/A", dto.DepartmentName);
        NotSaved();
    }

    [Fact]
    public async Task GetById_MapsStudent_AndReturnsNullForMissingId()
    {
        var student = new Student { StudentId = "SE1", Address = "Hue", DepartmentId = Guid.NewGuid(),
            DateOfBirth = new DateTime(2001, 2, 3) };
        Repository(student);
        var dto = await Service.GetStudentByIdAsync(student.Id);
        Assert.NotNull(dto);
        Assert.Equal(student.Id, dto.Id);
        Assert.Equal(student.StudentId, dto.StudentId);
        Assert.Equal(student.DateOfBirth, dto.DateOfBirth);
        Assert.Equal(student.Address, dto.Address);
        Assert.Equal(student.DepartmentId, dto.DepartmentId);
        Assert.Null(await Service.GetStudentByIdAsync(Guid.NewGuid()));
        NotSaved();
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task Create_MapsFields_AndReturnsSaveOutcome(int saved, bool expected)
    {
        var repo = Repository<Student>();
        Unit.Setup(u => u.CompleteAsync()).ReturnsAsync(saved);
        Student? added = null;
        repo.Setup(r => r.AddAsync(It.IsAny<Student>())).Callback<Student>(s => added = s).Returns(Task.CompletedTask);
        var dto = new CreateStudentDto { UserId = "user", StudentId = "SE1", DepartmentId = Guid.NewGuid(),
            Address = "Hue", DateOfBirth = new DateTime(2001, 2, 3) };
        var before = DateTime.UtcNow;
        Assert.Equal(expected, await Service.CreateStudentAsync(dto));
        Assert.NotNull(added);
        Assert.NotEqual(Guid.Empty, added.Id);
        Assert.Equal(dto.UserId, added.UserId);
        Assert.Equal(dto.StudentId, added.StudentId);
        Assert.Equal(dto.DepartmentId, added.DepartmentId);
        Assert.Equal(dto.Address, added.Address);
        Assert.Equal(dto.DateOfBirth, added.DateOfBirth);
        Assert.InRange(added.EnrollmentDate, before, DateTime.UtcNow);
        repo.Verify(r => r.AddAsync(It.IsAny<Student>()), Times.Once);
        repo.Verify(r => r.Update(It.IsAny<Student>()), Times.Never);
        repo.Verify(r => r.Remove(It.IsAny<Student>()), Times.Never);
        SavedOnce();
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task Update_ChangesEditableFields_PreservesIdentity(int saved, bool expected)
    {
        var enrolled = new DateTime(2020, 1, 1);
        var student = new Student { UserId = "user", StudentId = "SE1", EnrollmentDate = enrolled };
        var repo = Repository(student);
        Unit.Setup(u => u.CompleteAsync()).ReturnsAsync(saved);
        var dto = new UpdateStudentDto { Id = student.Id, Address = "New", DepartmentId = Guid.NewGuid(),
            DateOfBirth = new DateTime(2002, 3, 4) };
        Assert.Equal(expected, await Service.UpdateStudentAsync(dto));
        Assert.Equal(dto.Address, student.Address);
        Assert.Equal(dto.DepartmentId, student.DepartmentId);
        Assert.Equal(dto.DateOfBirth, student.DateOfBirth);
        Assert.Equal("user", student.UserId);
        Assert.Equal("SE1", student.StudentId);
        Assert.Equal(enrolled, student.EnrollmentDate);
        repo.Verify(r => r.Update(student), Times.Once);
        SavedOnce();
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task Delete_RemovesRequestedEntity_AndReturnsSaveOutcome(int saved, bool expected)
    {
        var student = new Student();
        var repo = Repository(student);
        Unit.Setup(u => u.CompleteAsync()).ReturnsAsync(saved);
        Assert.Equal(expected, await Service.DeleteStudentAsync(student.Id));
        repo.Verify(r => r.Remove(student), Times.Once);
        SavedOnce();
    }

    [Fact]
    public async Task UpdateAndDelete_MissingStudent_DoNotMutateOrSave()
    {
        var repo = Repository<Student>();
        Assert.False(await Service.UpdateStudentAsync(new UpdateStudentDto { Id = Guid.NewGuid() }));
        Assert.False(await Service.DeleteStudentAsync(Guid.NewGuid()));
        NotMutated(repo);
        NotSaved();
    }

    [Fact]
    public async Task GetDepartments_ReturnsRepositoryRows()
    {
        var department = new Department { Name = "IT" };
        Repository(department);
        Assert.Same(department, Assert.Single(await Service.GetDepartmentsAsync()));
        NotSaved();
    }

    [Fact]
    public async Task Create_WhenAddFails_PropagatesException_WithoutSaving()
    {
        var repo = Repository<Student>();
        var error = new InvalidOperationException("Repository failed");
        repo.Setup(r => r.AddAsync(It.IsAny<Student>())).ThrowsAsync(error);
        Assert.Same(error, await Assert.ThrowsAsync<InvalidOperationException>(() => Service.CreateStudentAsync(new())));
        NotSaved();
    }
}
