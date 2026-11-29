using Volo.Abp.Application.Dtos;

namespace Abp.RadzenUI.Application.Contracts.Messages;

/// <summary>列表用：不带 HTML 正文，移动端一页消息的正文可能有几百 KB。</summary>
public class UserMessageListItemDto : EntityDto<Guid>
{
    public string Title { get; set; } = default!;

    public string MessageType { get; set; } = default!;

    public bool IsRead { get; set; }

    public DateTime? ReadTime { get; set; }

    public DateTime CreationTime { get; set; }
}
