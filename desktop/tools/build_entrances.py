import json
from pathlib import Path
from shutil import copyfile

from PIL import Image


DESKTOP = Path(__file__).resolve().parents[1]
ACTIONS = DESKTOP / "assets" / "actions"
ATLAS = "character-poses.png"
PROPS = "prop-atlas.png"
IDLE_ACTOR = "idle-poses.png"
FLOOR_X, FLOOR_Y = 150, 237


def packed_pose(source, name, left, top, scale, curve="linear"):
    return {
        "image": name,
        "source": source,
        "destination": [round(value, 3) for value in (
            left - FLOOR_X, top - FLOOR_Y, source[2] * scale, source[3] * scale
        )],
        "track": "actor",
        "curve": curve,
    }


def read_atlas(folder, hips):
    with Image.open(folder / ATLAS) as atlas:
        alpha = atlas.getchannel("A").point(lambda value: 255 if value >= 64 else 0)
    poses = []
    for index, hip in enumerate(hips):
        row, col = divmod(index, 4)
        left, right = (col * alpha.width // 4, (col + 1) * alpha.width // 4)
        top, bottom = (row * alpha.height // 2, (row + 1) * alpha.height // 2)
        _, _, _, y1 = alpha.crop((left, top, right, bottom)).getbbox()
        # Keep a stable tile size so the actor track doesn't stretch between poses.
        poses.append(([left, top, right - left, bottom - top], hip, y1 - 0.5))
    return poses


def actor(poses, pose, x, feet, scale, curve="linear"):
    source, hip, sole = poses[pose - 1]
    return packed_pose(source, ATLAS, x - hip * scale, feet - sole * scale, scale, curve)


def resting_pose():
    # Match PetArtwork's first baked pose exactly at the idle hand-off.
    pose = packed_pose([0, 0, 443, 443], PROPS, FLOOR_X - 236 * 0.495,
                       FLOOR_Y - 422 * 0.495, 0.495)
    del pose["track"]
    return pose


def resting_layers(ball_angle):
    body = packed_pose([0, 0, 443, 443], IDLE_ACTOR, FLOOR_X - 236 * 0.495,
                       FLOOR_Y - 423 * 0.495, 0.495, "smooth")
    return [body, ball(106, 182, ball_angle, size=49)]


def ball(x, y, angle, curve="linear", size=44):
    return {
        "image": PROPS,
        "source": [1347, 330, 99, 99],
        "destination": [x - FLOOR_X - size / 2, y - FLOOR_Y - size / 2, size, size],
        "track": "basketball",
        "stageSpace": True,
        "rotation": angle,
        "curve": curve,
        "clipEllipse": True,
    }


def moonwalk(poses):
    glide = [
        (0, 1, 400), (235, 2, 375), (460, 3, 350),
        (685, 4, 322), (920, 5, 293), (1155, 6, 269),
        (1390, 1, 244), (1625, 2, 218), (1850, 3, 194),
        (2075, 4, 172), (2280, 5, 152), (2435, 7, 145),
    ]
    keys = [(time, [actor(poses, pose, x, 237, 0.50)]) for time, pose, x in glide]
    keys += [
        (2535, [actor(poses, 7, 146, 237, 0.50), ball(-27, 215, 133)]),
        (2645, [actor(poses, 8, 148, 237, 0.50), ball(10, 215, 187)]),
        (2790, [actor(poses, 8, 150, 237, 0.50), ball(54, 215, 246, "rise")]),
        (2990, [actor(poses, 8, 150, 237, 0.50), ball(85, 181, 315, "smooth", 46)]),
        (3145, [actor(poses, 8, 150, 237, 0.50), ball(104, 182, 360, size=48)]),
        (3280, resting_layers(360)),
        (3430, [resting_pose()]),
    ]
    return keys, 3820


def rift(poses):
    keys = [
        (0, []),
        (960, [ball(216, 132, 0, size=3)]),
        (1090, [ball(191, 143, -35, "fall", 31)]),
        (1350, [ball(129, 215, -117, "rise")]),
        (1460, [ball(110, 199, -165, "smooth")]),
        (1565, [ball(96, 201, -209, "fall")]),
        (1725, [ball(78, 215, -262, "rise")]),
        (1810, [ball(71, 211, -279, "fall")]),
        (1935, [ball(66, 215, -292)]),
        (1970, [actor(poses, 1, 212, 146, 0.07, "rise"), ball(65, 215, -294)]),
        (2110, [actor(poses, 1, 212, 179, 0.28, "smooth"), ball(64, 215, -298)]),
        (2205, [actor(poses, 2, 210, 185, 0.34, "smooth"), ball(64, 215, -298)]),
        (2380, [actor(poses, 2, 202, 201, 0.44, "rise"), ball(64, 215, -298)]),
        (2480, [actor(poses, 3, 190, 185, 0.48, "rise"), ball(64, 215, -298)]),
        (2600, [actor(poses, 4, 174, 167, 0.50, "fall"), ball(64, 215, -298)]),
        (2725, [actor(poses, 5, 161, 195, 0.50, "fall"), ball(64, 215, -298)]),
        (2960, [actor(poses, 6, 153, 237, 0.50, "smooth"), ball(64, 215, -298)]),
        (3095, [actor(poses, 6, 150, 237, 0.50, "smooth"), ball(64, 215, -298)]),
        (3225, [actor(poses, 7, 145, 237, 0.50, "smooth"), ball(64, 215, -298)]),
        (3410, [actor(poses, 7, 146, 237, 0.50, "smooth"), ball(70, 207, -282, "rise")]),
        (3610, [actor(poses, 8, 148, 237, 0.50, "smooth"), ball(87, 181, -333, "smooth", 46)]),
        (3825, [actor(poses, 8, 150, 237, 0.50), ball(104, 182, -360, size=48)]),
        (4000, resting_layers(-360)),
        (4180, [resting_pose()]),
    ]
    return keys, 4540


def write_action(action_id, name, hips, build_keys, tween_ms):
    folder = ACTIONS / action_id
    keys, end = build_keys(read_atlas(folder, hips))
    times = [time for time, _ in keys] + [end]
    frames = [{"durationMs": times[i + 1] - time, "layers": layers}
              for i, (time, layers) in enumerate(keys)]
    fields = {"schemaVersion": 1, "id": action_id, "name": name, "mode": "once", "poseTweenMs": tween_ms}
    lines = ["{", *(f'  "{key}": {json.dumps(value, ensure_ascii=False)},' for key, value in fields.items()),
             '  "frames": [',
             ",\n".join("    " + json.dumps(frame, ensure_ascii=False) for frame in frames),
             "  ],", f'  "safeExitFrames": [{len(frames) - 1}]', "}"]
    copyfile(DESKTOP.parent / "篮球关键姿势.png", folder / PROPS)
    copyfile(DESKTOP / "assets" / "basketball-character-poses.png", folder / IDLE_ACTOR)
    target = folder / "action.json"
    temporary = target.with_suffix(".tmp")
    temporary.write_text("\n".join(lines) + "\n", encoding="utf-8")
    temporary.replace(target)
    print(f"{action_id}: {len(frames)} frames, {end} ms")


if __name__ == "__main__":
    write_action("moonwalk-enter", "太空步入场", [225] * 8, moonwalk, 90)
    write_action("void-enter", "虚空裂隙入场", [230, 222, 246, 218, 225, 221, 232, 227], rift, 65)
