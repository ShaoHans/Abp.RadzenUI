using System.Reflection;
using Abp.RadzenUI.Application.Contracts.Messages;
using Abp.RadzenUI.HttpApi.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Moq;
using Volo.Abp.Application.Dtos;
using Xunit;

namespace Abp.RadzenUI.HttpApi.Tests;

public class MessageControllerTests
{
    private static MethodInfo[] PublicActions() =>
        typeof(MessageController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    [Fact]
    public void Controller_Should_Require_Authentication()
    {
        Assert.NotNull(typeof(MessageController).GetCustomAttribute<AuthorizeAttribute>());
    }

    [Fact]
    public void Controller_Should_Expose_Only_Reviewed_Actions()
    {
        // 新增或删除端点必须同步改这里：Create / Update / Delete 永远不能出现
        string[] expected =
        [
            "BatchMarkAsReadAsync",
            "GetAsync",
            "GetListAsync",
            "GetTypesAsync",
            "GetUnreadCountAsync",
            "MarkAllAsReadAsync",
            "MarkAsReadAsync",
        ];

        Assert.Equal(expected, PublicActions().Select(m => m.Name).Order());
    }

    [Fact]
    public void Every_Public_Method_Should_Declare_Its_Http_Verb()
    {
        // MVC 会把没有 Http* 特性的公共方法当成匹配任意谓词的 action
        Assert.All(PublicActions(), m => Assert.NotEmpty(m.GetCustomAttributes<HttpMethodAttribute>()));
    }

    [Fact]
    public void Routes_Should_Match_The_Mini_Program_Contract()
    {
        // 小程序按这些谓词 + 路由调用，写错一个字符其余测试都发现不了
        Assert.Equal("api/abp-radzen/messages", typeof(MessageController).GetCustomAttribute<RouteAttribute>()!.Template);

        (string Action, string Verb, string Template)[] expected =
        [
            ("GetListAsync", "GET", ""),
            ("GetAsync", "GET", "{id:guid}"),
            ("GetUnreadCountAsync", "GET", "unread-count"),
            ("MarkAsReadAsync", "POST", "{id:guid}/read"),
            ("BatchMarkAsReadAsync", "POST", "read"),
            ("MarkAllAsReadAsync", "POST", "read-all"),
            ("GetTypesAsync", "GET", "types"),
        ];

        Assert.Equal(expected.Length, PublicActions().Length);
        foreach (var (action, verb, template) in expected)
        {
            var attribute = Assert.Single(PublicActions().Single(m => m.Name == action).GetCustomAttributes<HttpMethodAttribute>());
            Assert.Equal([verb], attribute.HttpMethods);
            Assert.Equal(template, attribute.Template ?? "");
        }
    }

    [Fact]
    public async Task GetListAsync_Should_Map_Without_Content()
    {
        var id = Guid.NewGuid();
        var created = new DateTime(2026, 11, 29, 1, 2, 3, DateTimeKind.Utc);
        var read = created.AddHours(1);
        var service = new Mock<IMessageAppService>();
        service
            .Setup(s => s.GetListAsync(It.IsAny<GetUserMessagesInput>()))
            .ReturnsAsync(
                new PagedResultDto<UserMessageDto>(
                    5,
                    [
                        new UserMessageDto
                        {
                            Id = id,
                            Title = "t",
                            Content = "<b>secret</b>",
                            MessageType = "类型",
                            IsRead = true,
                            ReadTime = read,
                            CreationTime = created,
                        },
                    ]
                )
            );
        var controller = new MessageController(service.Object, Mock.Of<IMessageTypeLookupAppService>());

        var result = await controller.GetListAsync(new GetUserMessagesInput());

        Assert.Equal(5, result.TotalCount);
        var item = Assert.Single(result.Items);
        Assert.Equal(id, item.Id);
        Assert.Equal("t", item.Title);
        Assert.Equal("类型", item.MessageType);
        Assert.True(item.IsRead);
        Assert.Equal(read, item.ReadTime);
        Assert.Equal(created, item.CreationTime);
        Assert.Null(typeof(UserMessageListItemDto).GetProperty("Content"));
    }

    [Fact]
    public async Task Actions_Should_Delegate_To_Services()
    {
        var id = Guid.NewGuid();
        var service = new Mock<IMessageAppService>();
        service.Setup(s => s.GetUnreadCountAsync()).ReturnsAsync(7);
        var lookup = new Mock<IMessageTypeLookupAppService>();
        lookup
            .Setup(s => s.GetListAsync(It.IsAny<GetMessageTypeLookupInput>()))
            .ReturnsAsync(new ListResultDto<MessageTypeLookupDto>([new MessageTypeLookupDto { Value = "a", Text = "a" }]));
        var controller = new MessageController(service.Object, lookup.Object);
        var batch = new MarkUserMessagesAsReadInput { Ids = [id] };

        await controller.GetAsync(id);
        Assert.Equal(7, await controller.GetUnreadCountAsync());
        await controller.MarkAsReadAsync(id);
        await controller.BatchMarkAsReadAsync(batch);
        await controller.MarkAllAsReadAsync();
        var types = await controller.GetTypesAsync(new GetMessageTypeLookupInput());

        service.Verify(s => s.GetAsync(id), Times.Once);
        service.Verify(s => s.MarkAsReadAsync(id), Times.Once);
        service.Verify(s => s.BatchMarkAsReadAsync(batch), Times.Once);
        service.Verify(s => s.MarkAllAsReadAsync(), Times.Once);
        Assert.Equal("a", Assert.Single(types.Items).Value);
    }
}
