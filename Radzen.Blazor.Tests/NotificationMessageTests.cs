using System;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class NotificationMessageTests
    {
        private static (TestContext ctx, NotificationService service, IRenderedComponent<RadzenNotification> component) CreateNotification()
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var service = new NotificationService();
            ctx.Services.AddSingleton(service);
            return (ctx, service, ctx.RenderComponent<RadzenNotification>());
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(-2)]
        [InlineData(-5000)]
        public async Task Notification_WithNegativeDuration_StaysOpen(double duration)
        {
            var (ctx, service, component) = CreateNotification();
            using var _ = ctx;

            await component.InvokeAsync(() => service.Notify(new NotificationMessage { Summary = "Persistent", Duration = duration }));
            await Task.Delay(300);

            Assert.Single(service.Messages);
            Assert.Single(component.FindAll(".rz-notification-item-wrapper"));
        }

        [Fact]
        public async Task Notification_WithInfiniteTimeSpan_StaysOpen()
        {
            var (ctx, service, component) = CreateNotification();
            using var _ = ctx;

            await component.InvokeAsync(() => service.Notify(NotificationSeverity.Info, "Persistent", "", Timeout.InfiniteTimeSpan));
            await Task.Delay(300);

            Assert.Single(service.Messages);
        }

        [Fact]
        public async Task Notification_WithNegativeDuration_DoesNotShowProgress()
        {
            var (ctx, service, component) = CreateNotification();
            using var _ = ctx;

            await component.InvokeAsync(() => service.Notify(new NotificationMessage { Summary = "Persistent", Duration = -1, ShowProgress = true }));

            Assert.Single(component.FindAll(".rz-notification-item-wrapper"));
            Assert.Empty(component.FindAll("[role=progressbar]"));
        }

        [Fact]
        public async Task Notification_WithNegativeDuration_ClosesWithCloseButton()
        {
            var (ctx, service, component) = CreateNotification();
            using var _ = ctx;

            await component.InvokeAsync(() => service.Notify(new NotificationMessage { Summary = "Persistent", Duration = -1 }));
            await component.Find(".rz-notification-close").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

            Assert.Empty(service.Messages);
            component.WaitForAssertion(() => Assert.Empty(component.FindAll(".rz-notification-item-wrapper")));
        }

        [Fact]
        public async Task Notification_WithNegativeDuration_ClosesWhenRemovedFromService()
        {
            var (ctx, service, component) = CreateNotification();
            using var _ = ctx;
            var message = new NotificationMessage { Summary = "Persistent", Duration = -1 };

            await component.InvokeAsync(() => service.Notify(message));
            await component.InvokeAsync(() => service.Messages.Remove(message));

            component.WaitForAssertion(() => Assert.Empty(component.FindAll(".rz-notification-item-wrapper")));
        }

        [Theory]
        [InlineData(3e9)]
        [InlineData(double.PositiveInfinity)]
        public async Task Notification_WithDurationAboveInt32Range_RendersAndStaysOpen(double duration)
        {
            var (ctx, service, component) = CreateNotification();
            using var _ = ctx;

            await component.InvokeAsync(() => service.Notify(new NotificationMessage { Summary = "Long", Duration = duration }));

            Assert.False(ctx.Renderer.UnhandledException.IsCompleted);
            Assert.Single(component.FindAll(".rz-notification-item-wrapper"));
        }

        [Fact]
        public async Task Notification_WithPositiveDuration_StillCloses()
        {
            var (ctx, service, component) = CreateNotification();
            using var _ = ctx;

            await component.InvokeAsync(() => service.Notify(new NotificationMessage { Summary = "Short", Duration = 100, ShowProgress = true }));

            Assert.Single(component.FindAll("[role=progressbar]"));
            component.WaitForAssertion(() => Assert.Empty(service.Messages), TimeSpan.FromSeconds(5));
        }
    }
}
