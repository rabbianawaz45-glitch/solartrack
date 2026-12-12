using SolarTrack.Api.Services;
using Xunit;

namespace SolarTrack.Tests;

public class GeoMathTests
{
    [Fact]
    public void Same_point_is_zero_metres()
        => Assert.Equal(0, GeoMath.DistanceMeters(31.5128, 74.3480, 31.5128, 74.3480), 3);

    [Fact]
    public void One_degree_of_latitude_is_about_111_km()
        => Assert.InRange(GeoMath.DistanceMeters(31.0, 74.0, 32.0, 74.0), 111_000, 111_400);

    [Fact]
    public void About_100_metres_north_is_measured_as_about_100_metres()
        => Assert.InRange(GeoMath.DistanceMeters(31.5128, 74.3480, 31.5128 + 0.0009, 74.3480), 95, 105);

    [Fact]
    public void Threshold_is_the_larger_of_the_setting_and_twice_the_accuracy()
    {
        Assert.Equal(200, GeoMath.EffectiveThreshold(200, null));
        Assert.Equal(200, GeoMath.EffectiveThreshold(200, 50));   // 2 x 50 = 100 < 200
        Assert.Equal(300, GeoMath.EffectiveThreshold(200, 150));  // poor accuracy widens it
    }

    [Fact]
    public void Arrival_is_flagged_only_beyond_the_threshold()
    {
        Assert.False(GeoMath.IsFarFromSite(150, 200, 10));
        Assert.True(GeoMath.IsFarFromSite(250, 200, 10));
        Assert.False(GeoMath.IsFarFromSite(250, 200, 150)); // accuracy 150 -> threshold 300
    }
}

public class ClockRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 11, 8, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Pkt = TimeSpan.FromHours(5);
    private static readonly DateOnly JobDate = new(2026, 12, 11);

    [Fact]
    public void A_missing_phone_time_uses_server_time_without_a_flag()
        => Assert.Equal((Now, false), ClockRules.ResolveAction(null, Now, JobDate, Pkt, 5));

    [Fact]
    public void An_offline_action_keeps_its_real_time()
    {
        var tapped = Now.AddMinutes(-40);
        Assert.Equal((tapped, false), ClockRules.ResolveAction(tapped, Now, JobDate, Pkt, 5));
    }

    [Fact]
    public void A_phone_time_in_the_future_is_replaced_and_flagged()
        => Assert.Equal((Now, true), ClockRules.ResolveAction(Now.AddHours(2), Now, JobDate, Pkt, 5));

    [Fact]
    public void A_few_minutes_of_drift_is_accepted()
    {
        var slightlyAhead = Now.AddMinutes(3);
        Assert.Equal((slightlyAhead, false), ClockRules.ResolveAction(slightlyAhead, Now, JobDate, Pkt, 5));
    }

    [Fact]
    public void A_phone_time_before_the_job_date_is_replaced_and_flagged()
        => Assert.Equal((Now, true), ClockRules.ResolveAction(Now.AddDays(-3), Now, JobDate, Pkt, 5));

    [Fact]
    public void The_job_date_is_compared_in_local_time()
    {
        // 19:30 UTC on 10 Dec is 00:30 on 11 Dec in Lahore, so it is on the job's date.
        var lateNight = new DateTime(2026, 12, 10, 19, 30, 0, DateTimeKind.Utc);
        Assert.Equal((lateNight, false), ClockRules.ResolveAction(lateNight, Now, JobDate, Pkt, 5));
    }

    [Fact]
    public void Pings_must_be_within_a_few_minutes_of_server_time()
    {
        Assert.Equal((Now.AddMinutes(-1), false), ClockRules.ResolvePing(Now.AddMinutes(-1), Now, 5));
        Assert.Equal((Now, true), ClockRules.ResolvePing(Now.AddMinutes(-30), Now, 5));
        Assert.Equal((Now, true), ClockRules.ResolvePing(Now.AddMinutes(30), Now, 5));
        Assert.Equal((Now, true), ClockRules.ResolvePing(null, Now, 5));
    }
}

public class JobRulesTests
{
    // Monday 7 December 2026, 10:45 local, the sample data of the specification wireframes.
    private static readonly DateTime LocalNow = new(2026, 12, 7, 10, 45, 0);
    private static readonly DateOnly Today = new(2026, 12, 7);

    [Fact]
    public void Assigned_job_whose_window_started_over_15_minutes_ago_is_at_risk()
    {
        Assert.True(JobRules.IsAtRisk(JobStatus.Assigned, Today, new TimeOnly(8, 0), LocalNow));  // Technician D, 2 h 45 late
        Assert.True(JobRules.IsAtRisk(JobStatus.Assigned, Today, new TimeOnly(9, 0), LocalNow));  // Technician B, 1 h 45 late
        Assert.False(JobRules.IsAtRisk(JobStatus.Assigned, Today, new TimeOnly(11, 0), LocalNow)); // not begun
        Assert.False(JobRules.IsAtRisk(JobStatus.Assigned, Today, new TimeOnly(10, 30), LocalNow)); // exactly 15 min is not "more than"
        Assert.True(JobRules.IsAtRisk(JobStatus.Assigned, Today, new TimeOnly(10, 29), LocalNow));
    }

