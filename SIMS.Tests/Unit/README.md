# Service unit tests

These tests cover every public method of StudentService, CourseService,
FacultyService, and StudentPortalService with xUnit and strict Moq mocks of
IUnitOfWork and IGenericRepository<T>. They do not open a database or start the web app.
Existing regression tests in the parent directory are retained.

Run this suite:

```powershell
dotnet test SIMS.Tests/SIMS.Tests.csproj --filter "Category=Unit"
```

Run all tests, including integration tests:

```powershell
dotnet test SIMS.Tests/SIMS.Tests.csproj
```

The shared helper evaluates repository predicates against explicitly supplied
rows, allowing tests to verify student, course, faculty, and semester selection.
It does not emulate persistence: tests capture added entities and verify update,
remove, and save calls directly. Save results are configured explicitly for both
success and zero affected rows.

Coverage includes DTO mapping and fallbacks, CRUD, missing entities, enrollment
rules and isolation, nullable grades, batch updates, and exception propagation.
Rejected operations assert that no mutation or save occurs. Relational constraints
and committed data are checked separately in ../Integration.

Collect coverage for service code only:

```powershell
dotnet test SIMS.Tests/SIMS.Tests.csproj --filter "Category=Unit" --collect:"XPlat Code Coverage" -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include="[SIMS.Application]SIMS.Application.Services.*"
```
