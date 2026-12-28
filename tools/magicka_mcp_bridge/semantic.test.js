'use strict';

const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { spawnSync } = require('node:child_process');
const {
  SEMANTIC_TOOLS,
  validateSemanticArguments,
  semanticTimeoutFor,
  callSemanticBackend,
} = require('./semantic_tools.js');

const directory = __dirname;
const backendPath = path.join(directory, 'semantic_backend.ps1');
const toolsPath = path.join(directory, 'semantic_tools.js');
const testPath = path.join(directory, 'semantic.test.js');
const handshakePath = 'D:\\SteamLibrary\\steamapps\\common\\Magicka\\FirstPersonMod\\dist\\manual_test_20261128_01\\game_test\\MagickaFirstPerson.semantic.json';
const powershellPath = path.join(
  process.env.SystemRoot || 'C:\\Windows',
  'System32', 'WindowsPowerShell', 'v1.0', 'powershell.exe',
);
const tempDirectory = path.join(directory, '.tmp');
const childEnvironment = {
  ...process.env,
  TMP: tempDirectory,
  TEMP: tempDirectory,
  TMPDIR: tempDirectory,
};
const backendSource = fs.readFileSync(backendPath, 'utf8');
const toolsSource = fs.readFileSync(toolsPath, 'utf8');
const elements = ['earth', 'water', 'cold', 'fire', 'lightning', 'arcane', 'life', 'shield'];
const modes = ['normal', 'force', 'area', 'self', 'magick', 'weapon'];
const buttons = ['attack', 'force', 'area', 'self', 'magick'];
const menuDirections = ['up', 'down', 'left', 'right', 'confirm', 'back'];

const validArguments = {
  game_state: {},
  game_events: { limit: 20 },
  game_move: { forward: 1, strafe: -0.5, duration_ms: 500 },
  game_look: { yaw_delta_degrees: 15, pitch_delta_degrees: -5 },
  game_jump: {},
  game_startup_continue: {},
  game_menu_input: { direction: 'confirm' },
  game_dialog_input: { direction: 'confirm' },
  game_pause_input: { direction: 'toggle' },
  game_skip_cutscene: {},
  game_load_scene: { scene: 'wc_s3', area: 'start2' },
  game_conjure: { element: 'fire' },
  game_cast: { elements: ['fire', 'earth'], mode: 'area' },
  game_combat: { button: 'attack', pressed: true },
  game_interact: {},
  game_toggle_hands: {},
  game_set_enabled: { enabled: true },
  game_render_probe: {},
};

const invalidArguments = {
  game_state: [{ unknown: true }],
  game_events: [
    { limit: 0 }, { limit: 1001 }, { limit: 1.5 }, { limit: '10' },
    { types: [] }, { types: 'move' }, { types: [1] }, { types: ['move', 1] },
    { types: Array(33).fill('move') }, { extra: true },
  ],
  game_move: [
    {}, { forward: 1, strafe: 0 }, { forward: 1.01, strafe: 0, duration_ms: 10 },
    { forward: 1, strafe: -1.01, duration_ms: 10 }, { forward: 1, strafe: 0, duration_ms: 0 },
    { forward: 1, strafe: 0, duration_ms: 10001 }, { forward: '1', strafe: 0, duration_ms: 10 },
    { forward: NaN, strafe: 0, duration_ms: 10 }, { forward: 1, strafe: Infinity, duration_ms: 10 },
    { forward: 1, strafe: 0, duration_ms: 10, extra: 1 },
  ],
  game_look: [
    {}, { yaw_delta_degrees: 361, pitch_delta_degrees: 0 },
    { yaw_delta_degrees: 0, pitch_delta_degrees: 90 },
    { yaw_delta_degrees: '0', pitch_delta_degrees: 0 }, { yaw_delta_degrees: 0 },
  ],
  game_jump: [{ pressed: true }],
  game_startup_continue: [{ times: 4 }, { direction: 'confirm' }],
  game_menu_input: [
    {}, { direction: 'diagonal' }, { direction: 'CONFIRM' }, { direction: 1 },
    { direction: 'confirm', extra: true },
  ],
  game_dialog_input: [
    {}, { direction: 'diagonal' }, { direction: 'CONFIRM' }, { direction: 1 },
    { direction: 'confirm', extra: true },
  ],
  game_pause_input: [
    {}, { direction: 'resume' }, { direction: 'CONFIRM' }, { direction: 'TOGGLE' },
    { direction: 'toggle', extra: true },
  ],
  game_skip_cutscene: [{ times: 2 }, { direction: 'confirm' }],
  game_load_scene: [
    {}, { scene: '', area: 'start0' }, { scene: 'wc_s3', area: '' },
    { scene: '../wc_s3', area: 'start0' }, { scene: 'wc_s3', area: ' start0' },
    { scene: 'x'.repeat(129), area: 'start0' }, { scene: 1, area: 'start0' },
    { scene: 'wc_s3', area: 'start0', extra: true },
  ],
  game_conjure: [
    {}, { element: 'ice' }, { element: 1 }, { element: 'FIRE' },
    { element: 'fire', extra: true },
  ],
  game_cast: [
    {}, { elements: [], mode: 'normal' }, { elements: 'fire', mode: 'normal' },
    { elements: ['ice'], mode: 'normal' }, { elements: ['fire', 1], mode: 'normal' },
    { elements: ['earth', 'water', 'fire', 'life', 'shield', 'arcane'], mode: 'normal' },
    { elements: ['fire'], mode: 'invalid' }, { elements: ['fire'] },
    { elements: ['fire'], mode: 'normal', extra: true },
  ],
  game_combat: [
    {}, { button: 'sprint', pressed: true }, { button: 1, pressed: true },
    { button: 'attack', pressed: 'true' }, { button: 'attack' },
    { button: 'attack', pressed: true, extra: 1 },
  ],
  game_interact: [{ target: 'door' }],
  game_toggle_hands: [{ enabled: 1 }, { enabled: null }, { extra: true }],
  game_set_enabled: [{}, { enabled: 1 }, { enabled: null }, { enabled: true, extra: 1 }],
  game_render_probe: [{ extra: true }],
};

