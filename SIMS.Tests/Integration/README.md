# Service integration tests

These tests exercise all four application services through the production
`UnitOfWork`, `GenericRepository<T>`, and `ApplicationDbContext`. No repository
or database mocks are used.

Each test creates its own SQLite in-memory database with foreign keys enabled,
seeds related entities, and disposes the connection afterward. Writes are checked
using a fresh context so assertions verify persisted data rather than EF tracking.
The suite can run in parallel without SQL Server or application credentials.

Run just integration tests from the repository root:

```powershell
dotnet test SIMS.Tests/SIMS.Tests.csproj --filter "Category=Integration"
```

Run the complete test suite:

```powershell
dotnet test SIMS.Tests/SIMS.Tests.csproj
```

Coverage includes every public method on StudentService, CourseService,
FacultyService, and StudentPortalService: CRUD, DTO mapping, lookups, missing
records, soft-delete query filters, enrollment isolation by student and semester,
duplicate enrollment, dropping courses, and grade reads/batch updates.
Foreign-key rejection cases also verify that failed writes leave stored data intact.

SQLite checks relational behavior but does not validate SQL Server-specific SQL,
collation, or migrations. The schema is created from the EF model using
`EnsureCreatedAsync`; these are service/persistence integration tests, not HTTP,
Identity authentication, or migration tests.
