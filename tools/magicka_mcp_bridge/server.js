'use strict';

const path = require('node:path');
const readline = require('node:readline');
const { spawn } = require('node:child_process');
const {
  SEMANTIC_TOOLS,
  validateSemanticArguments,
  semanticTimeoutFor,
  callSemanticBackend,
} = require('./semantic_tools.js');

const PROJECT_ROOT = path.resolve(__dirname, '..', '..');
const BACKEND = path.join(__dirname, 'bridge.ps1');
const TEMP_DIRECTORY = path.join(__dirname, '.tmp');
const POWERSHELL = path.join(
  process.env.SystemRoot || 'C:\\Windows',
  'System32', 'WindowsPowerShell', 'v1.0', 'powershell.exe',
);
const SERVER_VERSION = '2.0.0';
const SERVER_LATEST_PROTOCOL = '2025-11-25';
const SUPPORTED_PROTOCOLS = new Set([
  '2024-11-05',
  '2025-03-26',
  '2025-06-18',
  '2025-11-25',
]);

// Never let PowerShell or its C# compiler inherit a temp directory on another drive.
for (const key of ['TMP', 'TEMP', 'TMPDIR']) process.env[key] = TEMP_DIRECTORY;

const integer = (description, minimum, maximum) => ({
  type: 'integer', minimum, maximum, description,
});
const stringEnum = (values, description, defaultValue) => ({
  type: 'string', enum: values, description, ...(defaultValue === undefined ? {} : { default: defaultValue }),
});
const hwndProperty = {
  type: 'integer', minimum: 1, maximum: Number.MAX_SAFE_INTEGER,
  description: 'A HWND previously returned for the permitted staged Magicka process. The backend revalidates PID and executable path.',
};

