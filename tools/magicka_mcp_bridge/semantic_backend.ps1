param(
    [Parameter(Mandatory = $true)]
    [string]$RequestBase64
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$WarningPreference = 'SilentlyContinue'
$VerbosePreference = 'SilentlyContinue'
$InformationPreference = 'SilentlyContinue'
Set-StrictMode -Version 2.0

$HandshakePath = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\dist\manual_test_20261128_01\game_test\MagickaFirstPerson.semantic.json'
$AllowedExe = 'D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\dist\manual_test_20261128_01\game_test\Magicka.exe'
$MaxResponseBytes = 1048576
$ConnectTimeoutMs = 3000
$IpcTimeoutMs = 10000
$TokenMinimumLength = 32
$PidMinimum = 1
$PidMaximum = 2147483647
$StartTimeToleranceSeconds = 5
$HexTokenPattern = '^[0-9a-fA-F]{32,}$'
$PipePattern = '^[A-Za-z0-9_.-]+$'
$UtcTimestampPattern = '^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?Z$'

function New-ToolException {
    param([string]$Code, [string]$Message)
    $exception = New-Object System.InvalidOperationException($Message)
    $exception | Add-Member -NotePropertyName ToolCode -NotePropertyValue $Code -Force
    return $exception
}

function Get-ToolErrorCode {
    param($Exception)
    if ($null -eq $Exception) { return 'BACKEND_ERROR' }
    if ($Exception.PSObject.Properties.Name -contains 'ToolCode') {
        return [string]$Exception.ToolCode
    }
    return 'BACKEND_ERROR'
}

function Write-JsonResult {
    param($Value)
    [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
    [Console]::Out.WriteLine(($Value | ConvertTo-Json -Depth 40 -Compress))
}

function ConvertTo-OrderedMap {
    param($Value)
    $result = [ordered]@{}
    if ($null -eq $Value) { return $result }
    if ($Value -is [System.Collections.IDictionary]) {
        foreach ($key in $Value.Keys) { $result[$key] = $Value[$key] }
        return $result
    }
    if ($Value -isnot [psobject] -or $Value -is [array] -or $Value -is [string]) {
        return $result
    }
    foreach ($property in $Value.PSObject.Properties) {
        $result[$property.Name] = $property.Value
    }
    return $result
}

function Assert-NoExtraArguments {
    param($Arguments, [string[]]$Allowed)
    if ($null -eq $Arguments) {
        if ($Allowed.Count -gt 0) { return }
        return
    }
    if ($Arguments -isnot [psobject] -or $Arguments -is [array] -or $Arguments -is [string]) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message 'arguments must be a JSON object.')
    }
    foreach ($property in $Arguments.PSObject.Properties) {
        if (@($Allowed) -notcontains $property.Name) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Unknown argument '$($property.Name)'.")
        }
    }
}

function Assert-IntegerArgument {
    param($Arguments, [string]$Name, [long]$Minimum, [long]$Maximum, [bool]$Required = $false)
    if (-not $Arguments.Contains($Name)) {
        if ($Required) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Missing argument '$Name'.")
        }
        return
    }
    $value = $Arguments[$Name]
    if ($null -eq $value -or $value -is [bool] -or $value -is [double] -or ($value -isnot [long] -and $value -isnot [int])) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be an integer.")
    }
    if ([long]$value -lt $Minimum -or [long]$value -gt $Maximum) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be an integer between $Minimum and $Maximum.")
    }
}

function Assert-NumberArgument {
    param($Arguments, [string]$Name, [double]$Minimum, [double]$Maximum, [bool]$Required = $false)
    if (-not $Arguments.Contains($Name)) {
        if ($Required) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Missing argument '$Name'.")
        }
        return
    }
    $value = $Arguments[$Name]
    if ($null -eq $value -or $value -is [bool] -or ($value -isnot [long] -and $value -isnot [int] -and $value -isnot [double] -and $value -isnot [decimal])) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be a number.")
    }
    if ([double]$value -lt $Minimum -or [double]$value -gt $Maximum -or [double]::IsNaN([double]$value) -or [double]::IsInfinity([double]$value)) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be a number between $Minimum and $Maximum.")
    }
}

