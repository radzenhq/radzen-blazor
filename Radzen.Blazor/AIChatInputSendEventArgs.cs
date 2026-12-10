using System;
using System.Collections.Generic;

namespace Radzen.Blazor;

/// <summary>
/// The arguments of <see cref="RadzenAIChatInput.Send"/>: the message the user sends.
/// </summary>
public class AIChatInputSendEventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AIChatInputSendEventArgs"/> class.
    /// </summary>
    /// <param name="text">The text of the message.</param>
    /// <param name="attachments">The attachments of the message.</param>
    public AIChatInputSendEventArgs(string text, IReadOnlyList<ChatAttachment> attachments)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(attachments);
        Text = text;
        Attachments = attachments;
    }

    /// <summary>
    /// Gets the text of the message.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the attachments of the message.
    /// </summary>
    public IReadOnlyList<ChatAttachment> Attachments { get; }
}
