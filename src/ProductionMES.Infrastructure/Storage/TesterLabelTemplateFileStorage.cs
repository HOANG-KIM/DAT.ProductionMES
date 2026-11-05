using Microsoft.Extensions.Options;
using ProductionMES.Application.Abstractions.Storage;
using ProductionMES.Application.Options;

namespace ProductionMES.Infrastructure.Storage;

/// <inheritdoc cref="ITesterLabelTemplateStorage"/>
/// <remarks>File <c>{BasePath}/tester-labels/{templateId}.xlsx</c> — dùng chung thư mục gốc cấu hình của template đóng thùng.</remarks>
public class TesterLabelTemplateFileStorage : ITesterLabelTemplateStorage
{
    private readonly string _basePath;

    public TesterLabelTemplateFileStorage(IOptions<PackingTemplateStorageOptions> options)
    {
        _basePath = Path.Combine(options.Value.BasePath, "tester-labels");
    }

    public async Task SaveAsync(int templateId, Stream content, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_basePath);
        await using var fileStream = new FileStream(GetFilePath(templateId), FileMode.Create, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(fileStream, cancellationToken);
    }

    public Task<Stream?> OpenReadAsync(int templateId, CancellationToken cancellationToken = default)
    {
        var filePath = GetFilePath(templateId);
        if (!File.Exists(filePath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult<Stream?>(stream);
    }

    private string GetFilePath(int templateId) => Path.Combine(_basePath, $"{templateId}.xlsx");
}
