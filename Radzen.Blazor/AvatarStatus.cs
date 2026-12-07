namespace Radzen;

/// <summary>
/// Specifies the presence status displayed by a <see cref="Radzen.Blazor.RadzenAvatar" />.
/// </summary>
public enum AvatarStatus
{
    /// <summary>
    /// No status is displayed.
    /// </summary>
    None,

    /// <summary>
    /// The person is online.
    /// </summary>
    Online,

    /// <summary>
    /// The person is away.
    /// </summary>
    Away,

    /// <summary>
    /// The person is busy.
    /// </summary>
    Busy,

    /// <summary>
    /// The person is offline.
    /// </summary>
    Offline
}
