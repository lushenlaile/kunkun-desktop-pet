const ACTION_ID = /^[a-z][a-z0-9]*(?:-[a-z0-9]+)*$/;
const PATH_SEGMENT = /^[\p{L}\p{M}\p{N}_-][\p{L}\p{M}\p{N}_. -]*$/u;
const WINDOWS_DEVICE_NAME = /^(?:con|prn|aux|nul|(?:com|lpt)[1-9¹²³])(?:\.|$)/i;
const SOFT_CUT_DEADLINE_MS = 200;

const isRecord = (value) => value !== null && typeof value === 'object' && !Array.isArray(value);
const isPositiveInteger = (value) => Number.isSafeInteger(value) && value > 0;

function requireThat(condition, message) {
  if (!condition) throw new TypeError(message);
}

function isRelativePng(image) {
  return typeof image === 'string'
    && image.toLowerCase().endsWith('.png')
    && image.split('/').every((segment) => PATH_SEGMENT.test(segment)
      && !/[. ]$/.test(segment)
      && !WINDOWS_DEVICE_NAME.test(segment));
}

function compileLayer(layer, images) {
  requireThat(isRecord(layer) && isRelativePng(layer.image), 'Layer image must be a safe relative PNG path');
  const { image, source, destination } = layer;

  requireThat(Object.hasOwn(images, image), `Missing image metadata for ${image}`);
  const size = images[image];
  requireThat(isRecord(size) && isPositiveInteger(size.width) && isPositiveInteger(size.height),
    `Invalid image dimensions for ${image}`);
  requireThat(Array.isArray(source) && source.length === 4 && Array.from(source).every(Number.isSafeInteger),
    `Source rectangle must contain four integers for ${image}`);
  const [x, y, width, height] = source;
  requireThat(x >= 0 && y >= 0 && width > 0 && height > 0
    && width <= size.width - x && height <= size.height - y, `Source rectangle exceeds ${image}`);
  requireThat(Array.isArray(destination) && destination.length === 4 && Array.from(destination).every(Number.isFinite)
    && destination[2] > 0 && destination[3] > 0, `Invalid destination rectangle for ${image}`);

  return { image, source: [...source], destination: [...destination] };
}

function compileAction(pack) {
  requireThat(isRecord(pack) && isRecord(pack.manifest) && isRecord(pack.images), 'Invalid action descriptor');
  const { folderId, manifest, images } = pack;
  const { schemaVersion, id, name, mode, frames, safeExitFrames = [] } = manifest;
  requireThat(schemaVersion === 1, 'Unsupported action schema version');
  requireThat(typeof id === 'string' && ACTION_ID.test(id) && id === folderId, 'Action ID must match its folder');
  requireThat(typeof name === 'string' && name.trim().length > 0, 'Action name is required');
  requireThat(mode === 'once' || mode === 'loop', 'Action mode must be once or loop');
  requireThat(id !== 'idle' || mode === 'loop', 'The reserved idle action must loop');
  requireThat(Array.isArray(frames) && frames.length > 0, 'Action must contain at least one frame');
  requireThat(Array.isArray(safeExitFrames), 'Safe exit frames must be an array');
  const safeIndices = [...safeExitFrames];
  requireThat(safeIndices.every((index) => Number.isSafeInteger(index) && index >= 0 && index < frames.length)
    && new Set(safeIndices).size === safeIndices.length, 'Safe exit frames must be unique valid zero-based indices');

  let durationMs = 0;
  const compiledFrames = Array.from(frames, (frame) => {
    requireThat(isRecord(frame) && isPositiveInteger(frame.durationMs) && Array.isArray(frame.layers),
      'Frame requires a positive integer duration and an array of layers');
    const startMs = durationMs;
    durationMs += frame.durationMs;
    requireThat(Number.isSafeInteger(durationMs), 'Action duration is outside the safe integer range');
    return { startMs, durationMs: frame.durationMs, layers: Array.from(frame.layers, (layer) => compileLayer(layer, images)) };
  });
  const safeExitsMs = safeIndices.sort((a, b) => a - b).map((index) => compiledFrames[index].startMs);
  return { id, name, mode, durationMs, frames: compiledFrames, safeExitsMs };
}

function getLongestSafeExitGap(action) {
  const { safeExitsMs, mode, durationMs } = action;
  if (safeExitsMs.length === 0) return 0;

  const exits = mode === 'once' ? [0, ...safeExitsMs, durationMs] : safeExitsMs;
  let maxGapMs = mode === 'loop' ? durationMs - exits.at(-1) + exits[0] : 0;
  for (let index = 1; index < exits.length; index++) {
    maxGapMs = Math.max(maxGapMs, exits[index] - exits[index - 1]);
  }
  return maxGapMs;
}

// The caller supplies descriptors in registration order, with the built-in idle package first.
export function loadActions(packages) {
  const actions = new Map();
  const rejected = [];
  const warnings = [];
  for (const pack of packages) {
    try {
      const action = compileAction(pack);
      requireThat(!actions.has(action.id), `Duplicate action ID: ${action.id}`);
      const maxGapMs = getLongestSafeExitGap(action);
      actions.set(action.id, action);
      if (maxGapMs > SOFT_CUT_DEADLINE_MS) {
        warnings.push({ folderId: action.id, maxGapMs, reason: 'Safe exit gap exceeds the soft cut deadline' });
      }
    } catch (error) {
      rejected.push({ folderId: pack?.folderId ?? null, reason: error.message });
    }
  }
  requireThat(actions.has('idle'), 'A valid idle loop is required');
  return { actions, rejected, warnings };
}

function checkElapsed(elapsedMs) {
  requireThat(Number.isFinite(elapsedMs) && elapsedMs >= 0, 'Elapsed time must be a finite nonnegative number');
}

export function sampleAction(action, elapsedMs) {
  checkElapsed(elapsedMs);
  const once = action.mode === 'once';
  const finished = once && elapsedMs >= action.durationMs;
  const positionMs = once ? Math.min(elapsedMs, action.durationMs) : elapsedMs % action.durationMs;
  const index = action.frames.findLastIndex((frame) => frame.startMs <= positionMs);
  return { index, frame: action.frames[index], finished };
}

// Call once when a soft interruption arrives. The caller owns the resulting deadline.
export function softCutDelayMs(action, elapsedMs) {
  checkElapsed(elapsedMs);
  const once = action.mode === 'once';
  if (once && elapsedMs >= action.durationMs) return 0;

  const positionMs = once ? elapsedMs : elapsedMs % action.durationMs;
  const nextExit = action.safeExitsMs.find((offset) => offset >= positionMs);
  const timeToEnd = once ? action.durationMs - positionMs : Infinity;
  if (nextExit !== undefined) return Math.min(SOFT_CUT_DEADLINE_MS, timeToEnd, nextExit - positionMs);
  if (!once && action.safeExitsMs.length > 0) {
    const timeToNextLoopExit = action.durationMs - positionMs + action.safeExitsMs[0];
    return Math.min(SOFT_CUT_DEADLINE_MS, timeToNextLoopExit);
  }
  return Math.min(SOFT_CUT_DEADLINE_MS, timeToEnd);
}
