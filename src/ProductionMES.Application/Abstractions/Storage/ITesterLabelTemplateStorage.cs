namespace ProductionMES.Application.Abstractions.Storage;

/// <summary>Lưu file template tem QR trạm thông điện (.xlsx, US-29/AC8) theo <c>TesterLabelTemplate.Id</c> — cùng pattern <see cref="IPackingTemplateStorage"/>.</summary>
public interface ITesterLabelTemplateStorage
{
    Task SaveAsync(int templateId, Stream content, CancellationToken cancellationToken = default);

    /// <summary>Mở stream đọc file template — null nếu chưa có file.</summary>
    Task<Stream?> OpenReadAsync(int templateId, CancellationToken cancellationToken = default);
}