const TOOLS = [
  {
    name: 'game_launch',
    description: 'Launch only through the fixed Launch-Preview.ps1 primary profile, which pins the staged game to the primary monitor. No game arguments are accepted; duplicate launch is refused.',
    inputSchema: {
      type: 'object',
      properties: {},
      additionalProperties: false,
    },
    annotations: { title: 'Launch staged Magicka', readOnlyHint: false, destructiveHint: false, idempotentHint: true, openWorldHint: false },
  },
  {
    name: 'game_status',
    description: 'Return process metrics and main-window geometry, title, DPI, responsiveness, and exact foreground state. Missing game is a normal structured result.',
    inputSchema: { type: 'object', properties: {}, additionalProperties: false },
    annotations: { title: 'Read staged Magicka status', readOnlyHint: true, destructiveHint: false, idempotentHint: true, openWorldHint: false },
  },
  {
    name: 'game_windows',
    description: 'Enumerate top-level and owned/modal windows belonging only to the permitted staged process.',
    inputSchema: { type: 'object', properties: {}, additionalProperties: false },
    annotations: { title: 'List staged Magicka windows', readOnlyHint: true, destructiveHint: false, idempotentHint: true, openWorldHint: false },
  },
  {
    name: 'game_focus',
    description: 'Activate one permitted HWND and confirm GetForegroundWindow equals that exact HWND and PID.',
    inputSchema: {
      type: 'object', properties: { hwnd: hwndProperty, timeout_ms: integer('Foreground confirmation timeout in milliseconds.', 100, 5000) },
      required: ['hwnd'], additionalProperties: false,
    },
    annotations: { title: 'Focus staged Magicka window', readOnlyHint: false, destructiveHint: false, idempotentHint: true, openWorldHint: false },
  },
  {
    name: 'game_screenshot',
    description: 'Capture a validated game window, preferring Windows.Graphics.Capture (WGC) and falling back to CopyFromScreen. Save PNG only under research/live_qa_mcp/screenshots and return MCP image base64.',
    inputSchema: { type: 'object', properties: { hwnd: hwndProperty }, additionalProperties: false },
    annotations: { title: 'Capture staged Magicka window', readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: false },
  },
  {
    name: 'game_click',
    description: 'Click an allowed game window. Default global SendInput calls SetForegroundWindow and verifies exact foreground HWND/PID before every event; post_message is a separate addressed mode.',
    inputSchema: {
      type: 'object',
      properties: {
        hwnd: hwndProperty,
        x: integer('X coordinate relative to client or window.', 0, 1000000),
        y: integer('Y coordinate relative to client or window.', 0, 1000000),
        button: stringEnum(['left', 'right', 'middle'], 'Mouse button.', 'left'),
        click_count: integer('Number of complete clicks.', 1, 100),
        click_interval_ms: integer('Delay between mouse-down and mouse-up.', 0, 1000),
        coordinate_space: stringEnum(['client', 'window'], 'Coordinate origin.', 'client'),
        input_mode: stringEnum(['send_input', 'post_message'], 'send_input is foreground-checked global input; post_message targets the HWND directly.', 'send_input'),
      },
      required: ['hwnd', 'x', 'y'], additionalProperties: false,
    },
    annotations: { title: 'Click in staged Magicka', readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: true },
  },
  {
    name: 'game_key',
    description: 'Send press/down/up for a key or modifier hotkey such as Ctrl+F9. Supports Return, Escape, Space, Tab, arrows, letters/digits, F1-F12, Ctrl, Shift, Alt. Global input is foreground-checked before each event.',
    inputSchema: {
      type: 'object',
      properties: {
        hwnd: hwndProperty,
        key: { type: 'string', minLength: 1, maxLength: 64, description: 'Key name or a single modifier chord, for example Ctrl+F9.' },
        action: stringEnum(['press', 'down', 'up'], 'Key action.', 'press'),
        hold_ms: integer('Hold time before releasing a press.', 0, 60000),
        input_mode: stringEnum(['send_input', 'post_message'], 'send_input is foreground-checked global input; post_message targets the HWND directly.', 'send_input'),
      },
      required: ['hwnd', 'key'], additionalProperties: false,
    },
    annotations: { title: 'Send key to staged Magicka', readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: true },
  },
  {
    name: 'game_mouse_move',
    description: 'Move the mouse by relative dx/dy or to absolute client x/y after validating the permitted foreground window. post_message is available as addressed WM_MOUSEMOVE.',
    inputSchema: {
      type: 'object',
      properties: {
        hwnd: hwndProperty,
        dx: integer('Relative horizontal mouse delta; provide together with dy.', -10000, 10000),
        dy: integer('Relative vertical mouse delta; provide together with dx.', -10000, 10000),
        x: integer('Absolute client X; provide together with y instead of dx/dy.', 0, 1000000),
        y: integer('Absolute client Y; provide together with x instead of dx/dy.', 0, 1000000),
        input_mode: stringEnum(['send_input', 'post_message'], 'send_input is foreground-checked global input; post_message targets the HWND directly.', 'send_input'),
      },
      required: ['hwnd'], additionalProperties: false,
    },
    annotations: { title: 'Move mouse for staged Magicka', readOnlyHint: false, destructiveHint: false, idempotentHint: false, openWorldHint: true },
  },
  {
    name: 'game_audio',
    description: 'Enumerate Core Audio sessions for only the permitted PID: state, master volume, mute, and real peak meter when available. Peak is null with an explanation if unavailable.',
    inputSchema: { type: 'object', properties: {}, additionalProperties: false },
    annotations: { title: 'Read staged Magicka audio sessions', readOnlyHint: true, destructiveHint: false, idempotentHint: true, openWorldHint: true },
  },
  {
    name: 'game_wait',
    description: 'Bounded polling for process_alive, window_exists, window_foreground, or audio_active, optionally expecting false. Timeout is a normal result.',
    inputSchema: {
      type: 'object',
      properties: {
        condition: stringEnum(['process_alive', 'window_exists', 'window_foreground', 'audio_active'], 'Condition to wait for.'),
        hwnd: hwndProperty,
        expected: { type: 'boolean', default: true, description: 'Expected condition value.' },
        timeout_ms: integer('Maximum wait in milliseconds.', 0, 300000),
        interval_ms: integer('Polling interval in milliseconds.', 10, 5000),
      },
      required: ['condition'], additionalProperties: false,
    },
    annotations: { title: 'Wait for staged Magicka condition', readOnlyHint: true, destructiveHint: false, idempotentHint: true, openWorldHint: true },
  },
  {
    name: 'game_close',
    description: 'Post WM_CLOSE to an allowed HWND, wait, then stop only the same exact PID after rechecking full staged path and start time. Never kills by name.',
    inputSchema: {
      type: 'object',
      properties: {
        hwnd: hwndProperty,
        pid: integer('Optional exact game PID; the backend verifies its full executable path.', 1, 2147483647),
        timeout_ms: integer('Graceful-close wait before path/PID-revalidated termination.', 0, 60000),
      },
      additionalProperties: false,
    },
    annotations: { title: 'Close staged Magicka only', readOnlyHint: false, destructiveHint: true, idempotentHint: true, openWorldHint: false },
  },
  ...SEMANTIC_TOOLS,
];

