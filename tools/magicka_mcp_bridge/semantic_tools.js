'use strict';

const path = require('node:path');
const { spawn } = require('node:child_process');

const PROJECT_ROOT = path.resolve(__dirname, '..', '..');
const BACKEND = path.join(__dirname, 'semantic_backend.ps1');
const TEMP_DIRECTORY = path.join(__dirname, '.tmp');
const POWERSHELL = path.join(
  process.env.SystemRoot || 'C:\\Windows',
  'System32', 'WindowsPowerShell', 'v1.0', 'powershell.exe',
);
const STDOUT_LIMIT_BYTES = 2 * 1024 * 1024;
const STDERR_LIMIT_BYTES = 16 * 1024;
const BACKEND_TIMEOUT_MS = 15000;
const ELEMENTS = ['earth', 'water', 'cold', 'fire', 'lightning', 'arcane', 'life', 'shield'];
const MODES = ['normal', 'force', 'area', 'self', 'magick', 'weapon'];
const COMBAT_BUTTONS = ['attack', 'force', 'area', 'self', 'magick'];
const MENU_DIRECTIONS = ['up', 'down', 'left', 'right', 'confirm', 'back'];
const DIALOG_DIRECTIONS = ['up', 'down', 'left', 'right', 'confirm', 'back'];
const PAUSE_DIRECTIONS = ['toggle', 'select', 'back', 'up', 'down', 'left', 'right'];

const number = (description, minimum, maximum) => ({ type: 'number', minimum, maximum, description });
const integer = (description, minimum, maximum) => ({ type: 'integer', minimum, maximum, description });
const boolean = (description) => ({ type: 'boolean', description });
const stringEnum = (values, description) => ({ type: 'string', enum: values, description });
const readAnnotations = (title) => ({
  title, readOnlyHint: true, destructiveHint: false, idempotentHint: true, openWorldHint: true,
});
const actionAnnotations = (title, idempotentHint = false) => ({
  title, readOnlyHint: false, destructiveHint: false, idempotentHint, openWorldHint: true,
});

