'use strict';

const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');
const { spawn, spawnSync } = require('node:child_process');

const BACKEND = path.join(__dirname, 'semantic_backend.ps1');
const POWERSHELL = path.join(
  process.env.SystemRoot || 'C:\\Windows',
  'System32', 'WindowsPowerShell', 'v1.0', 'powershell.exe',
);
const STAGED_HANDSHAKE = 'D:\\SteamLibrary\\steamapps\\common\\Magicka\\FirstPersonMod\\dist\\manual_test_20261128_01\\game_test\\MagickaFirstPerson.semantic.json';
const TEMP_DRIVE = process.env.MAGICKA_IPC_TEST_TEMP_DRIVE || process.env.TMP || 'D:\\';
const MENU_DIRECTIONS = ['up', 'down', 'left', 'right', 'confirm', 'back'];
const DIALOG_DIRECTIONS = ['up', 'down', 'left', 'right', 'confirm', 'back'];
const PAUSE_DIRECTIONS = ['toggle', 'select', 'back', 'up', 'down', 'left', 'right'];
const REQUEST_TIMEOUT_MS = 25000;
const CHILD_TIMEOUT_MS = 30000;
const psLiteral = (value) => `'${value.replace(/'/g, "''")}'`;
const environment = { ...process.env, TMP: TEMP_DRIVE, TEMP: TEMP_DRIVE, TMPDIR: TEMP_DRIVE };
const approximateProcessStart = () => new Date(Date.now() - process.uptime() * 1000).toISOString();
const trace = (...values) => {
  if (process.env.MAGICKA_IPC_TEST_TRACE) console.error('[semantic-ipc-trace]', ...values);
};

const children = new Map();
const childRecords = [];
const temporaryPaths = new Set();
const results = [];

function psArguments(script) {
  return [
    '-NoLogo', '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass',
    '-EncodedCommand', Buffer.from(script, 'utf16le').toString('base64'),
  ];
}

function checkEnvironment() {
  for (const name of ['TMP', 'TEMP', 'TMPDIR']) {
    assert.match(process.env[name] || '', /^D:[\\/]/i, `${name} must point to D: before the test starts`);
  }
  assert.match(TEMP_DRIVE, /^D:[\\/]/i, 'The IPC fixture directory must be on D:');
  const probe = fs.mkdtempSync(path.join(TEMP_DRIVE, 'magicka-semantic-ipc-probe-'));
  temporaryPaths.add(probe);
  try {
    fs.writeFileSync(path.join(probe, 'probe.txt'), 'D: temp is writable', { encoding: 'utf8', flag: 'wx' });
  } finally {
    fs.rmSync(probe, { recursive: true, force: true });
    temporaryPaths.delete(probe);
  }
}

function inspectStagedState() {
  const processCheck = spawnSync(POWERSHELL, psArguments([
    '$processes = @(Get-Process Magicka -ErrorAction SilentlyContinue)',
    '$payload = @($processes | Select-Object Id, ProcessName, Path)',
    '[Console]::Out.WriteLine((ConvertTo-Json -InputObject @($payload) -Depth 4 -Compress))',
  ].join('; ')), { encoding: 'utf8', env: environment, windowsHide: true, timeout: CHILD_TIMEOUT_MS });
  assert.ifError(processCheck.error);
  assert.equal(processCheck.status, 0, processCheck.stderr);
  assert.deepEqual(JSON.parse(processCheck.stdout.trim()), [], 'Magicka must not be running; the game is never launched by this test');
  assert.equal(fs.existsSync(STAGED_HANDSHAKE), false, 'The real staged semantic handshake must be absent; no handshake is created or changed');
  const backendHash = crypto.createHash('sha256').update(fs.readFileSync(BACKEND)).digest('hex');
  const handshakeProbe = runBackend('game_state', {});
  assert.ifError(handshakeProbe.error);
  assert.equal(handshakeProbe.status, 1, 'The direct backend call without a handshake must exit 1');
  assert.equal(handshakeProbe.stderr, '', 'The missing-handshake call must not emit diagnostics containing a token');
  const failure = parseBackendOutput(handshakeProbe.stdout);
  assert.equal(failure.ok, false);
  assert.equal(failure.code, 'GAME_NOT_RUNNING');
  assert.equal(typeof failure.message, 'string');
  assert.equal(fs.existsSync(STAGED_HANDSHAKE), false);
  return backendHash;
}

function startChild(args, label) {
  const child = spawn(POWERSHELL, args, {
    cwd: __dirname,
    env: environment,
    windowsHide: true,
    stdio: ['ignore', 'pipe', 'pipe'],
  });
  const record = { child, label, stdout: '', stderr: '', exited: false, closePromise: null };
  record.closePromise = new Promise((resolve) => {
    child.once('close', (code, signal) => {
      record.exited = true;
      children.delete(record);
      resolve({ code, signal, stdout: record.stdout, stderr: record.stderr });
    });
  });
  child.once('error', (error) => { record.spawnError = error; });
  child.stdout.setEncoding('utf8');
  child.stderr.setEncoding('utf8');
  child.stdout.on('data', (chunk) => { record.stdout += chunk; });
  child.stderr.on('data', (chunk) => { record.stderr += chunk; });
  children.set(record, child);
  childRecords.push(record);
  return record;
}

function terminateChild(record) {
  if (!record || record.exited || record.spawnError || record.child.exitCode !== null || record.child.signalCode !== null) return;
  record.child.kill();
}

