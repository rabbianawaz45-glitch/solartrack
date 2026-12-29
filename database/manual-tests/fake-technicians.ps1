# Manual test helper for the live map: puts two technicians on duty with a position each.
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
$technicians = Invoke-RestMethod "$api/technicians" -Headers @{ Authorization = "Bearer $office" }
$today = [DateTime]::UtcNow.AddHours(5).ToString('yyyy-MM-dd')

foreach ($t in @(
        @{ name = 'Technician A'; email = 'techa@solartrack.test'; lat = 31.5204; lng = 74.3587; acc = 10; start = $true },
        @{ name = 'Technician B'; email = 'techb@solartrack.test'; lat = 31.4800; lng = 74.3200; acc = 250; start = $false })) {
    $id = ($technicians | Where-Object { $_.name -eq $t.name }).id
    $job = (Send 'jobs' $office @{ title = 'Map test'; description = 'Manual test job'; siteId = 1; jobTypeId = 1
            jobDate = $today; windowStart = '00:00:00'; windowEnd = '23:59:00'; priority = 'normal'; assignedTo = $id }).job
    $tech = Get-Token $t.email
    $null = Send 'duty/start' $tech @{}
    if ($t.start) {
        $null = Send "jobs/$($job.id)/start" $tech @{ clientRequestId = [guid]::NewGuid().ToString() }
    }
    $null = Send 'locations' $tech @{ latitude = $t.lat; longitude = $t.lng; accuracyM = $t.acc }
}
'Done. Open http://localhost:4200/office/map'