const SEMANTIC_TOOLS = [
  {
    name: 'game_state',
    description: 'Read live semantic state from the staged game agent through its authenticated named pipe. No screenshot or synthetic input is used.',
    inputSchema: { type: 'object', properties: {}, additionalProperties: false },
    annotations: readAnnotations('Read live Magicka semantic state'),
  },
  {
    name: 'game_events',
    description: 'Read recent semantic game events through the named pipe, optionally filtering by event types and limiting the count.',
    inputSchema: {
      type: 'object',
      properties: {
        limit: integer('Maximum number of recent events to return.', 1, 1000),
        types: {
          type: 'array',
          items: { type: 'string', minLength: 1, maxLength: 64 },
          minItems: 1,
          maxItems: 32,
          uniqueItems: true,
          description: 'Optional exact event type names accepted by the current game agent.',
        },
      },
      additionalProperties: false,
    },
    annotations: readAnnotations('Read live Magicka semantic events'),
  },
  {
    name: 'game_move',
    description: 'Ask the game agent to move for a bounded duration using semantic forward/strafe axes.',
    inputSchema: {
      type: 'object',
      properties: {
        forward: number('Forward movement axis, from -1 (backward) to 1 (forward).', -1, 1),
        strafe: number('Strafe axis, from -1 (left) to 1 (right).', -1, 1),
        duration_ms: integer('Movement duration in milliseconds.', 1, 10000),
      },
      required: ['forward', 'strafe', 'duration_ms'],
      additionalProperties: false,
    },
    annotations: actionAnnotations('Move Magicka semantically'),
  },
  {
    name: 'game_look',
    description: 'Ask the game agent to apply relative yaw and pitch deltas in degrees.',
    inputSchema: {
      type: 'object',
      properties: {
        yaw_delta_degrees: number('Relative horizontal look delta in degrees.', -360, 360),
        pitch_delta_degrees: number('Relative vertical look delta in degrees.', -89, 89),
      },
      required: ['yaw_delta_degrees', 'pitch_delta_degrees'],
      additionalProperties: false,
    },
    annotations: actionAnnotations('Look around Magicka semantically'),
  },
  {
    name: 'game_jump',
    description: 'Ask the game agent to perform one jump action.',
    inputSchema: { type: 'object', properties: {}, additionalProperties: false },
    annotations: actionAnnotations('Jump in Magicka semantically'),
  },
  {
    name: 'game_startup_continue',
    description: 'Advance exactly one native Magicka company-logo screen through CompanyState.SkipScreen on the game thread. No automatic skipping is performed.',
    inputSchema: { type: 'object', properties: {}, additionalProperties: false },
    annotations: actionAnnotations('Continue Magicka startup semantically'),
  },
  {
    name: 'game_menu_input',
    description: 'Send one direction to the native Magicka menu/Tome or an active messagebox through the game thread. Tome input requires a stable, non-store MenuState; messagebox input has native priority.',
    inputSchema: {
      type: 'object',
      properties: { direction: stringEnum(MENU_DIRECTIONS, 'Menu direction or native confirm/back action.') },
      required: ['direction'],
      additionalProperties: false,
    },
    annotations: actionAnnotations('Navigate Magicka menus semantically'),
  },
  {
    name: 'game_dialog_input',
    description: 'Send one native direction to the active Magicka messagebox, or confirm the story dialogue awaiting its real interactor.',
    inputSchema: {
      type: 'object',
      properties: { direction: stringEnum(DIALOG_DIRECTIONS, 'Dialog direction or native confirm/back action.') },
      required: ['direction'],
      additionalProperties: false,
    },
    annotations: actionAnnotations('Advance Magicka dialogs semantically'),
  },
  {
    name: 'game_pause_input',
    description: 'Toggle the native PlayState pause menu or navigate its visible top page using the exact native pause controller.',
    inputSchema: {
      type: 'object',
      properties: { direction: stringEnum(PAUSE_DIRECTIONS, 'Pause toggle, selection, back or navigation direction.') },
      required: ['direction'],
      additionalProperties: false,
    },
    annotations: actionAnnotations('Navigate Magicka pause semantically'),
  },
  {
    name: 'game_skip_cutscene',
    description: 'Confirm the native SubMenuIntro through its Tome ControllerA path (offline only), or call native PlayState.SkipCutscene twice: the first may show the skip tip and the second skips.',
    inputSchema: { type: 'object', properties: {}, additionalProperties: false },
    annotations: actionAnnotations('Skip a Magicka cutscene semantically'),
  },
  {
    name: 'game_load_scene',
    description: 'Load a source-XNB-allowlisted scene and spawn area inside the current native Level. Cross-level transitions are rejected.',
    inputSchema: {
      type: 'object',
      properties: {
        scene: { type: 'string', minLength: 1, maxLength: 128, pattern: '^[A-Za-z0-9_.-]+$', description: 'Scene name in the current Level; lookup is case-insensitive.' },
        area: { type: 'string', minLength: 1, maxLength: 128, pattern: '^[A-Za-z0-9_.-]+$', description: 'Verified native spawn locator; lookup is case-insensitive.' },
      },
      required: ['scene', 'area'],
      additionalProperties: false,
    },
    annotations: actionAnnotations('Load an allowlisted Magicka scene semantically'),
  },
  {
    name: 'game_conjure',
    description: 'Conjure one supported element through the game agent.',
    inputSchema: {
      type: 'object',
      properties: { element: stringEnum(ELEMENTS, 'Element to conjure.') },
      required: ['element'],
      additionalProperties: false,
    },
    annotations: actionAnnotations('Conjure a Magicka element'),
  },
  {
    name: 'game_cast',
    description: 'Cast a spell with one to five native queue elements and an explicit mode through the game agent.',
    inputSchema: {
      type: 'object',
      properties: {
        elements: {
          type: 'array',
          items: stringEnum(ELEMENTS, 'Spell element; order is preserved.'),
          minItems: 1,
          maxItems: 5,
          description: 'Ordered spell elements.',
        },
        mode: stringEnum(MODES, 'Spell casting mode.'),
      },
      required: ['elements', 'mode'],
      additionalProperties: false,
    },
    annotations: actionAnnotations('Cast a Magicka spell semantically'),
  },
  {
    name: 'game_combat',
    description: 'Press or release one supported combat button through the game agent.',
    inputSchema: {
      type: 'object',
      properties: {
        button: stringEnum(COMBAT_BUTTONS, 'Combat button to address.'),
        pressed: boolean('True for button-down; false for button-up.'),
      },
      required: ['button', 'pressed'],
      additionalProperties: false,
    },
    annotations: actionAnnotations('Operate a Magicka combat button semantically'),
  },
  {
    name: 'game_interact',
    description: 'Ask the game agent to perform its context interaction action.',
    inputSchema: { type: 'object', properties: {}, additionalProperties: false },
    annotations: actionAnnotations('Interact with Magicka semantically'),
  },
  {
    name: 'game_toggle_hands',
    description: 'Enable or disable first-person hands. When enabled is omitted, the backend reads mod.hands_enabled and sends the inverse set_hands action.',
    inputSchema: {
      type: 'object',
      properties: { enabled: boolean('Optional desired hands state; omission means toggle.') },
      additionalProperties: false,
    },
    annotations: actionAnnotations('Set or toggle Magicka hands semantically'),
  },
  {
    name: 'game_set_enabled',
    description: 'Enable or disable the first-person mod through the game agent.',
    inputSchema: {
      type: 'object',
      properties: { enabled: boolean('Desired first-person mod state.') },
      required: ['enabled'],
      additionalProperties: false,
    },
    annotations: actionAnnotations('Set Magicka first-person mod state semantically'),
  },
  {
    name: 'game_render_probe',
    description: 'Queue one read-only framebuffer color probe on the render thread immediately before Present; no screenshot or render-state change.',
    inputSchema: { type: 'object', properties: {}, additionalProperties: false },
    annotations: actionAnnotations('Probe Magicka framebuffer semantically'),
  },
];

