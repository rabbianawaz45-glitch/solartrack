using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Services;
using Xunit;

namespace SolarTrack.Tests;

/// <summary>Every allowed and every forbidden transition of section 5, including a planner failing a Started job.</summary>
public class JobStatusFlowTests
{
    private static readonly Actor Planner = new(2, Roles.Planner, "Planner");
    private static readonly Actor Admin = new(1, Roles.Administrator, "Admin");
    private static readonly Actor Tech = new(3, Roles.FieldStaff, "Tech A");

    // ---- allowed ----

    [Theory]
    [InlineData(Roles.Planner)]
    [InlineData(Roles.Administrator)]
    public void Office_can_create_assign_and_reassign(string role)
    {
        var actor = new Actor(9, role, "x");
        Assert.True(JobStatusFlow.Check(null, JobStatus.Created, actor, false).Allowed);
        Assert.True(JobStatusFlow.Check(JobStatus.Created, JobStatus.Assigned, actor, false).Allowed);
        Assert.True(JobStatusFlow.Check(JobStatus.Assigned, JobStatus.Assigned, actor, false).Allowed);
    }

    [Fact]
    public void Assigned_technician_can_start_complete_and_fail()
    {
        Assert.True(JobStatusFlow.Check(JobStatus.Assigned, JobStatus.Started, Tech, true).Allowed);
        Assert.True(JobStatusFlow.Check(JobStatus.Started, JobStatus.Completed, Tech, true).Allowed);
        Assert.True(JobStatusFlow.Check(JobStatus.Started, JobStatus.Failed, Tech, true).Allowed);
    }

    [Theory]
    [InlineData(Roles.Planner)]
    [InlineData(Roles.Administrator)]
    public void Planner_or_administrator_can_fail_a_started_job_on_the_technicians_behalf(string role)
    {
        var decision = JobStatusFlow.Check(JobStatus.Started, JobStatus.Failed, new Actor(9, role, "x"), false);
        Assert.True(decision.Allowed);
    }

    // ---- wrong person: 403 ----

    [Fact]
    public void Technician_cannot_create_assign_or_reassign()
    {
        Assert.Equal(403, JobStatusFlow.Check(null, JobStatus.Created, Tech, false).HttpStatus);
        Assert.Equal(403, JobStatusFlow.Check(JobStatus.Created, JobStatus.Assigned, Tech, false).HttpStatus);
        Assert.Equal(403, JobStatusFlow.Check(JobStatus.Assigned, JobStatus.Assigned, Tech, true).HttpStatus);
    }

    [Fact]
    public void A_technician_who_does_not_own_the_job_cannot_act_on_it()
    {
        Assert.Equal(403, JobStatusFlow.Check(JobStatus.Assigned, JobStatus.Started, Tech, false).HttpStatus);
        Assert.Equal(403, JobStatusFlow.Check(JobStatus.Started, JobStatus.Completed, Tech, false).HttpStatus);
        Assert.Equal(403, JobStatusFlow.Check(JobStatus.Started, JobStatus.Failed, Tech, false).HttpStatus);
    }

    [Theory]
    [InlineData(Roles.Planner)]
    [InlineData(Roles.Administrator)]
    public void Office_cannot_start_or_complete_for_a_technician(string role)
    {
        var actor = new Actor(9, role, "x");
        Assert.Equal(403, JobStatusFlow.Check(JobStatus.Assigned, JobStatus.Started, actor, false).HttpStatus);
        Assert.Equal(403, JobStatusFlow.Check(JobStatus.Started, JobStatus.Completed, actor, false).HttpStatus);
    }

    // ---- forbidden transitions: every pair not in the diagram is 409 ----

    [Fact]
    public void Every_transition_that_is_not_in_the_diagram_is_409_for_every_role()
    {
        var allowed = new HashSet<(string?, string)>
        {
            (null, JobStatus.Created),
            (JobStatus.Created, JobStatus.Assigned),
            (JobStatus.Assigned, JobStatus.Assigned),
            (JobStatus.Assigned, JobStatus.Started),
            (JobStatus.Started, JobStatus.Completed),
            (JobStatus.Started, JobStatus.Failed)
        };

        var froms = new string?[] { null }.Concat(JobStatus.All.Cast<string?>());
        foreach (var from in froms)
        foreach (var to in JobStatus.All)
        {
            if (allowed.Contains((from, to))) continue;
            foreach (var actor in new[] { Planner, Admin, Tech })
            foreach (var owner in new[] { true, false })
            {
                var decision = JobStatusFlow.Check(from, to, actor, owner);
                Assert.False(decision.Allowed, $"{from} -> {to} must not be allowed");
                Assert.Equal(409, decision.HttpStatus);
                Assert.Equal("INVALID_TRANSITION", decision.Code);
            }
        }
    }

    [Fact]
    public void A_job_cannot_be_failed_without_being_started()
    {
        Assert.Equal(409, JobStatusFlow.Check(JobStatus.Assigned, JobStatus.Failed, Planner, false).HttpStatus);
        Assert.Equal(409, JobStatusFlow.Check(JobStatus.Created, JobStatus.Failed, Planner, false).HttpStatus);
    }

    [Theory]
    [InlineData(JobStatus.Completed)]
    [InlineData(JobStatus.Failed)]
    public void Completed_and_failed_are_final(string final)
    {
        foreach (var to in JobStatus.All)
        {
            Assert.False(JobStatusFlow.Check(final, to, Planner, false).Allowed);
            Assert.False(JobStatusFlow.Check(final, to, Tech, true).Allowed);
        }
    }

    [Fact]
    public void The_conflict_message_reads_like_the_specification()
    {
        var decision = JobStatusFlow.Check(JobStatus.Completed, JobStatus.Started, Tech, true);
        Assert.Equal("A completed job cannot be started.", decision.Message);
    }

    // ---- edit and delete only before the job is started ----

    [Theory]
    [InlineData(JobStatus.Created, true)]
    [InlineData(JobStatus.Assigned, true)]
    [InlineData(JobStatus.Started, false)]
    [InlineData(JobStatus.Completed, false)]
    [InlineData(JobStatus.Failed, false)]
    public void Edit_and_delete_are_allowed_only_while_created_or_assigned(string status, bool allowed)
    {
        Assert.Equal(allowed, JobStatusFlow.CheckEditable(status, "edited").Allowed);
        if (!allowed) Assert.Equal(409, JobStatusFlow.CheckEditable(status, "deleted").HttpStatus);
    }
}
