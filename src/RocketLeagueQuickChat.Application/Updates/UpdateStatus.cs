namespace RocketLeagueQuickChat.Application.Updates;

/// <summary>Where updates stand.</summary>
public enum UpdateStatus
{
    /// <summary>This build can't update itself (a development build).</summary>
    Unsupported,

    /// <summary>No check has finished yet.</summary>
    Idle,

    /// <summary>Checking, and downloading if there's an update.</summary>
    Checking,

    /// <summary>The last check found nothing newer.</summary>
    UpToDate,

    /// <summary>An update is downloaded and waiting to be installed.</summary>
    Ready,
}
