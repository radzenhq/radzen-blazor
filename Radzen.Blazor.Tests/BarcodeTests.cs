using Bunit;
using Microsoft.JSInterop;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class BarcodeTests
    {
        [Fact]
        public void Barcode_Code128_ABC_Renders_CorrectViewBox()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "ABC");
            });

            // Code128 "ABC" produces a viewBox of 88x68 (bars + text area)
            Assert.Contains(@"viewBox=""0 0 88 68""", component.Markup);
        }

        [Fact]
        public void Barcode_Code128_ABC_Renders_BackgroundRect()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "ABC");
            });

            // Full background rect covering entire viewBox
            Assert.Contains(@"<rect x=""0"" y=""0"" width=""88"" height=""68"" fill=""#FFF"">", component.Markup);
        }

        [Fact]
        public void Barcode_Code128_ABC_Renders_CorrectBarCount()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "ABC");
            });

            // Code128 "ABC" = start code B + A + B + C + checksum + stop = specific bar pattern
            // Count bar rects (height="50" are the bars, background rect has height="68")
            var barCount = System.Text.RegularExpressions.Regex.Matches(component.Markup, @"height=""50""").Count;
            Assert.Equal(19, barCount); // 19 bar rects for Code128 "ABC" (start + 3 chars + checksum + stop)
        }

        [Fact]
        public void Barcode_Code128_ABC_ShowsChecksum_InText()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "ABC");
            });

            // Default ShowValue=true, ShowChecksum=true. Code128 checksum for "ABC" is 1
            Assert.Contains(">ABC 1</", component.Markup);
        }

        [Fact]
        public void Barcode_Code39_AB_Renders_CorrectViewBox()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "AB");
                p.Add(x => x.Type, RadzenBarcodeType.Code39);
            });

            Assert.Contains(@"viewBox=""0 0 71 68""", component.Markup);
        }

        [Fact]
        public void Barcode_Code39_AB_ShowsValue_InText()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "AB");
                p.Add(x => x.Type, RadzenBarcodeType.Code39);
            });

            // Code39 has no checksum, so only value text
            Assert.Contains(">AB</", component.Markup);
        }

        [Fact]
        public void Barcode_CustomColors_AppliedToAllBarsAndBackground()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "AB");
                p.Add(x => x.Foreground, "#FF0000");
                p.Add(x => x.Background, "#EEEEFF");
            });

            // Background rect uses custom background color
            Assert.Contains(@"fill=""#EEEEFF""", component.Markup);
            // All bar rects use custom foreground color
            Assert.Contains(@"fill=""#FF0000""", component.Markup);
            // Text also uses foreground color
            Assert.Contains(@"fill=""#FF0000"">AB", component.Markup);
            // No default black bars should remain
            Assert.DoesNotContain(@"fill=""#000""", component.Markup);
        }

        [Fact]
        public void Barcode_ShowValue_False_NoTextElement()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "AB");
                p.Add(x => x.ShowValue, false);
            });

            // No text element when ShowValue is false
            Assert.DoesNotContain("<svg:text", component.Markup);
            // viewBox height should be just bar height (50), no text area
            Assert.Contains(@"viewBox=""0 0 77 50""", component.Markup);
        }

        [Fact]
        public void Barcode_CustomDimensions_Applied()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "AB");
                p.Add(x => x.Width, "300px");
                p.Add(x => x.Height, "100px");
            });

            Assert.Contains(@"width=""300px""", component.Markup);
            Assert.Contains(@"height=""100px""", component.Markup);
        }

        [Fact]
        public void Code128_EndsWithStopPattern()
        {
            var widths = RadzenBarcodeEncoder.EncodeCode128B("ABC");

            // Start code B, 3 characters and checksum (11 modules each) and the stop pattern (13 modules)
            Assert.Equal("2331112", string.Concat(widths.TakeLast(7)));
            Assert.Equal(5 * 11 + 13, widths.Sum());
        }

        // Bar and space widths of every Codabar character (n = narrow, w = wide), starting with a bar.
        [Theory]
        [InlineData('0', "nnnnnww")]
        [InlineData('1', "nnnnwwn")]
        [InlineData('2', "nnnwnnw")]
        [InlineData('3', "wwnnnnn")]
        [InlineData('4', "nnwnnwn")]
        [InlineData('5', "wnnnnwn")]
        [InlineData('6', "nwnnnnw")]
        [InlineData('7', "nwnnwnn")]
        [InlineData('8', "nwwnnnn")]
        [InlineData('9', "wnnwnnn")]
        [InlineData('-', "nnnwwnn")]
        [InlineData('$', "nnwwnnn")]
        [InlineData(':', "wnnnwnw")]
        [InlineData('/', "wnwnnnw")]
        [InlineData('.', "wnwnwnn")]
        [InlineData('+', "nnwnwnw")]
        public void Codabar_EncodesCharacter(char value, string expected)
        {
            var widths = RadzenBarcodeEncoder.EncodeCodabar($"A{value}B");

            Assert.Equal($"nnwwnwnn{expected}nnwnwnnw", string.Concat(widths.Select(w => w == 1 ? 'n' : 'w')));
        }

        [Theory]
        [InlineData('A', "nnwwnwn")]
        [InlineData('B', "nwnwnnw")]
        [InlineData('C', "nnnwnww")]
        [InlineData('D', "nnnwwwn")]
        public void Codabar_EncodesStartAndStop(char value, string expected)
        {
            var widths = RadzenBarcodeEncoder.EncodeCodabar($"{value}{value}");

            Assert.Equal($"{expected}n{expected}", string.Concat(widths.Select(w => w == 1 ? 'n' : 'w')));
        }

        [Fact]
        public void Rm4scc_StartsWithAscender_And_EndsWithFullBar()
        {
            var (bars, _) = RadzenBarcodeEncoder.EncodeRm4scc("SN34RD1A", 30, 0, out var checksum);

            Assert.Equal("K", checksum);
            Assert.Equal(0, bars[0].Y);
            Assert.Equal(20, bars[0].Height);
            Assert.Equal(0, bars[^1].Y);
            Assert.Equal(30, bars[^1].Height);
        }

        [Fact]
        public void Barcode_HasChecksum_StaticMethod()
        {
            Assert.True(RadzenBarcode.HasChecksum(RadzenBarcodeType.Code128));
            Assert.True(RadzenBarcode.HasChecksum(RadzenBarcodeType.Ean13));
            Assert.True(RadzenBarcode.HasChecksum(RadzenBarcodeType.Msi));
            Assert.False(RadzenBarcode.HasChecksum(RadzenBarcodeType.Code39));
            Assert.False(RadzenBarcode.HasChecksum(RadzenBarcodeType.Itf));
            Assert.False(RadzenBarcode.HasChecksum(RadzenBarcodeType.Codabar));
        }

        [Fact]
        public void Barcode_BarHeight_AffectsRendering()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "AB");
                p.Add(x => x.BarHeight, 80);
                p.Add(x => x.ShowValue, false);
            });

            // Bars should be 80px high
            Assert.Contains(@"height=""80""", component.Markup);
            Assert.DoesNotContain(@"height=""50""", component.Markup);
        }

        [Fact]
        public async Task Barcode_ToPng_ReturnsPngData()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Setup<string>("Radzen.outerHTML", _ => true).SetResult("<svg></svg>");

            var data = new byte[] { 137, 80, 78, 71 };
            ctx.JSInterop.Setup<IJSStreamReference>("Radzen.svgToPng", _ => true).SetResult(new TestJSStreamReference(data));

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "AB");
            });

            var result = await component.Instance.ToPng(256, 100);

            Assert.Equal(data, result);
        }

        [Fact]
        public async Task Barcode_ToPng_PassesSizeToInterop()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Setup<string>("Radzen.outerHTML", _ => true).SetResult("<svg></svg>");

            var component = ctx.RenderComponent<RadzenBarcode>(p =>
            {
                p.Add(x => x.Value, "AB");
            });

            await component.Instance.ToPng("code.png", 512, 200);

            var invocation = ctx.JSInterop.VerifyInvoke("Radzen.downloadSvgAsPng");
            Assert.Equal("<svg></svg>", invocation.Arguments[0]);
            Assert.Equal("code.png", invocation.Arguments[1]);
            Assert.Equal(512, invocation.Arguments[2]);
            Assert.Equal(200, invocation.Arguments[3]);
        }
    }
}
