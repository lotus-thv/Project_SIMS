using Microsoft.EntityFrameworkCore;
using SIMS.Application.Services;
using SIMS.Domain.Entities;

namespace SIMS.Tests.Integration;

[Trait("Category", "Integration")]
public class StudentPortalServiceIntegrationTests : ServiceIntegrationTest
{
    private StudentPortalService Service => new(Unit);

    [Fact]
    public async Task ProfileAndStudentLookup_ReturnMatchingStudent()
    {
        Assert.Equal(Student.Id, (await Service.GetStudentEntityByUserIdAsync(StudentUser.Id))!.Id);
        var profile = await Service.GetMyProfileAsync(StudentUser.Id);
        Assert.NotNull(profile);
        Assert.Equal(Student.StudentId, profile.StudentId);
        Assert.Equal(Student.DateOfBirth, profile.DateOfBirth);
        Assert.Equal(Student.Address, profile.Address);
        Assert.Equal(Department.Name, profile.DepartmentName);
    }

    [Fact]
    public async Task UnknownUser_ReturnsEmptyResults_AndCannotMutateEnrollments()
    {
        await Enroll();
        Assert.Null(await Service.GetStudentEntityByUserIdAsync("missing"));
        Assert.Null(await Service.GetMyProfileAsync("missing"));
        Assert.Empty(await Service.GetAvailableCoursesAsync("missing"));
        Assert.Empty(await Service.GetMyGradesAsync("missing"));
        Assert.False(await Service.EnrollInCourseAsync("missing", Course.Id));
        Assert.False(await Service.DropCourseAsync("missing", Course.Id));
        await using var verify = OpenContext();
        Assert.Single(await verify.Enrollments.ToListAsync());
    }

    [Fact]
    public async Task AvailableCourses_FiltersDepartment_MapsFields_UsesOnlyCurrentStudentsActiveEnrollment()
    {
        await Enroll(semester: Previous);
        await Enroll(OtherStudent);
        var dto = Assert.Single(await Service.GetAvailableCoursesAsync(StudentUser.Id));
        Assert.Equal(Course.Id, dto.CourseId);
        Assert.Equal(Course.Code, dto.Code);
        Assert.Equal(Course.Title, dto.Title);
        Assert.Equal(Course.Credits, dto.Credits);
        Assert.Equal(Department.Name, dto.DepartmentName);
        Assert.Equal("Binh Tran", dto.AssignedFacultyName);
        Assert.False(dto.IsEnrolled);
        await Enroll();
        Assert.True(Assert.Single(await Service.GetAvailableCoursesAsync(StudentUser.Id)).IsEnrolled);
    }

    [Fact]
    public async Task AvailableCourses_HandlesUnassignedAndBlankFacultyNames_ExcludesDeletedCourses()
    {
        var unassigned = new Course { Code = "CS102", DepartmentId = Department.Id };
        Db.Courses.Add(unassigned);
        var user = await Db.Users.FindAsync(TeacherUser.Id);
        user!.FirstName = "";
        user.LastName = "";
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        var rows = (await Service.GetAvailableCoursesAsync(StudentUser.Id)).ToList();
        Assert.Equal("F001", Assert.Single(rows, c => c.CourseId == Course.Id).AssignedFacultyName);
        Assert.Equal("Unassigned", Assert.Single(rows, c => c.CourseId == unassigned.Id).AssignedFacultyName);
        (await Db.Courses.FindAsync(unassigned.Id))!.IsDeleted = true;
        await Db.SaveChangesAsync();
        Assert.Single(await Service.GetAvailableCoursesAsync(StudentUser.Id));
    }

    [Fact]
    public async Task Enroll_PersistsActiveSemester_RejectsDuplicate_AllowsRetakingPreviousSemester()
    {
        await Enroll(semester: Previous, grade: 4);
        var before = DateTime.UtcNow;
        Assert.True(await Service.EnrollInCourseAsync(StudentUser.Id, Course.Id));
        Db.ChangeTracker.Clear();
        Assert.False(await Service.EnrollInCourseAsync(StudentUser.Id, Course.Id));
        await using var verify = OpenContext();
        Assert.Equal(2, await verify.Enrollments.CountAsync());
        var saved = await verify.Enrollments.SingleAsync(e => e.SemesterId == Active.Id);
        Assert.Equal(Student.Id, saved.StudentId);
        Assert.Equal(Course.Id, saved.CourseId);
        Assert.Null(saved.Grade);
        Assert.InRange(saved.EnrollmentDate, before, DateTime.UtcNow);
    }

