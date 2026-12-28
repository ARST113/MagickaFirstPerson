'use strict';

const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const readline = require('node:readline');
const { spawn, spawnSync } = require('node:child_process');

const directory = __dirname;
const serverPath = path.join(directory, 'server.js');
const backendPath = path.join(directory, 'bridge.ps1');
const powershellPath = path.join(
  process.env.SystemRoot || 'C:\\Windows',
  'System32', 'WindowsPowerShell', 'v1.0', 'powershell.exe',
);
const expectedPath = 'D:\\SteamLibrary\\steamapps\\common\\Magicka\\FirstPersonMod\\dist\\manual_test_20261128_01\\game_test\\Magicka.exe';
const expectedLaunchScript = 'D:\\SteamLibrary\\steamapps\\common\\Magicka\\FirstPersonMod\\dist\\manual_test_20261128_01\\Launch-Preview.ps1';
const expectedTools = [
  'game_launch', 'game_status', 'game_windows', 'game_focus', 'game_screenshot',
  'game_click', 'game_key', 'game_mouse_move', 'game_audio', 'game_wait', 'game_close',
  'game_state', 'game_events', 'game_move', 'game_look', 'game_jump', 'game_startup_continue',
  'game_menu_input', 'game_dialog_input', 'game_pause_input', 'game_skip_cutscene', 'game_load_scene',
  'game_conjure', 'game_cast', 'game_combat', 'game_interact',
  'game_toggle_hands', 'game_set_enabled', 'game_render_probe',
];
const tempDirectory = path.join(directory, '.tmp');
fs.mkdirSync(tempDirectory, { recursive: true });
const childEnvironment = {
  ...process.env,
  TMP: tempDirectory,
  TEMP: tempDirectory,
  TMPDIR: tempDirectory,
};
const backendSource = fs.readFileSync(backendPath, 'utf8');
const serverSource = fs.readFileSync(serverPath, 'utf8');