function waitFor(record, predicate, description, timeoutMs = REQUEST_TIMEOUT_MS) {
  return new Promise((resolve, reject) => {
    let poll;
    let settled = false;
    const timer = setTimeout(() => finish(new Error(`Timeout waiting for ${description} (${record.label})`)), timeoutMs);
    const finish = (error, value) => {
      if (settled) return;
      settled = true;
      clearTimeout(poll);
      clearTimeout(timer);
      record.child.stdout.off('data', onChange);
      record.child.off('close', onClose);
      if (error) reject(error); else resolve(value);
    };
    const evaluate = () => {
      if (record.spawnError) return finish(record.spawnError);
      try {
        const value = predicate();
        if (value) finish(null, value);
      } catch (error) {
        finish(error);
      }
    };
    const onChange = () => evaluate();
    const onClose = () => {
      try {
        const value = predicate();
        if (value) return finish(null, value);
      } catch (error) {
        return finish(error);
      }
      finish(new Error(`${record.label} exited before ${description}: ${record.stderr || record.stdout}`));
    };
    record.child.stdout.on('data', onChange);
    record.child.once('close', onClose);
    evaluate();
    if (!settled) poll = setInterval(evaluate, 10);
  });
}

async function closeRecord(record) {
  if (!record) return;
  terminateChild(record);
  const outcome = await record.closePromise;
  assert.equal(record.spawnError, undefined, `${record.label} failed to start: ${record.spawnError}`);
  return outcome;
}