const SEMANTIC_TOOL_NAMES = new Set(SEMANTIC_TOOLS.map((tool) => tool.name));
const TOOL_NAMES = new Set(TOOLS.map((tool) => tool.name));
const TOOL_SCHEMAS = new Map(TOOLS.map((tool) => [tool.name, tool.inputSchema]));
const activeExecutions = new Map();
let commandQueue = Promise.resolve();
let negotiatedProtocol = SERVER_LATEST_PROTOCOL;

function diagnostic(message) {
  process.stderr.write(`[magicka-mcp-bridge] ${message}\n`);
}

function rpcError(id, code, message, data) {
  process.stdout.write(`${JSON.stringify({ jsonrpc: '2.0', id, error: { code, message, ...(data ? { data } : {}) } })}\n`);
}

function rpcResult(id, result) {
  process.stdout.write(`${JSON.stringify({ jsonrpc: '2.0', id, result })}\n`);
}

function toolError(id, code, message) {
  const error = { ok: false, code, message };
  rpcResult(id, {
    content: [{ type: 'text', text: JSON.stringify(error) }],
    structuredContent: error,
    isError: true,
  });
}

function validateToolArguments(name, args) {
  if (SEMANTIC_TOOL_NAMES.has(name)) {
    try {
      validateSemanticArguments(name, args);
      return null;
    } catch (error) {
      return error.message;
    }
  }
  const schema = TOOL_SCHEMAS.get(name);
  const properties = schema.properties || {};
  for (const key of Object.keys(args)) {
    if (!Object.prototype.hasOwnProperty.call(properties, key)) return `Unknown argument '${key}'.`;
  }
  for (const key of schema.required || []) {
    if (!Object.prototype.hasOwnProperty.call(args, key)) return `Missing argument '${key}'.`;
  }
  for (const [key, rule] of Object.entries(properties)) {
    if (!Object.prototype.hasOwnProperty.call(args, key)) continue;
    const value = args[key];
    if (rule.type === 'integer' && (!Number.isSafeInteger(value) || value < rule.minimum || value > rule.maximum)) {
      return `Argument '${key}' must be an integer between ${rule.minimum} and ${rule.maximum}.`;
    }
    if (rule.type === 'string') {
      if (typeof value !== 'string') return `Argument '${key}' must be a string.`;
      if (rule.minLength !== undefined && value.length < rule.minLength) return `Argument '${key}' is too short.`;
      if (rule.maxLength !== undefined && value.length > rule.maxLength) return `Argument '${key}' is too long.`;
      if (rule.enum && !rule.enum.includes(value)) return `Argument '${key}' has an unsupported value.`;
      if (rule.pattern && !new RegExp(rule.pattern).test(value)) return `Argument '${key}' has an invalid format.`;
    }
    if (rule.type === 'boolean' && typeof value !== 'boolean') return `Argument '${key}' must be a boolean.`;
  }
  if (name === 'game_mouse_move') {
    const hasDx = Object.prototype.hasOwnProperty.call(args, 'dx');
    const hasDy = Object.prototype.hasOwnProperty.call(args, 'dy');
    const hasX = Object.prototype.hasOwnProperty.call(args, 'x');
    const hasY = Object.prototype.hasOwnProperty.call(args, 'y');
    const relative = hasDx || hasDy;
    const absolute = hasX || hasY;
    if (relative === absolute) return 'Supply either both dx/dy or both x/y.';
    if (relative && (!hasDx || !hasDy)) return 'Supply both dx and dy.';
    if (absolute && (!hasX || !hasY)) return 'Supply both x and y.';
  }
  return null;
}

function timeoutFor(toolName, args) {
  if (SEMANTIC_TOOL_NAMES.has(toolName)) return semanticTimeoutFor(toolName, args);
  if (toolName === 'game_wait') return Math.min(330000, args.timeout_ms ?? 10000) + 30000;
  if (toolName === 'game_close') return Math.min(60000, args.timeout_ms ?? 5000) + 30000;
  if (toolName === 'game_launch') return 55000;
  if (toolName === 'game_audio') return 45000;
  if (toolName === 'game_screenshot') return 45000;
  return 30000;
}