function Assert-BooleanArgument {
    param($Arguments, [string]$Name, [bool]$Required = $false)
    if (-not $Arguments.Contains($Name)) {
        if ($Required) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Missing argument '$Name'.")
        }
        return
    }
    if ($Arguments[$Name] -isnot [bool]) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be a boolean.")
    }
}

function Assert-StringArgument {
    param($Arguments, [string]$Name, [string[]]$Values, [bool]$Required = $false)
    if (-not $Arguments.Contains($Name)) {
        if ($Required) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Missing argument '$Name'.")
        }
        return
    }
    $value = $Arguments[$Name]
    if ($value -isnot [string]) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be a string.")
    }
    if (@($Values) -cnotcontains $value) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' has an unsupported value.")
    }
}

function Assert-SemanticNameArgument {
    param($Arguments, [string]$Name)
    if (-not $Arguments.Contains($Name)) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Missing argument '$Name'.")
    }
    $value = $Arguments[$Name]
    if ($value -isnot [string] -or [string]::IsNullOrEmpty($value) -or $value.Length -gt 128 -or $value -ne $value.Trim() -or $value -notmatch '^[A-Za-z0-9_.-]+$') {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be a non-empty name of at most 128 characters using only letters, digits, underscore, dot or hyphen.")
    }
}

function Assert-StringArrayArgument {
    param($Arguments, [string]$Name, [string[]]$Values, [int]$MinimumLength, [int]$MaximumLength, [bool]$Required = $false)
    if (-not $Arguments.Contains($Name)) {
        if ($Required) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Missing argument '$Name'.")
        }
        return
    }
    $value = $Arguments[$Name]
    if ($null -eq $value -or $value -is [string] -or $value -isnot [array]) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be an array.")
    }
    if ($value.Count -lt $MinimumLength -or $value.Count -gt $MaximumLength) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must contain between $MinimumLength and $MaximumLength elements.")
    }
    foreach ($item in $value) {
        if ($item -isnot [string] -or @($Values) -notcontains $item) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' contains an unsupported element.")
        }
    }
}

function Assert-EventTypesArgument {
    param($Arguments, [string]$Name)
    if (-not $Arguments.Contains($Name)) { return }
    $value = $Arguments[$Name]
    if ($null -eq $value -or $value -is [string] -or $value -isnot [array]) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must be an array.")
    }
    if ($value.Count -lt 1 -or $value.Count -gt 32) {
        throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must contain between 1 and 32 elements.")
    }
    $seen = New-Object System.Collections.Generic.HashSet[string]
    foreach ($item in $value) {
        if ($item -isnot [string] -or $item.Length -lt 1 -or $item.Length -gt 64) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must contain event type strings of 1 to 64 characters.")
        }
        if (-not $seen.Add($item)) {
            throw (New-ToolException -Code 'INVALID_ARGUMENT' -Message "Argument '$Name' must not contain duplicate event types.")
        }
    }
}

