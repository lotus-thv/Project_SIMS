using Microsoft.EntityFrameworkCore;
using SIMS.Application.DTOs;
using SIMS.Application.Services;

namespace SIMS.Tests.Integration;

[Trait("Category", "Integration")]
public class FacultyServiceIntegrationTests : ServiceIntegrationTest
{
    private FacultyService Service => new(Unit);

    [Fact]
    public async Task AssignedCourses_FiltersByFaculty_AndExcludesDeletedCourses()
    {
        Assert.Equal(Course.Id, Assert.Single(await Service.GetAssignedCoursesAsync(TeacherUser.Id)).Id);
        Assert.Empty(await Service.GetAssignedCoursesAsync("missing"));
        (await Db.Courses.FindAsync(Course.Id))!.IsDeleted = true;
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        Assert.Empty(await Service.GetAssignedCoursesAsync(TeacherUser.Id));
    }

    [Fact]
    public async Task GetCourseById_ReturnsStoredCourse_OrNull()
    {
        var course = await Service.GetCourseByIdAsync(Course.Id);
        Assert.NotNull(course);
        Assert.Equal(Course.Code, course.Code);
        Assert.Null(await Service.GetCourseByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetGrades_JoinsStudentUserSemester_AndFiltersByCourse()
    {
        var enrollment = await Enroll(grade: 8.5);
        await Enroll(OtherStudent, OtherCourse, grade: 4);
        var dto = Assert.Single(await Service.GetCourseGradesAsync(Course.Id));
        Assert.Equal(enrollment.Id, dto.EnrollmentId);
        Assert.Equal(Student.Id, dto.StudentId);
        Assert.Equal(Student.StudentId, dto.StudentCode);
        Assert.Equal("An Nguyen", dto.StudentName);
        Assert.Equal(Active.Name, dto.SemesterName);
        Assert.Equal(8.5, dto.Grade);
        Assert.Empty(await Service.GetCourseGradesAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetGrades_UsesCodeForBlankName_AndSkipsDeletedStudents()
    {
        await Enroll(OtherStudent);
        Assert.Equal(OtherStudent.StudentId, Assert.Single(await Service.GetCourseGradesAsync(Course.Id)).StudentName);
        (await Db.Students.FindAsync(OtherStudent.Id))!.IsDeleted = true;
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        Assert.Empty(await Service.GetCourseGradesAsync(Course.Id));
    }

    [Fact]
    public async Task UpdateGrades_PersistsBatch_IncludingNull_IgnoresMissingEnrollment()
    {
        var first = await Enroll();
        var second = await Enroll(OtherStudent, grade: 5);
        var untouched = await Enroll(course: OtherCourse, grade: 7);
        await Service.UpdateGradesAsync(new[] {
            new CourseGradeUpdateDto { EnrollmentId = first.Id, Grade = 9 },
            new CourseGradeUpdateDto { EnrollmentId = second.Id, Grade = null },
            new CourseGradeUpdateDto { EnrollmentId = Guid.NewGuid(), Grade = 2 }
        });
        await using var verify = OpenContext();
        Assert.Equal(9d, (await verify.Enrollments.FindAsync(first.Id))!.Grade);
        Assert.Null((await verify.Enrollments.FindAsync(second.Id))!.Grade);
        Assert.Equal(7d, (await verify.Enrollments.FindAsync(untouched.Id))!.Grade);
        Assert.Equal(3, await verify.Enrollments.CountAsync());
    }

    [Fact]
    public async Task UpdateGrades_EmptyBatch_PreservesExistingGrade()
    {
        var enrollment = await Enroll(grade: 8);
        await Service.UpdateGradesAsync(Array.Empty<CourseGradeUpdateDto>());
        await using var verify = OpenContext();
        Assert.Equal(8d, (await verify.Enrollments.SingleAsync()).Grade);
        Assert.Equal(enrollment.Id, (await verify.Enrollments.SingleAsync()).Id);
    }
}
