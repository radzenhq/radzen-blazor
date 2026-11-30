using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class AIChatTypingTests
    {
        sealed class Host : ComponentBase
        {
            public string Input { get; set; }

            public int MessageRenders { get; set; }

            public int EmptyRenders { get; set; }

            public RadzenAIChat Chat { get; set; }

            public void Refresh() => StateHasChanged();

            protected override void BuildRenderTree(RenderTreeBuilder builder)
            {
                builder.OpenComponent<RadzenAIChat>(0);
                builder.AddAttribute(1, nameof(RadzenAIChat.Input), Input);
                builder.AddAttribute(2, nameof(RadzenAIChat.InputChanged), EventCallback.Factory.Create<string>(this, value => Input = value));
                builder.AddAttribute(3, nameof(RadzenAIChat.MessageTemplate), (RenderFragment<ChatMessage>)(message => content =>
                {
                    MessageRenders++;
                    content.AddContent(0, message.Content);
                }));
                builder.AddAttribute(4, nameof(RadzenAIChat.EmptyTemplate), (RenderFragment)(content =>
                {
                    EmptyRenders++;
                    content.AddContent(0, Input);
                }));
                builder.AddComponentReferenceCapture(5, chat => Chat = (RadzenAIChat)chat);
                builder.CloseComponent();
            }
        }

        static TestContext CreateContext()
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.Services.AddAIChatService();
            return ctx;
        }

        static async Task<IRenderedComponent<Host>> RenderWithMessages(TestContext ctx)
        {
            var host = ctx.RenderComponent<Host>();

            await host.InvokeAsync(() => host.Instance.Chat.LoadMessages(new[]
            {
                new ChatMessage { Content = "First", IsUser = true },
                new ChatMessage { Content = "Second" },
                new ChatMessage { Content = "Third", IsUser = true }
            }));

            host.WaitForAssertion(() => Assert.Contains("Third", host.Markup));

            return host;
        }

        [Fact]
        public async Task Typing_DoesNotRenderTheMessagesAgain()
        {
            using var ctx = CreateContext();
            var host = await RenderWithMessages(ctx);
            var before = host.Instance.MessageRenders;

            host.Find("textarea").KeyDown("H");
            host.Find("textarea").Input("H");
            host.Find("textarea").KeyDown("i");
            host.Find("textarea").Input("Hi");

            Assert.Equal(before, host.Instance.MessageRenders);
            Assert.Equal("Hi", host.Instance.Input);
        }

        [Fact]
        public async Task Typing_StillUpdatesTheSendButton()
        {
            using var ctx = CreateContext();
            var host = await RenderWithMessages(ctx);

            Assert.True(host.Find(".rz-chat-send-btn").HasAttribute("disabled"));

            host.Find("textarea").Input("Hi");

            Assert.False(host.Find(".rz-chat-send-btn").HasAttribute("disabled"));
        }

        [Fact]
        public async Task AMessageAddedAfterTyping_IsRendered()
        {
            using var ctx = CreateContext();
            var host = await RenderWithMessages(ctx);

            host.Find("textarea").Input("Hi");
            await host.InvokeAsync(() => host.Instance.Chat.AddMessage("Fourth"));

            host.WaitForAssertion(() => Assert.Contains("Fourth", host.Markup));
        }

        [Fact]
        public async Task TheParentRenderingAgainAfterTyping_RendersTheMessagesAgain()
        {
            using var ctx = CreateContext();
            var host = await RenderWithMessages(ctx);

            host.Find("textarea").Input("Hi");
            var before = host.Instance.MessageRenders;

            await host.InvokeAsync(() => host.Instance.Refresh());

            Assert.Equal(before + 3, host.Instance.MessageRenders);
        }

        [Fact]
        public async Task Refresh_RendersTheMessagesAgain()
        {
            using var ctx = CreateContext();
            var host = await RenderWithMessages(ctx);

            host.Find("textarea").Input("Hi");
            var before = host.Instance.MessageRenders;

            await host.InvokeAsync(() => host.Instance.Chat.Refresh());

            host.WaitForAssertion(() => Assert.Equal(before + 3, host.Instance.MessageRenders));
        }

        [Fact]
        public void TypingInAnEmptyChat_RendersTheEmptyTemplateAgain()
        {
            using var ctx = CreateContext();
            var host = ctx.RenderComponent<Host>();
            var before = host.Instance.EmptyRenders;

            host.Find("textarea").Input("Hi");

            Assert.True(host.Instance.EmptyRenders > before);
            Assert.Contains("Hi", host.Find(".rz-chat-messages").TextContent);
        }
    }
}