function Get-SemanticSpec {
    param([string]$Tool, $Arguments)
    $map = ConvertTo-OrderedMap -Value $Arguments
    $method = 'action'
    $params = $null
    switch ($Tool) {
        'game_state' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @()
            $method = 'state'
            $params = [ordered]@{}
        }
        'game_events' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('limit', 'types')
            Assert-IntegerArgument -Arguments $map -Name 'limit' -Minimum 1 -Maximum 1000 -Required $false
            Assert-EventTypesArgument -Arguments $map -Name 'types'
            $method = 'events'
            $params = [ordered]@{}
            if ($map.Contains('limit')) { $params['limit'] = [int]$map['limit'] }
            if ($map.Contains('types')) { $params['types'] = @($map['types']) }
        }
        'game_move' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('forward', 'strafe', 'duration_ms')
            Assert-NumberArgument -Arguments $map -Name 'forward' -Minimum -1 -Maximum 1 -Required $true
            Assert-NumberArgument -Arguments $map -Name 'strafe' -Minimum -1 -Maximum 1 -Required $true
            Assert-IntegerArgument -Arguments $map -Name 'duration_ms' -Minimum 1 -Maximum 10000 -Required $true
            $params = [ordered]@{ type = 'move'; forward = [double]$map['forward']; strafe = [double]$map['strafe']; duration_ms = [int]$map['duration_ms'] }
        }
        'game_look' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('yaw_delta_degrees', 'pitch_delta_degrees')
            Assert-NumberArgument -Arguments $map -Name 'yaw_delta_degrees' -Minimum -360 -Maximum 360 -Required $true
            Assert-NumberArgument -Arguments $map -Name 'pitch_delta_degrees' -Minimum -89 -Maximum 89 -Required $true
            $params = [ordered]@{ type = 'look'; yaw_delta_degrees = [double]$map['yaw_delta_degrees']; pitch_delta_degrees = [double]$map['pitch_delta_degrees'] }
        }
        'game_jump' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @()
            $params = [ordered]@{ type = 'jump' }
        }
        'game_startup_continue' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @()
            $params = [ordered]@{ type = 'startup_continue' }
        }
        'game_menu_input' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('direction')
            Assert-StringArgument -Arguments $map -Name 'direction' -Values @('up', 'down', 'left', 'right', 'confirm', 'back') -Required $true
            $params = [ordered]@{ type = 'menu_input'; direction = [string]$map['direction'] }
        }
        'game_dialog_input' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('direction')
            Assert-StringArgument -Arguments $map -Name 'direction' -Values @('up', 'down', 'left', 'right', 'confirm', 'back') -Required $true
            $params = [ordered]@{ type = 'dialog_input'; direction = [string]$map['direction'] }
        }
        'game_pause_input' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('direction')
            Assert-StringArgument -Arguments $map -Name 'direction' -Values @('toggle', 'select', 'back', 'up', 'down', 'left', 'right') -Required $true
            $params = [ordered]@{ type = 'pause_input'; direction = [string]$map['direction'] }
        }
        'game_skip_cutscene' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @()
            $params = [ordered]@{ type = 'skip_cutscene' }
        }
        'game_load_scene' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('scene', 'area')
            Assert-SemanticNameArgument -Arguments $map -Name 'scene'
            Assert-SemanticNameArgument -Arguments $map -Name 'area'
            $params = [ordered]@{ type = 'load_scene'; scene = [string]$map['scene']; area = [string]$map['area'] }
        }
        'game_conjure' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('element')
            Assert-StringArgument -Arguments $map -Name 'element' -Values @('earth', 'water', 'cold', 'fire', 'lightning', 'arcane', 'life', 'shield') -Required $true
            $params = [ordered]@{ type = 'conjure'; element = [string]$map['element'] }
        }
        'game_cast' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('elements', 'mode')
            Assert-StringArrayArgument -Arguments $map -Name 'elements' -Values @('earth', 'water', 'cold', 'fire', 'lightning', 'arcane', 'life', 'shield') -MinimumLength 1 -MaximumLength 5 -Required $true
            Assert-StringArgument -Arguments $map -Name 'mode' -Values @('normal', 'force', 'area', 'self', 'magick', 'weapon') -Required $true
            $params = [ordered]@{ type = 'cast_spell'; elements = @($map['elements']); mode = [string]$map['mode'] }
        }
        'game_combat' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('button', 'pressed')
            Assert-StringArgument -Arguments $map -Name 'button' -Values @('attack', 'force', 'area', 'self', 'magick') -Required $true
            Assert-BooleanArgument -Arguments $map -Name 'pressed' -Required $true
            $params = [ordered]@{ type = 'combat_button'; button = [string]$map['button']; pressed = [bool]$map['pressed'] }
        }
        'game_interact' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @()
            $params = [ordered]@{ type = 'interact' }
        }
        'game_toggle_hands' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('enabled')
            Assert-BooleanArgument -Arguments $map -Name 'enabled'
            $params = [ordered]@{ type = 'set_hands' }
            if ($map.Contains('enabled')) { $params['enabled'] = [bool]$map['enabled'] }
        }
        'game_set_enabled' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @('enabled')
            Assert-BooleanArgument -Arguments $map -Name 'enabled' -Required $true
            $params = [ordered]@{ type = 'set_enabled'; enabled = [bool]$map['enabled'] }
        }
        'game_render_probe' {
            Assert-NoExtraArguments -Arguments $Arguments -Allowed @()
            $params = [ordered]@{ type = 'render_probe' }
        }
        default {
            throw (New-ToolException -Code 'UNKNOWN_TOOL' -Message "Unknown semantic tool '$Tool'.")
        }
    }
    return @{ method = $method; params = $params }
}