const TOOL_SCHEMAS = new Map(SEMANTIC_TOOLS.map((tool) => [tool.name, tool.inputSchema]));

function invalid(message) {
  const error = new Error(message);
  error.code = 'INVALID_ARGUMENT';
  return error;
}

function validateValue(value, schema, name) {
  if (schema.type === 'object') {
    if (!value || typeof value !== 'object' || Array.isArray(value)) return `${name} must be an object.`;
    for (const key of Object.keys(value)) {
      if (!Object.prototype.hasOwnProperty.call(schema.properties || {}, key)) return `Unknown argument '${key}'.`;
    }
    for (const key of schema.required || []) {
      if (!Object.prototype.hasOwnProperty.call(value, key)) return `Missing argument '${key}'.`;
    }
    for (const [key, child] of Object.entries(schema.properties || {})) {
      if (!Object.prototype.hasOwnProperty.call(value, key)) continue;
      const problem = validateValue(value[key], child, key);
      if (problem) return problem;
    }
    return null;
  }
  if (schema.type === 'array') {
    if (!Array.isArray(value)) return `${name} must be an array.`;
    if (schema.minItems !== undefined && value.length < schema.minItems) return `${name} contains too few items.`;
    if (schema.maxItems !== undefined && value.length > schema.maxItems) return `${name} contains too many items.`;
    for (let index = 0; index < value.length; index += 1) {
      const problem = validateValue(value[index], schema.items, `${name}[${index}]`);
      if (problem) return problem;
    }
    if (schema.uniqueItems && new Set(value.map((item) => JSON.stringify(item))).size !== value.length) {
      return `${name} must not contain duplicate items.`;
    }
    return null;
  }
  if (schema.type === 'integer') {
    if (!Number.isSafeInteger(value)) return `${name} must be an integer.`;
  } else if (schema.type === 'number') {
    if (typeof value !== 'number' || !Number.isFinite(value)) return `${name} must be a finite number.`;
  } else if (schema.type === 'boolean') {
    if (typeof value !== 'boolean') return `${name} must be a boolean.`;
  } else if (schema.type === 'string') {
    if (typeof value !== 'string') return `${name} must be a string.`;
    if (schema.minLength !== undefined && value.length < schema.minLength) return `${name} is too short.`;
    if (schema.maxLength !== undefined && value.length > schema.maxLength) return `${name} is too long.`;
    if (schema.pattern && !(new RegExp(schema.pattern)).test(value)) return `${name} has an invalid format.`;
  }
  if (schema.minimum !== undefined && value < schema.minimum) return `${name} is below its minimum.`;
  if (schema.maximum !== undefined && value > schema.maximum) return `${name} is above its maximum.`;
  if (schema.enum && !schema.enum.includes(value)) return `${name} has an unsupported value.`;
  return null;
}

