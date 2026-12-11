using System.Linq.Expressions;
using Moq;
using ProductionMES.Application.Abstractions.Persistence;

namespace ProductionMES.Application.Tests.Support;

/// <summary>
/// Repository giả dựa trên <see cref="List{T}"/> in-memory: <c>FindAsync</c>/<c>FindPagedAsync</c> chạy predicate thật (compile) nên
/// test kiểm chứng đúng bộ lọc; <c>AddAsync</c> tự gán <c>Id</c> int khi bằng 0. Dùng cho entity chỉ cần CRUD đơn giản.
/// </summary>
internal static class ListRepositoryMock
{
    public static Mock<IRepository<T>> Create<T>(List<T> store) where T : class
    {
        var mock = new Mock<IRepository<T>>();

        mock.Setup(r => r.FindAsync(It.IsAny<Expression<Func<T, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<T, bool>> predicate, CancellationToken _) => (IReadOnlyList<T>)store.Where(predicate.Compile()).ToList());

        mock.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => (IReadOnlyList<T>)store.ToList());

        mock.Setup(r => r.GetByIdAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((object id, CancellationToken _) =>
            {
                var idProperty = typeof(T).GetProperty("Id");
                return store.FirstOrDefault(e => Equals(idProperty?.GetValue(e), id));
            });

        mock.Setup(r => r.AddAsync(It.IsAny<T>(), It.IsAny<CancellationToken>()))
            .Callback((T entity, CancellationToken _) =>
            {
                var idProperty = typeof(T).GetProperty("Id");
                if (idProperty is { PropertyType.Name: "Int32" } && (int)idProperty.GetValue(entity)! == 0)
                {
                    idProperty.SetValue(entity, store.Count + 1);
                }

                store.Add(entity);
            })
            .Returns(Task.CompletedTask);

        mock.Setup(r => r.FindPagedAsync(
                It.IsAny<Expression<Func<T, bool>>>(), It.IsAny<Func<IQueryable<T>, IOrderedQueryable<T>>>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<T, bool>> predicate, Func<IQueryable<T>, IOrderedQueryable<T>> orderBy, int page, int pageSize, CancellationToken _) =>
            {
                var filtered = store.AsQueryable().Where(predicate).ToList();
                var items = orderBy(filtered.AsQueryable()).Skip((page - 1) * pageSize).Take(pageSize).ToList();
                return ((IReadOnlyList<T>)items, filtered.Count);
            });

        mock.Setup(r => r.Remove(It.IsAny<T>())).Callback((T entity) => store.Remove(entity));
        return mock;
    }
}
