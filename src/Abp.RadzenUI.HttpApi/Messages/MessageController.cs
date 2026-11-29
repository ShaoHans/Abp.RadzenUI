using Asp.Versioning;
using Abp.RadzenUI.Application.Contracts.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.AspNetCore.Mvc;

namespace Abp.RadzenUI.HttpApi.Messages;

/// <summary>
/// 当前用户的站内消息。所有方法都委托给按 CurrentUser 过滤的服务方法；
/// IMessageAppService 的 Create / Update / Delete 不按用户过滤或可写任意收件人，刻意不路由。
/// </summary>
[Authorize]
[RemoteService(Name = AbpRadzenUIRemoteServiceConsts.RemoteServiceName)]
[Area(AbpRadzenUIRemoteServiceConsts.ModuleName)]
[ControllerName("Message")]
[Route("api/abp-radzen/messages")]
public class MessageController(
    IMessageAppService messageAppService,
    IMessageTypeLookupAppService messageTypeLookupAppService
) : AbpControllerBase
{
    [HttpGet]
    public virtual async Task<PagedResultDto<UserMessageListItemDto>> GetListAsync([FromQuery] GetUserMessagesInput input)
    {
        var result = await messageAppService.GetListAsync(input);
        return new PagedResultDto<UserMessageListItemDto>(result.TotalCount, [.. result.Items.Select(ToListItem)]);
    }

    /// <summary>与 PC 端一致：读取即标为已读。</summary>
    [HttpGet("{id:guid}")]
    public virtual Task<UserMessageDto> GetAsync(Guid id) => messageAppService.GetAsync(id);

    [HttpGet("unread-count")]
    public virtual Task<long> GetUnreadCountAsync() => messageAppService.GetUnreadCountAsync();

    [HttpPost("{id:guid}/read")]
    public virtual Task MarkAsReadAsync(Guid id) => messageAppService.MarkAsReadAsync(id);

    [HttpPost("read")]
    public virtual Task BatchMarkAsReadAsync([FromBody] MarkUserMessagesAsReadInput input) =>
        messageAppService.BatchMarkAsReadAsync(input);

    [HttpPost("read-all")]
    public virtual Task MarkAllAsReadAsync() => messageAppService.MarkAllAsReadAsync();

    [HttpGet("types")]
    public virtual Task<ListResultDto<MessageTypeLookupDto>> GetTypesAsync([FromQuery] GetMessageTypeLookupInput input) =>
        messageTypeLookupAppService.GetListAsync(input);

    private static UserMessageListItemDto ToListItem(UserMessageDto message) =>
        new()
        {
            Id = message.Id,
            Title = message.Title,
            MessageType = message.MessageType,
            IsRead = message.IsRead,
            ReadTime = message.ReadTime,
            CreationTime = message.CreationTime,
        };
}