function validateSemanticArguments(name, args) {
  const schema = TOOL_SCHEMAS.get(name);
  if (!schema) throw invalid(`Unknown semantic tool '${name}'.`);
  const argumentsValue = args === undefined ? {} : args;
  if (!argumentsValue || typeof argumentsValue !== 'object' || Array.isArray(argumentsValue)) {
    throw invalid('arguments must be an object.');
  }
  const problem = validateValue(argumentsValue, schema, 'arguments');
  if (problem) throw invalid(problem);
  return argumentsValue;
}

function semanticTimeoutFor(name, args) {
  validateSemanticArguments(name, args);
  // All semantic calls, including the optional state + set_hands toggle, fit
  // inside the same bounded bridge deadline. The game agent's own IPC deadline
  // is enforced by semantic_backend.ps1.
  return BACKEND_TIMEOUT_MS;
}

function diagnostic(message) {
  process.stderr.write(`[magicka-semantic-bridge] ${message}\n`);
}

function callSemanticBackend(name, args, execution = {}) {
  let request;
  try {
    const validated = validateSemanticArguments(name, args);
    request = Buffer.from(JSON.stringify({ version: 1, tool: name, arguments: validated }), 'utf8').toString('base64');
  } catch (error) {
    return Promise.reject(error);
  }

  return new Promise((resolve, reject) => {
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
    let stdout = Buffer.alloc(0);
    let stderr = '';
    let settled = false;
    let timer;

    const finish = (callback, value) => {
      if (settled) return;
      settled = true;
      if (timer) clearTimeout(timer);
      callback(value);
    };

    child.stdout.on('data', (chunk) => {
      if (settled) return;
      stdout = Buffer.concat([stdout, chunk]);
      if (stdout.length > STDOUT_LIMIT_BYTES) {
        finish(reject, new Error('Semantic backend stdout exceeded the 2 MiB safety limit.'));
        child.kill();
      }
    });
    child.stderr.setEncoding('utf8');
    child.stderr.on('data', (chunk) => { stderr = (stderr + chunk).slice(-STDERR_LIMIT_BYTES); });
    child.on('error', (error) => finish(reject, new Error(`Could not start PowerShell 5.1 semantic backend: ${error.message}`)));
    child.on('close', (code, signal) => {
      if (execution.cancelled) {
        finish(reject, new Error('Semantic backend call was cancelled.'));
        return;
      }
      const text = stdout.toString('utf8').replace(/^\uFEFF/, '').trim();
      if (!text) {
        finish(reject, new Error(`Semantic backend returned no JSON (exit ${code}, signal ${signal}).${stderr ? ` ${stderr}` : ''}`));
        return;
      }
      try {
        const result = JSON.parse(text);
        if (!result || typeof result !== 'object' || Array.isArray(result)) throw new Error('Backend JSON must be an object.');
        if (typeof result.ok !== 'boolean') throw new Error('Backend JSON must contain a boolean ok field.');
        if (result.ok && !Object.prototype.hasOwnProperty.call(result, 'result')) throw new Error('Backend success is missing result.');
        if (!result.ok && (typeof result.code !== 'string' || typeof result.message !== 'string')) {
          throw new Error('Backend failure must contain string code and message fields.');
        }
        if (code !== 0 && result.ok) throw new Error(`Semantic backend exited ${code} without a structured failure.`);
        if (stderr.trim()) diagnostic(`backend diagnostic: ${stderr.trim()}`);
        finish(resolve, result);
      } catch (error) {
        finish(reject, new Error(`Invalid semantic backend JSON: ${error.message}${stderr ? ` ${stderr}` : ''}`));
      }
    });
    timer = setTimeout(() => {
      diagnostic(`${name} timed out; terminating only the bridge-owned PowerShell child, never the game.`);
      child.kill();
      finish(reject, new Error(`Semantic backend timeout for ${name}.`));
    }, semanticTimeoutFor(name, args));
  });
}

module.exports = {
  SEMANTIC_TOOLS,
  validateSemanticArguments,
  semanticTimeoutFor,
  callSemanticBackend,
};
