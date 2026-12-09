using System.Linq.Expressions;
using Moq;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;

namespace SIMS.Tests.Unit;

public abstract class ServiceUnitTest
{
    protected Mock<IUnitOfWork> Unit { get; } = new(MockBehavior.Strict);

    protected ServiceUnitTest() => Unit.Setup(u => u.CompleteAsync()).ReturnsAsync(1);

    protected Mock<IGenericRepository<T>> Repository<T>(params T[] rows) where T : class
    {
        var repo = new Mock<IGenericRepository<T>>(MockBehavior.Strict);
        repo.Setup(r => r.GetAllAsync()).ReturnsAsync(rows);
        repo.Setup(r => r.FindAsync(It.IsAny<Expression<Func<T, bool>>>()))
            .ReturnsAsync((Expression<Func<T, bool>> predicate) => rows.Where(predicate.Compile()).ToArray());
        repo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid id) => rows.SingleOrDefault(row => row is BaseEntity entity && entity.Id == id));
        repo.Setup(r => r.AddAsync(It.IsAny<T>())).Returns(Task.CompletedTask);
        repo.Setup(r => r.Update(It.IsAny<T>()));
        repo.Setup(r => r.Remove(It.IsAny<T>()));
        Unit.Setup(u => u.Repository<T>()).Returns(repo.Object);
        return repo;
    }

    protected void SavedOnce() => Unit.Verify(u => u.CompleteAsync(), Times.Once);
    protected void NotSaved() => Unit.Verify(u => u.CompleteAsync(), Times.Never);
    protected static void NotMutated<T>(Mock<IGenericRepository<T>> repo) where T : class
    {
        repo.Verify(r => r.AddAsync(It.IsAny<T>()), Times.Never);
        repo.Verify(r => r.Update(It.IsAny<T>()), Times.Never);
        repo.Verify(r => r.Remove(It.IsAny<T>()), Times.Never);
    }
}
