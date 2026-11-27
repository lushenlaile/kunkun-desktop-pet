import { strict as assert } from 'node:assert';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { loadActions, sampleAction, softCutDelayMs } from './action-contract.mjs';

const atlas = readFileSync(new URL('../篮球关键姿势.png', import.meta.url));
assert.equal(atlas.subarray(0, 8).toString('hex'), '89504e470d0a1a0a');
assert.equal(atlas.toString('ascii', 12, 16), 'IHDR');
const atlasSize = { width: atlas.readUInt32BE(16), height: atlas.readUInt32BE(20) };
const poseAnchors = [[236, 422], [210, 422], [205, 422], [181, 417], [214, 412], [207, 411], [195, 413], [185, 414]];
const basketballStops = [0, 850, 1500, 2250, 3100, 3800, 4700, 5550, 6450, 7000];

function atlasLayer(pose) {
  const column = pose % 4;
  const row = Math.floor(pose / 4);
  const x = Math.floor(column * atlasSize.width / 4);
  const y = Math.floor(row * atlasSize.height / 2);
  const width = Math.floor((column + 1) * atlasSize.width / 4) - x;
  const height = Math.floor((row + 1) * atlasSize.height / 2) - y;
  const [anchorX, anchorY] = poseAnchors[pose];
  return { image: 'poses.png', source: [x, y, width, height], destination: [-anchorX, -anchorY, width, height] };
}

const idle = {
  folderId: 'idle',
  images: { 'poses.png': atlasSize },
  manifest: {
    schemaVersion: 1,
    id: 'idle',
    name: '抱球待机',
    mode: 'loop',
    frames: [{ durationMs: 1000, layers: [atlasLayer(0)] }],
    safeExitFrames: [0]
  }
};

const basketball = {
  folderId: 'basketball',
  images: { 'poses.png': atlasSize },
  manifest: {
    schemaVersion: 1,
    id: 'basketball',
    name: '篮球关键姿势预演',
    mode: 'once',
    frames: [0, 1, 2, 3, 4, 5, 6, 7, 0].map((pose, index) => ({
      durationMs: basketballStops[index + 1] - basketballStops[index],
      layers: [atlasLayer(pose)]
    })),
    safeExitFrames: [8]
  }
};

// Placeholder image dimensions prove extension via data without claiming finished wave artwork.
const shortWave = {
  folderId: 'short-wave',
  images: { 'body.png': { width: 48, height: 24 }, 'overlays/hand.png': { width: 8, height: 8 } },
  manifest: {
    schemaVersion: 1,
    id: 'short-wave',
    name: '挥手测试动作',
    mode: 'once',
    frames: [
      { durationMs: 130, layers: [{ image: 'body.png', source: [0, 0, 24, 24], destination: [-12, -24, 24, 24] }] },
      {
        durationMs: 310,
        layers: [
          { image: 'body.png', source: [24, 0, 24, 24], destination: [-12, -24, 24, 24] },
          { image: 'overlays/hand.png', source: [0, 0, 8, 8], destination: [9.5, -20, 8, 8] }
        ]
      }
    ]
  }
};

function makePack(id, edit) {
  const pack = structuredClone(shortWave);
  pack.folderId = id;
  pack.manifest.id = id;
  edit(pack);
  return pack;
}

test('one sampler handles a 7 s atlas clip, a differently timed multi-layer clip and an idle loop', () => {
  const { actions, rejected } = loadActions([idle, basketball, shortWave]);
  assert.deepEqual(rejected, []);
  assert.deepEqual([...actions.keys()], ['idle', 'basketball', 'short-wave']);
  const hoops = actions.get('basketball');
  assert.equal(hoops.durationMs, 7000);
  assert.deepEqual(hoops.frames.map((frame) => frame.startMs), basketballStops.slice(0, -1));
  assert.equal(sampleAction(hoops, 849.99).index, 0);
  assert.equal(sampleAction(hoops, 850).index, 1);
  assert.equal(sampleAction(hoops, 6999.99).finished, false);
  assert.equal(sampleAction(hoops, 7000).finished, true);
  assert.deepEqual(sampleAction(hoops, 7000).frame.layers, sampleAction(hoops, 0).frame.layers);

  const wave = actions.get('short-wave');
  assert.equal(wave.durationMs, 440);
  assert.deepEqual(sampleAction(wave, 130).frame.layers.map((layer) => layer.image), ['body.png', 'overlays/hand.png']);
  assert.deepEqual(sampleAction(wave, 130).frame.layers[1].destination, [9.5, -20, 8, 8]);
  assert.equal(sampleAction(actions.get('idle'), 2500).finished, false);
});