function check(condition, message) {
  if (!condition) throw new Error(message);
}

async function runSyntaxAndSafetyChecks() {
  for (const file of [toolsPath, testPath]) {
    const result = spawnSync(process.execPath, ['--check', file], { encoding: 'utf8', env: childEnvironment });
    check(result.status === 0, `node --check failed for ${file}: ${result.stderr || result.stdout}`);
  }
  console.log('PASS: node --check semantic_tools.js and semantic.test.js.');

  const astScript = [
    "$ErrorActionPreference = 'Stop'",
    '$tokens = $null; $errors = $null',
    '$tree = [System.Management.Automation.Language.Parser]::ParseFile($env:MAGICKA_SEMANTIC_BACKEND, [ref]$tokens, [ref]$errors)',
    'if ($null -eq $tree -or $errors.Count -ne 0) {',
    '  $messages = @($errors | ForEach-Object { $_.Message })',
    '  [Console]::Error.WriteLine(($messages -join " | ")); exit 1',
    '}',
    "[Console]::Out.WriteLine('AST parse OK')",
  ].join('; ');
  const ast = spawnSync(powershellPath, [
    '-NoLogo', '-NoProfile', '-NonInteractive', '-EncodedCommand', Buffer.from(astScript, 'utf16le').toString('base64'),
  ], {
    encoding: 'utf8', env: { ...childEnvironment, MAGICKA_SEMANTIC_BACKEND: backendPath }, windowsHide: true,
  });
  check(ast.status === 0, `PowerShell AST parse failed: ${ast.stderr || ast.stdout}`);
  console.log('PASS: PowerShell 5.1 AST parse semantic_backend.ps1.');

  check(!/\bSendInput\b|PostMessage\s*\(|keybd_event|mouse_event/i.test(backendSource + '\n' + toolsSource),
    'Semantic backend must not contain screenshot or synthetic-input APIs.');
  check(!/\b(?:PrintWindow|BitBlt|CopyFromScreen)\b/i.test(backendSource + '\n' + toolsSource),
    'Semantic backend must not contain screen-capture APIs.');
  check(!/Start-Process|Stop-Process|Kill\s*\(|TerminateProcess|\.Kill\s*\(|taskkill/i.test(backendSource),
    'PowerShell semantic backend must never launch or terminate the game.');
  check(!fs.existsSync(handshakePath), 'No-handshake test requires the semantic handshake to be absent; no file was created or changed.');
  console.log('PASS: no screenshot/input functions and no game launch/termination in the PowerShell backend.');
}

function validateSchemas() {
  const expectedNames = Object.keys(validArguments);
  check(JSON.stringify(SEMANTIC_TOOLS.map((tool) => tool.name).sort()) === JSON.stringify(expectedNames.sort()),
    'Semantic tool descriptors do not match the required tool set.');
  for (const tool of SEMANTIC_TOOLS) {
    const schema = tool.inputSchema;
    check(schema.type === 'object' && schema.additionalProperties === false, `${tool.name} must reject extra properties.`);
    check(tool.annotations && typeof tool.annotations.readOnlyHint === 'boolean', `${tool.name} needs readOnlyHint.`);
    const readOnly = tool.name === 'game_state' || tool.name === 'game_events';
    check(tool.annotations.readOnlyHint === readOnly, `${tool.name} has the wrong readOnlyHint.`);
    const positive = validArguments[tool.name];
    check(validateSemanticArguments(tool.name, positive) === positive, `${tool.name} rejected its valid arguments.`);
    check(semanticTimeoutFor(tool.name, positive) === 15000, `${tool.name} must use the 15 second backend timeout.`);
    for (const negative of invalidArguments[tool.name]) {
      assert.throws(() => validateSemanticArguments(tool.name, negative), (error) => error.code === 'INVALID_ARGUMENT',
        `${tool.name} accepted invalid arguments: ${JSON.stringify(negative)}`);
      assert.throws(() => semanticTimeoutFor(tool.name, negative), (error) => error.code === 'INVALID_ARGUMENT');
    }
  }
  assert.throws(() => validateSemanticArguments('unknown_tool', {}), (error) => error.code === 'INVALID_ARGUMENT');
  assert.throws(() => validateSemanticArguments('game_state', null), (error) => error.code === 'INVALID_ARGUMENT');
  assert.throws(() => validateSemanticArguments('game_state', []), (error) => error.code === 'INVALID_ARGUMENT');
  for (const element of elements) validateSemanticArguments('game_conjure', { element });
  for (const mode of modes) validateSemanticArguments('game_cast', { elements: ['life', 'shield'], mode });
  validateSemanticArguments('game_cast', { elements: ['earth', 'water', 'fire', 'life', 'shield'], mode: 'normal' });
  for (const button of buttons) validateSemanticArguments('game_combat', { button, pressed: false });
  for (const direction of menuDirections) validateSemanticArguments('game_menu_input', { direction });
  for (const direction of menuDirections) validateSemanticArguments('game_dialog_input', { direction });
  for (const direction of ['toggle', 'select', 'back', 'up', 'down', 'left', 'right'])
    validateSemanticArguments('game_pause_input', { direction });
  validateSemanticArguments('game_skip_cutscene', {});
  validateSemanticArguments('game_events', { types: ['custom.event', 'combat'], limit: 1000 });
  validateSemanticArguments('game_toggle_hands', { enabled: false });
  console.log('PASS: descriptor schemas and positive/negative validation for every semantic tool.');
}

function runBackend(tool, argumentsValue, timeout = 30000) {
  const request = Buffer.from(JSON.stringify({ version: 1, tool, arguments: argumentsValue }), 'utf8').toString('base64');
  return spawnSync(powershellPath, [
    '-NoLogo', '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass',
    '-File', backendPath, '-RequestBase64', request,
  ], {
    cwd: directory,
    encoding: 'utf8',
    env: childEnvironment,
    windowsHide: true,
    timeout,
  });
}

function testBackend() {
  const noHandshake = runBackend('game_state', {});
  check(!noHandshake.error, `Backend spawn failed: ${noHandshake.error}`);
  check(noHandshake.status === 1, `No-handshake backend exit was ${noHandshake.status}, expected 1.`);
  check(!noHandshake.stdout.startsWith('\uFEFF'), 'Backend stdout must not have a BOM.');
  check(noHandshake.stdout.split(/\r?\n/).filter((line) => line.length > 0).length === 1,
    'Backend stdout must contain exactly one JSON object and no extra lines.');
  const payload = JSON.parse(noHandshake.stdout.trim());
  check(payload.ok === false && payload.code === 'GAME_NOT_RUNNING', `Expected structured GAME_NOT_RUNNING, got ${JSON.stringify(payload)}`);
  check(typeof payload.message === 'string' && payload.message.length > 0, 'GAME_NOT_RUNNING needs a message.');

  const invalid = runBackend('game_cast', { elements: 'fire', mode: 'normal' });
  check(!invalid.error && invalid.status === 1, 'Invalid backend request must exit 1.');
  const invalidPayload = JSON.parse(invalid.stdout.trim());
  check(invalidPayload.ok === false && invalidPayload.code === 'INVALID_ARGUMENT', 'Backend must reject malformed arguments before IPC.');
  check(invalid.stdout.split(/\r?\n/).filter((line) => line.length > 0).length === 1, 'Backend failure must remain one JSON line.');

  const invalidMenu = runBackend('game_menu_input', { direction: 'diagonal' });
  check(!invalidMenu.error && invalidMenu.status === 1, 'Invalid menu direction must exit 1.');
  const invalidMenuPayload = JSON.parse(invalidMenu.stdout.trim());
  check(invalidMenuPayload.ok === false && invalidMenuPayload.code === 'INVALID_ARGUMENT',
    'Backend must reject an invalid menu direction before IPC.');
  check(invalidMenu.stdout.split(/\r?\n/).filter((line) => line.length > 0).length === 1,
    'Invalid menu direction must remain one JSON line.');

  const invalidPause = runBackend('game_pause_input', { direction: 'resume' });
  check(!invalidPause.error && invalidPause.status === 1, 'Invalid pause direction must exit 1.');
  const invalidPausePayload = JSON.parse(invalidPause.stdout.trim());
  check(invalidPausePayload.ok === false && invalidPausePayload.code === 'INVALID_ARGUMENT',
    'Backend must reject an invalid pause direction before IPC.');

  const invalidDialog = runBackend('game_dialog_input', { direction: 'diagonal' });
  check(!invalidDialog.error && invalidDialog.status === 1, 'Invalid dialog direction must exit 1.');
  const invalidDialogPayload = JSON.parse(invalidDialog.stdout.trim());
  check(invalidDialogPayload.ok === false && invalidDialogPayload.code === 'INVALID_ARGUMENT',
    'Backend must reject an invalid dialog direction before IPC.');

  const invalidScene = runBackend('game_load_scene', { scene: '../wc_s3', area: 'start0' });
  check(!invalidScene.error && invalidScene.status === 1, 'Invalid scene name must exit 1.');
  const invalidScenePayload = JSON.parse(invalidScene.stdout.trim());
  check(invalidScenePayload.ok === false && invalidScenePayload.code === 'INVALID_ARGUMENT',
    'Backend must reject an unsafe scene name before IPC.');

  for (const [tool, args] of [
    ['game_move', { forward: 0.5, strafe: -0.25, duration_ms: 250 }],
    ['game_look', { yaw_delta_degrees: 12.5, pitch_delta_degrees: -3.75 }],
    ['game_startup_continue', {}],
    ['game_menu_input', { direction: 'confirm' }],
    ['game_dialog_input', { direction: 'back' }],
    ['game_pause_input', { direction: 'toggle' }],
    ['game_skip_cutscene', {}],
    ['game_load_scene', { scene: 'WC_S3', area: 'START2' }],
  ]) {
    const valid = runBackend(tool, args);
    check(!valid.error && valid.status === 1, `${tool} valid numeric request must reach handshake validation.`);
    const validPayload = JSON.parse(valid.stdout.trim());
    check(validPayload.ok === false && validPayload.code === 'GAME_NOT_RUNNING',
      `${tool} rejected valid numeric arguments: ${JSON.stringify(validPayload)}`);
  }

  const malformedBase64 = spawnSync(powershellPath, [
    '-NoLogo', '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass',
    '-File', backendPath, '-RequestBase64', 'not base64!',
  ], { cwd: directory, encoding: 'utf8', env: childEnvironment, windowsHide: true, timeout: 30000 });
  check(malformedBase64.status === 1, 'Malformed RequestBase64 must exit 1.');
  check(JSON.parse(malformedBase64.stdout.trim()).ok === false, 'Malformed RequestBase64 must return structured JSON.');
  console.log('PASS: backend returns structured GAME_NOT_RUNNING without a handshake and validates arguments before IPC.');
}

async function testLauncher() {
  const execution = {};
  const missing = await callSemanticBackend('game_state', {}, execution);
  check(missing.ok === false && missing.code === 'GAME_NOT_RUNNING', 'callSemanticBackend must preserve structured backend failures.');
  check(execution.child && typeof execution.child.kill === 'function', 'callSemanticBackend must publish execution.child.');
  await assert.rejects(callSemanticBackend('game_cast', { elements: 'fire', mode: 'normal' }, {}),
    (error) => error.code === 'INVALID_ARGUMENT');
  console.log('PASS: CommonJS launcher uses PowerShell, preserves GAME_NOT_RUNNING, and rejects invalid arguments before spawn.');
}

async function main() {
  await runSyntaxAndSafetyChecks();
  validateSchemas();
  testBackend();
  await testLauncher();
  console.log('ALL SEMANTIC TESTS PASSED (offline; game was not launched).');
}

main().catch((error) => {
  console.error(error.stack || error.message);
  process.exitCode = 1;
});