function createFixture() {
  const fixturePath = fs.mkdtempSync(path.join(TEMP_DRIVE, 'magicka-semantic-ipc-'));
  temporaryPaths.add(fixturePath);
  const source = fs.readFileSync(BACKEND, 'utf8');
  const boundary = source.indexOf('\n$result = $null');
  assert.ok(boundary > 0, 'semantic_backend.ps1 must contain the executable tail boundary');
  const definitions = source.slice(0, boundary);
  assert.match(definitions, /function Send-SemanticIpc\s*\{/);
  assert.doesNotMatch(definitions, /\$result\s*=\s*\$null|Write-JsonResult\s+-Value\s+\$result/);
  const pipe = `magicka_semantic_ipc_test_${process.pid}_${crypto.randomBytes(12).toString('hex')}`;
  const handshakePath = path.join(fixturePath, 'handshake.json');
  const serverPath = path.join(fixturePath, 'server.ps1');
  const token = crypto.randomBytes(32).toString('hex');
  const derivedPath = path.join(fixturePath, 'semantic_backend_test.ps1');
  fs.writeFileSync(derivedPath, definitions, { encoding: 'utf8', flag: 'wx' });

  // This template is never validated directly. Each client replaces pid/path/time
  // with its own live process data before calling production handshake validation.
  const handshake = {
    protocol: 1,
    pid: process.pid,
    pipe,
    token,
    executable: process.execPath,
    started_utc: approximateProcessStart(),
  };
  assert.match(handshake.token, /^[0-9a-f]{64}$/);
  assert.match(handshake.pipe, /^[A-Za-z0-9_.-]+$/);
  fs.writeFileSync(handshakePath, `${JSON.stringify(handshake)}\n`, { encoding: 'utf8', flag: 'wx' });

  // This server is only a loopback named-pipe peer. It never opens a network socket.
  const serverSource = [
    "$ErrorActionPreference = 'Stop'",
    "$ProgressPreference = 'SilentlyContinue'",
    'Set-StrictMode -Version 2.0',
    `$server = New-Object System.IO.Pipes.NamedPipeServerStream(${psLiteral(pipe)}, [System.IO.Pipes.PipeDirection]::InOut, 1, [System.IO.Pipes.PipeTransmissionMode]::Byte, [System.IO.Pipes.PipeOptions]::Asynchronous)`,
    `$casesPath = ${psLiteral(path.join(fixturePath, 'cases.json'))}`,
    `$readyPath = ${psLiteral(path.join(fixturePath, 'ready.json'))}`,
    `$donePath = ${psLiteral(path.join(fixturePath, 'done.json'))}`,
    `$requestsPath = ${psLiteral(path.join(fixturePath, 'requests.json'))}`,
    `$responsesPath = ${psLiteral(path.join(fixturePath, 'responses.json'))}`,
    '$cases = [IO.File]::ReadAllText($casesPath, [Text.Encoding]::UTF8) | ConvertFrom-Json',
    'if ($cases -isnot [array]) { $cases = @($cases) }',
    '[Console]::Out.WriteLine(\'SERVER_READY\')',
    '$utf8 = New-Object System.Text.UTF8Encoding($false)',
    '$strictUtf8 = New-Object System.Text.UTF8Encoding($false, $true)',
    '$writer = $null',
    '$reader = $null',
    '$actual = New-Object System.Collections.ArrayList',
    '$responses = New-Object System.Collections.ArrayList',
    '$caseIndex = 0',
    '[IO.File]::WriteAllText($readyPath, \'{}\', (New-Object System.Text.UTF8Encoding($false)))',
    'try {',
    '  foreach ($case in $cases) {',
    '    $connect = $server.WaitForConnectionAsync()',
    '    if (-not $connect.Wait(30000)) { throw \'Server timed out waiting for the test client\' }',
    '    [void]$connect.Result',
    '    $reader = New-Object System.IO.StreamReader($server, $strictUtf8, $true, 4096, $true)',
    '    $read = $reader.ReadLineAsync()',
    '    if (-not $read.Wait(30000)) { throw \'Server timed out reading a request\' }',
    '    if (-not $read.Result) { throw \'Client closed the pipe before sending a request\' }',
    '    $requestLine = $read.Result + "`n"',
    '    $request = $requestLine | ConvertFrom-Json',
    '    [void]$actual.Add([ordered]@{ name = $case.name; line = $requestLine; request = $request })',
    '    $writer = New-Object System.IO.StreamWriter($server, $utf8, 4096, $true)',
    '    $writer.NewLine = "`n"',
    '    $closeWithoutNewline = $false',
    '    switch ($case.reply) {',
    "      'success' { $response = [ordered]@{ protocol = 1; id = $request.id; ok = $true; result = [ordered]@{ tool = $case.name; request_id = $request.id } } }",
    "      'toggle_state' { $response = [ordered]@{ protocol = 1; id = $request.id; ok = $true; result = [ordered]@{ mod = [ordered]@{ hands_enabled = [bool]$case.handsEnabled } } } }",
    "      'agent_error' { $response = [ordered]@{ protocol = 1; id = $request.id; ok = $false; error = [ordered]@{ code = 'AGENT_REJECTED'; message = 'Structured agent refusal' } } }",
    "      'wrong_id' { $response = [ordered]@{ protocol = 1; id = [Guid]::NewGuid().ToString(); ok = $true; result = [ordered]@{} } }",
    "      'oversized' { $response = [ordered]@{ protocol = 1; id = $request.id; ok = $true; result = [ordered]@{ padding = ('x' * 1048576) } } }",
    "      'closed_without_newline' { $response = [ordered]@{ protocol = 1; id = $request.id; ok = $true; result = [ordered]@{} }; $closeWithoutNewline = $true }",
    '      default { throw "Unknown server case: $($case.reply)" }',
    '    }',
    '    $responseJson = $response | ConvertTo-Json -Depth 20 -Compress',
    '    if ($closeWithoutNewline) { $writer.Write($responseJson) } else { $writer.WriteLine($responseJson) }',
    '    $writer.Flush()',
    '    $responseLine = $responseJson',
    '    if (-not $closeWithoutNewline) { $responseLine = $responseLine + "`n" }',
    '    [void]$responses.Add([ordered]@{ name = $case.name; reply = $case.reply; request_id = $request.id; line = $responseLine; newline = (-not $closeWithoutNewline); json = $responseJson })',
    '    [Console]::Out.WriteLine((\'SERVER_RESPONSE:\' + $caseIndex))',
    '    try { $server.WaitForPipeDrain() } catch [System.IO.IOException] { } catch [System.ObjectDisposedException] { }',
    '    if ($null -ne $writer) { try { $writer.Dispose() } catch { }; $writer = $null }',
    '    if ($null -ne $reader) { try { $reader.Dispose() } catch { }; $reader = $null }',
    '    try { $server.Disconnect() } catch [System.IO.IOException] { } catch [System.ObjectDisposedException] { }',
    '    [Console]::Out.WriteLine((\'SERVER_DRAINED:\' + $caseIndex))',
    '    $caseIndex++',
    '  }',
    '  [IO.File]::WriteAllText($requestsPath, (ConvertTo-Json -InputObject $actual -Depth 20 -Compress), (New-Object System.Text.UTF8Encoding($false)))',
    '  [IO.File]::WriteAllText($responsesPath, (ConvertTo-Json -InputObject $responses -Depth 20 -Compress), (New-Object System.Text.UTF8Encoding($false)))',
    '  [IO.File]::WriteAllText($donePath, \'{}\', (New-Object System.Text.UTF8Encoding($false)))',
    '} finally {',
    '  if ($null -ne $writer) { try { $writer.Dispose() } catch { } }',
    '  if ($null -ne $reader) { try { $reader.Dispose() } catch { } }',
    '  if ($null -ne $server) { try { $server.Dispose() } catch { } }',
    '}',
  ].join('\n');
  assert.match(serverSource, /\$response \| ConvertTo-Json -Depth 20 -Compress/);
  assert.doesNotMatch(serverSource, /\$writer\.WriteLine\(\$response\)/);
  fs.writeFileSync(serverPath, serverSource, { encoding: 'utf8', flag: 'wx' });

  // Keep production process validation real: the client itself is the handshake
  // PID and AllowedExe is its live process.Path, never a staged executable.
  const clientSource = [
    "$ErrorActionPreference = 'Stop'",
    'Set-StrictMode -Version 2.0',
    `. ${psLiteral(derivedPath)} -RequestBase64 'e30='`,
    `$HandshakePath = ${psLiteral(handshakePath)}`,
    '$clientProcess = Get-Process -Id $PID -ErrorAction Stop',
    '$AllowedExe = $clientProcess.Path',
    '$ConnectTimeoutMs = 3000',
    '$IpcTimeoutMs = 10000',
    '$parameters = @{ tool = [string]$env:MAGICKA_IPC_TEST_TOOL }',
    '$parameters.arguments = $env:MAGICKA_IPC_TEST_ARGUMENTS | ConvertFrom-Json',
    '$spec = Get-SemanticSpec @parameters',
    '$templateHandshake = [IO.File]::ReadAllText($HandshakePath, [Text.Encoding]::UTF8) | ConvertFrom-Json',
    '$clientHandshake = [ordered]@{',
    '  protocol = 1',
    '  pid = $clientProcess.Id',
    '  pipe = $templateHandshake.pipe',
    '  token = $templateHandshake.token',
    '  executable = $AllowedExe',
    "  started_utc = $clientProcess.StartTime.ToUniversalTime().ToString('o', [Globalization.CultureInfo]::InvariantCulture)",
    '}',
    '[IO.File]::WriteAllText($HandshakePath, (ConvertTo-Json -InputObject $clientHandshake -Compress), (New-Object System.Text.UTF8Encoding($false)))',
    '$result = $null',
    '$exitCode = 0',
    'try {',
    '  $handshake = Get-ValidatedHandshake',
    "  if ($parameters.tool -eq 'game_toggle_hands' -and -not $spec.params.Contains('enabled')) {",
    '    $state = Get-StateResult -Handshake $handshake',
    '    if ($null -eq $state.mod -or $state.mod.hands_enabled -isnot [bool]) { throw \'Fixture requires state.mod.hands_enabled boolean\' }',
    "    $spec.params['enabled'] = -not $state.mod.hands_enabled",
    '  }',
    '  $response = Send-SemanticIpc -Handshake $handshake -Method $spec.method -Params $spec.params -RequestId ([Guid]::NewGuid().ToString())',
    '  if ($response.ok) {',
    '    $result = New-SemanticSuccess -Result $response.result',
    '  } else {',
    '    $result = [ordered]@{ ok = $false; code = [string]$response.error.code; message = [string]$response.error.message }',
    '    $exitCode = 1',
    '  }',
    '} catch {',
    '  $result = [ordered]@{ ok = $false; code = Get-ToolErrorCode -Exception $_.Exception; message = $_.Exception.Message }',
    '  $exitCode = 1',
    '}',
    'Write-JsonResult -Value $result',
    'exit $exitCode',
  ].join('\n');
  fs.writeFileSync(path.join(fixturePath, 'client.ps1'), clientSource, { encoding: 'utf8', flag: 'wx' });
  return { fixturePath, pipe, token, handshakePath, derivedPath, serverPath, handshake };
}

function parseBackendOutput(stdout) {
  assert.equal(stdout.startsWith('\uFEFF'), false, 'Backend stdout must not contain a BOM');
  assert.ok(stdout.endsWith('\n'), `Backend stdout must end with one line terminator: ${JSON.stringify(stdout)}`);
  let line = stdout.slice(0, -1);
  if (line.endsWith('\r')) line = line.slice(0, -1);
  assert.ok(line.length > 0, 'Backend stdout JSON line must not be empty');
  assert.ok(!line.includes('\n') && !line.includes('\r'), `Backend stdout must contain exactly one JSON line: ${JSON.stringify(stdout)}`);
  return JSON.parse(line);
}

function runBackend(tool, argumentsValue) {
  const request = Buffer.from(JSON.stringify({ version: 1, tool, arguments: argumentsValue }), 'utf8').toString('base64');
  return spawnSync(POWERSHELL, [
    '-NoLogo', '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass',
    '-File', BACKEND, '-RequestBase64', request,
  ], { cwd: __dirname, encoding: 'utf8', env: environment, windowsHide: true, timeout: CHILD_TIMEOUT_MS });
}

const mappingCases = [
  { name: 'game_state', args: {}, method: 'state', params: {}, reply: 'success' },
  { name: 'game_events', args: { limit: 17 }, method: 'events', params: { limit: 17 }, reply: 'success' },
  { name: 'game_events', args: { limit: 9, types: ['custom.event', 'combat'] }, method: 'events', params: { limit: 9, types: ['custom.event', 'combat'] }, reply: 'success' },
  { name: 'game_events', args: { types: ['custom.event'] }, method: 'events', params: { types: ['custom.event'] }, reply: 'success' },
  { name: 'game_move', args: { forward: 0.75, strafe: -0.25, duration_ms: 321 }, method: 'action', params: { type: 'move', forward: 0.75, strafe: -0.25, duration_ms: 321 }, reply: 'success' },
  { name: 'game_look', args: { yaw_delta_degrees: -12.5, pitch_delta_degrees: 3 }, method: 'action', params: { type: 'look', yaw_delta_degrees: -12.5, pitch_delta_degrees: 3 }, reply: 'success' },
  { name: 'game_jump', args: {}, method: 'action', params: { type: 'jump' }, reply: 'success' },
  { name: 'game_startup_continue', args: {}, method: 'action', params: { type: 'startup_continue' }, reply: 'success' },
  ...MENU_DIRECTIONS.map((direction) => ({
    name: 'game_menu_input', args: { direction }, method: 'action',
    params: { type: 'menu_input', direction }, reply: 'success',
  })),
  ...DIALOG_DIRECTIONS.map((direction) => ({
    name: 'game_dialog_input', args: { direction }, method: 'action',
    params: { type: 'dialog_input', direction }, reply: 'success',
  })),
  ...PAUSE_DIRECTIONS.map((direction) => ({
    name: 'game_pause_input', args: { direction }, method: 'action',
    params: { type: 'pause_input', direction }, reply: 'success',
  })),
  { name: 'game_skip_cutscene', args: {}, method: 'action', params: { type: 'skip_cutscene' }, reply: 'success' },
  { name: 'game_load_scene', args: { scene: 'wc_s3', area: 'start2' }, method: 'action', params: { type: 'load_scene', scene: 'wc_s3', area: 'start2' }, reply: 'success' },
  { name: 'game_conjure', args: { element: 'lightning' }, method: 'action', params: { type: 'conjure', element: 'lightning' }, reply: 'success' },
  { name: 'game_cast', args: { elements: ['life', 'shield', 'arcane'], mode: 'magick' }, method: 'action', params: { type: 'cast_spell', elements: ['life', 'shield', 'arcane'], mode: 'magick' }, reply: 'success' },
  { name: 'game_combat', args: { button: 'area', pressed: false }, method: 'action', params: { type: 'combat_button', button: 'area', pressed: false }, reply: 'success' },
  { name: 'game_interact', args: {}, method: 'action', params: { type: 'interact' }, reply: 'success' },
  { name: 'game_toggle_hands', args: {}, method: 'action', params: { type: 'set_hands', enabled: false }, reply: 'success', toggle: true, handsEnabled: true },
  { name: 'game_toggle_hands', args: {}, method: 'action', params: { type: 'set_hands', enabled: true }, reply: 'success', toggle: true, handsEnabled: false },
  { name: 'game_toggle_hands', args: { enabled: true }, method: 'action', params: { type: 'set_hands', enabled: true }, reply: 'success' },
  { name: 'game_set_enabled', args: { enabled: false }, method: 'action', params: { type: 'set_enabled', enabled: false }, reply: 'success' },
  { name: 'game_render_probe', args: {}, method: 'action', params: { type: 'render_probe' }, reply: 'success' },
  { name: 'game_conjure', args: { element: 'fire' }, method: 'action', params: { type: 'conjure', element: 'fire' }, reply: 'agent_error' },
  { name: 'game_state', args: {}, method: 'state', params: {}, reply: 'wrong_id' },
  { name: 'game_state', args: {}, method: 'state', params: {}, reply: 'oversized' },
  { name: 'game_state', args: {}, method: 'state', params: {}, reply: 'closed_without_newline' },
];

const invalidArgumentCases = [
  { name: 'game_move', args: { forward: 2, strafe: 0, duration_ms: 1 } },
  { name: 'game_startup_continue', args: { times: 4 } },
  { name: 'game_menu_input', args: {} },
  { name: 'game_menu_input', args: { direction: 'diagonal' } },
  { name: 'game_menu_input', args: { direction: 'CONFIRM' } },
  { name: 'game_menu_input', args: { direction: 1 } },
  { name: 'game_menu_input', args: { direction: 'confirm', extra: true } },
  { name: 'game_dialog_input', args: {} },
  { name: 'game_dialog_input', args: { direction: 'diagonal' } },
  { name: 'game_dialog_input', args: { direction: 'CONFIRM' } },
  { name: 'game_pause_input', args: {} },
  { name: 'game_pause_input', args: { direction: 'resume' } },
  { name: 'game_pause_input', args: { direction: 'TOGGLE' } },
  { name: 'game_skip_cutscene', args: { times: 2 } },
  { name: 'game_render_probe', args: { width: 320 } },
  { name: 'game_load_scene', args: { scene: '../wc_s3', area: 'start0' } },
  { name: 'game_load_scene', args: { scene: 'wc_s3' } },
  { name: 'game_events', args: { limit: 1.5 } },
  { name: 'game_events', args: { types: [] } },
  { name: 'game_events', args: { types: [1] } },
  { name: 'game_events', args: { types: ['same', 'same'] } },
  { name: 'game_events', args: { types: ['x'.repeat(65)] } },
  { name: 'game_events', args: { types: Array(33).fill('move') } },
];

function expectedRequests() {
  const expected = [];
  for (const testCase of mappingCases) {
    if (testCase.toggle) {
      expected.push({
        name: 'game_toggle_hands', method: 'state', params: {}, reply: 'toggle_state', handsEnabled: testCase.handsEnabled,
      });
    }
    expected.push({ name: testCase.name, method: testCase.method, params: testCase.params, reply: testCase.reply });
  }
  return expected.map((item, index) => ({ ...item, index, protocol: 1 }));
}

async function launchSession(fixture) {
  const casesPath = path.join(fixture.fixturePath, 'cases.json');
  fs.writeFileSync(casesPath, JSON.stringify(expectedRequests()), { encoding: 'utf8', flag: 'wx' });
  const readyPath = path.join(fixture.fixturePath, 'ready.json');
  const server = startChild(psArguments(`& ${psLiteral(fixture.serverPath)}`), 'named-pipe server');
  await waitFor(server, () => fs.existsSync(readyPath) && server.stdout.includes('SERVER_READY'), 'the named-pipe server to be ready');
  return { server };
}

function runClient(fixture, testCase) {
  const script = [
    `$env:MAGICKA_IPC_TEST_TOOL = ${psLiteral(testCase.name)}`,
    `$env:MAGICKA_IPC_TEST_ARGUMENTS = ${psLiteral(JSON.stringify(testCase.args || {}))}`,
    `& ${psLiteral(path.join(fixture.fixturePath, 'client.ps1'))}`,
  ].join('; ');
  return startChild(psArguments(script), `client:${testCase.name}:${testCase.reply}`);
}

async function collectClient(record, testCase) {
  let timer;
  try {
    return await Promise.race([
      record.closePromise,
      new Promise((_, reject) => {
        timer = setTimeout(() => reject(new Error(`Client timed out: ${testCase.name}/${testCase.reply}`)), REQUEST_TIMEOUT_MS);
      }),
    ]);
  } finally {
    clearTimeout(timer);
  }
}

async function testInvalidArgumentsBeforeConnect() {
  const direct = runBackend('game_move', { forward: 2, strafe: 0, duration_ms: 1 });
  assert.ifError(direct.error);
  assert.equal(direct.status, 1);
  assert.equal(direct.stderr, '');
  const directFailure = parseBackendOutput(direct.stdout);
  assert.equal(directFailure.ok, false);
  assert.equal(directFailure.code, 'INVALID_ARGUMENT');

  const fixturePath = fs.mkdtempSync(path.join(TEMP_DRIVE, 'magicka-invalid-args-'));
  temporaryPaths.add(fixturePath);
  const token = crypto.randomBytes(32).toString('hex');
  const fakeHandshake = path.join(fixturePath, 'handshake.json');
  const handshake = {
    protocol: 1, pid: process.pid, pipe: `magicka_must_not_connect_${process.pid}_${crypto.randomBytes(8).toString('hex')}`,
    token, executable: process.execPath, started_utc: approximateProcessStart(),
  };
  fs.writeFileSync(fakeHandshake, JSON.stringify(handshake), { encoding: 'utf8', flag: 'wx' });
  const source = fs.readFileSync(BACKEND, 'utf8');
  const definitions = source.slice(0, source.indexOf('\n$result = $null'));
  const prefixPath = path.join(fixturePath, 'prefix.ps1');
  fs.writeFileSync(prefixPath, definitions, { encoding: 'utf8', flag: 'wx' });
  const script = [
    `. ${psLiteral(prefixPath)} -RequestBase64 'e30='`,
    `$HandshakePath = ${psLiteral(fakeHandshake)}`,
    '$ConnectTimeoutMs = 100',
    '$cases = $env:MAGICKA_IPC_TEST_ARGUMENTS | ConvertFrom-Json',
    '$outcomes = New-Object System.Collections.ArrayList',
    'foreach ($case in $cases) {',
    '  try {',
    '    $null = Get-SemanticSpec -Tool $case.name -Arguments $case.args',
    '    [void]$outcomes.Add([ordered]@{ name = $case.name; ok = $true; code = $null })',
    '  } catch {',
    '    [void]$outcomes.Add([ordered]@{ name = $case.name; ok = $false; code = Get-ToolErrorCode -Exception $_.Exception })',
    '  }',
    '}',
    'Write-JsonResult -Value ([ordered]@{ cases = @($outcomes) })',
    'if (@($outcomes | Where-Object { $_.ok }).Count -gt 0) { exit 2 }',
  ].join('\n');
  const result = spawnSync(POWERSHELL, psArguments(script), {
    encoding: 'utf8', env: { ...environment, MAGICKA_IPC_TEST_ARGUMENTS: JSON.stringify(invalidArgumentCases) },
    windowsHide: true, timeout: CHILD_TIMEOUT_MS,
  });
  assert.ifError(result.error);
  assert.equal(result.status, 0, result.stderr || result.stdout);
  assert.equal(result.stderr, '');
  const payload = parseBackendOutput(result.stdout);
  assert.equal(payload.cases.length, invalidArgumentCases.length);
  for (let index = 0; index < payload.cases.length; index += 1) {
    assert.equal(payload.cases[index].name, invalidArgumentCases[index].name);
    assert.equal(payload.cases[index].ok, false);
    assert.equal(payload.cases[index].code, 'INVALID_ARGUMENT');
  }
  assert.equal(result.stdout.includes(token), false);
  assert.equal(result.stderr.includes(token), false);
  results.push(`${invalidArgumentCases.length} invalid argument cases rejected before handshake/connect`);
}

async function testHandshakeValidation() {
  const fixturePath = fs.mkdtempSync(path.join(TEMP_DRIVE, 'magicka-handshake-validation-'));
  temporaryPaths.add(fixturePath);
  const source = fs.readFileSync(BACKEND, 'utf8');
  const definitions = source.slice(0, source.indexOf('\n$result = $null'));
  const prefixPath = path.join(fixturePath, 'prefix.ps1');
  const handshakePath = path.join(fixturePath, 'handshake.json');
  const token = 'a'.repeat(64);
  fs.writeFileSync(prefixPath, definitions, { encoding: 'utf8', flag: 'wx' });
  const script = [
    '. ' + psLiteral(prefixPath) + " -RequestBase64 'e30='",
    `$HandshakePath = ${psLiteral(handshakePath)}`,
    '$process = Get-Process -Id $PID -ErrorAction Stop',
    '$realExe = $process.Path',
    '$realStart = $process.StartTime.ToUniversalTime()',
    '$AllowedExe = $realExe',
    '$outcomes = New-Object System.Collections.ArrayList',
    'function New-TestHandshake {',
    '  return [ordered]@{ protocol = 1; pid = $PID; pipe = \'magicka_handshake_validation\'; token = \'' + token + '\'; executable = $realExe; started_utc = $realStart.ToString(\'o\', [Globalization.CultureInfo]::InvariantCulture) }',
    '}',
    'function Save-TestHandshake($Value) {',
    '  [IO.File]::WriteAllText($HandshakePath, (ConvertTo-Json -InputObject $Value -Compress), (New-Object System.Text.UTF8Encoding($false)))',
    '}',
    'function Invoke-CurrentHandshakeCase($Name) {',
    '  try {',
    '    $null = Get-ValidatedHandshake',
    '    return [ordered]@{ name = $Name; ok = $true; code = $null }',
    '  } catch {',
    '    return [ordered]@{ name = $Name; ok = $false; code = Get-ToolErrorCode -Exception $_.Exception }',
    '  }',
    '}',
    'function Invoke-TestHandshakeCase($Name, $Value, $Exe = $null) {',
    '  if ($null -eq $Exe) { $Exe = $realExe }',
    '  $script:AllowedExe = $Exe',
    '  Save-TestHandshake $Value',
    '  return Invoke-CurrentHandshakeCase $Name',
    '}',
    '$valid = New-TestHandshake',
    '[void]$outcomes.Add((Invoke-TestHandshakeCase \'exact_pid_path_and_start\' $valid))',
    '$withinTolerance = New-TestHandshake',
    '$withinTolerance.started_utc = $realStart.AddSeconds(4).ToString(\'o\', [Globalization.CultureInfo]::InvariantCulture)',
    '[void]$outcomes.Add((Invoke-TestHandshakeCase \'within_start_tolerance\' $withinTolerance))',
    '$stale = New-TestHandshake',
    '$stale.started_utc = $realStart.AddSeconds(-60).ToString(\'o\', [Globalization.CultureInfo]::InvariantCulture)',
    '[void]$outcomes.Add((Invoke-TestHandshakeCase \'stale_start\' $stale))',
    '$badTimestamp = New-TestHandshake',
    '$badTimestamp.started_utc = \'not-a-timestamp\'',
    '[void]$outcomes.Add((Invoke-TestHandshakeCase \'invalid_timestamp\' $badTimestamp))',
    '$badExecutable = New-TestHandshake',
    '$badExecutable.executable = $realExe + \'.other\'',
    '[void]$outcomes.Add((Invoke-TestHandshakeCase \'executable_mismatch\' $badExecutable))',
    '$wrongProcessPath = New-TestHandshake',
    '$wrongProcessPath.executable = $realExe + \'.allowed\'',
    '[void]$outcomes.Add((Invoke-TestHandshakeCase \'process_path_mismatch\' $wrongProcessPath $wrongProcessPath.executable))',
    '$unknownPid = New-TestHandshake',
    '$unknownPid.pid = 2147483647',
    '[void]$outcomes.Add((Invoke-TestHandshakeCase \'unknown_pid\' $unknownPid))',
    '$script:AllowedExe = $realExe',
    '[IO.File]::WriteAllText($HandshakePath, \'{\', (New-Object System.Text.UTF8Encoding($false)))',
    '[void]$outcomes.Add((Invoke-CurrentHandshakeCase \'malformed_json\'))',
    '[IO.File]::WriteAllBytes($HandshakePath, [byte[]](0xff, 0xfe, 0x00))',
    '[void]$outcomes.Add((Invoke-CurrentHandshakeCase \'invalid_utf8\'))',
    'Save-TestHandshake $valid',
    '$lock = [IO.File]::Open($HandshakePath, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)',
    'try { [void]$outcomes.Add((Invoke-CurrentHandshakeCase \'locked_read\')) } finally { $lock.Dispose() }',
    'Write-JsonResult -Value ([ordered]@{ cases = @($outcomes) })',
  ].join('\n');
  const execution = spawnSync(POWERSHELL, psArguments(script), {
    encoding: 'utf8', env: environment, windowsHide: true, timeout: CHILD_TIMEOUT_MS,
  });
  assert.ifError(execution.error);
  assert.equal(execution.status, 0, execution.stderr || execution.stdout);
  assert.equal(execution.stderr, '');
  assert.equal(execution.stdout.includes(token), false);
  const payload = parseBackendOutput(execution.stdout);
  const expected = new Map([
    ['exact_pid_path_and_start', [true, null]],
    ['within_start_tolerance', [true, null]],
    ['stale_start', [false, 'HANDSHAKE_INVALID']],
    ['invalid_timestamp', [false, 'HANDSHAKE_INVALID']],
    ['executable_mismatch', [false, 'HANDSHAKE_INVALID']],
    ['process_path_mismatch', [false, 'GAME_NOT_RUNNING']],
    ['unknown_pid', [false, 'GAME_NOT_RUNNING']],
    ['malformed_json', [false, 'HANDSHAKE_INVALID']],
    ['invalid_utf8', [false, 'HANDSHAKE_INVALID']],
    ['locked_read', [false, 'HANDSHAKE_INVALID']],
  ]);
  assert.equal(payload.cases.length, expected.size);
  for (const item of payload.cases) {
    assert.ok(expected.has(item.name), `Unexpected handshake case ${item.name}`);
    assert.deepEqual([item.ok, item.code], expected.get(item.name), item.name);
  }
  results.push('handshake PID/path/start-time validation and structured read errors');
}

function assertTransportRequests(actual, fixture) {
  const expected = expectedRequests();
  assert.equal(actual.length, expected.length, 'The server must receive every expected request and no extras');
  for (let index = 0; index < actual.length; index += 1) {
    const request = actual[index].request;
    const wanted = expected[index];
    assert.equal(actual[index].name, wanted.name, `Request ${index}: fixture case name`);
    assert.ok(actual[index].line.endsWith('\n'), `Request ${index}: LF-terminated request line`);
    assert.equal(actual[index].line.includes('\r'), false, `Request ${index}: request must not contain CR`);
    assert.equal(actual[index].line.slice(0, -1).includes('\n'), false, `Request ${index}: exactly one request line`);
    assert.equal(request.protocol, 1, `Request ${index}: protocol`);
    assert.equal(request.token, fixture.token, `Request ${index}: exact token`);
    assert.match(request.id, /^[0-9a-fA-F-]{36}$/, `Request ${index}: nonempty request id`);
    assert.equal(request.method, wanted.method, `Request ${index}: ${wanted.name} method`);
    assert.deepEqual(request.params, wanted.params, `Request ${index}: ${wanted.name} params mapping`);
    if (wanted.method === 'action') {
      assert.equal(typeof request.params.type, 'string', `Request ${index}: canonical params.type`);
      assert.equal(Object.prototype.hasOwnProperty.call(request.params, 'action'), false, `Request ${index}: no legacy params.action`);
      assert.equal(Object.prototype.hasOwnProperty.call(request.params, 'method'), false, `Request ${index}: no params.method`);
    }
  }
}

function assertServerResponses(responses, fixture) {
  const expected = expectedRequests();
  assert.equal(responses.length, expected.length, 'The server must record every response');
  for (let index = 0; index < responses.length; index += 1) {
    const response = responses[index];
    const wanted = expected[index];
    assert.equal(response.name, wanted.name, `Response ${index}: case name`);
    assert.equal(response.reply, wanted.reply, `Response ${index}: reply kind`);
    assert.equal(typeof response.request_id, 'string');
    assert.equal(response.line.includes(fixture.token), false, `Response ${index}: token must not be echoed`);
    if (wanted.reply === 'closed_without_newline') {
      assert.equal(response.newline, false);
      assert.equal(response.line.endsWith('\n'), false);
      assert.equal(response.line, response.json);
    } else {
      assert.equal(response.newline, true);
      assert.ok(response.line.endsWith('\n'), `Response ${index}: LF-terminated JSON`);
      assert.equal(response.line.includes('\r'), false, `Response ${index}: response must not contain CR`);
      assert.equal(response.line.slice(0, -1).includes('\n'), false, `Response ${index}: exactly one response line`);
      assert.equal(response.line, `${response.json}\n`);
    }
    const envelope = JSON.parse(response.json);
    assert.equal(envelope.protocol, 1, `Response ${index}: protocol`);
    if (wanted.reply === 'wrong_id') {
      assert.notEqual(envelope.id, response.request_id);
    } else {
      assert.equal(envelope.id, response.request_id, `Response ${index}: matching id`);
    }
    if (wanted.reply === 'agent_error') {
      assert.equal(envelope.ok, false);
      assert.equal(envelope.error.code, 'AGENT_REJECTED');
      assert.equal(envelope.error.message, 'Structured agent refusal');
    } else {
      assert.equal(envelope.ok, true);
      assert.ok(envelope.result && typeof envelope.result === 'object');
    }
    if (wanted.reply === 'toggle_state') {
      assert.equal(envelope.result.mod.hands_enabled, wanted.handsEnabled);
    }
    if (wanted.reply === 'oversized') {
      assert.ok(envelope.result.padding.length >= 1024 * 1024);
    }
  }
}

function assertClientOutcome(outcome, testCase, fixture) {
  assert.equal(outcome.signal, null, `${testCase.name}/${testCase.reply}: unexpected signal ${outcome.signal}`);
  assert.equal(outcome.stderr, '', `${testCase.name}/${testCase.reply}: stderr must be empty`);
  assert.equal(outcome.stdout.includes(fixture.token), false, `${testCase.name}/${testCase.reply}: token leaked to stdout`);
  assert.equal(outcome.stderr.includes(fixture.token), false, `${testCase.name}/${testCase.reply}: token leaked to stderr`);
  const payload = parseBackendOutput(outcome.stdout);
  const success = testCase.reply === 'success' || testCase.reply === 'toggle_state';
  assert.equal(outcome.code, success ? 0 : 1, `${testCase.name}/${testCase.reply}: exit code`);
  assert.equal(payload.ok, success, `${testCase.name}/${testCase.reply}: response ok`);
  if (success) {
    assert.ok(payload.result && typeof payload.result === 'object', 'Successful response must contain result');
  } else if (testCase.reply === 'agent_error') {
    assert.equal(payload.code, 'AGENT_REJECTED');
    assert.equal(payload.message, 'Structured agent refusal');
  } else {
    assert.equal(payload.code, 'IPC_PROTOCOL_ERROR');
    assert.equal(typeof payload.message, 'string');
    if (testCase.reply === 'oversized') assert.match(payload.message, /1 MiB safety limit/);
    if (testCase.reply === 'closed_without_newline') assert.match(payload.message, /closed the pipe without a newline/);
  }
  return payload;
}

async function main() {
  checkEnvironment();
  const originalHash = inspectStagedState();
  trace('staged state checked');
  results.push('game absent; staged handshake absent; direct backend returned GAME_NOT_RUNNING');
  const fixture = createFixture();
  trace('fixture created', fixture.fixturePath);
  const { server } = await launchSession(fixture);
  trace('server ready');
  try {
    let requestIndex = 0;
    for (const testCase of mappingCases) {
      trace('start client', testCase.name, testCase.reply);
      const client = runClient(fixture, testCase);
      const outcome = await collectClient(client, testCase);
      trace('client closed', testCase.name, testCase.reply, outcome.code, outcome.stderr.length);
      assertClientOutcome(outcome, testCase, fixture);
      requestIndex += testCase.toggle ? 2 : 1;
      trace('wait for drain', requestIndex - 1);
      await waitFor(server, () => server.stdout.includes(`SERVER_DRAINED:${requestIndex - 1}`), 'the pipe session to drain');
      trace('session drained', requestIndex - 1);
      results.push(`${testCase.name}${testCase.toggle ? ' (state + inverse set_hands)' : `/${testCase.reply}`}`);
    }
    await waitFor(server, () => fs.existsSync(path.join(fixture.fixturePath, 'done.json')), 'the named-pipe server to finish');
    const serverOutcome = await server.closePromise;
    assert.equal(serverOutcome.code, 0, serverOutcome.stderr || serverOutcome.stdout);
    assert.equal(serverOutcome.stderr, '');
    assert.match(serverOutcome.stdout, /^SERVER_READY\r?\n/);
    const actual = JSON.parse(fs.readFileSync(path.join(fixture.fixturePath, 'requests.json'), 'utf8'));
    const responses = JSON.parse(fs.readFileSync(path.join(fixture.fixturePath, 'responses.json'), 'utf8'));
    assertTransportRequests(actual, fixture);
    assertServerResponses(responses, fixture);
  } finally {
    if (children.has(server)) terminateChild(server);
    await server.closePromise;
  }
  await testInvalidArgumentsBeforeConnect();
  trace('invalid argument checks passed');
  await testHandshakeValidation();
  trace('handshake checks passed');
  assert.equal(crypto.createHash('sha256').update(fs.readFileSync(BACKEND)).digest('hex'), originalHash, 'Production backend changed during the test');
  assert.equal(fs.existsSync(STAGED_HANDSHAKE), false, 'The staged handshake was created or changed');
  console.log(`PASS: ${results.length} real named-pipe IPC and validation checks; no network sockets, game, staged exe substitution, or production hooks.`);
  console.log(`PASS: ${new Set(mappingCases.map((item) => item.name)).size} tools, canonical params.type, LF JSON, token secrecy, response limits, protocol failures, and pre-connect validation.`);
}

main().catch((error) => {
  console.error(error.stack || error.message);
  for (const record of childRecords) {
    console.error(`[${record.label} stdout] ${record.stdout}`);
    console.error(`[${record.label} stderr] ${record.stderr}`);
  }
  process.exitCode = 1;
}).finally(async () => {
  trace('cleanup started');
  for (const record of childRecords) terminateChild(record);
  await Promise.all(childRecords.map((record) => record.closePromise));
  trace('children closed');
  for (const target of [...temporaryPaths].reverse()) {
    try { fs.rmSync(target, { recursive: true, force: true }); } catch { /* best-effort cleanup */ }
  }
  trace('cleanup finished');
});