function Get-ValidatedHandshake {
    try {
        $handshakeExists = Test-Path -LiteralPath $HandshakePath -PathType Leaf -ErrorAction Stop
    } catch {
        throw (New-ToolException -Code 'HANDSHAKE_INVALID' -Message 'The semantic handshake could not be inspected.')
    }
    if (-not $handshakeExists) {
        throw (New-ToolException -Code 'GAME_NOT_RUNNING' -Message 'Semantic handshake is absent; the staged game agent is not running.')
    }
    try {
        $handshakeBytes = [IO.File]::ReadAllBytes($HandshakePath)
        $strictUtf8 = New-Object System.Text.UTF8Encoding($false, $true)
        $raw = $strictUtf8.GetString($handshakeBytes)
        $handshake = $raw | ConvertFrom-Json
    } catch {
        throw (New-ToolException -Code 'HANDSHAKE_INVALID' -Message 'Semantic handshake is not valid UTF-8 JSON.')
    }
    if ($null -eq $handshake -or $handshake -isnot [psobject] -or $handshake -is [array]) {
        throw (New-ToolException -Code 'HANDSHAKE_INVALID' -Message 'Semantic handshake must be a JSON object.')
    }
    foreach ($required in @('protocol', 'pid', 'pipe', 'token', 'executable', 'started_utc')) {
        if (-not $handshake.PSObject.Properties.Name.Contains($required)) {
            throw (New-ToolException -Code 'HANDSHAKE_INVALID' -Message "Semantic handshake is missing '$required'.")
        }
    }
    if (($handshake.protocol -isnot [long] -and $handshake.protocol -isnot [int]) -or $handshake.protocol -ne 1) {
        throw (New-ToolException -Code 'HANDSHAKE_INVALID' -Message 'Semantic handshake protocol must be 1.')
    }
    if ($null -eq $handshake.pid -or $handshake.pid -is [bool] -or ($handshake.pid -isnot [long] -and $handshake.pid -isnot [int]) -or $handshake.pid -lt $PidMinimum -or $handshake.pid -gt $PidMaximum) {
        throw (New-ToolException -Code 'HANDSHAKE_INVALID' -Message 'Semantic handshake PID is invalid.')
    }
    if ($handshake.pipe -isnot [string] -or $handshake.pipe -notmatch $PipePattern) {
        throw (New-ToolException -Code 'HANDSHAKE_INVALID' -Message 'Semantic handshake pipe name is unsafe.')
    }
    if ($handshake.token -isnot [string] -or $handshake.token.Length -lt $TokenMinimumLength -or $handshake.token -notmatch $HexTokenPattern) {
        throw (New-ToolException -Code 'HANDSHAKE_INVALID' -Message 'Semantic handshake token must contain at least 32 hexadecimal characters.')
    }
    if ($handshake.executable -isnot [string] -or -not [string]::Equals($handshake.executable, $AllowedExe, [StringComparison]::OrdinalIgnoreCase)) {
        throw (New-ToolException -Code 'HANDSHAKE_INVALID' -Message 'Semantic handshake executable does not match the exact staged path.')
    }
    $handshakeStartedUtc = [DateTime]::MinValue
    if ($handshake.started_utc -isnot [string] -or [string]::IsNullOrWhiteSpace($handshake.started_utc) -or $handshake.started_utc -notmatch $UtcTimestampPattern -or -not [DateTime]::TryParse($handshake.started_utc, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::RoundtripKind, [ref]$handshakeStartedUtc) -or $handshakeStartedUtc.Kind -ne [DateTimeKind]::Utc) {
        throw (New-ToolException -Code 'HANDSHAKE_INVALID' -Message 'Semantic handshake started_utc must be an ISO-8601 UTC timestamp.')
    }

    $process = $null
    try { $process = Get-Process -Id ([int]$handshake.pid) -ErrorAction Stop } catch { }
    if ($null -eq $process) {
        throw (New-ToolException -Code 'GAME_NOT_RUNNING' -Message 'The staged game process from the semantic handshake is not running.')
    }
    try { $hasExited = $process.HasExited } catch { $hasExited = $true }
    if ($hasExited) {
        throw (New-ToolException -Code 'GAME_NOT_RUNNING' -Message 'The staged game process from the semantic handshake has exited.')
    }
    try { $processPath = $process.Path } catch {
        throw (New-ToolException -Code 'GAME_NOT_RUNNING' -Message 'The staged game process path is unavailable.')
    }
    if ($process.Id -ne [int]$handshake.pid -or $processPath -isnot [string] -or -not [string]::Equals($processPath, $AllowedExe, [StringComparison]::OrdinalIgnoreCase) -or -not [string]::Equals($processPath, [string]$handshake.executable, [StringComparison]::OrdinalIgnoreCase)) {
        throw (New-ToolException -Code 'GAME_NOT_RUNNING' -Message 'The handshake PID belongs to a process other than the exact staged Magicka executable.')
    }
    try { $processStartedUtc = $process.StartTime.ToUniversalTime() } catch {
        throw (New-ToolException -Code 'GAME_NOT_RUNNING' -Message 'The staged game process start time is unavailable.')
    }
    $startTimeDifferenceSeconds = [Math]::Abs(($handshakeStartedUtc - $processStartedUtc).TotalSeconds)
    if ($startTimeDifferenceSeconds -gt $StartTimeToleranceSeconds) {
        throw (New-ToolException -Code 'HANDSHAKE_INVALID' -Message "Semantic handshake started_utc does not match the process start time within $StartTimeToleranceSeconds seconds.")
    }
    return $handshake
}

