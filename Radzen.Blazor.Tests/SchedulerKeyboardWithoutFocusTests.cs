using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor.Rendering;
using System;
using System.Collections.Generic;
using System.Globalization;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class SchedulerKeyboardWithoutFocusTests
    {
        class Appointment
        {
            public DateTime Start { get; set; }
            public DateTime End { get; set; }
            public string Text { get; set; } = "";
        }

        static IRenderedComponent<RadzenScheduler<Appointment>> Render<TView>(TestContext ctx) where TView : IComponent
        {
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.Services.AddScoped<DialogService>();
            ctx.JSInterop.Setup<Rect>("Radzen.createResizable", _ => true)
                .SetResult(new Rect { Left = 0, Top = 0, Width = 800, Height = 600 });

            return ctx.RenderComponent<RadzenScheduler<Appointment>>(p =>
            {
                p.Add(x => x.Culture, CultureInfo.InvariantCulture);
                p.Add(x => x.Date, new DateTime(2024, 12, 9));
                p.Add(x => x.Data, new List<Appointment>());
                p.Add(x => x.StartProperty, nameof(Appointment.Start));
                p.Add(x => x.EndProperty, nameof(Appointment.End));
                p.Add(x => x.TextProperty, nameof(Appointment.Text));
                p.Add(x => x.SelectedIndex, 0);
                p.AddChildContent<TView>();
            });
        }

        static void PressArrows(IRenderedComponent<RadzenScheduler<Appointment>> cut, string selector, int index = 0)
        {
            foreach (var key in new[] { "ArrowUp", "ArrowLeft", "ArrowDown", "ArrowRight" })
            {
                cut.FindAll(selector)[index].KeyDown(new KeyboardEventArgs { Key = key, Code = key });
            }
        }

        [Fact]
        public void DayView_ArrowKeys_WithoutFocus_DoesNotThrow()
        {
            using var ctx = new TestContext();
            var cut = Render<RadzenDayView>(ctx);

            PressArrows(cut, ".rz-view-content");

            Assert.NotEmpty(cut.FindAll(".rz-slot.rz-state-focused"));
        }

        [Fact]
        public void WeekView_ArrowKeys_WithoutFocus_DoesNotThrow()
        {
            using var ctx = new TestContext();
            var cut = Render<RadzenWeekView>(ctx);

            PressArrows(cut, ".rz-week-view-content");

            Assert.NotEmpty(cut.FindAll(".rz-slots.rz-state-focused"));
        }

        [Fact]
        public void YearView_ArrowKeys_WithoutFocus_DoesNotThrow()
        {
            using var ctx = new TestContext();
            var cut = Render<RadzenYearView>(ctx);

            PressArrows(cut, ".rz-year-month");

            Assert.Single(cut.FindAll(".rz-slot-title.rz-state-focused"));
        }

        [Fact]
        public void YearView_ArrowKeys_WithoutFocus_HighlightsDayInThatMonth()
        {
            using var ctx = new TestContext();
            var cut = Render<RadzenYearView>(ctx);

            PressArrows(cut, ".rz-year-month", 5);

            Assert.Single(cut.FindAll(".rz-slot-title.rz-state-focused"));
            Assert.NotNull(cut.FindAll(".rz-year-month")[5].QuerySelector(".rz-slot-title.rz-state-focused"));
        }
    }
}
