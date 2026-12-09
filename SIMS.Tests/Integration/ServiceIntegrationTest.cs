using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;
using SIMS.Persistence.Repositories;

namespace SIMS.Tests.Integration;

// Each test owns its connection. Fresh contexts verify committed data, not tracked objects.
public abstract class ServiceIntegrationTest : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:;Foreign Keys=True");
    protected ApplicationDbContext Db { get; private set; } = null!;
    protected UnitOfWork Unit { get; private set; } = null!;
    protected Department Department { get; } = new() { Code = "SE", Name = "Software Engineering" };
    protected Department OtherDepartment { get; } = new() { Code = "AI", Name = "Artificial Intelligence" };
    protected AppUser StudentUser { get; } = new() { Id = "student", FirstName = "An", LastName = "Nguyen", Email = "an@example.test" };
    protected AppUser TeacherUser { get; } = new() { Id = "teacher", FirstName = "Binh", LastName = "Tran" };
    protected Student Student { get; private set; } = null!;
    protected Student OtherStudent { get; private set; } = null!;
    protected Faculty Faculty { get; private set; } = null!;
    protected Course Course { get; private set; } = null!;
    protected Course OtherCourse { get; private set; } = null!;
    protected Semester Active { get; } = new() { Name = "Fall", IsActive = true };
    protected Semester Previous { get; } = new() { Name = "Summer" };

    protected ApplicationDbContext OpenContext() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseSqlite(_connection).Options);

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        Db = OpenContext();
        await Db.Database.EnsureCreatedAsync();
        Unit = new UnitOfWork(Db);
        Student = new Student { UserId = StudentUser.Id, StudentId = "SE001", DepartmentId = Department.Id,
            Address = "Hanoi", DateOfBirth = new DateTime(2003, 1, 2) };
        OtherStudent = new Student { UserId = "other", StudentId = "SE002", DepartmentId = Department.Id };
        Faculty = new Faculty { UserId = TeacherUser.Id, FacultyId = "F001", DepartmentId = Department.Id };
        Course = new Course { Code = "CS101", Title = "Programming", Description = "Introduction", Credits = 3,
            DepartmentId = Department.Id, AssignedFacultyId = Faculty.Id };
        OtherCourse = new Course { Code = "AI101", Title = "AI", Credits = 4, DepartmentId = OtherDepartment.Id };
        Db.AddRange(Department, OtherDepartment, StudentUser, TeacherUser, new AppUser { Id = "other" },
            Student, OtherStudent, Faculty, Course, OtherCourse, Active, Previous);
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
    }

    protected async Task<Enrollment> Enroll(Student? student = null, Course? course = null,
        Semester? semester = null, double? grade = null)
    {
        var enrollment = new Enrollment { StudentId = (student ?? Student).Id, CourseId = (course ?? Course).Id,
            SemesterId = (semester ?? Active).Id, Grade = grade, EnrollmentDate = DateTime.UtcNow };
        Db.Enrollments.Add(enrollment);
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        return enrollment;
    }

    public async Task DisposeAsync()
    {
        await Db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