function Read-LimitedLine {
    param(
        [System.IO.StreamReader]$Reader,
        [System.IO.Pipes.NamedPipeClientStream]$Pipe,
        [DateTime]$Deadline
    )
    $builder = New-Object System.Text.StringBuilder
    $buffer = New-Object char[] 4096
    while ($true) {
        $remainingMs = [int][Math]::Max(1, ($Deadline - [DateTime]::UtcNow).TotalMilliseconds)
        if ([DateTime]::UtcNow -ge $Deadline) {
            throw (New-ToolException -Code 'IPC_TIMEOUT' -Message 'Timed out while reading the semantic IPC response.')
        }
        $readTask = $Reader.ReadAsync($buffer, 0, $buffer.Length)
        if (-not $readTask.Wait($remainingMs)) {
            throw (New-ToolException -Code 'IPC_TIMEOUT' -Message 'Timed out while reading the semantic IPC response.')
        }
        $count = $readTask.Result
        if ($count -eq 0) {
            throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message 'The semantic agent closed the pipe without a newline-terminated response.')
        }
        for ($index = 0; $index -lt $count; $index++) {
            $character = $buffer[$index]
            if ($character -eq [char]10) {
                $byteCount = [Text.Encoding]::UTF8.GetByteCount($builder.ToString()) + 1
                if ($byteCount -gt $MaxResponseBytes) {
                    throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message 'The semantic IPC response exceeds the 1 MiB safety limit.')
                }
                return $builder.ToString()
            }
            if ($character -eq [char]13) {
                throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message 'The semantic IPC response must use LF line termination.')
            }
            if ($builder.Length -ge $MaxResponseBytes) {
                throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message 'The semantic IPC response exceeds the 1 MiB safety limit.')
            }
            [void]$builder.Append($character)
        }
    }
}

