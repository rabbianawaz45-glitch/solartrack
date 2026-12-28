# Times the dashboard endpoint. The API must be running against solartrack_bench.
$api = 'http://127.0.0.1:5080/api'
$login = @{ email = 'admin@solartrack.test'; password = 'Solar@2026' } | ConvertTo-Json
$token = (Invoke-RestMethod "$api/auth/login" -Method Post -ContentType 'application/json' -Body $login).token
$headers = @{ Authorization = "Bearer $token" }

$first = Invoke-RestMethod "$api/dashboard" -Headers $headers   # warm-up, not timed
$times = 1..10 | ForEach-Object {
    (Measure-Command { Invoke-RestMethod "$api/dashboard" -Headers $headers }).TotalMilliseconds
}
$sorted = $times | Sort-Object

"Unassigned: $($first.unassigned)  Overdue: $($first.overdue)  In progress: $($first.inProgress)"
"Dashboard over 10 runs (ms): median {0:N0}, fastest {1:N0}, slowest {2:N0}" -f (($sorted[4] + $sorted[5]) / 2), $sorted[0], $sorted[9]
