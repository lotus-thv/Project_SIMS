using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;
using SIMS.Web.Controllers;

namespace SIMS.Tests;

public class DataTransferAuthorizationTests
{
    [Theory]
    [InlineData("students")]
    [InlineData("faculty")]
    [InlineData("unknown")]
    public async Task FacultyCannotImportOrExportAdministrativeLists(string kind)
    {
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=unused;Database=unused;Integrated Security=true").Options);
        var users = new Mock<UserManager<AppUser>>(Mock.Of<IUserStore<AppUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        var controller = new DataTransferController(db, users.Object, NullLogger<DataTransferController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "Faculty") }, "test"))
            } }
        };
        Assert.IsType<ForbidResult>(controller.Template(kind));
        Assert.IsType<ForbidResult>(await controller.Export(kind));
        Assert.IsType<ForbidResult>(await controller.Import(kind, null));
    }
}
