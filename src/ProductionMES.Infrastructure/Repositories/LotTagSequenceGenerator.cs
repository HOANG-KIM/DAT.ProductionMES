using Microsoft.EntityFrameworkCore;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Infrastructure.Persistence;

namespace ProductionMES.Infrastructure.Repositories;

/// <inheritdoc cref="ILotTagSequenceGenerator"/>
/// <remarks>
/// Dùng đúng <see cref="ApplicationDbContext"/> (cùng connection/transaction với UnitOfWork trong scope request):
/// <c>INSERT ... ON DUPLICATE KEY UPDATE</c> khoá dòng của Lot tới hết transaction nên 2 trạm cùng Lot được tuần tự
/// hoá, rồi đọc lại giá trị vừa tăng trong chính transaction đó. Cần unique index trên <c>LotTagCounter.LotKey</c>.
/// </remarks>
public class LotTagSequenceGenerator : ILotTagSequenceGenerator
{
    private readonly ApplicationDbContext _dbContext;

    public LotTagSequenceGenerator(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<int> NextAsync(string lot, CancellationToken cancellationToken = default)
    {
        var key = lot.Trim().ToUpperInvariant();

        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO LotTagCounter (LotKey, LastSequence) VALUES ({key}, 1) ON DUPLICATE KEY UPDATE LastSequence = LastSequence + 1",
            cancellationToken);

        var values = await _dbContext.Database
            .SqlQuery<int>($"SELECT LastSequence AS Value FROM LotTagCounter WHERE LotKey = {key}")
            .ToListAsync(cancellationToken);

        return values.Single();
    }
}
