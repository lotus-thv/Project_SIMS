using System.Globalization;
using System.Net.Mail;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;
using SIMS.Web.Services;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Administrator,Faculty")]
public class DataTransferController(ApplicationDbContext db, UserManager<AppUser> users,
    ILogger<DataTransferController> logger) : Controller
{
    private static readonly Dictionary<string, string[]> Headers = new()
    {
        ["students"] = ["StudentId", "Email", "FirstName", "LastName", "DateOfBirth", "Address", "DepartmentId"],
        ["faculty"] = ["FacultyId", "Email", "FirstName", "LastName", "Title", "HireDate", "DepartmentId"],
        ["grades"] = ["EnrollmentId", "StudentId", "CourseCode", "SemesterId", "Grade"]
    };

    public async Task<IActionResult> Index()
    {
        ViewBag.Departments = await db.Departments.AsNoTracking().ToListAsync();
        return View();
    }

    private bool Allowed(string kind) => Headers.ContainsKey(kind) && (kind == "grades" || User.IsInRole("Administrator"));
    private IQueryable<Enrollment> GradeScope() => db.Enrollments.Where(e => !e.IsDeleted &&
        e.Student != null && !e.Student.IsDeleted && e.Course != null && !e.Course.IsDeleted &&
        (User.IsInRole("Administrator") || e.Course.AssignedFaculty!.UserId == User.FindFirstValue(ClaimTypes.NameIdentifier)));

    [HttpGet]
    public IActionResult Template(string kind)
    {
        if (!Allowed(kind)) return Forbid();
        return File(CsvFile.Write(new[] { Headers[kind] }), "text/csv; charset=utf-8", $"{kind}-template.csv");
    }

    [HttpGet]
    public async Task<IActionResult> Export(string kind)
    {
        if (!Allowed(kind)) return Forbid();
        var rows = new List<string[]> { Headers[kind] };
        if (kind == "students")
            rows.AddRange((await db.Students.Include(s => s.User).AsNoTracking().ToListAsync()).Select(s => new[] {
                s.StudentId, s.User?.Email ?? "", s.User?.FirstName ?? "", s.User?.LastName ?? "",
                s.DateOfBirth.ToString("yyyy-MM-dd"), s.Address, s.DepartmentId.ToString() }));
        else if (kind == "faculty")
            rows.AddRange((await db.Faculties.Include(f => f.User).AsNoTracking().ToListAsync()).Select(f => new[] {
                f.FacultyId, f.User?.Email ?? "", f.User?.FirstName ?? "", f.User?.LastName ?? "",
                f.Title, f.HireDate.ToString("yyyy-MM-dd"), f.DepartmentId.ToString() }));
        else
            rows.AddRange((await GradeScope().Include(e => e.Student).Include(e => e.Course).AsNoTracking().ToListAsync())
                .Select(e => new[] { e.Id.ToString(), e.Student!.StudentId, e.Course!.Code, e.SemesterId.ToString(), e.Grade?.ToString(CultureInfo.InvariantCulture) ?? "" }));
        return File(CsvFile.Write(rows), "text/csv; charset=utf-8", $"{kind}-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> Import(string kind, IFormFile? file)
    {
        if (!Allowed(kind)) return Forbid();
        if (file == null || file.Length == 0 || file.Length > 1024 * 1024 ||
            !Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ErrorMessage"] = "Select a CSV file between 1 byte and 1 MB.";
            return RedirectToAction(nameof(Index));
        }
        await using var transaction = await db.Database.BeginTransactionAsync();
        var line = 1;
        try
        {
            using var stream = file.OpenReadStream();
            var rows = CsvFile.Read(stream);
            if (rows.Count < 2 || !rows[0].SequenceEqual(Headers[kind], StringComparer.OrdinalIgnoreCase))
                throw new FormatException("The file must contain data and headers matching the template.");
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows.Skip(1))
            {
                line++;
                if (row.Length != Headers[kind].Length) throw new FormatException("Incorrect number of columns.");
                if (!seen.Add(row[0])) throw new FormatException("Duplicate ID in the file.");
                if (kind == "grades")
                {
                    if (!Guid.TryParse(row[0], out var id)) throw new FormatException("Invalid EnrollmentId.");
                    var enrollment = await GradeScope().Include(e => e.Student).Include(e => e.Course).SingleOrDefaultAsync(e => e.Id == id);
                    if (enrollment == null || enrollment.Student!.StudentId != row[1] || enrollment.Course!.Code != row[2] || enrollment.SemesterId.ToString() != row[3])
                        throw new FormatException("The enrollment does not exist, does not match, or is outside your permissions.");
                    double? grade = null;
                    if (row[4].Length > 0)
                    {
                        if (!double.TryParse(row[4], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value) || value < 0 || value > 10)
                            throw new FormatException("Grades must be between 0 and 10, using a decimal point.");
                        grade = value;
                    }
                    enrollment.Grade = grade;
                    enrollment.UpdatedAt = DateTime.UtcNow;
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(row[0]) || row[0].Length > 50 || row[2].Length == 0 || row[3].Length == 0 || !MailAddress.TryCreate(row[1], out var email) || email.Address != row[1])
                        throw new FormatException("Invalid ID, email, first name, or last name.");
                    if (!Guid.TryParse(row[6], out var department) || !await db.Departments.AnyAsync(d => d.Id == department))
                        throw new FormatException("DepartmentId does not exist.");
                    var dateText = kind == "students" ? row[4] : row[5];
                    if (!DateTime.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) || date > DateTime.Today)
                        throw new FormatException("Dates must use yyyy-MM-dd and cannot be in the future.");
                    if (await users.FindByEmailAsync(row[1]) != null ||
                        (kind == "students" ? await db.Students.IgnoreQueryFilters().AnyAsync(s => s.StudentId == row[0]) : await db.Faculties.IgnoreQueryFilters().AnyAsync(f => f.FacultyId == row[0])))
                        throw new FormatException("The ID or email already exists. List imports only add new records.");
                    var user = new AppUser { UserName = row[1], Email = row[1], FirstName = row[2], LastName = row[3] };
                    // Passwordless accounts can use verified Google email; no shared default password.
                    var result = await users.CreateAsync(user);
                    if (!result.Succeeded) throw new FormatException(string.Join(" ", result.Errors.Select(e => e.Description)));
                    result = await users.AddToRoleAsync(user, kind == "students" ? "Student" : "Faculty");
                    if (!result.Succeeded) throw new FormatException("Unable to assign the role.");
                    if (kind == "students") db.Students.Add(new Student { StudentId = row[0], UserId = user.Id, DateOfBirth = date, Address = row[5], DepartmentId = department, EnrollmentDate = DateTime.UtcNow });
                    else db.Faculties.Add(new Faculty { FacultyId = row[0], UserId = user.Id, Title = row[4], HireDate = date, DepartmentId = department });
                }
                await db.SaveChangesAsync();
            }
            await transaction.CommitAsync();
            TempData["SuccessMessage"] = $"Successfully imported {rows.Count - 1} rows.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            logger.LogWarning(ex, "CSV import failed at record {Line}", line);
            TempData["ErrorMessage"] = $"Row {line}: " + (ex is FormatException or Microsoft.VisualBasic.FileIO.MalformedLineException or System.Text.DecoderFallbackException ? ex.Message : "Unable to save data. Check the file and try again.") + " No data was saved.";
        }
        return RedirectToAction(nameof(Index));
    }
}
