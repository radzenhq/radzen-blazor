using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Components;
using Radzen.Blazor.Rendering;

namespace Radzen.Blazor;

/// <summary>
/// Displays text and highlights the parts of it that match one or more search terms.
/// RadzenHighlighter is typically used in item templates of <see cref="RadzenAutoComplete" />, <see cref="RadzenDropDown{TValue}" /> and <see cref="RadzenDataGrid{TItem}" /> to show why an item matched the search.
/// Set <see cref="Text" /> to the text to display and <see cref="Highlight" /> to the search term. Use <see cref="Highlights" /> for several terms or <see cref="Delimiters" /> to split one search string into terms.
/// Matching ignores case by default and can also ignore accents with <see cref="IgnoreDiacritics" />, match whole words only with <see cref="WholeWord" />,
/// and follow the operator used for filtering with <see cref="FilterOperator" />.
/// The text is always rendered as text, never as markup, and matches are rendered as <c>mark</c> elements unless <see cref="MatchTemplate" /> is set.
/// </summary>
/// <example>
/// <code>
/// &lt;RadzenTextBox @bind-Value="@search" /&gt;
/// &lt;RadzenHighlighter Text="Radzen Blazor Components" Highlight="@search" /&gt;
/// </code>
/// </example>
public partial class RadzenHighlighter : RadzenComponent
{
    /// <summary>
    /// Gets or sets the text to display.
    /// </summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>
    /// Gets or sets the search term to highlight in <see cref="Text" />.
    /// </summary>
    [Parameter]
    public string? Highlight { get; set; }

    /// <summary>
    /// Gets or sets additional search terms to highlight in <see cref="Text" />. They are combined with <see cref="Highlight" />.
    /// </summary>
    [Parameter]
    public IEnumerable<string?>? Highlights { get; set; }

    /// <summary>
    /// Gets or sets the characters that split <see cref="Highlight" /> into separate search terms. For example set it to a space to highlight every word of the search string on its own.
    /// </summary>
    [Parameter]
    public string? Delimiters { get; set; }

    /// <summary>
    /// Gets or sets whether matching is case sensitive.
    /// </summary>
    /// <value><c>true</c> if matching is case sensitive; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool CaseSensitive { get; set; }

    /// <summary>
    /// Gets or sets whether matching ignores accents and other diacritical marks, so that <c>resume</c> matches <c>résumé</c>.
    /// </summary>
    /// <value><c>true</c> if diacritics are ignored; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool IgnoreDiacritics { get; set; }

    /// <summary>
    /// Gets or sets whether only whole words are highlighted. A word is a sequence of letters and digits.
    /// </summary>
    /// <value><c>true</c> to highlight whole words only; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool WholeWord { get; set; }

    /// <summary>
    /// Gets or sets whether a match is extended to the end of the word it is in.
    /// </summary>
    /// <value><c>true</c> to highlight until the end of the word; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool UntilNextBoundary { get; set; }

    /// <summary>
    /// Gets or sets where in <see cref="Text" /> a search term can match. Set it to the operator used to filter the data, so that only the part which made the item match is highlighted:
    /// <see cref="StringFilterOperator.Contains" /> highlights every occurrence, <see cref="StringFilterOperator.StartsWith" /> only a match at the start of the text and <see cref="StringFilterOperator.EndsWith" /> only a match at the end.
    /// </summary>
    /// <value>The filter operator. Default is <see cref="StringFilterOperator.Contains"/>.</value>
    [Parameter]
    public StringFilterOperator FilterOperator { get; set; } = StringFilterOperator.Contains;

    /// <summary>
    /// Gets or sets the maximum number of matches to highlight. The rest of the text is displayed without highlighting.
    /// </summary>
    /// <value>The maximum number of matches. Default is <c>null</c> - all matches are highlighted.</value>
    [Parameter]
    public int? MaxMatches { get; set; }

    /// <summary>
    /// Gets or sets the CSS class of the <c>mark</c> elements rendered for the matches.
    /// </summary>
    [Parameter]
    public string? MatchClass { get; set; }

    /// <summary>
    /// Gets or sets the inline CSS style of the <c>mark</c> elements rendered for the matches.
    /// </summary>
    [Parameter]
    public string? MatchStyle { get; set; }

    /// <summary>
    /// Gets or sets the template used to render a match instead of the default <c>mark</c> element. The context is the matched text.
    /// </summary>
    [Parameter]
    public RenderFragment<string>? MatchTemplate { get; set; }

    /// <summary>
    /// Gets the number of highlighted matches in <see cref="Text" />.
    /// </summary>
    public int MatchCount { get; private set; }

    IReadOnlyList<HighlightFragment> fragments = Array.Empty<HighlightFragment>();
    string text = string.Empty;

    string MatchCssClass => string.IsNullOrEmpty(MatchClass) ? "rz-highlighter-match" : $"rz-highlighter-match {MatchClass}";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        var terms = new List<string>();

        if (!string.IsNullOrEmpty(Highlight))
        {
            if (string.IsNullOrEmpty(Delimiters))
            {
                terms.Add(Highlight);
            }
            else
            {
                terms.AddRange(Highlight.Split(Delimiters.ToCharArray(), StringSplitOptions.RemoveEmptyEntries));
            }
        }

        if (Highlights != null)
        {
            terms.AddRange(Highlights.Where(term => !string.IsNullOrEmpty(term))!);
        }

        var options = new HighlightOptions
        {
            CaseSensitive = CaseSensitive,
            IgnoreDiacritics = IgnoreDiacritics,
            WholeWord = WholeWord,
            UntilNextBoundary = UntilNextBoundary,
            FilterOperator = FilterOperator,
            MaxMatches = MaxMatches
        };

        text = Text ?? string.Empty;
        fragments = TextHighlighter.Split(text, terms, options);
        MatchCount = fragments.Count(fragment => fragment.IsMatch);
    }

    /// <inheritdoc />
    protected override string GetComponentCssClass() => "rz-highlighter";
}
