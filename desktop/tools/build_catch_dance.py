from dataclasses import dataclass
import json
from pathlib import Path

from PIL import Image


ACTION = Path(__file__).resolve().parents[1] / "assets" / "actions" / "catch-dance"
FLOOR_X, FLOOR_Y = 150, 237
ATLAS_NAMES = {
    "A": "catch-ball-poses.png",
    "B": "catch-turn-poses.png",
    "C": "catch-step-poses.png",
    "D": "catch-combo-poses.png",
    "E": "catch-rap-poses.png",
    "R": "dribble-poses.png",
}


def read_poses(folder):
    poses = {}
    for group, name in ATLAS_NAMES.items():
        with Image.open(folder / name) as image:
            alpha = image.getchannel("A")
            width, height = alpha.size
            scale = 0.49 * (1774 / width)
            for index in range(8):
                column, row = index % 4, index // 4
                left, top = width * column // 4, height * row // 2
                right, bottom = width * (column + 1) // 4, height * (row + 1) // 2
                tile = alpha.crop((left, top, right, bottom)).point(
                    lambda value: 255 if value >= 64 else 0
                )
                x0, y0, x1, y1 = tile.getbbox()
                feet = tile.crop((0, max(y0, y1 - 28), tile.width, y1)).getbbox()
                anchor_x = (feet[0] + feet[2]) / 2
                anchor_y = y1 - 0.5
                crop_x, crop_y = max(0, x0 - 3), max(0, y0 - 3)
                crop_w = min(tile.width, x1 + 3) - crop_x
                crop_h = min(tile.height, y1 + 3) - crop_y
                poses[f"{group}{index + 1}"] = {
                    "image": name,
                    "source": [left + crop_x, top + crop_y, crop_w, crop_h],
                    "destination": [
                        round((crop_x - anchor_x) * scale, 2),
                        round((crop_y - anchor_y) * scale, 2),
                        round(crop_w * scale, 2),
                        round(crop_h * scale, 2),
                    ],
                }
    return poses


@dataclass(frozen=True)
class Ball:
    x: float
    y: float
    angle: float = 0
    curve: str = "smooth"
    behind: bool = False
    size: float = 44

    def layer(self):
        half = self.size / 2
        return {
            "image": "prop-atlas.png",
            "source": [1347, 330, 99, 99],
            "destination": [self.x - FLOOR_X - half, self.y - FLOOR_Y - half, self.size, self.size],
            "track": "basketball",
            "stageSpace": True,
            "rotation": self.angle,
            "curve": self.curve,
            "clipEllipse": True,
        }