function Send-SemanticIpc {
    param($Handshake, [string]$Method, $Params, [string]$RequestId)
    $pipe = $null
    $reader = $null
    $writer = $null
    $writeTask = $null
    $writeTimedOut = $false
    $readTask = $null
    try {
        try {
            $pipe = New-Object System.IO.Pipes.NamedPipeClientStream('.', [string]$Handshake.pipe, [System.IO.Pipes.PipeDirection]::InOut, [System.IO.Pipes.PipeOptions]::None)
            $pipe.Connect($ConnectTimeoutMs)
        } catch {
            throw (New-ToolException -Code 'IPC_TIMEOUT' -Message "Semantic pipe connection timed out or was rejected within $ConnectTimeoutMs ms: $($_.Exception.Message)")
        }
        $reader = New-Object System.IO.StreamReader($pipe, (New-Object System.Text.UTF8Encoding($false, $true)), $true, 4096, $true)
        $writer = New-Object System.IO.StreamWriter($pipe, (New-Object System.Text.UTF8Encoding($false)), 4096, $true)
        $writer.NewLine = "`n"
        $request = [ordered]@{
            protocol = 1
            token = [string]$Handshake.token
            id = $RequestId
            method = $Method
            params = $Params
        }
        $requestLine = ($request | ConvertTo-Json -Depth 20 -Compress) + "`n"
        try {
            $writeTask = $writer.WriteAsync($requestLine)
            if (-not $writeTask.Wait($ConnectTimeoutMs)) {
                $writeTimedOut = $true
                throw (New-ToolException -Code 'IPC_TIMEOUT' -Message 'Timed out while sending the semantic IPC request.')
            }
            $writer.Flush()
        } catch [System.AggregateException] {
            throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message "Could not write the semantic IPC request: $($_.Exception.InnerException.Message)")
        }
        $deadline = [DateTime]::UtcNow.AddMilliseconds($IpcTimeoutMs)
        try {
            $responseLine = Read-LimitedLine -Reader $reader -Pipe $pipe -Deadline $deadline
        } catch {
            if ((Get-ToolErrorCode -Exception $_.Exception) -ne 'BACKEND_ERROR') { throw }
            throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message "Could not read the semantic IPC response: $($_.Exception.Message)")
        }
        try {
            $response = $responseLine | ConvertFrom-Json
        } catch {
            throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message 'The semantic IPC response is not valid UTF-8 JSON.')
        }
        if ($null -eq $response -or $response -isnot [psobject] -or $response -is [array] -or ($response.protocol -isnot [long] -and $response.protocol -isnot [int]) -or $response.protocol -ne 1 -or $response.id -isnot [string] -or $response.id -cne $RequestId -or $response.ok -isnot [bool]) {
            throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message 'The semantic IPC response does not match the protocol envelope.')
        }
        if ($response.ok) {
            if (-not $response.PSObject.Properties.Name.Contains('result') -or $null -eq $response.result) {
                throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message 'A successful semantic IPC response is missing result.')
            }
        } else {
            if (-not $response.PSObject.Properties.Name.Contains('error') -or $null -eq $response.error -or $response.error -isnot [psobject] -or $response.error -is [array]) {
                throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message 'A failed semantic IPC response is missing error.')
            }
            if ($response.error.PSObject.Properties.Name -notcontains 'code' -or $response.error.code -isnot [string] -or [string]::IsNullOrWhiteSpace($response.error.code) -or $response.error.PSObject.Properties.Name -notcontains 'message' -or $response.error.message -isnot [string]) {
                throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message 'The semantic IPC error must contain string code and message fields.')
            }
        }
        return $response
    } finally {
        if ($writeTimedOut -or ($null -ne $writeTask -and -not $writeTask.IsCompleted)) {
            # Dispose the transport first so an abandoned async write cannot deadlock
            # while StreamWriter is flushing during cleanup. The game is never stopped.
            try { $pipe.Dispose() } catch { }
        }
        if ($null -ne $writer) { try { $writer.Dispose() } catch { } }
        if ($null -ne $reader) { try { $reader.Dispose() } catch { } }
        if ($null -ne $pipe) { try { $pipe.Dispose() } catch { } }
    }
}

