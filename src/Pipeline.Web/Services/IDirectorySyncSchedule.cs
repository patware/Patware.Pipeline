namespace Pipeline.Web.Services;

/// <summary>Provides the earliest useful time to check for directory synchronization.</summary>
public interface IDirectorySyncSchedule
{
    DateTimeOffset GetFirstCheckAt();
}
