$gh = "$env:LOCALAPPDATA\Programs\devtools\gh\gh.exe"
$repo = $args[0]
$path = $args[1]

& $gh api "repos/$repo/contents/$path" --jq ".content" 2>$null | Set-Content -Path "$env:TEMP\gh_b64.txt" -Encoding ascii

$b64 = (Get-Content "$env:TEMP\gh_b64.txt" -Raw) -replace "\s", ""
$bytes = [Convert]::FromBase64String($b64)
$txt = [System.Text.Encoding]::UTF8.GetString($bytes)

if ($args.Count -ge 3) {
    $pattern = $args[2]
    ($txt -split "`n") | Select-String -Pattern $pattern
} else {
    $txt
}
