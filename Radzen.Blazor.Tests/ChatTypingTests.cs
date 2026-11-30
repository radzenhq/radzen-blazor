using System.Collections.Generic;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class ChatTypingTests
    {
        sealed class Host : ComponentBase
        {
            public List<ChatMessage> Messages { get; set; } = new()
            {
                new ChatMessage { Content = "First", UserId = "me" },
                new ChatMessage { Content = "Second", UserId = "other" },
                new ChatMessage { Content = "Third", UserId = "me" }
            };

            public List<ChatUser> Users { get; } = new()
            {
                new ChatUser { Id = "me", Name = "Me" },
                new ChatUser { Id = "other", Name = "Other" }
            };

            public List<MentionUserContext> MentionUsers { get; set; } = new();

            [Parameter]
            public bool Mentions { get; set; }

            [Parameter]
            public bool ObserveTyping { get; set; }

            public int MessageRenders { get; set; }

            public List<bool> Typing { get; } = new();

            public RadzenChat Chat { get; set; }

            public void Refresh() => StateHasChanged();

            protected override void BuildRenderTree(RenderTreeBuilder builder)
            {
                builder.OpenComponent<RadzenChat>(0);
                builder.AddAttribute(1, nameof(RadzenChat.CurrentUserId), "me");
                builder.AddAttribute(2, nameof(RadzenChat.Users), Users);
                builder.AddAttribute(3, nameof(RadzenChat.Messages), Messages);
                builder.AddAttribute(4, nameof(RadzenChat.MessagesChanged), EventCallback.Factory.Create<IEnumerable<ChatMessage>>(this, messages => Messages = new List<ChatMessage>(messages)));
                builder.AddAttribute(5, nameof(RadzenChat.MessageTemplate), (RenderFragment<ChatMessage>)(message => content =>
                {
                    MessageRenders++;
                    content.AddContent(0, message.Content);
                }));
                builder.AddAttribute(6, nameof(RadzenChat.ShowTypingIndicator), true);

                if (Mentions)
                {
                    builder.AddAttribute(7, nameof(RadzenChat.MentionCharacter), (char?)'@');
                    builder.AddAttribute(8, nameof(RadzenChat.MentionUsers), MentionUsers);
                    builder.AddAttribute(9, nameof(RadzenChat.MentionSearch), EventCallback.Factory.Create<MentionSearchArgs>(this, args =>
                    {
                        MentionUsers = new List<MentionUserContext> { new MentionUserContext { UserId = "other", UserName = "Other" } };
                    }));
                }

                if (ObserveTyping)
                {
                    builder.AddAttribute(10, nameof(RadzenChat.TypingChanged), EventCallback.Factory.Create<ChatTypingEventArgs>(this, args => Typing.Add(args.IsTyping)));
                }

                builder.AddComponentReferenceCapture(11, chat => Chat = (RadzenChat)chat);
                builder.CloseComponent();
            }
        }

        static TestContext CreateContext()
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            return ctx;
        }

        [Fact]
        public void Typing_DoesNotRenderTheMessagesAgain()
        {
            using var ctx = CreateContext();
            var host = ctx.RenderComponent<Host>();
            var before = host.Instance.MessageRenders;

            host.Find("textarea").KeyDown("H");
            host.Find("textarea").Input("H");
            host.Find("textarea").KeyDown("i");
            host.Find("textarea").Input("Hi");

            Assert.Equal(before, host.Instance.MessageRenders);
        }

        [Fact]
        public void Typing_StillUpdatesTheSendButton()
        {
            using var ctx = CreateContext();
            var host = ctx.RenderComponent<Host>();

            Assert.True(host.Find(".rz-chat-send-btn").HasAttribute("disabled"));

            host.Find("textarea").Input("Hi");

            Assert.False(host.Find(".rz-chat-send-btn").HasAttribute("disabled"));
        }

        [Fact]
        public void Scrolling_DoesNotRenderTheMessagesAgain()
        {
            using var ctx = CreateContext();
            var host = ctx.RenderComponent<Host>();
            var before = host.Instance.MessageRenders;

            host.Find(".rz-chat-messages").Scroll();
            host.Find(".rz-chat-messages").Scroll();

            Assert.Equal(before, host.Instance.MessageRenders);
        }

        [Fact]
        public void TheMentionPopup_OpensWithTheKeyPressThatStartsTheMention()
        {
            using var ctx = CreateContext();
            var host = ctx.RenderComponent<Host>(parameters => parameters.Add(h => h.Mentions, true));

            host.Find("textarea").Input("@");

            Assert.Single(host.FindAll(".rz-chat-mention-item"));
        }

        [Fact]
        public void TypingChanged_IsRaisedOnceWhileTheUserKeepsTyping()
        {
            using var ctx = CreateContext();
            var host = ctx.RenderComponent<Host>(parameters => parameters.Add(h => h.ObserveTyping, true));

            host.Find("textarea").Input("H");
            host.Find("textarea").Input("Hi");

            Assert.Equal(new[] { true }, host.Instance.Typing);
        }

        [Fact]
        public async Task AMessageTheParentAddsAfterTyping_IsRendered()
        {
            using var ctx = CreateContext();
            var host = ctx.RenderComponent<Host>();

            host.Find("textarea").Input("Hi");

            await host.InvokeAsync(() =>
            {
                host.Instance.Messages.Add(new ChatMessage { Content = "Fourth", UserId = "other" });
                host.Instance.Refresh();
            });

            Assert.Contains("Fourth", host.Find(".rz-chat-messages").TextContent);
        }

        [Fact]
        public async Task AMessageAddedFromCodeAfterTyping_IsRendered()
        {
            using var ctx = CreateContext();
            var host = ctx.RenderComponent<Host>();

            host.Find("textarea").Input("Hi");
            await host.InvokeAsync(() => host.Instance.Chat.AddMessage("Fourth", "other"));

            host.WaitForAssertion(() => Assert.Contains("Fourth", host.Find(".rz-chat-messages").TextContent));
        }

        [Fact]
        public async Task ATypingUserSetAfterTyping_IsShown()
        {
            using var ctx = CreateContext();
            var host = ctx.RenderComponent<Host>();

            host.Find("textarea").Input("Hi");
            await host.InvokeAsync(() => host.Instance.Chat.SetUserTyping("other", true));

            host.WaitForAssertion(() => Assert.Contains("Other", host.Find(".rz-chat-typing").TextContent));
        }

        [Fact]
        public void SendingWithEnter_RendersTheNewMessage()
        {
            using var ctx = CreateContext();
            var host = ctx.RenderComponent<Host>();

            host.Find("textarea").Input("Fourth");
            host.Find("textarea").KeyDown("Enter");

            host.WaitForAssertion(() => Assert.Contains("Fourth", host.Find(".rz-chat-messages").TextContent));
        }
    }
}
