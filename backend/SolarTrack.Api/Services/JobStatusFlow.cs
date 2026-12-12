using SolarTrack.Api.Infrastructure;

namespace SolarTrack.Api.Services;

public record FlowDecision(bool Allowed, int HttpStatus, string Code, string Message)
{
    public static FlowDecision Ok { get; } = new(true, 200, "OK", "");

    public void ThrowIfDenied()
    {
        if (!Allowed) throw new ApiException(HttpStatus, Code, Message);
    }
}

/// <summary>
/// The job status flow of section 5, in one place so it can be unit tested without a database.
///   Created -> Assigned -> Started -> Completed, or Failed (with a reason) from Started.
///   Planner/Administrator: create, assign, reassign (Assigned -> Assigned), fail a Started job on a technician's behalf.
///   Assigned technician: start, complete, fail.
/// Anything else is 409 Conflict ("A completed job cannot be started."); the right transition by the wrong person is 403.
/// </summary>
public static class JobStatusFlow
{
    /// <param name="from">current status, or null for a job that does not exist yet</param>
    /// <param name="to">the status the action leads to</param>
    /// <param name="actor">who is acting</param>
    /// <param name="isAssignedTechnician">true when the actor is the technician the job belongs to</param>
    public static FlowDecision Check(string? from, string to, Actor actor, bool isAssignedTechnician)
    {
        if (!Exists(from, to))
        {
            return new FlowDecision(false, 409, "INVALID_TRANSITION", ConflictMessage(from, to));
        }

        var allowed = (from, to) switch
        {
            (null, JobStatus.Created) => actor.IsOffice,
            (JobStatus.Created, JobStatus.Assigned) => actor.IsOffice,
            (JobStatus.Assigned, JobStatus.Assigned) => actor.IsOffice,
            (JobStatus.Assigned, JobStatus.Started) => actor.IsFieldStaff && isAssignedTechnician,
            (JobStatus.Started, JobStatus.Completed) => actor.IsFieldStaff && isAssignedTechnician,
            (JobStatus.Started, JobStatus.Failed) => actor.IsOffice || (actor.IsFieldStaff && isAssignedTechnician),
            _ => false
        };

        return allowed
            ? FlowDecision.Ok
            : new FlowDecision(false, 403, "FORBIDDEN", "You do not have permission to do this to this job.");
    }

    /// <summary>The transitions that exist at all, whoever tries them.</summary>
    public static bool Exists(string? from, string to) => (from, to) switch
    {
        (null, JobStatus.Created) => true,
        (JobStatus.Created, JobStatus.Assigned) => true,
        (JobStatus.Assigned, JobStatus.Assigned) => true,
        (JobStatus.Assigned, JobStatus.Started) => true,
        (JobStatus.Started, JobStatus.Completed) => true,
        (JobStatus.Started, JobStatus.Failed) => true,
        _ => false
    };

    /// <summary>A job can be edited or deleted only before it is started.</summary>
    public static FlowDecision CheckEditable(string status, string what)
    {
        return JobStatus.IsEditable(status)
            ? FlowDecision.Ok
            : new FlowDecision(false, 409, "INVALID_TRANSITION", $"A {status} job cannot be {what}.");
    }

    public static string ConflictMessage(string? from, string to)
    {
        var verb = to switch
        {
            JobStatus.Assigned => "assigned",
            JobStatus.Started => "started",
            JobStatus.Completed => "completed",
            JobStatus.Failed => "failed",
            _ => "changed"
        };
        return $"A {from ?? "new"} job cannot be {verb}.";
    }
}
