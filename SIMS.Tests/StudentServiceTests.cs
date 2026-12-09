using Moq;
using SIMS.Application.Services;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;

namespace SIMS.Tests;

public class StudentServiceTests
{
    private readonly Mock<IUnitOfWork> _unit = new();

    private void SetRepository<T>(params T[] rows) where T : class
    {
        var repository = new Mock<IGenericRepository<T>>();
        repository.Setup(r => r.GetAllAsync()).ReturnsAsync(rows);
        _unit.Setup(u => u.Repository<T>()).Returns(repository.Object);
    }

    [Fact]
    public async Task GetAllStudents_UsesLinkedAccountInsteadOfStudentCodeEmail()
    {
        var department = new Department { Name = "Software Engineering" };
        var student = new Student
        {
            StudentId = "SE12345",
            UserId = "linked-user",
            Address = "Vietnam",
            DepartmentId = department.Id
        };
        SetRepository(student);
        SetRepository(department);
        SetRepository(
            new AppUser { Id = "linked-user", Email = "student@sims.com", FirstName = "Nguyễn", LastName = "Thị Ánh" },
            new AppUser { Id = "unrelated-user", Email = "SE12345@sims.com", FirstName = "Wrong", LastName = "Person" });

        var result = Assert.Single(await new StudentService(_unit.Object).GetAllStudentsAsync());

        Assert.Equal("Nguyễn", result.FirstName);
        Assert.Equal("Thị Ánh", result.LastName);
        Assert.Equal("student@sims.com", result.Email);
        Assert.Equal(student.StudentId, result.StudentId);
        Assert.Equal("Vietnam", result.Address);
        Assert.Equal(department.Name, result.DepartmentName);
    }

    [Fact]
    public async Task GetAllStudents_PreservesMappedRowsWhenEnumeratedAgain()
    {
        SetRepository(new Student { StudentId = "SE12345", UserId = "linked-user" });
        SetRepository<Department>();
        var user = new AppUser { Id = "linked-user", FirstName = "Jane", LastName = "Smith", Email = "student@sims.com" };
        SetRepository(user);

        var rows = await new StudentService(_unit.Object).GetAllStudentsAsync();
        var firstEnumeration = Assert.Single(rows);
        user.FirstName = "Changed after loading";
        var secondEnumeration = Assert.Single(rows);

        Assert.Same(firstEnumeration, secondEnumeration);
        Assert.Equal("Jane", secondEnumeration.FirstName);
        Assert.Equal("Smith", secondEnumeration.LastName);
        Assert.Equal("student@sims.com", secondEnumeration.Email);
    }

    [Fact]
    public async Task GetAllStudents_KeepsStudentWhenLinkedAccountIsMissing()
    {
        var student = new Student { StudentId = "SE12345", UserId = "missing-user" };
        SetRepository(student);
        SetRepository<Department>();
        SetRepository<AppUser>();

        var result = Assert.Single(await new StudentService(_unit.Object).GetAllStudentsAsync());

        Assert.Equal(student.Id, result.Id);
        Assert.Equal(student.StudentId, result.StudentId);
        Assert.Empty(result.FirstName);
        Assert.Empty(result.LastName);
        Assert.Empty(result.Email);
        Assert.Equal("N/A", result.DepartmentName);
    }
}