test('a new action needs no code branch, and removing basketball preserves idle and wave', () => {
  assert.deepEqual([...loadActions([idle]).actions.keys()], ['idle']);
  const { actions } = loadActions([idle, shortWave]);
  assert.deepEqual([...actions.keys()], ['idle', 'short-wave']);
  assert.equal(sampleAction(actions.get('idle'), 0).index, 0);
  assert.equal(sampleAction(actions.get('short-wave'), 0).index, 0);
});

test('bad schema, asset references, timing and duplicate packs are isolated', () => {
  const duplicate = structuredClone(basketball);
  duplicate.manifest.name = '错误的重名包';
  const failed = [
    duplicate,
    makePack('bad-version', (pack) => { pack.manifest.schemaVersion = 2; }),
    makePack('bad-id', (pack) => { pack.manifest.id = 'other-id'; }),
    makePack('bad-path', (pack) => { pack.manifest.frames[0].layers[0].image = '../body.png'; }),
    makePack('missing-image', (pack) => { pack.manifest.frames[0].layers[0].image = 'absent.png'; }),
    makePack('bad-source', (pack) => { pack.manifest.frames[0].layers[0].source = [47, 0, 2, 24]; }),
    makePack('bad-destination', (pack) => { pack.manifest.frames[0].layers[0].destination = [0, 0, -1, 24]; }),
    makePack('bad-exit', (pack) => { pack.manifest.safeExitFrames = [2]; }),
    makePack('bad-duration', (pack) => { pack.manifest.frames[0].durationMs = 0; })
  ];
  const { actions, rejected } = loadActions([idle, basketball, ...failed, shortWave]);
  assert.deepEqual([...actions.keys()], ['idle', 'basketball', 'short-wave']);
  assert.deepEqual(rejected.map(({ folderId }) => folderId), failed.map(({ folderId }) => folderId));
  assert.match(rejected[0].reason, /Duplicate/);
  assert.equal(actions.get('basketball').name, basketball.manifest.name);
  assert.throws(() => loadActions([basketball]), /idle loop/);
  assert.throws(() => loadActions([makePack('idle', () => {})]), /idle loop/);
});

test('soft cuts prefer the next marker within budget, respect once completion and wrap loops', () => {
  const { actions } = loadActions([idle, basketball, shortWave]);
  const hoops = actions.get('basketball');
  assert.equal(softCutDelayMs(hoops, 6200), 200);
  assert.equal(softCutDelayMs(hoops, 6300), 150);
  assert.equal(softCutDelayMs(hoops, 6450), 0);
  assert.equal(softCutDelayMs(hoops, 6990), 10);
  assert.equal(softCutDelayMs(hoops, 7000), 0);
  assert.equal(softCutDelayMs(actions.get('short-wave'), 0), 200);
  assert.equal(softCutDelayMs(actions.get('short-wave'), 400), 40);
  assert.equal(softCutDelayMs(actions.get('idle'), 900), 100);
  assert.equal(softCutDelayMs(actions.get('idle'), 2000), 0);
  assert.throws(() => sampleAction(hoops, -1), /finite nonnegative/);
});

test('sparse author markers warn without blocking their actions', () => {
  const atDeadline = makePack('at-deadline', (pack) => {
    pack.manifest.frames[0].durationMs = 200;
    pack.manifest.frames[1].durationMs = 200;
    pack.manifest.safeExitFrames = [1];
  });
  const { actions, rejected, warnings } = loadActions([idle, basketball, shortWave, atDeadline]);
  assert.equal(actions.size, 4);
  assert.deepEqual(rejected, []);
  assert.deepEqual(warnings.map(({ folderId, maxGapMs }) => [folderId, maxGapMs]), [
    ['idle', 1000], ['basketball', 6450]
  ]);
});
