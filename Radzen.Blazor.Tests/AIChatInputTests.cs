using System.Collections.Generic;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class AIChatInputTests
    {
        [Fact]
        public void Send_RaisesTheTextAndAttachmentsAndLeavesTheBoxToTheOwner()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var sent = new List<AIChatInputSendEventArgs>();

            var input = ctx.RenderComponent<RadzenAIChatInput>(parameters => parameters
                .Add(p => p.SendButtonText, "Build")
                .Add(p => p.Send, args => sent.Add(args)));

            var attachment = new ChatAttachment { Name = "sketch.png", MediaType = "image/png", Data = new byte[] { 1 } };
            input.InvokeAsync(() => input.Instance.AddAttachment(attachment));
            input.Find("textarea").Input("An app for loans");
            input.Find(".rz-chat-send-btn").Click();
            input.Find("textarea").KeyDown(new KeyboardEventArgs { Key = "Enter", ShiftKey = true });
            input.Find("textarea").KeyDown(new KeyboardEventArgs { Key = "Enter" });

            Assert.Equal(2, sent.Count);
            Assert.All(sent, args =>
            {
                Assert.Equal("An app for loans", args.Text);
                Assert.Same(attachment, Assert.Single(args.Attachments));
            });
            Assert.Equal("An app for loans", input.Find("textarea").GetAttribute("value"));
            Assert.Single(input.Instance.PendingAttachments);
            Assert.Contains("Build", input.Find(".rz-chat-send-btn").TextContent);
        }

        [Fact]
        public void Responding_ShowsTheStopButtonThatRaisesStop()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var stopped = 0;

            var input = ctx.RenderComponent<RadzenAIChatInput>(parameters => parameters
                .Add(p => p.Responding, true)
                .Add(p => p.Stop, () => stopped++));

            input.Find(".rz-chat-stop-btn").Click();

            Assert.Equal(1, stopped);
            Assert.Empty(input.FindAll(".rz-chat-send-btn"));
        }
    }
}
