using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Radzen.Blazor.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Radzen.Blazor
{
    /// <summary>
    /// RadzenAIChatInput component: the box <see cref="RadzenAIChat"/> composes messages in, with attachments and the send and stop buttons. Use it on its own to compose the first message of a chat shown elsewhere.
    /// </summary>
    /// <example>
    /// <code>
    /// &lt;RadzenAIChatInput @bind-Value="@prompt" SendButtonText="Build" AllowAttachments="true" Send="@OnSend" /&gt;
    /// </code>
    /// </example>
    public partial class RadzenAIChatInput : RadzenComponent
    {
        private string CurrentValue { get; set; } = string.Empty;
        private bool preventDefault;
        private ElementReference inputElement;
        private readonly List<ChatAttachment> pendingAttachments = new();
        private readonly string attachInputId = $"rz-chat-attach-{Guid.NewGuid():N}";

        /// <summary>
        /// Gets or sets the text of the input. Bind it with <c>@bind-Value</c>.
        /// </summary>
        [Parameter]
        public string? Value { get; set; }

        /// <summary>
        /// Event callback that is invoked when the text of the input changes.
        /// </summary>
        [Parameter]
        public EventCallback<string> ValueChanged { get; set; }

        /// <summary>
        /// Event callback that is invoked when the user sends the text and the pending attachments with the send button or the Enter key. The input is not cleared: set <see cref="Value"/> and call <see cref="ClearAttachments"/> once the message is taken.
        /// </summary>
        [Parameter]
        public EventCallback<AIChatInputSendEventArgs> Send { get; set; }

        /// <summary>
        /// Event callback that is invoked when the user clicks the stop button shown while <see cref="Responding"/> is <c>true</c>.
        /// </summary>
        [Parameter]
        public EventCallback Stop { get; set; }

        /// <summary>
        /// Gets or sets whether a response is being generated: the stop button is shown and attachments cannot be added or removed. Default is <c>false</c>.
        /// </summary>
        [Parameter]
        public bool Responding { get; set; }

        /// <summary>
        /// Gets or sets whether the send button stays next to the stop button while <see cref="Responding"/> is <c>true</c>. Default is <c>false</c>.
        /// </summary>
        [Parameter]
        public bool SendWhileResponding { get; set; }

        /// <summary>
        /// Specifies additional custom attributes that will be rendered by the text box, for example <c>rows</c>.
        /// </summary>
        [Parameter]
        public IReadOnlyDictionary<string, object>? InputAttributes { get; set; }

        /// <summary>
        /// Gets or sets the content rendered above the text box, below the pending attachments.
        /// </summary>
        [Parameter]
        public RenderFragment? HeaderTemplate { get; set; }

        /// <summary>
        /// Gets or sets the content rendered below the text box.
        /// </summary>
        [Parameter]
        public RenderFragment? FooterTemplate { get; set; }

        private string? placeholder;

        /// <summary>
        /// Gets or sets the placeholder text of the input.
        /// </summary>
        [Parameter]
        public string Placeholder { get => placeholder ?? Localize(nameof(RadzenStrings.AIChat_Placeholder)); set => placeholder = value; }

        /// <summary>
        /// Gets or sets the text of the send button. Default is <c>null</c>: the button shows only its icon.
        /// </summary>
        [Parameter]
        public string? SendButtonText { get; set; }

        /// <summary>
        /// Gets or sets the icon of the send button. Default is <c>send</c>.
        /// </summary>
        [Parameter]
        public string SendButtonIcon { get; set; } = "send";

        /// <summary>
        /// Gets or sets the text of the stop button. Default is <c>null</c>: the button shows only its icon.
        /// </summary>
        [Parameter]
        public string? StopButtonText { get; set; }

        /// <summary>
        /// Gets or sets the icon of the stop button. Default is <c>stop_circle</c>.
        /// </summary>
        [Parameter]
        public string StopButtonIcon { get; set; } = "stop_circle";

        /// <summary>
        /// Gets or sets whether the input is disabled.
        /// </summary>
        [Parameter]
        public bool Disabled { get; set; }

        /// <summary>
        /// Gets or sets whether the input is read-only.
        /// </summary>
        [Parameter]
        public bool ReadOnly { get; set; }

        /// <summary>
        /// Gets or sets whether the user can attach files. Default is <c>false</c>.
        /// </summary>
        [Parameter]
        public bool AllowAttachments { get; set; }

        /// <summary>
        /// Gets or sets the accepted attachment types as an <c>accept</c> attribute value, for example <c>image/*,.txt,.csv,.pdf</c>. Default is <c>image/*</c>.
        /// </summary>
        [Parameter]
        public string AcceptedAttachmentTypes { get; set; } = "image/*";

        /// <summary>
        /// Gets or sets the maximum size of an attachment in bytes. Default is 4 MB.
        /// </summary>
        [Parameter]
        public long MaxAttachmentSize { get; set; } = 4 * 1024 * 1024;

        /// <summary>
        /// Gets or sets the maximum total size in bytes of the pending attachments. A file the user picks that would push them over it is not attached and <see cref="Error"/> is raised.
        /// Checked after <see cref="AttachmentAdding"/>, on the attachment it leaves. Attachments added from code with <see cref="AddAttachment"/> are not checked. Default is <c>null</c>: no limit.
        /// </summary>
        [Parameter]
        public long? MaxTotalAttachmentSize { get; set; }

        /// <summary>
        /// Event callback that is invoked when an attachment cannot be read, for example because it exceeds <see cref="MaxAttachmentSize"/>.
        /// </summary>
        [Parameter]
        public EventCallback<Exception> Error { get; set; }

        /// <summary>
        /// Event callback that is invoked with every file the user picks before it is attached. Set <see cref="ChatAttachmentAddingEventArgs.Cancel"/> to reject it or replace
        /// <see cref="ChatAttachmentAddingEventArgs.Attachment"/>, for example with a scaled down image. Files added from code with <see cref="AddAttachment"/> do not raise it.
        /// </summary>
        [Parameter]
        public EventCallback<ChatAttachmentAddingEventArgs> AttachmentAdding { get; set; }

        /// <summary>
        /// Gets the attachments that will be sent with the next message.
        /// </summary>
        public IReadOnlyList<ChatAttachment> PendingAttachments => pendingAttachments;

        /// <summary>
        /// Adds an attachment as it is: <see cref="AttachmentAdding"/>, <see cref="MaxAttachmentSize"/> and <see cref="MaxTotalAttachmentSize"/> apply only to files the user picks.
        /// </summary>
        /// <param name="attachment">The attachment.</param>
        public void AddAttachment(ChatAttachment attachment)
        {
            ArgumentNullException.ThrowIfNull(attachment);
            pendingAttachments.Add(attachment);
            InvokeAsync(StateHasChanged);
        }

        /// <summary>
        /// Removes a pending attachment.
        /// </summary>
        /// <param name="attachment">The attachment.</param>
        public void RemoveAttachment(ChatAttachment attachment)
        {
            pendingAttachments.Remove(attachment);
            InvokeAsync(StateHasChanged);
        }

        /// <summary>
        /// Removes all pending attachments.
        /// </summary>
        public void ClearAttachments()
        {
            pendingAttachments.Clear();
            InvokeAsync(StateHasChanged);
        }

        /// <summary>
        /// Focuses the input.
        /// </summary>
        public ValueTask FocusAsync() => inputElement.Context != null ? inputElement.FocusAsync() : ValueTask.CompletedTask;

        [Inject]
        private IServiceProvider? ServiceProvider { get; set; }

        private ButtonTooltips? buttonTooltips;

        private ButtonTooltips Tooltips => buttonTooltips ??= new ButtonTooltips(ServiceProvider?.GetService<TooltipService>());

        private async Task OnFilesSelected(InputFileChangeEventArgs args)
        {
            foreach (var file in args.GetMultipleFiles())
            {
                try
                {
                    using var stream = file.OpenReadStream(MaxAttachmentSize);
                    using var memory = new System.IO.MemoryStream();
                    await stream.CopyToAsync(memory);

                    var attachment = new ChatAttachment { Name = file.Name, MediaType = string.IsNullOrEmpty(file.ContentType) ? ChatAttachment.GetMediaType(file.Name) : file.ContentType, Data = memory.ToArray() };

                    if (AttachmentAdding.HasDelegate)
                    {
                        var adding = new ChatAttachmentAddingEventArgs(attachment);
                        await AttachmentAdding.InvokeAsync(adding);

                        if (adding.Cancel)
                        {
                            continue;
                        }

                        attachment = adding.Attachment ?? attachment;
                    }

                    if (MaxTotalAttachmentSize != null && pendingAttachments.Sum(pending => (long)pending.Data.Length) + attachment.Data.Length > MaxTotalAttachmentSize)
                    {
                        throw new System.IO.IOException($"Attaching {attachment.Name} ({attachment.Data.Length} bytes) would exceed the total attachment limit of {MaxTotalAttachmentSize} bytes.");
                    }

                    pendingAttachments.Add(attachment);
                }
                catch (Exception exception) when (exception is System.IO.IOException or InvalidOperationException)
                {
                    await Error.InvokeAsync(exception);
                }
            }

            await InvokeAsync(StateHasChanged);
        }

        private void OnRemoveAttachmentClick(ChatAttachment attachment)
        {
            Tooltips.Close();
            RemoveAttachment(attachment);
        }

        private Task OnStopClick()
        {
            Tooltips.Close();
            return Stop.InvokeAsync();
        }

        private Task OnSendClick()
        {
            Tooltips.Close();
            return OnSend();
        }

        private async Task OnAttachClick()
        {
            Tooltips.Close();

            if (JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.clickElement", attachInputId);
            }
        }

        private Task OnInput(ChangeEventArgs args)
        {
            CurrentValue = args.Value as string ?? string.Empty;
            Value = CurrentValue;
            return ValueChanged.InvokeAsync(CurrentValue);
        }

        private Task OnKeyDown(KeyboardEventArgs e)
        {
            if (e.Key == "Enter" && !e.ShiftKey)
            {
                return OnEnter();
            }

            preventDefault = false;
            return Task.CompletedTask;
        }

        private async Task OnEnter()
        {
            preventDefault = true;
            await OnSend();
            preventDefault = false;
        }

        private Task OnSend()
        {
            if (string.IsNullOrWhiteSpace(CurrentValue) && pendingAttachments.Count == 0)
            {
                return Task.CompletedTask;
            }

            return Send.InvokeAsync(new AIChatInputSendEventArgs(CurrentValue, pendingAttachments.ToList()));
        }

        /// <inheritdoc />
        public override async Task SetParametersAsync(ParameterView parameters)
        {
            var valueChanged = parameters.DidParameterChange(nameof(Value), Value);

            await base.SetParametersAsync(parameters);

            if (valueChanged)
            {
                CurrentValue = Value ?? string.Empty;
            }
        }

        /// <inheritdoc />
        protected override string GetComponentCssClass()
        {
            return ClassList.Create("rz-chat-input").ToString();
        }
    }
}
