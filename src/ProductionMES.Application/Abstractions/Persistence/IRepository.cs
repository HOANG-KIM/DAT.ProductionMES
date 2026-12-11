using System.Linq.Expressions;

namespace ProductionMES.Application.Abstractions.Persistence;

/// <summary>
/// Interface repository generic làm mẫu cho pattern Repository + Unit of Work.
/// Đặt tại tầng Application (không phải Infrastructure) để Service có thể phụ thuộc vào abstraction này
/// mà không cần reference ngược sang Infrastructure — implementation cụ thể (EF Core) nằm ở Infrastructure.
/// </summary>
/// <typeparam name="TEntity">Kiểu entity quản lý bởi repository.</typeparam>
public interface IRepository<TEntity> where TEntity : class
{
    Task<TEntity?> GetByIdAsync(object id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lấy toàn bộ bản ghi, cho phép tùy biến query (vd. <c>Include</c> navigation property) qua
    /// <paramref name="queryModifier"/> — bổ sung cho <see cref="GetAllAsync(CancellationToken)"/> khi Service
    /// cần nạp kèm dữ liệu liên quan (vd. <c>RolePermission.Permission</c>) mà không phải lazy-load thêm request.
    /// </summary>
    Task<IReadOnlyList<TEntity>> GetAllAsync(Func<IQueryable<TEntity>, IQueryable<TEntity>> queryModifier, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TEntity>> FindAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lọc + sắp xếp + phân trang NGAY TẠI DB (<c>WHERE</c> + <c>ORDER BY</c> + <c>LIMIT/OFFSET</c>), kèm tổng số bản ghi khớp bộ lọc —
    /// dùng cho bảng lớn (vd log thông điện US-34) để không kéo toàn bộ về bộ nhớ. <paramref name="page"/> bắt đầu từ 1.
    /// </summary>
    Task<(IReadOnlyList<TEntity> Items, int TotalCount)> FindPagedAsync(
        Expression<Func<TEntity, bool>> predicate,
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>> orderBy,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);

    void Update(TEntity entity);

    void Remove(TEntity entity);
}
