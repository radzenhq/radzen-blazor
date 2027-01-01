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

            var files = Directory.GetFiles(cssDir, "*.css").Where(file => !file.EndsWith("-wcag.css", StringComparison.OrdinalIgnoreCase)).ToArray();

            Assert.NotEmpty(files);

            foreach (var file in files)
            {
                var css = File.ReadAllText(file);
                var fontFaces = Regex.Matches(css, @"@font-face\s*\{[^{}]*font-family\s*:\s*[""']Material Symbols[""'][^{}]*\}");

                Assert.True(fontFaces.Count > 0, $"{Path.GetFileName(file)} does not declare the Material Symbols font face");

                foreach (Match fontFace in fontFaces)
                {
                    Assert.True(Regex.IsMatch(fontFace.Value, @"font-display\s*:\s*block\b"), $"{Path.GetFileName(file)} Material Symbols font face does not use font-display: block");
                }
            }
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
