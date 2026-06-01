param(
    [string]$AppPath = "$PSScriptRoot\..\artifacts\publish\NdiColorTrigger\NdiColorTrigger.exe",
    [switch]$Remove
)

$ErrorActionPreference = "Stop"

$Rules = @(
    @{ Name = "NDI Color Trigger App In";     Args = @("dir=in", "action=allow", "program=$AppPath", "enable=yes") },
    @{ Name = "NDI Color Trigger App Out";    Args = @("dir=out", "action=allow", "program=$AppPath", "enable=yes") },
    @{ Name = "NDI Color Trigger NDI TCP In"; Args = @("dir=in", "action=allow", "protocol=TCP", "localport=5960", "enable=yes") },
    @{ Name = "NDI Color Trigger mDNS In";    Args = @("dir=in", "action=allow", "protocol=UDP", "localport=5353", "enable=yes") },
    @{ Name = "NDI Color Trigger OSC Out";    Args = @("dir=out", "action=allow", "protocol=UDP", "remoteport=8000", "enable=yes") },
    @{ Name = "NDI Color Trigger ArtNet Out"; Args = @("dir=out", "action=allow", "protocol=UDP", "remoteport=6454", "enable=yes") }
)

foreach ($Rule in $Rules) {
    if ($Remove) {
        & netsh advfirewall firewall delete rule "name=$($Rule.Name)"
    }
    else {
        & netsh advfirewall firewall add rule "name=$($Rule.Name)" @($Rule.Args)
    }
}
