using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class ThemeIconFontTests
    {
        [Fact]
        public void Theme_Icon_Font_Face_Uses_Font_Display_Block()
        {
            var cssDir = FindCssDir();
            if (cssDir == null)
            {
                return;
            }

            var themes = new[] { "material", "material-dark", "standard", "standard-dark", "default", "dark", "software", "software-dark", "humanistic", "humanistic-dark" };
            var files = themes.SelectMany(theme => new[] { $"{theme}.css", $"{theme}-base.css" });

            foreach (var name in files)
            {
                var file = Path.Combine(cssDir, name);
                Assert.True(File.Exists(file), $"Theme stylesheet {name} was not generated");
                var css = File.ReadAllText(file);
                var fontFaces = Regex.Matches(css, @"@font-face\s*\{[^{}]*font-family\s*:\s*[""']Material Symbols[""'][^{}]*\}");

                Assert.True(fontFaces.Count > 0, $"{Path.GetFileName(file)} does not declare the Material Symbols font face");

                foreach (Match fontFace in fontFaces)
                {
                    Assert.True(Regex.IsMatch(fontFace.Value, @"font-display\s*:\s*block\b"), $"{Path.GetFileName(file)} Material Symbols font face does not use font-display: block");
                }
            }
        }

        [Fact]
        public void Marquee_Stylesheet_Contains_Animation_Without_Font_Face()
        {
            var cssDir = FindCssDir();
            if (cssDir == null)
            {
                return;
            }

            var file = Path.Combine(cssDir, "marquee.css");
            Assert.True(File.Exists(file), "Standalone marquee stylesheet was not generated");
            var css = File.ReadAllText(file);
            Assert.Contains("rz-marquee-scroll", css);
            Assert.DoesNotContain("@font-face", css);
        }

        private static string FindCssDir()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, "Radzen.Blazor", "wwwroot", "css", "material-base.css");
                if (File.Exists(candidate)) return Path.GetDirectoryName(candidate);
                dir = dir.Parent;
            }
            return null;
        }
    }
}