function callBackend(toolName, args, execution) {
  return new Promise((resolve, reject) => {
    const request = Buffer.from(JSON.stringify({ version: 1, tool: toolName, arguments: args || {} }), 'utf8').toString('base64');
    const child = spawn(POWERSHELL, [
      '-NoLogo', '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass',
      '-File', BACKEND, '-RequestBase64', request,
    ], {
      cwd: PROJECT_ROOT,
      env: { ...process.env, TMP: TEMP_DIRECTORY, TEMP: TEMP_DIRECTORY, TMPDIR: TEMP_DIRECTORY },
      windowsHide: true,
      stdio: ['ignore', 'pipe', 'pipe'],
    });
    execution.child = child;
    let stdout = '';
    let stderr = '';
    let settled = false;
    let timer;

    const finish = (fn, value) => {
      if (settled) return;
      settled = true;
      if (timer) clearTimeout(timer);
      if (activeExecutions.get(execution.id) === execution) activeExecutions.delete(execution.id);
      fn(value);
    };

    child.stdout.setEncoding('utf8');
    child.stderr.setEncoding('utf8');
    child.stdout.on('data', (chunk) => {
      stdout += chunk;
      if (stdout.length > 96 * 1024 * 1024) {
        finish(reject, new Error('Backend stdout exceeded the 96 MiB safety limit.'));
        child.kill();
      }
    });
    child.stderr.on('data', (chunk) => { stderr = (stderr + chunk).slice(-16384); });
    child.on('error', (error) => finish(reject, new Error(`Could not start PowerShell 5.1 backend: ${error.message}`)));
    child.on('close', (code, signal) => {
      const text = stdout.replace(/^\uFEFF/, '').trim();
      if (!text) {
        finish(reject, new Error(`PowerShell backend returned no JSON (exit ${code}, signal ${signal}).${stderr ? ` ${stderr}` : ''}`));
        return;
      }
      try {
        const result = JSON.parse(text);
        if (!result || typeof result !== 'object' || Array.isArray(result)) throw new Error('Backend JSON must be an object.');
        if (code !== 0 && result.ok !== false) {
          finish(reject, new Error(`Backend exited ${code} without a structured failure.${stderr ? ` ${stderr}` : ''}`));
          return;
        }
        if (stderr.trim()) diagnostic(`backend diagnostic: ${stderr.trim()}`);
        finish(resolve, result);
      } catch (error) {
        finish(reject, new Error(`Invalid backend JSON: ${error.message}${stderr ? ` ${stderr}` : ''}`));
      }
    });
    timer = setTimeout(() => {
      diagnostic(`${toolName} timed out; terminating only the bridge-owned PowerShell child.`);
      child.kill();
      finish(reject, new Error(`Backend timeout for ${toolName}.`));
    }, timeoutFor(toolName, args));
  });
}

function makeToolResult(result) {
  const output = { ...result };
  let imageContent = null;
  if (typeof output.base64_png === 'string') {
    imageContent = { type: 'image', data: output.base64_png, mimeType: output.mime_type || 'image/png' };
    delete output.base64_png;
  }
  const text = typeof output.screenshot_path === 'string'
    ? `Screenshot saved to ${output.screenshot_path}\n${JSON.stringify(output)}`
    : JSON.stringify(output);
  return {
    content: [...(imageContent ? [imageContent] : []), { type: 'text', text }],
    structuredContent: output,
    isError: false,
  };
}

async function executeToolCall(id, name, args) {
  const execution = { id, child: null, cancelled: false };
  activeExecutions.set(id, execution);
  try {
    if (execution.cancelled) return;
    const backendCall = SEMANTIC_TOOL_NAMES.has(name)
      ? () => callSemanticBackend(name, args, execution)
      : () => callBackend(name, args, execution);
    let backendResult;
    try {
      backendResult = await backendCall();
    } catch (error) {
      if (execution.cancelled) return;
      toolError(id, 'BACKEND_EXECUTION_FAILED', error.message);
      return;
    }
    if (execution.cancelled) return;
    rpcResult(id, makeToolResult(backendResult));
  } finally {
    if (activeExecutions.get(id) === execution) activeExecutions.delete(id);
  }
}