    [Fact]
    public void Only_assigned_jobs_dated_today_can_be_at_risk()
    {
        Assert.False(JobRules.IsAtRisk(JobStatus.Started, Today, new TimeOnly(8, 0), LocalNow));
        Assert.False(JobRules.IsAtRisk(JobStatus.Created, Today, new TimeOnly(8, 0), LocalNow));
        Assert.False(JobRules.IsAtRisk(JobStatus.Assigned, Today.AddDays(-1), new TimeOnly(8, 0), LocalNow));
    }

    [Fact]
    public void Overdue_means_not_final_and_the_window_has_ended()
    {
        Assert.True(JobRules.IsOverdue(JobStatus.Assigned, Today, new TimeOnly(10, 0), LocalNow));
        Assert.True(JobRules.IsOverdue(JobStatus.Created, Today, new TimeOnly(10, 0), LocalNow));  // also counted as unassigned
        Assert.True(JobRules.IsOverdue(JobStatus.Started, Today.AddDays(-1), new TimeOnly(23, 0), LocalNow));
        Assert.False(JobRules.IsOverdue(JobStatus.Assigned, Today, new TimeOnly(11, 0), LocalNow));
        Assert.False(JobRules.IsOverdue(JobStatus.Completed, Today, new TimeOnly(10, 0), LocalNow));
        Assert.False(JobRules.IsOverdue(JobStatus.Failed, Today.AddDays(-5), new TimeOnly(10, 0), LocalNow));
    }
}

public class ReportHasherTests
{
    private static ReportHashInput Sample() => new()
    {
        JobId = 12,
        TechnicianId = 3,
        SubmittedAtUtc = new DateTime(2026, 12, 7, 5, 30, 15, 321, DateTimeKind.Utc),
        Notes = "Installed 8 panels.\nInverter on.",
        Checklist = new[] { (2, true), (1, true), (3, false) },
        Photos = new[] { (11, new string('b', 64)), (10, new string('a', 64)) },
        SignatureHash = new string('c', 64),
        Latitude = 31.5128m,
        Longitude = 74.348m
    };

    [Fact]
    public void The_hash_is_stable_and_64_hex_characters()
    {
        var first = ReportHasher.Hash(Sample());
        Assert.Equal(first, ReportHasher.Hash(Sample()));
        Assert.Equal(64, first.Length);
        Assert.Matches("^[0-9a-f]{64}$", first);
    }

    [Fact]
    public void Checklist_and_photos_are_sorted_so_input_order_does_not_matter()
    {
        var reordered = Sample();
        reordered.Checklist = new[] { (3, false), (2, true), (1, true) };
        reordered.Photos = new[] { (10, new string('a', 64)), (11, new string('b', 64)) };
        Assert.Equal(ReportHasher.Hash(Sample()), ReportHasher.Hash(reordered));
    }

    [Fact]
    public void Canonical_text_has_the_fields_in_the_documented_order()
    {
        var lines = ReportHasher.CanonicalText(Sample()).Split('\n');
        Assert.Equal("job_id=12", lines[0]);
        Assert.Equal("technician_id=3", lines[1]);
        Assert.Equal("submitted_at=2026-12-07T05:30:15Z", lines[2]);        // to the second
        Assert.Equal("notes=Installed 8 panels.\\nInverter on.", lines[3]);  // line break escaped, so one field per line
        Assert.Equal("checklist=1:1,2:1,3:0", lines[4]);
        Assert.Equal("photo_hashes=" + new string('a', 64) + "," + new string('b', 64), lines[5]);
        Assert.Equal("signature_hash=" + new string('c', 64), lines[6]);
        Assert.Equal("position=31.512800,74.348000", lines[7]);
        Assert.Equal(8, lines.Length);
    }

    [Fact]
    public void A_missing_position_or_signature_is_written_as_none()
    {
        var input = Sample();
        input.Latitude = null;
        input.Longitude = null;
        input.SignatureHash = null;
        var text = ReportHasher.CanonicalText(input);
        Assert.Contains("signature_hash=none", text);
        Assert.Contains("position=none", text);
    }

    [Fact]
    public void Changing_any_hashed_field_changes_the_hash()
    {
        var original = ReportHasher.Hash(Sample());

        var notes = Sample(); notes.Notes += "!";
        var checklist = Sample(); checklist.Checklist = new[] { (1, true), (2, true), (3, true) };
        var photo = Sample(); photo.Photos = new[] { (10, new string('f', 64)), (11, new string('b', 64)) };
        var signature = Sample(); signature.SignatureHash = new string('f', 64);
        var position = Sample(); position.Latitude = 31.5129m;
        var time = Sample(); time.SubmittedAtUtc = time.SubmittedAtUtc.AddSeconds(1);
        var technician = Sample(); technician.TechnicianId = 4;

        foreach (var changed in new[] { notes, checklist, photo, signature, position, time, technician })
            Assert.NotEqual(original, ReportHasher.Hash(changed));
    }

    [Fact]
    public void Milliseconds_are_not_part_of_the_hash()
    {
        var other = Sample();
        other.SubmittedAtUtc = other.SubmittedAtUtc.AddMilliseconds(400);
        Assert.Equal(ReportHasher.Hash(Sample()), ReportHasher.Hash(other));
    }
}