    [Theory]
    [InlineData("missing-course")]
    [InlineData("other-department")]
    [InlineData("no-active-semester")]
    [InlineData("deleted-student")]
    [InlineData("deleted-course")]
    public async Task Enroll_InvalidRequest_DoesNotInsertRows(string scenario)
    {
        var courseId = Course.Id;
        if (scenario == "missing-course") courseId = Guid.NewGuid();
        if (scenario == "other-department") courseId = OtherCourse.Id;
        if (scenario == "no-active-semester") (await Db.Semesters.FindAsync(Active.Id))!.IsActive = false;
        if (scenario == "deleted-student") (await Db.Students.FindAsync(Student.Id))!.IsDeleted = true;
        if (scenario == "deleted-course") (await Db.Courses.FindAsync(Course.Id))!.IsDeleted = true;
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        Assert.False(await Service.EnrollInCourseAsync(StudentUser.Id, courseId));
        await using var verify = OpenContext();
        Assert.Empty(await verify.Enrollments.ToListAsync());
    }

    [Fact]
    public async Task NoActiveSemester_AvailableCoursesAreNotEnrolled_AndDropPreservesRows()
    {
        await Enroll();
        (await Db.Semesters.FindAsync(Active.Id))!.IsActive = false;
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        Assert.False(Assert.Single(await Service.GetAvailableCoursesAsync(StudentUser.Id)).IsEnrolled);
        Assert.False(await Service.DropCourseAsync(StudentUser.Id, Course.Id));
        await using var verify = OpenContext();
        Assert.Single(await verify.Enrollments.ToListAsync());
    }

    [Fact]
    public async Task Drop_RemovesOnlyCurrentStudentsActiveEnrollment()
    {
        var current = await Enroll();
        var historical = await Enroll(semester: Previous, grade: 8);
        var other = await Enroll(OtherStudent);
        var otherCourse = await Enroll(course: OtherCourse);
        Assert.True(await Service.DropCourseAsync(StudentUser.Id, Course.Id));
        Assert.False(await Service.DropCourseAsync(StudentUser.Id, Course.Id));
        await using var verify = OpenContext();
        var ids = await verify.Enrollments.Select(e => e.Id).ToListAsync();
        Assert.DoesNotContain(current.Id, ids);
        Assert.Equal(3, ids.Count);
        Assert.Contains(historical.Id, ids);
        Assert.Contains(other.Id, ids);
        Assert.Contains(otherCourse.Id, ids);
    }

    [Fact]
    public async Task Drop_WithoutEnrollment_ReturnsFalse()
    {
        Assert.False(await Service.DropCourseAsync(StudentUser.Id, Course.Id));
        await using var verify = OpenContext();
        Assert.Empty(await verify.Enrollments.ToListAsync());
    }

    [Fact]
    public async Task Grades_ReturnAllSemestersForCurrentStudent_WithCourseDetailsAndNullableGrades()
    {
        await Enroll(semester: Previous, grade: 8.5);
        await Enroll();
        await Enroll(OtherStudent, grade: 2);
        var grades = (await Service.GetMyGradesAsync(StudentUser.Id)).ToList();
        Assert.Equal(2, grades.Count);
        Assert.All(grades, g => {
            Assert.Equal(Course.Code, g.CourseCode);
            Assert.Equal(Course.Title, g.CourseTitle);
            Assert.Equal(Course.Credits, g.Credits);
        });
        Assert.Equal(8.5, Assert.Single(grades, g => g.SemesterName == Previous.Name).Grade);
        Assert.Null(Assert.Single(grades, g => g.SemesterName == Active.Name).Grade);
    }

    [Fact]
    public async Task GradesAndProfile_UseFallbacksForSoftDeletedRelatedRows()
    {
        await Enroll(grade: 7);
        (await Db.Courses.FindAsync(Course.Id))!.IsDeleted = true;
        (await Db.Departments.FindAsync(Department.Id))!.IsDeleted = true;
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        var grade = Assert.Single(await Service.GetMyGradesAsync(StudentUser.Id));
        Assert.Equal("N/A", grade.CourseCode);
        Assert.Equal("N/A", grade.CourseTitle);
        Assert.Equal(0, grade.Credits);
        Assert.Equal(7d, grade.Grade);
        Assert.Equal("N/A", (await Service.GetMyProfileAsync(StudentUser.Id))!.DepartmentName);
    }
}