function enqueueToolCall(id, name, args) {
  commandQueue = commandQueue.then(() => executeToolCall(id, name, args)).catch((error) => {
    diagnostic(`unexpected tool dispatch error: ${error.stack || error.message}`);
    toolError(id, 'INTERNAL_ERROR', 'An unexpected bridge error occurred; diagnostics are on stderr.');
  });
}

function handleRequest(message) {
  if (!message || typeof message !== 'object' || Array.isArray(message) || message.jsonrpc !== '2.0' || typeof message.method !== 'string') {
    rpcError(null, -32600, 'Invalid JSON-RPC request.');
    return;
  }
  const hasId = Object.prototype.hasOwnProperty.call(message, 'id');
  const id = hasId ? message.id : null;
  if (hasId && id !== null && typeof id !== 'string' && !(typeof id === 'number' && Number.isFinite(id))) {
    rpcError(null, -32600, 'Request id must be a string, number, or null.');
    return;
  }
  const method = message.method;
  const params = message.params === undefined ? {} : message.params;
  if (params === null || typeof params !== 'object' || Array.isArray(params)) {
    if (hasId) rpcError(id, -32602, 'params must be an object.');
    return;
  }

  if (method === 'initialize') {
    if (!hasId) return;
    if (typeof params.protocolVersion !== 'string') {
      rpcError(id, -32602, 'initialize requires protocolVersion.');
      return;
    }
    negotiatedProtocol = SUPPORTED_PROTOCOLS.has(params.protocolVersion) ? params.protocolVersion : SERVER_LATEST_PROTOCOL;
    rpcResult(id, {
      protocolVersion: negotiatedProtocol,
      capabilities: { tools: { listChanged: false } },
      serverInfo: { name: 'magicka-local-staged-bridge', version: SERVER_VERSION },
      instructions: 'Controls only the fixed staged Magicka.exe. No network or ports. Use game_state, game_events and game_* semantic actions for gameplay through an authenticated named pipe; no screenshots or synthetic input are required. Legacy window tools still require exact HWND/PID validation.',
    });
    return;
  }
  if (method === 'notifications/initialized' || method === 'notifications/cancelled') {
    if (method === 'notifications/cancelled' && params && params.requestId !== undefined) {
      const execution = activeExecutions.get(params.requestId);
      if (execution) {
        execution.cancelled = true;
        if (execution.child) execution.child.kill();
      }
    }
    return;
  }
  if (method === 'ping') {
    if (hasId) rpcResult(id, {});
    return;
  }
  if (method === 'tools/list') {
    if (!hasId) return;
    rpcResult(id, { tools: TOOLS });
    return;
  }
  if (method === 'tools/call') {
    if (!hasId) return;
    const name = params.name;
    if (typeof name !== 'string' || !TOOL_NAMES.has(name)) {
      rpcError(id, -32602, 'Unknown tool name.');
      return;
    }
    const args = params.arguments === undefined ? {} : params.arguments;
    if (!args || typeof args !== 'object' || Array.isArray(args)) {
      toolError(id, 'INVALID_ARGUMENTS', 'tools/call arguments must be an object.');
      return;
    }
    const validationError = validateToolArguments(name, args);
    if (validationError) {
      toolError(id, 'INVALID_ARGUMENTS', validationError);
      return;
    }
    enqueueToolCall(id, name, args);
    return;
  }
  if (hasId) rpcError(id, -32601, `Method not found: ${method}`);
}

const input = readline.createInterface({ input: process.stdin, crlfDelay: Infinity });
input.on('line', (line) => {
  if (!line.trim()) return;
  let message;
  try {
    message = JSON.parse(line);
  } catch (error) {
    rpcError(null, -32700, `Parse error: ${error.message}`);
    return;
  }
  try {
    handleRequest(message);
  } catch (error) {
    diagnostic(`request handler error: ${error.stack || error.message}`);
    if (message && Object.prototype.hasOwnProperty.call(message, 'id')) {
      rpcError(message.id, -32603, 'Internal error.');
    }
  }
});
input.on('close', () => {
  for (const execution of activeExecutions.values()) {
    if (execution.child) execution.child.kill();
  }
});

diagnostic(`stdio server ${SERVER_VERSION}; PowerShell 5.1 backend; fixed staged Magicka; temp directory ${TEMP_DIRECTORY}`);