def add_ball(key):
    key("A1", 155, "来球入画", x=-4, ball=Ball(24, 155, -128, "linear"))
    key("A1", 170, "双手接球", x=-3, ball=Ball(82, 164, -43))
    key("A2", 325, "屈肘吸收来球", x=-2, sy=0.983, ball=Ball(97, 170, 2))
    key("A2", 515, x=0, sy=1.006, ball=Ball(105, 170, 7))
    key("R1", 525, "右手收球在侧", x=-2, tilt=-2, ball=Ball(106, 179, 17))
    key("R2", 310, "向下压重心", x=1, sy=0.975, ball=Ball(140, 174, 36))

    angle = 36
    hand_x = {"右": 86, "左": 217}
    hand_pose = {"右": "R3", "左": "R6"}

    def bounce(start, end, cue):
        nonlocal angle
        crossing = start != end
        sign = -1 if start == "右" else 1
        origin, target = hand_x[start], hand_x[end]
        floor_x = 150 if crossing else origin + sign * 6
        drop_pose = "A4" if start == "右" and crossing else "R5" if crossing else (
            "R4" if start == "右" else "A5"
        )
        key(hand_pose[start], 150, cue, x=sign * 4, sy=0.995,
            ball=Ball(origin, 188, angle, "fall"))
        key(drop_pose, 125, x=sign * 5, sy=0.987,
            ball=Ball(origin * .70 + floor_x * .30, 197, angle + 26, "fall", crossing))
        key("R5" if crossing else drop_pose, 64, "球触地",
            x=0 if crossing else sign * 5, sy=0.971,
            ball=Ball(floor_x, 216, angle + 51, "rise", crossing))
        key("R5" if crossing else drop_pose, 205, x=0 if crossing else sign * 4, sy=0.983,
            ball=Ball(floor_x * .64 + target * .36, 209, angle + 62, "rise", crossing))
        key(hand_pose[end], 190, "接回" + end + "手", x=3 if end == "左" else -3,
            sy=1.008, ball=Ball(target, 190, angle + 93))
        angle += 105

    bounce("右", "右", "原地拍球 1")
    bounce("右", "左", "胯下 1 右到左")
    bounce("左", "右", "胯下 2 左到右")
    bounce("右", "左", "胯下 3 右到左")
    bounce("左", "左", "原地拍球 2")
    bounce("左", "左", "原地拍球 3")
    bounce("左", "右", "胯下 4 左到右")
    bounce("右", "左", "胯下 5 右到左")
    bounce("左", "左", "原地拍球 4")

    key("A6", 260, "收球准备补拍", ball=Ball(190, 167, angle + 12))
    key("A2", 290, x=-2, ball=Ball(112, 171, angle + 33))
    angle += 42
    bounce("右", "右", "转球前补拍")
    key("A2", 275, "双手收球", x=-2, ball=Ball(106, 171, angle + 34))
    key("A6", 320, "举球到脸前", sy=1.012, ball=Ball(150, 137, angle + 90, "rise"))
    key("R7", 300, "左手高托", x=3, tilt=-2, ball=Ball(217, 100, angle + 165))
    key("A6", 220, "高位从左手交到右手", y=-2, ball=Ball(177, 105, angle + 232))
    key("A6", 260, ball=Ball(125, 119, angle + 294))
    key("A7", 420, "右手托转篮球", x=1, tilt=-1,
        ball=Ball(86, 105, angle + 354, "linear"))
    key("A7", 640, x=2, sy=1.014, ball=Ball(88, 103, angle + 775, "linear"))
    key("A7", 520, x=1, sy=0.994, ball=Ball(85, 104, angle + 1410, "linear"))
    key("A7", 370, "右腕带球准备离手", x=0, ball=Ball(83, 107, angle + 1915))
    key("A8", 215, "向右侧外抛，双手打开", x=4, tilt=-2,
        ball=Ball(80, 106, angle + 2135, "rise"))
    key("A8", 170, x=6, tilt=-1, ball=Ball(43, 82, angle + 2244, "linear"))
    key("A8", 75, "球离开画面", x=6, ball=Ball(-27, 80, angle + 2355, "linear"))


def build_manifest(sections, folder=ACTION):
    poses = read_poses(folder)
    frames = []

    def key(pose, milliseconds, cue=None, *, x=0, y=0, sx=1, sy=1, tilt=0, ball=None):
        actor = poses[pose]
        layers = [actor]
        if ball is not None:
            layers.insert(0 if ball.behind else 1, ball.layer())
        frame = {"durationMs": milliseconds, "layers": layers}
        motion = {
            name: value for name, value, default in
            (("x", x, 0), ("y", y, 0), ("scaleX", sx, 1), ("scaleY", sy, 1), ("tilt", tilt, 0))
            if value != default
        }
        if motion:
            frame["motion"] = motion
        if cue is not None:
            frame["cue"] = cue
        frames.append(frame)

    for section in sections:
        section(key)
    return {
        "schemaVersion": 1,
        "id": "catch-dance",
        "name": "鸡你太美舞蹈（新版）",
        "mode": "once",
        "poseTweenMs": 95,
        "frames": frames,
        "safeExitFrames": [0, len(frames) - 1],
    }


def write_manifest(manifest, folder=ACTION):
    lines = ["{"]
    for field in ("schemaVersion", "id", "name", "mode", "poseTweenMs"):
        lines.append(f'  "{field}": {json.dumps(manifest[field], ensure_ascii=False)},')
    lines.append('  "frames": [')
    lines.append(",\n".join("    " + json.dumps(frame, ensure_ascii=False) for frame in manifest["frames"]))
    lines.extend(('  ],', f'  "safeExitFrames": {manifest["safeExitFrames"]}', "}"))
    destination = folder / "action.json"
    stage = destination.with_suffix(".tmp")
    stage.write_text("\n".join(lines) + "\n", encoding="utf-8")
    stage.replace(destination)


if __name__ == "__main__":
    from catch_finish import add_finish
    from catch_middle import add_middle

    action = build_manifest((add_ball, add_middle, add_finish))
    write_manifest(action)
    print(f'{len(action["frames"])} poses across {sum(f["durationMs"] for f in action["frames"])} ms')
