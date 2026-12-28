# Manual test helper: creates one failed job with a failure report, standing in for the field app.
# The API must be running on a LOCAL development database.
$ErrorActionPreference = 'Stop'
$api = 'http://127.0.0.1:5080/api'

function Get-Token($email) {
    $body = @{ email = $email; password = 'Solar@2026' } | ConvertTo-Json
    (Invoke-RestMethod "$api/auth/login" -Method Post -ContentType 'application/json' -Body $body).token
}
function Send($path, $token, $data) {
    Invoke-RestMethod "$api/$path" -Method Post -ContentType 'application/json' `
        -Headers @{ Authorization = "Bearer $token" } -Body ($data | ConvertTo-Json)
}

$office = Get-Token 'admin@solartrack.test'
$tech = Get-Token 'techa@solartrack.test'
$technicians = Invoke-RestMethod "$api/technicians" -Headers @{ Authorization = "Bearer $office" }
$techA = ($technicians | Where-Object { $_.name -eq 'Technician A' }).id
$today = [DateTime]::UtcNow.AddHours(5).ToString('yyyy-MM-dd')   # Pakistan date

$job = (Send 'jobs' $office @{ title = 'Verify test'; description = 'Manual test job'; siteId = 1; jobTypeId = 1
        jobDate = $today; windowStart = '00:00:00'; windowEnd = '23:59:00'; priority = 'normal'; assignedTo = $techA }).job
$null = Send 'duty/start' $tech @{}
# A position far from the site, so the arrival warning appears.
$null = Send "jobs/$($job.id)/start" $tech @{ clientRequestId = [guid]::NewGuid().ToString(); latitude = 31.0; longitude = 74.0; accuracyM = 10 }

curl.exe --fail-with-body -sS -o NUL -H "Authorization: Bearer $tech" `
    -F "ClientRequestId=$([guid]::NewGuid())" -F "Outcome=failed" -F "Notes=Gate locked (manual test)" `
    "$api/jobs/$($job.id)/report"
if ($LASTEXITCODE -ne 0) { throw 'The failure report was not accepted.' }

$null = Send "jobs/$($job.id)/fail" $tech @{ clientRequestId = [guid]::NewGuid().ToString(); reason = 'Customer not home (manual test)' }
$null = Send 'duty/end' $tech @{}

"Done. Open http://localhost:4200/office/jobs/$($job.id)"