function Get-StateResult {
    param($Handshake)
    return (Send-SemanticIpc -Handshake $Handshake -Method 'state' -Params ([ordered]@{}) -RequestId ([Guid]::NewGuid().ToString())).result
}

function New-SemanticSuccess {
    param($Result)
    return [ordered]@{ ok = $true; result = $Result }
}

$result = $null
$exitCode = 0
try {
    if ([string]::IsNullOrWhiteSpace($RequestBase64)) {
        throw (New-ToolException -Code 'INVALID_REQUEST' -Message 'RequestBase64 is required.')
    }
    if ($RequestBase64.Length -gt 262144) {
        throw (New-ToolException -Code 'INVALID_REQUEST' -Message 'RequestBase64 exceeds the 256 KiB safety limit.')
    }
    try {
        $requestBytes = [Convert]::FromBase64String($RequestBase64)
        $strictUtf8 = New-Object System.Text.UTF8Encoding($false, $true)
        $requestJson = $strictUtf8.GetString($requestBytes)
    } catch {
        throw (New-ToolException -Code 'INVALID_REQUEST' -Message 'RequestBase64 must contain valid UTF-8 JSON.')
    }
    try { $request = $requestJson | ConvertFrom-Json } catch {
        throw (New-ToolException -Code 'INVALID_REQUEST' -Message 'RequestBase64 must contain valid UTF-8 JSON.')
    }
    if ($null -eq $request -or $request -isnot [psobject] -or $request -is [array] -or $request.PSObject.Properties.Name -notcontains 'version' -or ($request.version -isnot [long] -and $request.version -isnot [int]) -or $request.version -ne 1 -or $request.PSObject.Properties.Name -notcontains 'tool' -or $request.tool -isnot [string] -or [string]::IsNullOrWhiteSpace($request.tool)) {
        throw (New-ToolException -Code 'INVALID_REQUEST' -Message 'The backend request must contain version=1 and a nonempty string tool name.')
    }
    $arguments = $null
    if ($request.PSObject.Properties.Name.Contains('arguments')) { $arguments = $request.arguments }
    $spec = Get-SemanticSpec -Tool $request.tool -Arguments $arguments
    $handshake = Get-ValidatedHandshake
    if ($request.tool -eq 'game_toggle_hands' -and $null -ne $spec.params -and -not $spec.params.Contains('enabled')) {
        $state = Get-StateResult -Handshake $handshake
        if ($null -eq $state -or $state -isnot [psobject] -or $state -is [array] -or $state.PSObject.Properties.Name -notcontains 'mod' -or $null -eq $state.mod -or $state.mod -isnot [psobject] -or $state.mod -is [array] -or $state.mod.PSObject.Properties.Name -notcontains 'hands_enabled' -or $state.mod.hands_enabled -isnot [bool]) {
            throw (New-ToolException -Code 'IPC_PROTOCOL_ERROR' -Message 'State result.mod.hands_enabled must be a boolean for hands toggle.')
        }
        $spec.params['enabled'] = -not $state.mod.hands_enabled
    }
    $response = Send-SemanticIpc -Handshake $handshake -Method $spec.method -Params $spec.params -RequestId ([Guid]::NewGuid().ToString())
    if ($response.ok) {
        $result = New-SemanticSuccess -Result $response.result
    } else {
        $result = [ordered]@{ ok = $false; code = [string]$response.error.code; message = [string]$response.error.message }
        $exitCode = 1
    }
} catch {
    $result = [ordered]@{
        ok = $false
        code = Get-ToolErrorCode -Exception $_.Exception
        message = $_.Exception.Message
    }
    $exitCode = 1
}
Write-JsonResult -Value $result
exit $exitCode
