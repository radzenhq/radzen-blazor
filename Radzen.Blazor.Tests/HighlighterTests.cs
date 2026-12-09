using System.Linq;
using Bunit;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class HighlighterTests
    {
        static TestContext CreateContext()
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            return ctx;
        }

        static string[] Matches(IRenderedComponent<RadzenHighlighter> component)
        {
            return component.FindAll("mark").Select(m => m.TextContent).ToArray();
        }

        [Fact]
        public void Highlighter_Renders_TextWithoutHighlight()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p.Add(x => x.Text, "Radzen Blazor"));

            Assert.Equal("Radzen Blazor", component.Find("span.rz-highlighter").TextContent);
            Assert.Empty(component.FindAll("mark"));
            Assert.Equal(0, component.Instance.MatchCount);
        }

        [Fact]
        public void Highlighter_Highlights_AllOccurrences_IgnoringCase()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p.Add(x => x.Text, "Banana band").Add(x => x.Highlight, "AN"));

            Assert.Equal(new[] { "an", "an", "an" }, Matches(component));
            Assert.Equal("Banana band", component.Find("span.rz-highlighter").TextContent);
            Assert.Equal(3, component.Instance.MatchCount);
            Assert.Contains("rz-highlighter-match", component.Find("mark").ClassList);
        }

        [Fact]
        public void Highlighter_CaseSensitive_MatchesExactCase()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "Blazor blazor")
                .Add(x => x.Highlight, "blazor")
                .Add(x => x.CaseSensitive, true));

            Assert.Equal(new[] { "blazor" }, Matches(component));
        }

        [Fact]
        public void Highlighter_Highlights_MultipleTerms_AndMergesOverlaps()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "abcdef xyz")
                .Add(x => x.Highlight, "abc")
                .Add(x => x.Highlights, new[] { "cde", "xyz", null, "" }));

            Assert.Equal(new[] { "abcde", "xyz" }, Matches(component));
        }

        [Fact]
        public void Highlighter_Delimiters_SplitHighlightIntoTerms()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "Nancy Davolio, Sales")
                .Add(x => x.Highlight, "dav  nan;sal")
                .Add(x => x.Delimiters, " ;"));

            Assert.Equal(new[] { "Nan", "Dav", "Sal" }, Matches(component));
        }

        [Fact]
        public void Highlighter_IgnoreDiacritics_MatchesAccentedText()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "Crème brûlée and creme")
                .Add(x => x.Highlight, "creme")
                .Add(x => x.IgnoreDiacritics, true));

            Assert.Equal(new[] { "Crème", "creme" }, Matches(component));
        }

        [Fact]
        public void Highlighter_IgnoreDiacritics_MatchesAccentedTerm_AndCombiningMarks()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "Café society")
                .Add(x => x.Highlight, "CAFÉ")
                .Add(x => x.IgnoreDiacritics, true));

            Assert.Equal(new[] { "Café" }, Matches(component));
        }

        [Fact]
        public void Highlighter_WithoutIgnoreDiacritics_DoesNotMatchAccentedText()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p.Add(x => x.Text, "Crème").Add(x => x.Highlight, "creme"));

            Assert.Empty(Matches(component));
        }

        [Fact]
        public void Highlighter_WholeWord_SkipsPartialMatches()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "cat concat cat, category")
                .Add(x => x.Highlight, "cat")
                .Add(x => x.WholeWord, true));

            Assert.Equal(2, component.Instance.MatchCount);
            Assert.StartsWith("<mark", component.Find("span.rz-highlighter").InnerHtml);
            Assert.Contains(" concat <mark", component.Find("span.rz-highlighter").InnerHtml);
            Assert.EndsWith(", category", component.Find("span.rz-highlighter").InnerHtml);
        }

        [Fact]
        public void Highlighter_UntilNextBoundary_ExtendsToEndOfWord()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "Chocolate chips")
                .Add(x => x.Highlight, "ch")
                .Add(x => x.UntilNextBoundary, true));

            Assert.Equal(new[] { "Chocolate", "chips" }, Matches(component));
        }

        [Theory]
        [InlineData(StringFilterOperator.Contains, 2)]
        [InlineData(StringFilterOperator.StartsWith, 1)]
        [InlineData(StringFilterOperator.EndsWith, 1)]
        public void Highlighter_FilterOperator_LimitsWhereTermsMatch(StringFilterOperator filterOperator, int expected)
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "ana banana")
                .Add(x => x.Highlight, "ana")
                .Add(x => x.FilterOperator, filterOperator));

            Assert.Equal(expected, component.Instance.MatchCount);

            var html = component.Find("span.rz-highlighter").InnerHtml;

            if (filterOperator == StringFilterOperator.StartsWith)
            {
                Assert.StartsWith("<mark", html);
                Assert.EndsWith(" banana", html);
            }

            if (filterOperator == StringFilterOperator.EndsWith)
            {
                Assert.StartsWith("ana ban", html);
                Assert.EndsWith("</mark>", html);
            }
        }

        [Fact]
        public void Highlighter_MaxMatches_LimitsHighlights()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "a a a a")
                .Add(x => x.Highlight, "a")
                .Add(x => x.MaxMatches, 2));

            Assert.Equal(2, component.FindAll("mark").Count);
            Assert.Equal("a a a a", component.Find("span.rz-highlighter").TextContent);
        }

        [Fact]
        public void Highlighter_Encodes_TextAndTerms()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "<b>bold</b> (a+b)*")
                .Add(x => x.Highlight, "(a+b)*"));

            Assert.Empty(component.FindAll("b"));
            Assert.Equal(new[] { "(a+b)*" }, Matches(component));
            Assert.Equal("<b>bold</b> (a+b)*", component.Find("span.rz-highlighter").TextContent);
        }

        [Fact]
        public void Highlighter_MatchTemplate_ReplacesMark()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "Hello world")
                .Add(x => x.Highlight, "world")
                .Add(x => x.MatchTemplate, match => $"<strong class=\"found\">{match}</strong>"));

            Assert.Empty(component.FindAll("mark"));
            Assert.Equal("world", component.Find("strong.found").TextContent);
        }

        [Fact]
        public void Highlighter_Renders_MatchClassAndStyle()
        {
            using var ctx = CreateContext();

            var mark = ctx.RenderComponent<RadzenHighlighter>(p => p
                .Add(x => x.Text, "Hello")
                .Add(x => x.Highlight, "ell")
                .Add(x => x.MatchClass, "custom")
                .Add(x => x.MatchStyle, "color: red")).Find("mark");

            Assert.Contains("rz-highlighter-match", mark.ClassList);
            Assert.Contains("custom", mark.ClassList);
            Assert.Equal("color: red", mark.GetAttribute("style"));
        }

        [Fact]
        public void Highlighter_Updates_WhenHighlightChanges()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p.Add(x => x.Text, "Hello world").Add(x => x.Highlight, "hello"));

            component.SetParametersAndRender(p => p.Add(x => x.Highlight, "world"));

            Assert.Equal(new[] { "world" }, Matches(component));

            component.SetParametersAndRender(p => p.Add(x => x.Highlight, null));

            Assert.Empty(Matches(component));
        }

        [Fact]
        public void Highlighter_Renders_EmptySpan_ForNullText()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p.Add(x => x.Highlight, "a"));

            Assert.Equal("", component.Find("span.rz-highlighter").TextContent);
        }

        [Fact]
        public void Highlighter_Renders_EmptySpan_WhenTextBecomesNull()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p.Add(x => x.Text, "Hello world").Add(x => x.Highlight, "world"));

            component.SetParametersAndRender(p => p.Add(x => x.Text, null));

            Assert.Equal("", component.Find("span.rz-highlighter").TextContent);
            Assert.Equal(0, component.Instance.MatchCount);
        }

        [Fact]
        public void Highlighter_Handles_RepeatedCharacterTerms()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenHighlighter>(p => p.Add(x => x.Text, "aaaa").Add(x => x.Highlight, "aa"));

            Assert.Equal(new[] { "aaaa" }, Matches(component));
        }
    }
}