function runSyntaxAndSafetyChecks() {
  for (const file of [serverPath, path.join(directory, 'test.js')]) {
    const result = spawnSync(process.execPath, ['--check', file], { encoding: 'utf8', env: childEnvironment });
    assert.equal(result.status, 0, `node --check failed for ${file}: ${result.stderr || result.stdout}`);
  }
  console.log('PASS: node --check server.js and test.js.');

  assert.ok(backendSource.includes(`$LaunchScript = '${expectedLaunchScript}'`), 'launcher path must stay fixed');
  assert.match(backendSource, /\$LaunchProfile = 'primary'/);
  const settleMatch = backendSource.match(/\$LaunchSettleSeconds = (\d+)/);
  assert.ok(settleMatch, 'settle seconds must be fixed');
  assert.ok(Number(settleMatch[1]) <= 20, 'settle must not exceed 20 seconds');
  const launchStart = backendSource.indexOf('function Invoke-Launch {');
  const launchEnd = backendSource.indexOf('\nfunction Invoke-BridgeTool', launchStart);
  assert.ok(launchStart >= 0 && launchEnd > launchStart, 'Invoke-Launch must exist');
  const launchBody = backendSource.slice(launchStart, launchEnd);
  assert.doesNotMatch(launchBody, /\$Arguments|Get-StringArrayArgument/);
  assert.doesNotMatch(launchBody, /Start-Process\s+-FilePath\s+\$AllowedExe/);
  assert.match(launchBody, /Start-Process\s+-FilePath\s+\$PowerShellPath/);
  assert.doesNotMatch(launchBody, /-UseShellExecute/);
  assert.match(launchBody, /-RedirectStandardOutput\s+\$launcherStdoutPath/);
  assert.match(launchBody, /'-File',\s*\$LaunchScript/);
  assert.match(launchBody, /'-Profile',\s*\$LaunchProfile/);
  assert.match(launchBody, /WaitForExit\(45000\)/);
  assert.match(launchBody, /\$launcher\.ExitCode/);
  assert.match(launchBody, /Resolve-GameProcess\s+-ProcessId\s+\$launchedPid/);
  assert.match(launchBody, /Invoke-Status\s+-ProcessId\s+\$launchedPid/);
  assert.match(launchBody, /New-GameLaunchMutex/);
  assert.match(launchBody, /ReleaseMutex/);
  assert.match(backendSource, /game_launch'[\s\S]*?accepts no arguments/);
  assert.doesNotMatch(serverSource, /require\(['"]node:(?:net|http|https|tls|dgram)['"]\)/);
  assert.doesNotMatch(serverSource, /\.listen\s*\(|createServer\s*\(/);
  console.log('PASS: fixed primary launcher, no args bypass, no direct Magicka start, mutex/PID/status checks, no ports.');

  const astScript = [
    "$ErrorActionPreference = 'Stop'",
    '[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)',
    "$ProgressPreference = 'SilentlyContinue'",
    '$tokens = $null; $errors = $null',
    '$tree = [System.Management.Automation.Language.Parser]::ParseFile($env:MAGICKA_BRIDGE_FILE, [ref]$tokens, [ref]$errors)',
    "$launch = $tree.Find({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Invoke-Launch' }, $true)",
    "$launchText = if ($null -ne $launch) { $launch.Extent.Text } else { '' }",
    "$starts = if ($null -ne $launch) { @($launch.Body.FindAll({ param($node) $node -is [System.Management.Automation.Language.CommandAst] -and $node.GetCommandName() -eq 'Start-Process' }, $true)) } else { @() }",
    "$startText = if ($starts.Count -eq 1) { $starts[0].Extent.Text } else { '' }",
    '$checks = [ordered]@{',
    '  parse_ok = ($errors.Count -eq 0)',
    '  launch_found = ($null -ne $launch)',
    '  one_start_process = ($starts.Count -eq 1)',
    "  starts_powershell = $startText.Contains('-FilePath $PowerShellPath')",
    "  fixed_script = ($startText.Contains('-File') -and $startText.Contains('$LaunchScript'))",
    "  primary_profile = ($startText.Contains('-Profile') -and $startText.Contains('$LaunchProfile'))",
    "  no_exe_start = (-not $startText.Contains('$AllowedExe'))",
    "  no_arguments = ((-not $launchText.Contains('$Arguments')) -and (-not $launchText.Contains('Get-StringArrayArgument')))",
    "  waits_for_launcher = $launchText.Contains('.WaitForExit(45000)')",
    "  checks_exit_code = $launchText.Contains('$launcher.ExitCode')",
    "  resolves_exact_pid = $launchText.Contains('Resolve-GameProcess -ProcessId $launchedPid')",
    "  gets_status = $launchText.Contains('Invoke-Status -ProcessId $launchedPid')",
    "  keeps_mutex = ($launchText.Contains('New-GameLaunchMutex') -and $launchText.Contains('ReleaseMutex'))",
    '}',
    'if ($errors.Count -gt 0 -or @($checks.Values | Where-Object { -not $_ }).Count -gt 0) { [Console]::Out.WriteLine(($checks | ConvertTo-Json -Compress)); exit 1 }',
    '[Console]::Out.WriteLine(($checks | ConvertTo-Json -Compress))',
  ].join('\n');
  const encoded = Buffer.from(astScript, 'utf16le').toString('base64');
  const result = spawnSync(powershellPath, [
    '-NoLogo', '-NoProfile', '-NonInteractive', '-EncodedCommand', encoded,
  ], {
    encoding: 'utf8',
    env: { ...childEnvironment, MAGICKA_BRIDGE_FILE: backendPath },
    windowsHide: true,
  });
  assert.equal(result.status, 0, `PowerShell AST safety checks failed: ${result.stderr || result.stdout}`);
  const astChecks = JSON.parse(result.stdout.trim());
  assert.ok(Object.values(astChecks).every(Boolean), `AST safety checks failed: ${JSON.stringify(astChecks)}`);
  console.log('PASS: PowerShell AST parse and launch safety checks.');
}

function callBackendDirect(tool, args) {
  const request = Buffer.from(JSON.stringify({ version: 1, tool, arguments: args }), 'utf8').toString('base64');
  const result = spawnSync(powershellPath, [
    '-NoLogo', '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass',
    '-File', backendPath, '-RequestBase64', request,
  ], {
    cwd: directory,
    encoding: 'utf8',
    env: childEnvironment,
    windowsHide: true,
    timeout: 30000,
  });
  assert.equal(result.error, undefined, `backend spawn failed: ${result.error}`);
  const lines = result.stdout.trim().split(/\r?\n/);
  assert.equal(lines.length, 1, 'backend stdout must contain exactly one JSON line');
  return { status: result.status, payload: JSON.parse(lines[0]), stderr: result.stderr };
}

class RpcClient {
  constructor(child) {
    this.child = child;
    this.nextId = 1;
    this.pending = new Map();
    this.protocolErrors = [];
    this.stderr = '';
    this.lines = readline.createInterface({ input: child.stdout, crlfDelay: Infinity });
    this.lines.on('line', (line) => {
      let message;
      try {
        message = JSON.parse(line);
      } catch (error) {
        this.protocolErrors.push(`non-JSON stdout: ${error.message}: ${line.slice(0, 120)}`);
        return;
      }
      if (!message || message.jsonrpc !== '2.0') {
        this.protocolErrors.push('stdout line was not a JSON-RPC 2.0 message');
        return;
      }
      const pending = this.pending.get(message.id);
      if (!pending) {
        this.protocolErrors.push(`unexpected response id ${String(message.id)}`);
        return;
      }
      this.pending.delete(message.id);
      clearTimeout(pending.timer);
      if (message.error) pending.reject(new Error(`${message.error.code}: ${message.error.message}`));
      else pending.resolve(message.result);
    });
    child.stderr.setEncoding('utf8');
    child.stderr.on('data', (chunk) => { this.stderr = (this.stderr + chunk).slice(-32768); });
  }

  request(method, params = {}, timeoutMs = 60000) {
    const id = this.nextId++;
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        this.pending.delete(id);
        reject(new Error(`MCP request timed out: ${method}`));
      }, timeoutMs);
      this.pending.set(id, { resolve, reject, timer });
      this.child.stdin.write(`${JSON.stringify({ jsonrpc: '2.0', id, method, params })}\n`, (error) => {
        if (error) {
          clearTimeout(timer);
          this.pending.delete(id);
          reject(error);
        }
      });
    });
  }

  notify(method, params = {}) {
    this.child.stdin.write(`${JSON.stringify({ jsonrpc: '2.0', method, params })}\n`);
  }

  async call(name, args = {}, timeoutMs = 60000) {
    const result = await this.request('tools/call', { name, arguments: args }, timeoutMs);
    assert.ok(Array.isArray(result.content), 'tool result must have content');
    assert.ok(result.structuredContent && typeof result.structuredContent === 'object', 'tool result must have structuredContent');
    assert.equal(typeof result.isError, 'boolean', 'tool result must declare isError');
    return result;
  }
}

async function waitForExit(child, timeoutMs) {
  if (child.exitCode !== null || child.signalCode !== null) return;
  await new Promise((resolve, reject) => {
    const timer = setTimeout(() => {
      child.off('exit', onExit);
      reject(new Error('MCP server did not exit after stdin closed'));
    }, timeoutMs);
    const onExit = () => { clearTimeout(timer); resolve(); };
    child.once('exit', onExit);
  });
}

function runLaunchPreflightCheck() {
  const script = [
    "$ErrorActionPreference = 'Stop'",
    'Set-StrictMode -Version 2.0',
    '$source = [IO.File]::ReadAllText($env:MAGICKA_BRIDGE_FILE)',
    '$tokens = $null; $errors = $null',
    '$tree = [System.Management.Automation.Language.Parser]::ParseInput($source, [ref]$tokens, [ref]$errors)',
    "$dispatch = $tree.Find({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Invoke-BridgeTool' }, $true)",
    'if ($null -eq $dispatch -or $errors.Count -ne 0) { throw "Dispatch AST unavailable" }',
    'function Invoke-Launch { return [ordered]@{ ok = $true; preflight_reached = $true } }',
    'function New-ToolException { param([string]$Code, [string]$Message); return (New-Object System.InvalidOperationException($Message)) }',
    '. ([scriptblock]::Create($dispatch.Extent.Text))',
    "$result = Invoke-BridgeTool -Tool 'game_launch' -Arguments ([pscustomobject]@{})",
    'if (-not $result.ok -or -not $result.preflight_reached) { throw "Empty arguments did not reach the mocked launcher" }',
    "[Console]::Out.WriteLine('PASS_LAUNCH_PREFLIGHT')",
  ].join('\n');
  const result = spawnSync(powershellPath, [
    '-NoLogo', '-NoProfile', '-NonInteractive', '-EncodedCommand', Buffer.from(script, 'utf16le').toString('base64'),
  ], {
    encoding: 'utf8',
    env: { ...childEnvironment, MAGICKA_BRIDGE_FILE: backendPath },
    windowsHide: true,
    timeout: 30000,
  });
  assert.equal(result.error, undefined, `launch preflight test failed to run: ${result.error}`);
  assert.equal(result.status, 0, `launch preflight test failed: ${result.stderr || result.stdout}`);
  assert.match(result.stdout, /PASS_LAUNCH_PREFLIGHT/);
}

async function main() {
  runSyntaxAndSafetyChecks();
  const backendNegative = callBackendDirect('game_launch', { args: ['-fullscreen'] });
  assert.equal(backendNegative.status, 1);
  assert.equal(backendNegative.payload.ok, false);
  assert.equal(backendNegative.payload.code, 'INVALID_ARGUMENT');
  assert.match(backendNegative.payload.message, /accepts no arguments/);
  console.log('PASS: backend rejects game args before any launch; one JSON line on stdout.');

  runLaunchPreflightCheck();
  console.log('PASS: empty launch arguments reach only a mocked launcher; test never starts the game.');

  const child = spawn(process.execPath, [serverPath], {
    cwd: directory,
    env: childEnvironment,
    stdio: ['pipe', 'pipe', 'pipe'],
    windowsHide: true,
  });
  const client = new RpcClient(child);
  try {
    const initialized = await client.request('initialize', {
      protocolVersion: '2025-11-25',
      capabilities: {},
      clientInfo: { name: 'magicka-bridge-smoke-test', version: '1.1.0' },
    });
    assert.equal(initialized.protocolVersion, '2025-11-25');
    assert.equal(initialized.serverInfo.name, 'magicka-local-staged-bridge');
    assert.equal(initialized.serverInfo.version, '2.0.0');
    assert.match(initialized.instructions, /authenticated named pipe/);
    assert.ok(initialized.capabilities.tools);
    client.notify('notifications/initialized');
    assert.deepEqual(await client.request('ping'), {});

    const listed = await client.request('tools/list');
    assert.deepEqual(listed.tools.map((tool) => tool.name), expectedTools);
    for (const tool of listed.tools) {
      assert.equal(tool.inputSchema.type, 'object');
      assert.equal(tool.inputSchema.additionalProperties, false);
    }
    const launch = listed.tools.find((tool) => tool.name === 'game_launch');
    assert.deepEqual(launch.inputSchema.properties, {});
    assert.equal(Object.prototype.hasOwnProperty.call(launch.inputSchema.properties, 'args'), false);
    assert.match(launch.description, /Launch-Preview\.ps1 primary profile/);
    assert.match(launch.description, /No game arguments are accepted/);

    const launchArgs = await client.call('game_launch', { args: ['-window'] });
    assert.equal(launchArgs.isError, true);
    assert.equal(launchArgs.structuredContent.code, 'INVALID_ARGUMENTS');
    assert.match(launchArgs.structuredContent.message, /Unknown argument 'args'/);

    const zeroHwnd = await client.call('game_focus', { hwnd: 0 });
    assert.equal(zeroHwnd.isError, true);
    assert.equal(zeroHwnd.structuredContent.code, 'INVALID_ARGUMENTS');
    const partialMove = await client.call('game_mouse_move', { hwnd: 1, dx: 1 });
    assert.equal(partialMove.isError, true);
    assert.equal(partialMove.structuredContent.code, 'INVALID_ARGUMENTS');
    const invalidAction = await client.call('game_key', { hwnd: 1, key: 'F9', action: 'hold' });
    assert.equal(invalidAction.isError, true);
    assert.equal(invalidAction.structuredContent.code, 'INVALID_ARGUMENTS');
    const invalidCast = await client.call('game_cast', { elements: 'fire', mode: 'normal' });
    assert.equal(invalidCast.isError, true);
    assert.equal(invalidCast.structuredContent.code, 'INVALID_ARGUMENTS');
    assert.match(invalidCast.structuredContent.message, /must be an array/);
    const invalidMove = await client.call('game_move', { forward: NaN, strafe: 0, duration_ms: 100 });
    assert.equal(invalidMove.isError, true);
    assert.equal(invalidMove.structuredContent.code, 'INVALID_ARGUMENTS');
    const invalidProbe = await client.call('game_render_probe', { width: 320 });
    assert.equal(invalidProbe.isError, true);
    assert.equal(invalidProbe.structuredContent.code, 'INVALID_ARGUMENTS');

    const invalidWindow = await client.call('game_focus', { hwnd: 1, timeout_ms: 100 });
    assert.equal(invalidWindow.structuredContent.ok, false);
    assert.ok(['WINDOW_NOT_FOUND', 'WINDOW_NOT_ALLOWED'].includes(invalidWindow.structuredContent.code));
    console.log('PASS: negative args/HWND/input validation without launching or sending input.');

    const statusResult = await client.call('game_status');
    assert.equal(statusResult.isError, false, 'missing game must be a normal tool result');
    const status = statusResult.structuredContent;
    assert.equal(status.ok, true);
    assert.equal(status.allowed_path, expectedPath);
    if (!status.running) {
      assert.equal(status.pid, null);
      assert.equal(status.main_hwnd, null);
      const semanticState = await client.call('game_state');
      assert.equal(semanticState.isError, false, 'missing semantic agent must be a normal tool result');
      assert.equal(semanticState.structuredContent.ok, false);
      assert.equal(semanticState.structuredContent.code, 'GAME_NOT_RUNNING');
      assert.equal(Object.prototype.hasOwnProperty.call(semanticState.structuredContent, 'base64_png'), false);
    }

    const windowsResult = await client.call('game_windows');
    assert.equal(windowsResult.isError, false, 'missing game windows must be a normal tool result');
    assert.ok(Array.isArray(windowsResult.structuredContent.windows));

    const audioResult = await client.call('game_audio');
    assert.equal(audioResult.isError, false, 'missing audio/game must be a normal tool result');
    const audio = audioResult.structuredContent;
    assert.equal(audio.ok, true);
    assert.ok(Array.isArray(audio.sessions));
    if (!audio.running) {
      assert.equal(audio.audio_active, false);
      assert.equal(audio.session_count, 0);
      assert.equal(typeof audio.unavailable_reason, 'string');
    }

    if (!status.running) {
      const wait = await client.call('game_wait', {
        condition: 'process_alive', expected: false, timeout_ms: 100, interval_ms: 20,
      });
      assert.equal(wait.structuredContent.condition_met, true);
      assert.equal(wait.structuredContent.timed_out, false);
    }

    assert.deepEqual(client.protocolErrors, [], 'stdout must contain only valid JSON-RPC responses');
    client.child.stdin.end();
    await waitForExit(child, 5000);
    assert.equal(child.exitCode, 0, `server exit ${child.exitCode}; stderr: ${client.stderr}`);
    console.log(`PASS: MCP initialize, ping, tools/list (${expectedTools.length} tools), JSON-RPC-only stdout.`);
    console.log('PASS: game_status, semantic game_state, game_windows, game_audio and bounded game_wait without launching the game.');
    console.log(`game_status: running=${status.running}; game_audio: sessions=${audio.session_count}.`);
  } catch (error) {
    for (const pending of client.pending.values()) clearTimeout(pending.timer);
    client.pending.clear();
    client.child.stdin.end();
    await new Promise((resolve) => setTimeout(resolve, 100));
    if (child.exitCode === null && child.signalCode === null) child.kill();
    error.message += `\nMCP server stderr:\n${client.stderr}`;
    throw error;
  }
}

main().catch((error) => {
  console.error(error.stack || error.message);
  process.exitCode = 1;
});
